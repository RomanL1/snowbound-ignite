using System;
using UnityEngine;

namespace Snowbound
{
    public enum RiderState { Grounded, Air, Grinding, Wipeout }

    public struct LandingInfo
    {
        public bool Clean;
        public bool Fakie;
        public float AirTime;
        public float SpinDegrees;   // signed total yaw rotated in the air
        public float FlipDegrees;   // signed total pitch rotated in the air
        public float TiltError;     // deg between board up and ground normal at touchdown
        public float YawError;      // deg between board and travel direction (fakie-aware)
        public SurfaceType Surface;
        public bool Perfect;        // textbook touchdown: tight tilt/yaw window after a real air (D9.3)
    }

    /// <summary>
    /// Arcade snowboard physics. Rigidbody with authored rotation and a frictionless sphere collider.
    /// Gravity is integrated here (useGravity = false) so every intended speed change is ours; anything the
    /// solver removes on concave slope transitions is restored (momentum preservation).
    /// </summary>
    [DefaultExecutionOrder(0)]
    [RequireComponent(typeof(Rigidbody))]
    public class BoardController : MonoBehaviour
    {
        public const int RiderLayer = 2; // "Ignore Raycast": riders never block their own ground probes.
        const int GroundMask = ~(1 << RiderLayer);
        const float WalkableDot = 0.45f; // cos ~63deg

        [Header("Refs")]
        public RiderInputSource InputSource;
        public BoostManager Boost;
        [Tooltip("Speed targets and drag source. Unassigned = GDD defaults.")]
        public RiderTuning Tuning;

        [Header("Shape")]
        public float Radius = 0.4f;

        [Header("Ground")]
        [Tooltip("Gravity along the slope while grounded. Speed-target drag is derived from it.")]
        public float Gravity = 22f;            // stronger than real for arcade weight
        [Tooltip("Sticky gravity into the slope while grounded (GDD 35 m/s²).")]
        public float StickAccel = 35f;
        public float AlignSharpness = 12f;
        public float EdgeGrip = 7f;
        [Range(0, 1)] public float CarveConversion = 0.8f;
        public float BrakeDrag = 0.02f;
        public float BrakeDecel = 6f;
        public float PushSpeed = 12f;
        public float PushAccel = 4f;
        [Tooltip("Boost acceleration (GDD +18 m/s²).")]
        public float BoostAccel = 18f;
        public float TurnRateLow = 150f;
        public float TurnRateHigh = 80f;

        [Header("Jump")]
        [Tooltip("Legacy fallback pop speed; RiderTuning.OllieSpeed is the live value (D9.2).")]
        public float OllieSpeed = 8.5f;
        [Tooltip("Hold time (s) of the perfect release. Rider is fully crouched here.")]
        public float SweetSpotTime = 0.66f;
        [Tooltip("Width (s) of the perfect-release peak. Smaller = harder to nail the peak multiplier.")]
        public float SweetSpotWidth = 0.06f;
        [Tooltip("Legacy fallback; RiderTuning.HeldPopMultiplier is the live value.")]
        public float HeldMultiplier = 1.4f;
        [Tooltip("Legacy fallback; RiderTuning.PeakPopMultiplier is the live value.")]
        public float PeakMultiplier = 2.2f;

        [Header("Air")]
        [Tooltip("Legacy fallback; RiderTuning.AirGravity is the live value (D9.2).")]
        public float AirGravity = 14f;
        /// <summary>Live air gravity from <see cref="RiderTuning"/> (D9.2).</summary>
        public float AirGravityNow => T.AirGravity;
        /// <summary>Live Perfect Pop multiplier (HUD compares against it).</summary>
        public float PeakMultiplierNow => T.PeakPopMultiplier;
        /// <summary>Live held-pop multiplier.</summary>
        public float HeldMultiplierNow => T.HeldPopMultiplier;
        /// <summary>Kicker size of the last launch ('S' / 'M' / 'L', ' ' for a plain ollie).</summary>
        public char LastLaunchKickerSize { get; private set; } = ' ';
        /// <summary>Current spin/flip rate ramp from holding the stick (1 = none, D9.2).</summary>
        public float AirRateRamp => _airRateRamp;
        [Tooltip("Base spin rate (deg/s) of an uncharged pop. Scales with sqrt of the charge multiplier.")]
        public float SpinRate = 540f;
        [Tooltip("Base flip rate (deg/s) of an uncharged pop. Scales with sqrt of the charge multiplier.")]
        public float FlipRate = 480f;
        public float SpinAccel = 3000f;
        public float AutoLevelRate = 5f;

        [Header("Landing")]
        [Tooltip("Max angle (deg) between the board's up and the ground normal for a clean landing (pitch/roll). Yaw never bails (D1.3).")]
        public float CleanTiltTolerance = 30f;
        [Tooltip("Height (m) below which a descending board inside tolerance auto-levels to the ground normal.")]
        public float LandingAssistHeight = 2.5f;
        [Tooltip("How fast (1/s) the landing assist blends in.")]
        public float LandingAssistRate = 6f;

        [Header("Rails")]
        public float RailMagnetRadius = 1.8f;

