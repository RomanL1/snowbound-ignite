using UnityEngine;

namespace Snowbound
{
    /// <summary>
    /// Greybox AI: follows a lane down the course, pre-loads jumps at kicker lips, spins in the air, rubber-bands
    /// against the player, and fights by grudge tier (GDD §4.3, DECISIONS D3.6-D3.11):
    /// Neutral never starts a shove, it only shoves back at a rider that just shoved it (D3.15); Annoyed contests its target's line on straights, shoves and trash-talks;
    /// Nemesis hunts its target everywhere, goes for heavy knockdowns within 3 m and gets +5% top speed when behind
    /// the player.
    /// </summary>
    public class AIInputSource : RiderInputSource
    {
        public BoardController Board;
        public RivalSystem Self;
        public float Lane;                     // preferred local X on the course
        [Range(0, 1)] public float Skill = 0.6f;
        [Range(0, 1)] public float BaseAggression = 0.3f;

        /// <summary>Rider this AI is currently after (null = Neutral), and how much it hates them.</summary>
        public RivalSystem Target { get; private set; }
        public GrudgeTier TargetTier { get; private set; }

        /// <summary>D9.11: catch-up/drop-off rubber band from the course-distance gap (+ = player ahead).</summary>
        public static float RubberBandFor(float playerAhead, RiderTuning t)
        {
            float range = Mathf.Max(1f, t.RubberBandRange);
            if (playerAhead < -40f)
                return 1f + t.RubberBandCatchUp * Mathf.Clamp01((-playerAhead - 40f) / range);
            if (playerAhead > 60f)
                return 1f - t.RubberBandDrop * Mathf.Clamp01((playerAhead - 60f) / range);
            return 1f;
        }

        const float StraightClearance = 30f;   // no kicker lip this far ahead = a straightaway
        const float TauntRange = 30f;

        float _laneJitter, _jitterTimer, _spinDir, _targetSpin, _shoveHold, _shoveDir, _retaliateUntil;
        bool _wasAir;
        RivalSystem _lastAttacker;
        TrickSystem _tricks;

        void Start()
        {
            if (Self != null) Self.OnShoved += a => { _lastAttacker = a; _retaliateUntil = Time.time + Self.T.RetaliateWindow; };
        }

        void Update()
        {
            var course = CourseInfo.Instance;
            if (course == null || Board == null || Self == null) return;

            var s = new RiderInputState();
            var T = Self.T;
            Vector3 local = course.ToLocal(transform.position);

            RivalSystem player = null;
            foreach (var r in RivalSystem.All) if (r.IsPlayer) { player = r; break; }
            PickTarget(T);

            _jitterTimer -= Time.deltaTime;
            if (_jitterTimer <= 0f)
            {
                _jitterTimer = Random.Range(1.5f, 3.5f);
                _laneJitter = Random.Range(-6f, 6f);
            }
            float targetX = Lane + _laneJitter;

            float progressGap = 0f;
            if (player != null) progressGap = course.ToLocal(player.transform.position).z - local.z; // + = player ahead

            float nextLip = float.MaxValue;
            foreach (float lip in course.KickerLipsZ)
                if (lip > local.z) nextLip = Mathf.Min(nextLip, lip - local.z);

            // Grudge behaviour and the D9.11 personality pass: every rival gets a gentle catch-up/drop-off band, and a
            // Nemesis keeps its extra +5% when behind the player. Barks are per rider, not a shared table.
            Board.RubberBand = RubberBandFor(progressGap, T);
            if (Target != null)
            {
                bool straight = nextLip > StraightClearance;
                if (TargetTier == GrudgeTier.Nemesis || straight) targetX = course.ToLocal(Target.transform.position).x;
                if (TargetTier == GrudgeTier.Nemesis && Target.IsPlayer && progressGap > 0f)
                    Board.RubberBand *= 1f + T.NemesisRubberBand;
                if (Random.value < 0.15f * Time.deltaTime && Vector3.Distance(Target.transform.position, transform.position) < TauntRange)
                    Self.TrashTalk(Target, RiderBarks.Line(Self.RiderId, TargetTier));
            }
            DecideShove(ref s, T);

            if (Board.State == RiderState.Grounded)
            {
                // Steer toward the target lane using heading vs the course a little ahead (turns in early on bends, D7.9).
                float look = local.z + Mathf.Clamp(Board.Speed * 0.5f, 4f, 25f);
                Vector3 headingLocal = course.DirectionToLocal(Board.Heading, look);
                float half = Mathf.Max(0f, course.HalfWidthAt(look) - 6f);
                targetX = Mathf.Clamp(targetX, -half, half);
                if (GameModeManager.Instance != null) targetX = GameModeManager.Instance.SteerIntoGate(Self, local.z, targetX);
                // D7.5: skilled riders take the narrow ice tunnel when one is near; everyone else holds the main line.
                // D9.9: a harness may force a specific alternate route for the per-track routes check.
                if (AutopilotInputSource.ForcedRoute >= 0 && course.Shape != null &&
                    (course.Shape.TryRouteLane(local.z, AutopilotInputSource.ForcedRoute, out float rx, out _) ||
                     course.Shape.TryRouteLane(look, AutopilotInputSource.ForcedRoute, out rx, out _)))
                    targetX = rx;
                else if (course.TryShortcutLane(local.z, Skill, out float shortcutX, out _) ||
                         course.TryShortcutLane(look, Skill, out shortcutX, out _))
                    targetX = shortcutX;
                float desiredYaw = Mathf.Clamp((targetX - local.x) * 3f, -35f, 35f);
                float yaw = Mathf.Atan2(headingLocal.x, headingLocal.z) * Mathf.Rad2Deg;
                s.Move.x = Mathf.Clamp((desiredYaw - yaw) / 25f, -1f, 1f);

                // Rubber band: tuck when behind, cruise when well ahead.
                s.Move.y = progressGap > -15f ? 1f : 0f;
                s.BoostHeld = progressGap > 20f && Board.Boost != null && Board.Boost.Meter > 0.3f;

                // Pre-load jumps near kicker lips.
                if (nextLip < 12f)
                {
                    if (_spinDir == 0f) _spinDir = Random.value < 0.5f ? -1f : 1f;
                    s.JumpHeld = true; s.Move.y = 0f;
                    s.TrickMove = new Vector2(_spinDir, 0f); // set the spin up before the pop (D12.2)
                }
            }
            else if (Board.State == RiderState.Air)
            {
                if (!_wasAir)
                {
                    if (_spinDir == 0f) _spinDir = Random.value < 0.5f ? -1f : 1f;
                    _targetSpin = 180f * Random.Range(1, 2 + Mathf.RoundToInt(Skill * 3f));
                }
                if (Mathf.Abs(Board.AirSpinStopYaw) < _targetSpin - 5f) s.Move.x = _spinDir;
                s.GrabHeld = Board.AirTime > 0.2f && Board.HeightAboveGround > 1.5f && Random.value < Skill; // let go to land (D1.3)
                // One uber per jump for AI (players may chain them, D4.7).
                if (_tricks == null) _tricks = GetComponent<TrickSystem>();
                bool fresh = _tricks == null || (!_tricks.IsUbering && _tricks.UbersThisAir == 0);
                if (fresh && _tricks != null && Board.Boost != null && Board.Boost.IsUberState && Board.HeightAboveGround > 6f && Skill > 0.5f && AirLeft() > _tricks.UberDuration) s.UberPressed = true;
            }
            if (_wasAir && Board.State != RiderState.Air) _spinDir = 0f; // next jump picks a new side
            _wasAir = Board.State == RiderState.Air;

            var prev = State;
            s.UberPressed |= prev.UberPressed;
            s.ShovePressed |= prev.ShovePressed;
            State = s;
        }

