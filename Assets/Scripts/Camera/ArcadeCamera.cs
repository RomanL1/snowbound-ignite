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

        Camera _cam;
        Vector3 _dir = Vector3.forward;
        float _shake;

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

            Vector3 pivot = Target.transform.position;
            Vector3 desiredPos = pivot - _dir * Distance + Vector3.up * Height;

            // Keep the camera above terrain.
            if (Physics.Raycast(desiredPos + Vector3.up * 20f, Vector3.down, out var hit, 40f, ~(1 << BoardController.RiderLayer), QueryTriggerInteraction.Ignore))
                desiredPos.y = Mathf.Max(desiredPos.y, hit.point.y + 1.2f);

            transform.position = Vector3.Lerp(transform.position, desiredPos, 1f - Mathf.Exp(-PositionSharpness * dt));

            Vector3 look = pivot + _dir * LookAhead + Vector3.up * 0.8f - transform.position;
            var rot = Quaternion.LookRotation(look, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, rot, 1f - Mathf.Exp(-RotationSharpness * dt));

            if (_shake > 0f)
            {
                transform.position += Random.insideUnitSphere * _shake * 0.3f;
                _shake = Mathf.MoveTowards(_shake, 0f, dt * 1.5f);
            }

            float speed01 = Mathf.Clamp01(Target.Speed / Target.MaxBoostSpeed);
            bool boosting = Target.Boost != null && Target.Boost.IsBoosting;
            bool ignite = Target.Boost != null && Target.Boost.IgniteActive;
            float motion = GameSettings.ReducedMotion ? 0.35f : 1f;
            float fov = ignite && boosting ? IgniteFov
                : GameSettings.CameraFov + (SpeedFov * speed01 + (boosting ? BoostFov : 0f)) * motion;
            _cam.fieldOfView = Mathf.Lerp(_cam.fieldOfView, fov, 1f - Mathf.Exp(-FovSharpness * dt));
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