        // ---- speed targets (from RiderTuning, m/s) ----
        // All targets scale with TopSpeedBonus (I-G-N-I-T-E letters: +2% each for the rest of the run).
        public float CruiseDrag => T.DragFor(T.CruiseKmh * SpeedBonus, Gravity);
        public float TuckDrag => T.DragFor(T.TuckKmh * SpeedBonus, Gravity);
        public float MaxSpeed => T.TuckKmh * SpeedBonus / 3.6f;
        public float MaxBoostSpeed => T.BoostKmh * SpeedBonus / 3.6f;
        public float MaxIgniteSpeed => T.IgniteKmh * SpeedBonus / 3.6f;
        /// <summary>Run-long top-speed multiplier (1 = none). Set by TrickSystem as letters light.</summary>
        public float TopSpeedBonus { get; set; } = 1f;
        /// <summary>Nemesis catch-up multiplier (1 = none), set by AI while behind the player (GDD §4.3).</summary>
        public float RubberBand { get; set; } = 1f;
        /// <summary>Rider + board stat multipliers (DECISIONS D5.4). Neutral = baseline tuning.</summary>
        public RiderStats Stats { get; set; } = RiderStats.Neutral;
        float SpeedBonus => TopSpeedBonus * RubberBand * Stats.Speed;
        float BoostAccelNow => BoostAccel * Stats.Speed;

        // ---- events ----
        public event Action OnTakeoff;
        public event Action<LandingInfo> OnLand;
        public event Action<Rail> OnGrindStart;
        public event Action OnGrindEnd;
        public event Action OnBail;
        public event Action<Vector3> OnHit;
        /// <summary>Seconds ridden along a wall when the wall ride ends (D9.6).</summary>
        public event Action<float> OnWallRideEnd;
        public event Action<float> OnPop;           // charge multiplier of a released jump

        // ---- read-only state ----
        public RiderState State { get; private set; } = RiderState.Grounded;
        public RiderInputState CurrentInput { get; private set; }
        public Vector3 Velocity => _rb.isKinematic ? _kinematicVelocity : _rb.linearVelocity;
        public float Speed => Velocity.magnitude;
        public float SpeedKmh => Speed * 3.6f;
        public float AirTime { get; private set; }
        public float AirYaw { get; private set; }
        public float AirPitch { get; private set; }
        public float GrindTime { get; private set; }
        /// <summary>0..1 through the current wipeout (drives the fall and sit-up animation).</summary>
        public float WipeoutProgress => _wipeoutLength > 0f ? Mathf.Clamp01(1f - _wipeoutTimer / _wipeoutLength) : 0f;
        public float HeightAboveGround { get; private set; }
        /// <summary>Crouch depth while charging: 0 = none, 1 = at/after the sweet spot.</summary>
        public float JumpCharge => SweetSpotTime > 0f ? Mathf.Clamp01(_chargeTime / SweetSpotTime) : 0f;
        /// <summary>Seconds jump has been held while charging (0 when not charging).</summary>
        public float ChargeTime => _chargeTime;
        /// <summary>Multiplier the current charge would give if released now.</summary>
        public float ChargeMultiplier => ChargeMultiplierAt(_chargeTime);
        /// <summary>Height and rotation-speed multiplier of the current air (1 when not popped).</summary>
        public float AirMultiplier { get; private set; } = 1f;
        public bool IsTucking { get; private set; }
        public bool IsBraking { get; private set; }
        /// <summary>D9.6: riding along a wall keeps the combo alive and scores.</summary>
        public bool IsWallRiding { get; private set; }
        public float WallRideTime { get; private set; }
        public bool IsBoardslide { get; private set; }
        public bool ControlEnabled { get; set; } = true;
        public bool IsFrozen { get; private set; }
        public Vector3 GroundNormal => _groundNormal;
        public bool IsSleeping => _rb.IsSleeping();
        public bool IsKinematic => _rb.isKinematic;
        /// <summary>Name of the last collider hit (diagnostics).</summary>
        public string LastCollider { get; private set; } = "";
        public Vector3 Heading => _heading;
        /// <summary>Surface under the board (Rail while grinding). Kept from the last contact while airborne.</summary>
        public SurfaceType Surface { get; private set; } = SurfaceType.PackedSnow;
        /// <summary>Handling modifiers in effect, blended toward the current surface's profile.</summary>
        public SurfaceProfile SurfaceHandling => _handling;
        /// <summary>0..1 blend of the landing auto-level assist (diagnostics / visuals).</summary>
        public float LandingAssist => _assist;

        /// <summary>Set by the trick system while an uncompletable move (uber) is in progress: landing = bail.
        /// Touching down with grab held bails too (D1.3).</summary>
        public bool LandingBlocked { get; set; }

        Rigidbody _rb;
        Vector3 _groundNormal = Vector3.up;
        Vector3 _heading = Vector3.forward;
        Vector3 _airHeading = Vector3.forward;
        Quaternion _takeoffTilt = Quaternion.identity;
        Vector3 _kinematicVelocity;
        float _lastGroundSpeed;
        float _groundIgnore, _railCooldown, _stagger, _wipeoutTimer, _wipeoutLength;
        float _spinVel, _flipVel, _chargeTime, _spinHold, _flipHold, _airRateRamp = 1f;
        float _wallRideTime, _wallRideCooldown;
        bool _prevJumpHeld, _hardImpact;
        Rail _rail;
        float _railS, _railSign, _grindSpeed;
        SurfaceProfile _handling = new SurfaceProfile(1f, 1f, 1f);
        Quaternion _airBaseRot = Quaternion.identity;
        Vector3 _belowNormal = Vector3.up;
        float _assist;
        Vector3 _wantedSlide;
        int _pinnedSteps;
        bool _wallContact;

        RiderTuning T => RiderTuning.OrDefault(Tuning);

