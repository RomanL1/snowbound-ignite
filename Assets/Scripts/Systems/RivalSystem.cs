using System;
using System.Collections.Generic;
using UnityEngine;

namespace Snowbound
{
    /// <summary>A shove as the attacker's side detected it. Network seam (DECISIONS D3.12): plain data only.</summary>
    public struct ShoveHit
    {
        public string AttackerId;
        public bool Heavy;
        public bool Aura;         // IGNITE aura knock: push only, no bail roll, steal or grudge
        public Vector3 PushDir;   // flat world direction the victim is pushed
    }

    /// <summary>What the victim's side applied for a <see cref="ShoveHit"/>, reported back to the attacker.</summary>
    public struct ShoveResult
    {
        public bool Bailed;       // the bail roll forced a wipeout
        public bool Nemesis;      // the victim was a Nemesis of the attacker and went down
        public float Stolen;      // boost (0..1) taken from the victim and given to the attacker
    }

    /// <summary>
    /// Rider identity + shove combat (GDD §4.2, DECISIONS D3.1-D3.12). The attacker detects a shove and sends a
    /// <see cref="ShoveHit"/>; the victim applies push, bail roll, boost steal and grudge and returns a
    /// <see cref="ShoveResult"/>. Today both sides run locally; a network layer would carry the two structs.
    /// </summary>
    [DefaultExecutionOrder(10)]
    public class RivalSystem : MonoBehaviour
    {
        public static readonly List<RivalSystem> All = new List<RivalSystem>();

        public string RiderId = "Player";
        public string DisplayName = "You";
        public bool IsPlayer;
        /// <summary>LAN partner's rider: simulated here, but its shoves and the hits it takes resolve on its own machine.</summary>
        [NonSerialized] public bool IsRemote;
        public Color Color = Color.white;
        /// <summary>Roster entry this body rides as (set by <see cref="Session.CastRiders"/>); null = scene defaults.</summary>
        [NonSerialized] public RiderDef Def;

        public BoardController Board;
        public BoostManager Boost;
        [Tooltip("Shove and grudge numbers. Unassigned = defaults.")]
        public RiderTuning Tuning;

        public RiderTuning T => RiderTuning.OrDefault(Tuning);

        public float CooldownRemaining { get; private set; }
        public bool IsShoving => _shoveAnim > 0f;
        /// <summary>Shove button held, waiting to see whether it becomes a heavy.</summary>
        public bool IsChargingShove => _charging;

        public event Action<RivalSystem> OnShoveLanded;              // victim
        public event Action<RivalSystem, ShoveResult> OnShoveResult;  // victim, what happened
        public event Action<RivalSystem> OnShoved;                   // attacker
        /// <summary>
        /// A hit on an <see cref="IsRemote"/> rider: the network layer sends it to the partner and calls
        /// <see cref="ConfirmRemoteHit"/> with the reply. (attacker, victim, hit)
        /// </summary>
        public static event Action<RivalSystem, RivalSystem, ShoveHit> OnRemoteHit;
        /// <summary>This AI taunts <c>target</c> (D3.11 text trash talk).</summary>
        public event Action<RivalSystem, string> OnTrashTalk;
        /// <summary>Riders knocked by this rider's IGNITE aura (diagnostics).</summary>
        public int AuraKnocks { get; private set; }
        /// <summary>This rider's IGNITE aura knocked <c>victim</c> aside; true if it wiped out (D3.17).</summary>
        public event Action<RivalSystem, bool> OnAuraLanded;
        /// <summary>Seconds left on the hit flash after an aura knock (drives <see cref="RiderVisual"/>).</summary>
        public float AuraFlash { get; private set; }

        TrickSystem _tricks;
        float _shoveAnim, _chargeTime, _chargeDir, _nextTaunt;
        bool _charging;
        readonly Dictionary<RivalSystem, float> _auraNext = new Dictionary<RivalSystem, float>();

        void Awake() => _tricks = GetComponent<TrickSystem>();
        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        public static RivalSystem Find(string riderId)
        {
            foreach (var r in All) if (r.RiderId == riderId) return r;
            return null;
        }

