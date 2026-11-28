using UnityEngine;

namespace Snowbound
{
    /// <summary>
    /// Velocity-oriented chase camera with lag, look-ahead, landing shake and FOV that scales with speed,
    /// boost and IGNITE mode.
    /// </summary>
    [DefaultExecutionOrder(100)]
    [RequireComponent(typeof(Camera))]
    public class ArcadeCamera : MonoBehaviour
    {
        public BoardController Target;

        /// <summary>Current camera FOV (diagnostics).</summary>
        public float Fov => _cam != null ? _cam.fieldOfView : GameSettings.CameraFov;

        public float Distance = 7.5f;
        public float Height = 2.8f;
        public float LookAhead = 6f;
        public float PositionSharpness = 6f;
        public float RotationSharpness = 10f;

        [Header("FOV (GDD §1.1: 65° → 88° in IGNITE)")]
        public float BaseFov = 65f;
        [Tooltip("Added at boost top speed, scaled by speed.")]
        public float SpeedFov = 8f;
        [Tooltip("Added while boosting.")]
        public float BoostFov = 7f;
        [Tooltip("Absolute FOV while IGNITE is active.")]
        public float IgniteFov = 88f;
        public float FovSharpness = 4f;

        [Header("Speed feel (D9.4)")]
        [Tooltip("Extra FOV kick while boosting, on top of the speed FOV.")]
        public float BoostKickFov = 7f;
        [Tooltip("Extra chase distance at full big-air pull-back.")]
        public float AirPullback = 2.6f;
        [Tooltip("Height above ground where the pull-back is at its strongest.")]
        public float AirPullbackHeight = 18f;

        /// <summary>Last big-air pull-back (0..1) for the speedfx check.</summary>
        public float LastPullback01 { get; private set; }
        /// <summary>Last boost FOV kick for the speedfx check.</summary>
        public float LastBoostKick { get; private set; }
        /// <summary>Set-piece camera treatment still running (D9.10).</summary>
        public bool SetPieceActive => _setPieceTimer > 0f;
        public string SetPieceKind => _setPieceKind;
        float _setPieceTimer, _setPieceLength;
        string _setPieceKind = "";

        Camera _cam;
        Vector3 _dir = Vector3.forward;
        float _shake, _boostShake;

        void Awake() => _cam = GetComponent<Camera>();

        void OnEnable()
        {
            if (Target != null) Target.OnLand += Shake;
        }

        void OnDisable()
        {
            if (Target != null) Target.OnLand -= Shake;
        }

        void Shake(LandingInfo info)
        {
            float strength = GameSettings.ReducedMotion ? 0f : GameSettings.CameraShake / 100f;
            _shake = Mathf.Clamp(0.15f + info.AirTime * 0.12f, 0f, 0.5f) * (info.Clean ? 1f : 2f) * strength;
        }

        void LateUpdate()
        {
            if (Target == null) return;
            float dt = Time.deltaTime;

            Vector3 vel = Target.Velocity;
            Vector3 flat = new Vector3(vel.x, 0f, vel.z);
            Vector3 desiredDir = flat.sqrMagnitude > 4f ? flat.normalized : new Vector3(Target.Heading.x, 0f, Target.Heading.z).normalized;
            // Don't whip around during air spins: direction follows travel, not the rider's yaw.
            _dir = Vector3.Slerp(_dir, desiredDir, 1f - Mathf.Exp(-3f * dt)).normalized;

            // D9.4: pull back in big air; reduced motion keeps the normal chase distance.
            LastPullback01 = SpeedFx.Pullback01(Target.HeightAboveGround, Target.AirTime, GameSettings.ReducedMotion);
            float distance = Distance + AirPullback * LastPullback01;
            float height = Height + AirPullback * 0.3f * LastPullback01;

            // D9.10 set-piece camera: its own framing per set piece, layered on the chase.
            if (_setPieceTimer > 0f)
            {
                _setPieceTimer -= dt;
                float k = Mathf.Clamp01(_setPieceTimer / Mathf.Max(0.1f, _setPieceLength));
                float arc = Mathf.Sin(k * Mathf.PI);
                if (_setPieceKind == "ChasmJump") { distance += 6f * arc; height += 2.4f * arc; }
                else if (_setPieceKind == "ChasingCollapse") { distance += 3.5f * arc; height += 3.2f * arc; }
                else if (_setPieceKind == "RingJump") { distance += 4f * arc; height += 1.5f * arc; }
            }
            Vector3 pivot = Target.transform.position;
            Vector3 desiredPos = pivot - _dir * distance + Vector3.up * height;

            // Keep the camera above terrain.
            if (Physics.Raycast(desiredPos + Vector3.up * 20f, Vector3.down, out var hit, 40f, ~(1 << BoardController.RiderLayer), QueryTriggerInteraction.Ignore))
                desiredPos.y = Mathf.Max(desiredPos.y, hit.point.y + 1.2f);

            transform.position = Vector3.Lerp(transform.position, desiredPos, 1f - Mathf.Exp(-PositionSharpness * dt));

            Vector3 look = pivot + _dir * LookAhead + Vector3.up * 0.8f - transform.position;
            var rot = Quaternion.LookRotation(look, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, rot, 1f - Mathf.Exp(-RotationSharpness * dt));

            float speed01 = Mathf.Clamp01(Target.Speed / Target.MaxBoostSpeed);
            bool boosting = Target.Boost != null && Target.Boost.IsBoosting;
            bool ignite = Target.Boost != null && Target.Boost.IgniteActive;
            bool reduced = GameSettings.ReducedMotion;

            // D9.4: boost shake and FOV kick; reduced motion and the camera-shake setting both switch them off.
            _boostShake = SpeedFx.BoostShake(boosting, speed01, GameSettings.CameraShake, reduced);
            LastBoostKick = SpeedFx.FovKick(boosting, speed01, reduced, BoostKickFov);
            if (_shake > 0f || _boostShake > 0f)
            {
                transform.position += Random.insideUnitSphere * (_shake * 0.3f + _boostShake * 0.35f);
                _shake = Mathf.MoveTowards(_shake, 0f, dt * 1.5f);
            }

            float setPieceFov = _setPieceTimer > 0f && _setPieceKind == "RingJump" ? 10f * Mathf.Sin(Mathf.Clamp01(_setPieceTimer / Mathf.Max(0.1f, _setPieceLength)) * Mathf.PI) : 0f;
            float fov = !reduced && ignite && boosting ? IgniteFov
                : GameSettings.CameraFov + (reduced ? 0f : SpeedFov * speed01 + LastBoostKick + setPieceFov + (boosting ? BoostFov : 0f));
            _cam.fieldOfView = Mathf.Lerp(_cam.fieldOfView, fov, 1f - Mathf.Exp(-FovSharpness * dt));
        }

        /// <summary>D9.10: start a set-piece camera treatment.</summary>
        public void PlaySetPiece(string kind, float duration)
        {
            _setPieceKind = kind;
            _setPieceTimer = Mathf.Max(0.1f, duration);
            _setPieceLength = _setPieceTimer;
        }

        /// <summary>Snap behind the target (scene start / respawn).</summary>
        public void Snap()
        {
            if (Target == null) return;
            _dir = new Vector3(Target.Heading.x, 0f, Target.Heading.z).normalized;
            transform.position = Target.transform.position - _dir * Distance + Vector3.up * Height;
            transform.rotation = Quaternion.LookRotation(Target.transform.position + _dir * LookAhead - transform.position, Vector3.up);
        }

        void Start() => Snap();
    }
}