        void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            _rb.useGravity = false;
            _rb.freezeRotation = true;
            _rb.interpolation = RigidbodyInterpolation.Interpolate;
            _rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            _rb.sleepThreshold = 0f; // we drive velocity every step; never let PhysX put the board to sleep
            gameObject.layer = RiderLayer;
            _heading = Flat(transform.forward, Vector3.forward);
        }

        public void SetFrozen(bool frozen)
        {
            IsFrozen = frozen;
            if (frozen)
            {
                if (!_rb.isKinematic) _rb.linearVelocity = Vector3.zero;
                _rb.isKinematic = true;
            }
            else if (State != RiderState.Grinding)
            {
                _rb.isKinematic = false;
            }
        }

        void FixedUpdate()
        {
            if (IsFrozen) return;
            float dt = Time.fixedDeltaTime;

            var input = InputSource != null && ControlEnabled ? InputSource.State : default;
            if (InputSource != null) InputSource.ConsumeEdges();
            if (_stagger > 0) { input.Move = input.TrickMove = Vector2.zero; input.JumpHeld = false; }
            // Trick-only input (e.g. WASD while charging a jump) drives spins/flips/grabs once airborne.
            if (State == RiderState.Air) input.Move = Vector2.ClampMagnitude(input.Move + input.TrickMove, 1f);
            CurrentInput = input;

            bool jumpReleased = _prevJumpHeld && !input.JumpHeld;
            _prevJumpHeld = input.JumpHeld;
            _groundIgnore -= dt;
            _railCooldown -= dt;
            _stagger -= dt;
            Unpin();

            switch (State)
            {
                case RiderState.Grounded: TickGrounded(input, jumpReleased, dt); break;
                case RiderState.Air: TickAir(input, dt); break;
                case RiderState.Grinding: TickGrind(input, jumpReleased, dt); break;
                case RiderState.Wipeout: TickWipeout(dt); break;
            }
            _hardImpact = false;
            _wantedSlide = _rb.isKinematic ? Vector3.zero : Vector3.ProjectOnPlane(_rb.linearVelocity, _groundNormal);
        }

        /// <summary>
        /// PhysX CCD can pin a ContinuousDynamic body that starts a step overlapping a collider (e.g. after a high-speed
        /// bail onto a kicker face): every sweep hits at distance 0 and the body never moves again. Detect "asked to
        /// slide along the surface, got no motion at all" for a few steps and lift the rider clear.
        /// </summary>
        void Unpin()
        {
            if (_rb.isKinematic) { _pinnedSteps = 0; return; }
            // A rider pressed against a wall or tree is blocked, not pinned.
            bool pinned = !_wallContact && _wantedSlide.sqrMagnitude > 0.05f * 0.05f && _rb.linearVelocity.sqrMagnitude < 1e-6f;
            _wallContact = false;
            _pinnedSteps = pinned ? _pinnedSteps + 1 : 0;
            if (_pinnedSteps < 10) return;
            _pinnedSteps = 0;
            _rb.position += _groundNormal * 0.3f;
            Debug.Log($"[Snowbound] unpinned {name} on '{LastCollider}' (state {State})");
        }

        // ------------------------------------------------------------------ grounded
        void TickGrounded(RiderInputState input, bool jumpReleased, float dt)
        {
            // Only walkable surfaces count as ground: walls, tree trunks and kicker drop faces never "stick".
            if (!Probe(-_groundNormal, 0.45f, out var hit) || Vector3.Dot(hit.normal, Vector3.up) < WalkableDot)
            {
                EnterAir(false);
                TickAir(input, dt);
                return;
            }

            _groundNormal = Vector3.Slerp(_groundNormal, hit.normal, 1f - Mathf.Exp(-20f * dt)).normalized;
            Vector3 n = _groundNormal;
            HeightAboveGround = 0f;
            BlendSurface(Snowbound.Surface.Of(hit.collider), dt);
            var sp = _handling;

            // Momentum preservation: re-project onto the surface, restore magnitude lost to solver on transitions.
            Vector3 v = _rb.linearVelocity;
            Vector3 vPlane = Vector3.ProjectOnPlane(v, n);
            float mag = _hardImpact ? vPlane.magnitude : Mathf.Max(vPlane.magnitude, _lastGroundSpeed);
            v = vPlane.sqrMagnitude > 1e-4f ? vPlane.normalized * mag : vPlane;

            IsTucking = input.Move.y > 0.4f;
            IsBraking = input.Move.y < -0.4f;
            float speed = v.magnitude;
            float speed01 = Mathf.Clamp01(speed / MaxSpeed);

            // Carving: rotate heading.
            // Tuck: -40% turn responsiveness (GDD §1.1). Surface grip scales turning and edge hold.
            // Edging stat: turn rate and edge grip (carve radius, ice grip).
            float turnRate = Mathf.Lerp(TurnRateLow, TurnRateHigh, speed01) * (IsBraking ? 1.35f : IsTucking ? 0.6f : 1f) * sp.TurnGrip * Stats.Edging;
            _heading = Quaternion.AngleAxis(input.Move.x * turnRate * dt, Vector3.up) * _heading;

            Vector3 fwd = Vector3.ProjectOnPlane(_heading, n).normalized;
            if (speed > 2f && Vector3.Dot(v, fwd) < -0.2f * speed)
            {
                // Riding switch: flip heading so "forward" is always along travel.
                _heading = -_heading;
                fwd = -fwd;
            }
            Vector3 right = Vector3.Cross(n, fwd);
            TickWallRide(input, right, dt);

            // Edge grip converts lateral slide into forward speed.
            float fwdSpeed = Vector3.Dot(v, fwd);
            float lateral = Vector3.Dot(v, right);
            float newLateral = lateral * Mathf.Exp(-EdgeGrip * sp.TurnGrip * Stats.Edging * (IsBraking ? 0.5f : 1f) * dt);
            fwdSpeed += (Mathf.Abs(lateral) - Mathf.Abs(newLateral)) * CarveConversion * Mathf.Sign(fwdSpeed + 1e-3f) * (IsBraking ? 0f : 1f);
            v = fwd * fwdSpeed + right * newLateral;

            // Gravity along the slope.
            v += Vector3.ProjectOnPlane(Vector3.down * Gravity, n) * dt;

            // Propulsion.
            bool boosting = Boost != null && Boost.IsBoosting;
            float cap = SpeedCap(boosting) * sp.MaxSpeed;
            if (speed < PushSpeed && !IsBraking) v += fwd * PushAccel * dt;
            // Boost only accelerates up to the cap; otherwise it outpushes the soft cap below by ~40 km/h.
            if (boosting && v.magnitude < cap) v += fwd * Mathf.Min(BoostAccelNow * dt, cap - v.magnitude);

            // Drag.
            speed = v.magnitude;
            float k = (IsBraking ? BrakeDrag : IsTucking ? TuckDrag : CruiseDrag) * sp.Friction;
            float decel = k * speed * speed + (IsBraking ? BrakeDecel : 0f);
            if (speed > cap) decel += (speed - cap) * 2f;
            if (speed > 1e-3f) v = v / speed * Mathf.Max(0f, speed - decel * dt);

            // Jump charge / release.
            if (input.JumpHeld) _chargeTime += dt;

            _rb.linearVelocity = v;
            _lastGroundSpeed = v.magnitude;
            _rb.AddForce(-n * StickAccel, ForceMode.Acceleration);

            var target = Quaternion.LookRotation(fwd, n);
            _rb.MoveRotation(Quaternion.Slerp(_rb.rotation, target, 1f - Mathf.Exp(-AlignSharpness * dt)));

            if (input.JumpHeld && TryRailSnap(true)) return;

            if (jumpReleased)
            {
                float mul = ReleaseCharge();
                _rb.linearVelocity = v + n * PopSpeed(mul);
                EnterAir(true, mul);
            }
            else if (!input.JumpHeld)
            {
                _chargeTime = 0f;
            }
        }