        /// <summary>Grudge this rider holds against <paramref name="other"/> (the player holds none).</summary>
        public float GrudgeAgainst(RivalSystem other) => IsPlayer || IsRemote || other == null ? 0f : GrudgeStore.Get(RiderId, other.RiderId);
        public GrudgeTier TierAgainst(RivalSystem other) => GrudgeStore.TierOf(GrudgeAgainst(other), T);

        bool CanAct => Board.State != RiderState.Wipeout && !Board.IsFrozen;
        bool CanBeHit => Board.State != RiderState.Wipeout && !Board.IsFrozen;

        void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            CooldownRemaining -= dt;
            _shoveAnim -= dt;
            AuraFlash -= dt;
            if (IsRemote) return; // the partner's machine throws its shoves
            TickShoveInput(Board.CurrentInput, dt);
            if (Boost != null && Boost.IgniteActive && Boost.IsBoosting) IgniteAura();
        }

        // ------------------------------------------------------------------ shove input
        /// <summary>Tap = light; hold <see cref="RiderTuning.HeavyShoveHold"/> or shove while boosting = heavy (D3.3).</summary>
        void TickShoveInput(RiderInputState input, float dt)
        {
            if (!CanAct) { _charging = false; return; }
            if (!_charging)
            {
                if (!input.ShovePressed || CooldownRemaining > 0f) return;
                _charging = true;
                _chargeTime = 0f;
                _chargeDir = input.ShoveDir;
                if (Boost != null && Boost.IsBoosting) ReleaseShove(true);
                return;
            }
            _chargeTime += dt;
            if (_chargeTime >= T.HeavyShoveHold) ReleaseShove(true);
            else if (!input.ShoveHeld) ReleaseShove(false);
        }

        void ReleaseShove(bool heavy)
        {
            _charging = false;
            Shove(heavy, _chargeDir);
        }

        /// <summary>Throws a shove now, skipping the hold (harness, future network replay). True if it connected.</summary>
        public bool Shove(bool heavy, float dir)
        {
            CooldownRemaining = T.ShoveCooldown;
            _shoveAnim = 0.3f;
            var victim = ShoveTarget(dir, out Vector3 push);
            if (victim == null) return false;
            var hit = new ShoveHit { AttackerId = RiderId, Heavy = heavy, PushDir = push };
            if (victim.IsRemote) OnRemoteHit?.Invoke(this, victim, hit);
            else ConfirmHit(victim, hit, victim.ReceiveHit(this, hit));
            return true;
        }

        /// <summary>
        /// Nearest rider inside the shove box (GDD 2.2 m sideways, 1.8 m ahead/behind; 1.6 m up/down) on the chosen side
        /// (<paramref name="dir"/> -1 left, +1 right, 0 either).
        /// </summary>
        public RivalSystem ShoveTarget(float dir, out Vector3 push)
        {
            Vector3 fwd = Board.Heading;
            fwd.y = 0f;
            fwd = fwd.sqrMagnitude > 1e-4f ? fwd.normalized : transform.forward;
            Vector3 right = Vector3.Cross(Vector3.up, fwd);

            RivalSystem best = null;
            float bestD = float.MaxValue, bestLat = 0f;
            foreach (var r in All)
            {
                if (r == this || !r.CanBeHit) continue;
                Vector3 d = r.transform.position - transform.position;
                float lat = Vector3.Dot(d, right), lon = Vector3.Dot(d, fwd);
                if (Mathf.Abs(lat) > T.ShoveRangeLateral || Mathf.Abs(lon) > T.ShoveRangeLongitudinal) continue;
                if (Mathf.Abs(d.y) > T.ShoveRangeVertical) continue;
                if (dir != 0f && lat * dir < -0.25f) continue; // wrong side (riders dead ahead/behind count for both)
                if (d.sqrMagnitude < bestD) { bestD = d.sqrMagnitude; best = r; bestLat = lat; }
            }
            float side = dir != 0f ? dir : bestLat >= 0f ? 1f : -1f;
            push = right * side;
            return best;
        }