        /// <summary>Seconds to fall the current height on a ballistic arc (slopes drop away, so this runs short).</summary>
        float AirLeft()
        {
            float g = Board.AirGravityNow, v = Board.Velocity.y;
            return (v + Mathf.Sqrt(v * v + 2f * g * Board.HeightAboveGround)) / g;
        }

        /// <summary>Highest-grudge rider within hunting distance; Neutral (null) below the Annoyed threshold.</summary>
        void PickTarget(RiderTuning T)
        {
            Target = null;
            TargetTier = GrudgeTier.Neutral;
            float best = T.AnnoyedGrudge - 0.001f;
            foreach (var r in RivalSystem.All)
            {
                if (r == Self) continue;
                float g = Self.GrudgeAgainst(r);
                if (g <= best || Vector3.Distance(r.transform.position, transform.position) > T.HuntDistance) continue;
                best = g;
                Target = r;
            }
            if (Target != null) TargetTier = GrudgeStore.TierOf(best, T);
        }

        /// <summary>Starts or holds a shove. Holding past <see cref="RiderTuning.HeavyShoveHold"/> makes it heavy.</summary>
        void DecideShove(ref RiderInputState s, RiderTuning T)
        {
            if (_shoveHold > 0f)
            {
                _shoveHold -= Time.deltaTime;
                s.ShoveHeld = true;
                s.ShoveDir = _shoveDir;
                return;
            }
            if (Self.CooldownRemaining > 0f || Self.IsChargingShove) return;

            float dt = Time.deltaTime;
            if (Target != null && TargetTier == GrudgeTier.Nemesis &&
                Vector3.Distance(Target.transform.position, transform.position) < T.NemesisKnockdownRange)
            {
                StartShove(ref s, SideOf(Target), T.HeavyShoveHold + 0.05f); // heavy knockdown attempt
                return;
            }
            var inRange = Self.ShoveTarget(0f, out _);
            if (inRange == null) return;
            float rate;
            if (inRange == Target) rate = T.AnnoyedShoveRate;
            else if (inRange == _lastAttacker && Time.time < _retaliateUntil) rate = T.DefensiveShoveRate * (0.5f + BaseAggression);
            else return; // D3.15: no unprovoked shoves outside the grudge target
            if (Random.value < rate * dt) StartShove(ref s, SideOf(inRange), 0f);
        }

        void StartShove(ref RiderInputState s, float dir, float hold)
        {
            _shoveDir = dir;
            _shoveHold = hold;
            s.ShovePressed = true;
            s.ShoveHeld = hold > 0f;
            s.ShoveDir = dir;
        }

        float SideOf(RivalSystem other)
        {
            Vector3 right = Vector3.Cross(Vector3.up, Board.Heading);
            return Vector3.Dot(other.transform.position - transform.position, right) >= 0f ? 1f : -1f;
        }
    }
}