        /// <summary>
        /// D9.6 wall ride: press into a wall while carrying speed and the board holds the wall for up to
        /// <see cref="RiderTuning.WallRideMaxTime"/> seconds. It scores on release and keeps the combo alive.
        /// </summary>
        void TickWallRide(RiderInputState input, Vector3 right, float dt)
        {
            _wallRideCooldown -= dt;
            if (Speed < 8f || Mathf.Abs(input.Move.x) < 0.2f || _wallRideCooldown > 0f)
            {
                EndWallRide();
                return;
            }
            Vector3 side = input.Move.x > 0f ? right : -right;
            bool wall = Physics.SphereCast(_rb.position, 0.35f, side, out var hit, 1.3f, GroundMask, QueryTriggerInteraction.Ignore)
                        && Mathf.Abs(hit.normal.y) < 0.45f;
            if (!wall) { EndWallRide(); return; }
            _wallRideTime += dt;
            WallRideTime = _wallRideTime;
            if (_wallRideTime >= T.WallRideMinTime) IsWallRiding = true;
            if (_wallRideTime >= T.WallRideMaxTime) EndWallRide();
        }

        void EndWallRide()
        {
            if (_wallRideTime <= 0f) { IsWallRiding = false; WallRideTime = 0f; return; }
            float held = Mathf.Min(_wallRideTime, T.WallRideMaxTime);
            bool scored = IsWallRiding;
            _wallRideTime = 0f;
            WallRideTime = 0f;
            IsWallRiding = false;
            _wallRideCooldown = 0.45f;
            if (scored) OnWallRideEnd?.Invoke(held);
        }

        float SpeedCap(bool boosting)
        {
            bool ignite = Boost != null && Boost.IgniteActive;
            bool super = Boost != null && Boost.SuperActive;
            // IGNITE and the D9.8 super state raise the boost cap only: without Boost held the rider rides at cruise cap.
            if (boosting && super) return MaxIgniteSpeed * T.SuperStateTopSpeed;
            return boosting ? (ignite ? MaxIgniteSpeed : MaxBoostSpeed) : MaxSpeed;
        }

        void BlendSurface(SurfaceType type, float dt)
        {
            Surface = type;
            var t = T;
            _handling = SurfaceProfile.Lerp(_handling, t.Profile(type), 1f - Mathf.Exp(-t.SurfaceBlendRate * dt));
        }

        /// <summary>
        /// Charge curve: a smooth rise from 1 to <see cref="HeldMultiplierNow"/> at the sweet spot, plus a narrow Gaussian
        /// peak on top of it reaching <see cref="PeakMultiplierNow"/> exactly at the sweet spot. Holding past it falls back
        /// to <see cref="HeldMultiplierNow"/>, so charging early and waiting never beats timing the release.
        /// </summary>
        public float ChargeMultiplierAt(float t)
        {
            if (t <= 0f) return 1f;
            float rise = Mathf.SmoothStep(0f, 1f, SweetSpotTime > 0f ? t / SweetSpotTime : 1f);
            // Edging stat widens the Perfect Pop window (ollie stability).
            float d = (t - SweetSpotTime) / Mathf.Max(1e-3f, SweetSpotWidth * Stats.Edging);
            float peak = (T.PeakPopMultiplier - T.HeldPopMultiplier) * Mathf.Exp(-d * d);
            return 1f + (T.HeldPopMultiplier - 1f) * rise + peak;
        }