        // ------------------------------------------------------------------ hit resolution
        /// <summary>Victim side: push, bail roll (D3.4), boost loss (D3.5), grudge (D3.6).</summary>
        public ShoveResult ReceiveHit(RivalSystem attacker, ShoveHit hit)
        {
            var result = new ShoveResult();
            if (!CanBeHit) return result;
            if (hit.Aura)
            {
                result.Bailed = UnityEngine.Random.value < T.IgniteAuraBailChance;
                Board.ApplyHit(hit.PushDir, T.ShoveSpeedSteal, T.HeavyShovePush);
                if (result.Bailed) Board.Bail();
                AuraFlash = 0.5f;
                OnShoved?.Invoke(attacker);
                return result;
            }

            bool wasNemesis = TierAgainst(attacker) == GrudgeTier.Nemesis;
            // Toughness lowers the chance of going down (GDD §4.1).
            result.Bailed = UnityEngine.Random.value < (hit.Heavy ? T.HeavyShoveBailChance : T.LightShoveBailChance) * Board.Stats.Resist;
            result.Nemesis = wasNemesis && result.Bailed;
            result.Stolen = result.Nemesis ? T.BoostStealNemesis : hit.Heavy ? T.BoostStealHeavy : T.BoostStealLight;

            Board.ApplyHit(hit.PushDir, T.ShoveSpeedSteal, hit.Heavy ? T.HeavyShovePush : T.LightShovePush);
            if (result.Bailed) Board.Bail();
            Boost?.Drain(result.Stolen);
            if (!IsPlayer && attacker != null)
                GrudgeStore.Add(RiderId, attacker.RiderId, hit.Heavy ? T.GrudgeHeavy : T.GrudgeLight);

            OnShoved?.Invoke(attacker);
            return result;
        }

        /// <summary>Attacker side: speed share, stolen boost, revenge (D3.7) and the Nemesis bonus (D3.10).</summary>
        void ConfirmHit(RivalSystem victim, ShoveHit hit, ShoveResult result)
        {
            Board.AddSpeedFraction(T.ShoveSpeedSteal * T.ShoveAttackerSpeedShare);
            Boost?.Add(result.Stolen);
            if (result.Bailed && !IsPlayer) GrudgeStore.Add(RiderId, victim.RiderId, -T.GrudgeRevenge);
            if (result.Nemesis && _tricks != null) _tricks.AddBonus(T.NemesisKnockdownPoints);
            OnShoveLanded?.Invoke(victim);
            OnShoveResult?.Invoke(victim, result);
        }

        /// <summary>Attacker side of a hit the LAN partner resolved (shove only; aura knocks need no reply).</summary>
        public void ConfirmRemoteHit(RivalSystem victim, ShoveHit hit, ShoveResult result)
        {
            if (hit.Aura) { AuraKnocks++; OnShoveLanded?.Invoke(victim); OnAuraLanded?.Invoke(victim, result.Bailed); return; }
            ConfirmHit(victim, hit, result);
        }

        /// <summary>Called by AI to taunt; rate-limited per rider.</summary>
        public bool TrashTalk(RivalSystem target, string line)
        {
            if (Time.time < _nextTaunt) return false;
            _nextTaunt = Time.time + T.TrashTalkCooldown;
            OnTrashTalk?.Invoke(target, line);
            return true;
        }

        /// <summary>
        /// GDD §2.2: in IGNITE, boosting into a rival knocks them aside without pressing shove. Heavy-shove push and a
        /// bail roll (D3.17), but no boost steal and no grudge (DECISIONS, Phase 2 interpretations).
        /// </summary>
        void IgniteAura()
        {
            if (!CanAct) return;
            float now = Time.time;
            foreach (var r in All)
            {
                if (r == this || !r.CanBeHit) continue;
                Vector3 push = r.transform.position - transform.position;
                if (push.sqrMagnitude > T.IgniteAuraRange * T.IgniteAuraRange) continue;
                if (_auraNext.TryGetValue(r, out float next) && now < next) continue;
                _auraNext[r] = now + T.IgniteAuraCooldown;
                push.y = 0f;
                _shoveAnim = 0.3f;
                var hit = new ShoveHit { AttackerId = RiderId, Aura = true, PushDir = push.sqrMagnitude > 1e-4f ? push.normalized : transform.right };
                if (r.IsRemote) { OnRemoteHit?.Invoke(this, r, hit); continue; }
                var result = r.ReceiveHit(this, hit);
                AuraKnocks++;
                OnShoveLanded?.Invoke(r);
                OnAuraLanded?.Invoke(r, result.Bailed);
            }
        }

        void OnApplicationQuit() => GrudgeStore.Save();
    }
}
