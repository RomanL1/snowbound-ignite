using System;
using System.Collections.Generic;
using UnityEngine;

namespace Snowbound
{
    /// <summary>Persistent victim→attacker grudge counts (PlayerPrefs), read by AI to target aggression.</summary>
    public static class GrudgeBook
    {
        /// <summary>False = in-memory only (smoke tests must not leak grudges into the player's saves).</summary>
        public static bool Persist = true;
        static readonly Dictionary<string, int> Memory = new Dictionary<string, int>();

        static string Key(string victim, string attacker) => $"grudge.{victim}.{attacker}";

        public static int Get(string victim, string attacker)
        {
            string k = Key(victim, attacker);
            return Persist ? PlayerPrefs.GetInt(k, 0) : Memory.TryGetValue(k, out int v) ? v : 0;
        }

        public static int Increment(string victim, string attacker)
        {
            string k = Key(victim, attacker);
            int v = Get(victim, attacker) + 1;
            if (Persist) PlayerPrefs.SetInt(k, v);
            else Memory[k] = v;
            return v;
        }

        public static void Save()
        {
            if (Persist) PlayerPrefs.Save();
        }
    }

    /// <summary>
    /// Rider identity + shove combat. Shoving the nearest rider steals their momentum, feeds the attacker's boost,
    /// and records a grudge that makes AI hunt whoever wronged them.
    /// </summary>
    [DefaultExecutionOrder(10)]
    public class RivalSystem : MonoBehaviour
    {
        public static readonly List<RivalSystem> All = new List<RivalSystem>();

        public string RiderId = "Player";
        public string DisplayName = "You";
        public bool IsPlayer;
        public Color Color = Color.white;

        public BoardController Board;
        public BoostManager Boost;
        [Tooltip("Shove and grudge numbers. Unassigned = defaults.")]
        public RiderTuning Tuning;

        public RiderTuning T => RiderTuning.OrDefault(Tuning);
        public float ShoveRange => T.ShoveRange;

        public float CooldownRemaining { get; private set; }
        public bool IsShoving => _shoveAnim > 0f;

        public event Action<RivalSystem> OnShoveLanded;   // victim
        public event Action<RivalSystem> OnShoved;        // attacker
        /// <summary>Riders knocked by this rider's IGNITE aura (diagnostics).</summary>
        public int AuraKnocks { get; private set; }

        float _shoveAnim;
        readonly Dictionary<RivalSystem, float> _auraNext = new Dictionary<RivalSystem, float>();

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        void FixedUpdate()
        {
            CooldownRemaining -= Time.fixedDeltaTime;
            _shoveAnim -= Time.fixedDeltaTime;
            if (Board.CurrentInput.ShovePressed) TryShove();
            if (Boost != null && Boost.IgniteActive && Boost.IsBoosting) IgniteAura();
        }

        /// <summary>
        /// GDD §2.2: in IGNITE, boosting into a rival knocks them aside without pressing shove. Same hit as a shove,
        /// but no boost gain and no grudge (DECISIONS, Phase 2 interpretations).
        /// </summary>
        void IgniteAura()
        {
            if (Board.State == RiderState.Wipeout || Board.IsFrozen) return;
            float now = Time.time;
            foreach (var r in All)
            {
                if (r == this || r.Board.State == RiderState.Wipeout || r.Board.IsFrozen) continue;
                Vector3 push = r.transform.position - transform.position;
                if (push.sqrMagnitude > T.IgniteAuraRange * T.IgniteAuraRange) continue;
                if (_auraNext.TryGetValue(r, out float next) && now < next) continue;
                _auraNext[r] = now + T.IgniteAuraCooldown;
                push.y = 0f;
                r.Board.ApplyHit(push.sqrMagnitude > 1e-4f ? push.normalized : transform.right, T.ShoveSpeedSteal);
                AuraKnocks++;
                _shoveAnim = 0.3f;
                r.OnShoved?.Invoke(this);
                OnShoveLanded?.Invoke(r);
            }
        }

        public RivalSystem Nearest(float maxDist)
        {
            RivalSystem best = null;
            float bestD = maxDist;
            foreach (var r in All)
            {
                if (r == this) continue;
                float d = Vector3.Distance(r.transform.position, transform.position);
                if (d < bestD) { bestD = d; best = r; }
            }
            return best;
        }

        public bool TryShove()
        {
            if (CooldownRemaining > 0f || Board.State == RiderState.Wipeout || Board.IsFrozen) return false;
            CooldownRemaining = T.ShoveCooldown;
            _shoveAnim = 0.3f;

            var victim = Nearest(ShoveRange);
            if (victim == null || victim.Board.State == RiderState.Wipeout) return false;

            Vector3 push = victim.transform.position - transform.position;
            push.y = 0f;
            victim.Board.ApplyHit(push.normalized, T.ShoveSpeedSteal);
            Board.AddSpeedFraction(T.ShoveSpeedSteal * T.ShoveAttackerSpeedShare);
            Boost?.Add(T.BoostShove);

            GrudgeBook.Increment(victim.RiderId, RiderId);
            victim.OnShoved?.Invoke(this);
            OnShoveLanded?.Invoke(victim);
            return true;
        }

        void OnApplicationQuit() => GrudgeBook.Save();
    }
}