        float ReleaseCharge()
        {
            float mul = ChargeMultiplierAt(_chargeTime);
            _chargeTime = 0f;
            OnPop?.Invoke(mul);
            return mul;
        }

        /// <summary>Pop speed for a multiplier. Height ~ v^2, so v scales with sqrt to make height scale linearly.</summary>
        float PopSpeed(float mul) => T.OllieSpeed * Mathf.Sqrt(mul);

        // ------------------------------------------------------------------ air
        void EnterAir(bool jumped, float trickMul = 1f)
        {
            State = RiderState.Air;
            AirMultiplier = trickMul;
            _chargeTime = 0f; // holding through a lip doesn't carry a stale charge into the landing
            AirTime = 0f;
            AirYaw = 0f;
            AirPitch = 0f;
            _spinVel = _flipVel = 0f;
            _spinHold = _flipHold = 0f;
            _airRateRamp = 1f;
            _assist = 0f;
            IsTucking = IsBraking = false;
            _groundIgnore = jumped ? 0.2f : 0.1f;
            Vector3 v = _rb.linearVelocity;
            _airHeading = Flat(v.sqrMagnitude > 1f ? v : _heading, _heading);
            _takeoffTilt = Quaternion.Inverse(Quaternion.LookRotation(_airHeading, Vector3.up)) * _rb.rotation;
            LastLaunchKickerSize = ' ';
            if (!jumped) ApplyKickerLaunch();
            OnTakeoff?.Invoke();
        }

        /// <summary>
        /// D9.2 air fantasy: leaving a kicker lip without an ollie adds a small upward kick, so the big L ramps carry
        /// 3–6 s of hang time even at the lower gravity. Records the ramp size for the airtime check.
        /// </summary>
        void ApplyKickerLaunch()
        {
            var course = CourseInfo.Instance;
            if (course == null || course.KickerLipsZ == null) return;
            float z = course.Progress(_rb.position);
            for (int i = 0; i < course.KickerLipsZ.Length; i++)
            {
                if (Mathf.Abs(z - course.KickerLipsZ[i]) > T.KickerLaunchWindow) continue;
                LastLaunchKickerSize = i < course.KickerSizesZ.Length ? course.KickerSizesZ[i] : 'M';
                float up = Vector3.Dot(_rb.linearVelocity, course.UpAt(z));
                float boost = LastLaunchKickerSize == 'L' ? T.KickerLaunchBoostL : T.KickerLaunchBoost;
                if (up > 2f)
                {
                    _rb.linearVelocity += course.UpAt(z) * up * (boost - 1f);
                    // A slow entry must still clear the L landing; arcade air is the point.
                    if (LastLaunchKickerSize == 'L')
                    {
                        float now = Vector3.Dot(_rb.linearVelocity, course.UpAt(z));
                        if (now < T.KickerMinLaunchL)
                            _rb.linearVelocity += course.UpAt(z) * (T.KickerMinLaunchL - now);
                    }
                }
                return;
            }
        }

        void TickAir(RiderInputState input, float dt)
        {
            AirTime += dt;
            Vector3 v = _rb.linearVelocity;
            v += Vector3.down * T.AirGravity * dt;
            // A touch of air steering keeps lines correctable.
            v += Vector3.Cross(Vector3.up, _airHeading) * input.Move.x * 1.5f * dt;
            _rb.linearVelocity = v;

            // Spin (yaw) — magnetised to the nearest 180 when released.
            // Charged pops spin and flip faster, by sqrt of the multiplier like the pop speed.
            // Trick stat scales the base rates (GDD §1.3). D9.2: holding a direction ramps the rate up the longer it is
            // held, so a committed spin accelerates instead of running at one flat speed.
            float rateMul = Mathf.Sqrt(Mathf.Max(1f, AirMultiplier)) * Stats.Trick;
            bool spinHeld = Mathf.Abs(input.Move.x) > 0.25f;
            bool flipHeld = Mathf.Abs(input.Move.y) > 0.5f;
            _spinHold = spinHeld ? _spinHold + dt : 0f;
            _flipHold = flipHeld ? _flipHold + dt : 0f;
            float spinRamp = 1f + Mathf.Clamp((_spinHold - T.AirRateRampDelay) * T.AirRateRampPerSecond, 0f, T.AirRateRampMax);
            float flipRamp = 1f + Mathf.Clamp((_flipHold - T.AirRateRampDelay) * T.AirRateRampPerSecond, 0f, T.AirRateRampMax);
            _airRateRamp = Mathf.Max(spinRamp, flipRamp);
            float spinRate = SpinRate * rateMul * spinRamp, flipRate = FlipRate * rateMul * flipRamp, accel = SpinAccel * rateMul;
            if (spinHeld)
                _spinVel = Mathf.MoveTowards(_spinVel, input.Move.x * spinRate, accel * dt);
            else
                _spinVel = Mathf.MoveTowards(_spinVel, Mathf.Clamp((Mathf.Round(AirYaw / 180f) * 180f - AirYaw) * 8f, -spinRate, spinRate), accel * dt);

            // Flip (pitch) — magnetised to the nearest 360 when released.
            if (flipHeld)
                _flipVel = Mathf.MoveTowards(_flipVel, input.Move.y * flipRate, accel * dt);
            else
                _flipVel = Mathf.MoveTowards(_flipVel, Mathf.Clamp((Mathf.Round(AirPitch / 360f) * 360f - AirPitch) * 8f, -flipRate, flipRate), accel * dt);

            AirYaw += _spinVel * dt;
            AirPitch += _flipVel * dt;
            _takeoffTilt = Quaternion.Slerp(_takeoffTilt, Quaternion.identity, 1f - Mathf.Exp(-AutoLevelRate * dt));

            _airBaseRot = Quaternion.AngleAxis(AirYaw, Vector3.up)
                          * Quaternion.LookRotation(_airHeading, Vector3.up)
                          * Quaternion.AngleAxis(AirPitch, Vector3.right)
                          * _takeoffTilt;

            bool groundBelow = Physics.Raycast(_rb.position, Vector3.down, out var down, 200f, GroundMask, QueryTriggerInteraction.Ignore);
            HeightAboveGround = groundBelow ? Mathf.Max(0f, down.distance - Radius) : 200f;
            if (groundBelow) _belowNormal = down.normal;

            // Landing assist (GDD §1.3): descending within LandingAssistHeight and inside tolerance → level to the slope.
            bool blocked = LandingBlocked || input.GrabHeld; // grab or uber at touchdown = bail (D1.3)
            bool assist = groundBelow && v.y < 0f && HeightAboveGround < LandingAssistHeight && !blocked
                          && EvaluateLanding(_airBaseRot, _belowNormal, v, out _, out _, out _);
            _assist = Mathf.MoveTowards(_assist, assist ? 1f : 0f, LandingAssistRate * dt);
            var level = Quaternion.FromToRotation(_airBaseRot * Vector3.up, _belowNormal);
            _rb.MoveRotation(Quaternion.Slerp(Quaternion.identity, level, _assist) * _airBaseRot);

            if (TryRailSnap(false)) return;

            if (_groundIgnore <= 0f && Probe(Vector3.down, 0.15f, out var hit) && Vector3.Dot(hit.normal, Vector3.up) > WalkableDot)
                Land(hit, blocked);
        }

        void Land(RaycastHit hit, bool blocked)
        {
            // Judge the rider's own orientation (before the cosmetic assist) against the surface actually hit.
            bool clean = EvaluateLanding(_airBaseRot, hit.normal, _rb.linearVelocity, out float tiltErr, out float yawErr, out bool fakie)
                         && !blocked;
            var surface = Snowbound.Surface.Of(hit.collider);

            var info = new LandingInfo
            {
                Clean = clean, Fakie = fakie, AirTime = AirTime, SpinDegrees = AirYaw, FlipDegrees = AirPitch,
                TiltError = tiltErr, YawError = yawErr, Surface = surface,
                Perfect = IsPerfectLanding(clean, tiltErr, yawErr, AirTime, T),
            };
            if (clean && AirTime > 0.3f)
                Debug.Log($"[Snowbound] clean land tilt={tiltErr:0.0} yaw={yawErr:0.0} air={AirTime:0.00} " +
                          $"limits tilt<={T.PerfectLandingTilt:0.0} yaw<={T.PerfectLandingYaw:0.0} air>={T.PerfectLandingMinAir:0.00} perfect={info.Perfect}");

            _groundNormal = hit.normal;
            Surface = surface;
            Vector3 v = _rb.linearVelocity;
            Vector3 vPlane = Vector3.ProjectOnPlane(v, hit.normal);
            // Forgiving: convert part of the impact into forward speed. A sideways board scrubs speed (D1.3).
            float mag = Mathf.Lerp(vPlane.magnitude, v.magnitude, 0.35f);
            mag *= 1f - T.SidewaysLandingSpeedLoss * Mathf.Sin(yawErr * Mathf.Deg2Rad);
            v = vPlane.sqrMagnitude > 1e-4f ? vPlane.normalized * mag : vPlane;
            _heading = Flat(v.sqrMagnitude > 1f ? v : _airHeading, _airHeading);
            _rb.linearVelocity = v;
            _lastGroundSpeed = v.magnitude;
            State = RiderState.Grounded;

            OnLand?.Invoke(info);
            if (!clean) Bail();
        }

        /// <summary>
        /// Landing rule (DECISIONS D1.3): clean when the board's up is within <see cref="CleanTiltTolerance"/> of the
        /// ground normal. Yaw (straight, sideways or fakie) never bails; <paramref name="yawError"/> only scales the
        /// speed lost on touchdown.
        /// </summary>
        /// <summary>
        /// D9.3: a clean touchdown with a tight tilt/yaw window after at least <see cref="RiderTuning.PerfectLandingMinAir"/>
        /// seconds of air. Pure so the harness can exercise the edges.
        /// </summary>
        public static bool IsPerfectLanding(bool clean, float tiltError, float yawError, float airTime, RiderTuning tuning)
        {
            if (!clean || tuning == null) return false;
            return tiltError <= tuning.PerfectLandingTilt && yawError <= tuning.PerfectLandingYaw
                   && airTime >= tuning.PerfectLandingMinAir;
        }

        public bool EvaluateLanding(Quaternion boardRot, Vector3 groundNormal, Vector3 velocity,
            out float tiltError, out float yawError, out bool fakie)
        {
            tiltError = Vector3.Angle(boardRot * Vector3.up, groundNormal);
            Vector3 travel = Vector3.ProjectOnPlane(velocity, groundNormal);
            if (travel.sqrMagnitude < 1f) travel = Vector3.ProjectOnPlane(_airHeading, groundNormal);
            Vector3 board = Vector3.ProjectOnPlane(boardRot * Vector3.forward, groundNormal);
            float yaw = board.sqrMagnitude > 1e-4f ? Vector3.Angle(board, travel) : 90f;
            fakie = yaw > 90f;
            yawError = fakie ? 180f - yaw : yaw;
            return tiltError <= CleanTiltTolerance;
        }

        // ------------------------------------------------------------------ wipeout
        public void Bail()
        {
            if (State == RiderState.Grinding) LeaveRail();
            State = RiderState.Wipeout;
            _wipeoutTimer = _wipeoutLength = T.WipeoutDuration * Stats.Resist; // Toughness: faster recovery
            _rb.linearVelocity *= 0.4f;
            _lastGroundSpeed = 0f;
            _chargeTime = 0f;
            LandingBlocked = false;
            OnBail?.Invoke();
        }

        void TickWipeout(float dt)
        {
            _wipeoutTimer -= dt;
            Vector3 v = _rb.linearVelocity + Vector3.down * Gravity * dt;
            v *= Mathf.Exp(-1.5f * dt);

            // On the ground, slide along it. Velocity driven into the snow every step pins the body (CCD), and
            // Unpin then pops it up over and over.
            Vector3 up = Vector3.up;
            if (Probe(Vector3.down, 0.4f, out var ground) && Vector3.Dot(ground.normal, Vector3.up) > WalkableDot)
            {
                up = _groundNormal = ground.normal;
                if (Vector3.Dot(_rb.position - ground.point, up) - Radius < 0.05f && Vector3.Dot(v, up) < 0f)
                    v = Vector3.ProjectOnPlane(v, up);
            }
            _rb.linearVelocity = v;

            // A bail can leave the rider tipped or upside down; settle flat on the ground so the fall reads.
            var flat = Quaternion.LookRotation(Vector3.ProjectOnPlane(_heading, up), up);
            _rb.MoveRotation(Quaternion.Slerp(_rb.rotation, flat, 1f - Mathf.Exp(-AlignSharpness * dt)));

            if (_wipeoutTimer > 0f) return;
            _heading = Flat(v.sqrMagnitude > 1f ? v : (CourseInfo.Instance ? CourseInfo.Instance.DownhillAt(_rb.position) : _heading), _heading);
            if (Probe(Vector3.down, 0.4f, out var hit))
            {
                _groundNormal = hit.normal;
                _lastGroundSpeed = Vector3.ProjectOnPlane(v, hit.normal).magnitude;
                State = RiderState.Grounded;
            }
            else
            {
                EnterAir(false);
            }
        }

        // ------------------------------------------------------------------ rails
        bool TryRailSnap(bool fromGround)
        {
            if (_railCooldown > 0f) return false;
            Vector3 v = _rb.linearVelocity;
            Vector3 feet = _rb.position - Vector3.up * Radius;

            foreach (var rail in Rail.All)
            {
                float len = rail.Length;
                float s = rail.Project(feet);
                if (s < 0.3f || s > len - 0.3f) continue;
                Vector3 delta = feet - rail.PointAt(s);
                float vertical = Vector3.Dot(delta, rail.Up);
                float horiz = (delta - rail.Up * vertical).magnitude;
                if (horiz > RailMagnetRadius) continue;
                if (vertical > 2.5f || vertical < (fromGround ? -1.8f : -0.4f)) continue;
                float along = Vector3.Dot(v, rail.Direction);
                if (v.magnitude > 3f && Mathf.Abs(along) < 0.6f * v.magnitude) continue;

                StartGrind(rail, s, along);
                return true;
            }
            return false;
        }

        void StartGrind(Rail rail, float s, float along)
        {
            if (State != RiderState.Air) EnterAir(false); // grinds always count as "airborne" for trick flow
            _rail = rail;
            _railS = s;
            _railSign = along >= 0f ? 1f : -1f;
            _grindSpeed = Mathf.Max(Mathf.Abs(along), 8f);
            GrindTime = 0f;
            Surface = SurfaceType.Rail;
            _handling = T.Profile(SurfaceType.Rail);
            IsBoardslide = Mathf.Abs(CurrentInput.Move.x) > 0.5f;
            _kinematicVelocity = rail.Direction * _railSign * _grindSpeed;
            _rb.isKinematic = true;
            State = RiderState.Grinding;
            _chargeTime = 0f;
            OnGrindStart?.Invoke(rail);
        }

        void TickGrind(RiderInputState input, bool jumpReleased, float dt)
        {
            Vector3 dir = _rail.Direction * _railSign;
            GrindTime += dt;
            // Rail: cruise drag × rail friction (0.15×), top speed × 1.05 (GDD §1.2).
            var rail = _handling;
            bool boosting = Boost != null && Boost.IsBoosting;
            _grindSpeed += (Vector3.Dot(Vector3.down * Gravity, dir) - CruiseDrag * rail.Friction * _grindSpeed * _grindSpeed) * dt;
            if (boosting) _grindSpeed += BoostAccelNow * 0.5f * dt;
            float cap = SpeedCap(boosting) * rail.MaxSpeed;
            if (_grindSpeed > cap) _grindSpeed -= (_grindSpeed - cap) * 2f * dt;
            _grindSpeed = Mathf.Max(_grindSpeed, 4f);
            _railS += _railSign * _grindSpeed * dt;
            _kinematicVelocity = dir * _grindSpeed;

            _rb.MovePosition(_rail.PointAt(_railS) + _rail.Up * Radius);
            var rot = Quaternion.LookRotation(dir, _rail.Up);
            if (IsBoardslide) rot *= Quaternion.AngleAxis(80f, Vector3.up);
            _rb.MoveRotation(Quaternion.Slerp(_rb.rotation, rot, 1f - Mathf.Exp(-20f * dt)));

            if (input.JumpHeld) _chargeTime += dt;

            bool offEnd = _railS < 0f || _railS > _rail.Length;
            if (offEnd || jumpReleased)
            {
                float mul = jumpReleased ? ReleaseCharge() : 1f;
                float pop = jumpReleased ? PopSpeed(mul) : 2f;
                _chargeTime = 0f;
                LeaveRail();
                _rb.linearVelocity = dir * _grindSpeed + Vector3.up * pop;
                EnterAir(true, mul);
            }
        }

        void LeaveRail()
        {
            _rb.isKinematic = false;
            _railCooldown = 0.4f;
            _rail = null;
            State = RiderState.Air;
            OnGrindEnd?.Invoke();
        }

        // ------------------------------------------------------------------ external
        /// <summary>Shove impact from a rival. Loses a fraction of speed, gets pushed sideways and staggers.</summary>
        public void ApplyHit(Vector3 pushDir, float speedLoss, float pushSpeed = 5f)
        {
            if (IsFrozen) return;
            if (State == RiderState.Grinding)
            {
                LeaveRail();
                EnterAir(false);
            }
            // Toughness: less knockback taken.
            Vector3 v = _rb.linearVelocity * (1f - speedLoss) + Flat(pushDir, Vector3.zero) * pushSpeed * Stats.Resist;
            _rb.linearVelocity = v;
            _lastGroundSpeed = Vector3.ProjectOnPlane(v, _groundNormal).magnitude;
            _stagger = 0.6f;
            OnHit?.Invoke(pushDir);
        }

        /// <summary>
        /// LAN: pulls a locally simulated copy of the partner's rider toward the partner's own state. Small errors blend
        /// in; large ones (or a state the copy can't reach on its own) snap.
        /// </summary>
        public void NetCorrect(Vector3 pos, Vector3 vel, Quaternion rot, RiderState state, float blend)
        {
            if (IsFrozen) { _rb.position = pos; transform.position = pos; _rb.rotation = rot; _heading = Flat(rot * Vector3.forward, _heading); return; }
            if (state == RiderState.Wipeout && State != RiderState.Wipeout) Bail();

            Vector3 err = pos - _rb.position;
            bool snap = err.sqrMagnitude > 5f * 5f;
            if (State == RiderState.Grinding)
            {
                if (state == RiderState.Grinding && !snap) return; // rail motion is kinematic and deterministic enough
                LeaveRail();
                EnterAir(false);
            }
            if (snap)
            {
                _rb.position = pos;
                transform.position = pos;
                _rb.rotation = rot;
            }
            else _rb.position += err * blend;
            if (_rb.isKinematic) return;
            _rb.linearVelocity = vel;
            if (State == RiderState.Grounded)
            {
                _lastGroundSpeed = Vector3.ProjectOnPlane(vel, _groundNormal).magnitude;
                _heading = Flat(rot * Vector3.forward, _heading);
            }
        }

        /// <summary>
        /// Puts the rider at <paramref name="pos"/> facing <paramref name="heading"/>, airborne so it settles onto the
        /// ground. Ends grinds and wipeouts. Frozen riders only move; their speed is set on the next unfrozen call.
        /// Used by Freeride warps and Race gate resets (D4.4, D4.5).
        /// </summary>
        public void Teleport(Vector3 pos, Vector3 heading, float speed)
        {
            if (State == RiderState.Grinding) LeaveRail();
            _heading = Flat(heading, _heading);
            Quaternion rot = Quaternion.LookRotation(_heading, Vector3.up);
            _rb.position = pos;
            transform.position = pos;
            _rb.rotation = rot;
            transform.rotation = rot;
            _wipeoutTimer = 0f;
            _stagger = 0f;
            _lastGroundSpeed = speed;
            if (!_rb.isKinematic) _rb.linearVelocity = _heading * speed;
            EnterAir(false);
        }

        public void AddSpeedFraction(float frac)
        {
            if (_rb.isKinematic) { _grindSpeed *= 1f + frac; return; }
            _rb.linearVelocity *= 1f + frac;
            _lastGroundSpeed *= 1f + frac;
        }

        void OnCollisionEnter(Collision c)
        {
            LastCollider = c.collider.name;
            // Walls / rider bodies may cost speed; slope transitions never do.
            foreach (var cp in c.contacts)
            {
                if (Vector3.Dot(cp.normal, Vector3.up) < 0.35f) { _hardImpact = true; break; }
            }
        }

        void OnCollisionStay(Collision c)
        {
            for (int i = 0; i < c.contactCount; i++)
                if (Vector3.Dot(c.GetContact(i).normal, Vector3.up) < 0.35f) { _wallContact = true; return; }
        }

        // ------------------------------------------------------------------ helpers
        bool Probe(Vector3 dir, float extra, out RaycastHit hit)
        {
            const float castRadius = 0.3f;
            Vector3 origin = _rb.position - dir * 0.1f;
            float dist = 0.1f + (Radius - castRadius) + extra;
            return Physics.SphereCast(origin, castRadius, dir, out hit, dist, GroundMask, QueryTriggerInteraction.Ignore);
        }

        static Vector3 Flat(Vector3 v, Vector3 fallback)
        {
            v.y = 0f;
            return v.sqrMagnitude > 1e-4f ? v.normalized : fallback;
        }
    }
}
