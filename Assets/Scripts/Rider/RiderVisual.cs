using UnityEngine;

namespace Snowbound
{
    /// <summary>Procedural greybox "animation": crouch, tuck, brake slide, grabs, uber spin, shove, wipeout tumble.</summary>
    public class RiderVisual : MonoBehaviour
    {
        public BoardController Board;
        public TrickSystem Tricks;
        public RivalSystem Rival;
        public Transform Body;      // scaled for crouch / tuck
        public Transform BoardMesh;
        public Transform Arm;       // reaches for grabs / shoves

        /// <summary>Everything the pose depends on. Gathered from the rider in play; built by hand for previews.</summary>
        public struct PoseInput
        {
            public RiderState State;
            public bool Charging;
            public float JumpCharge;  // 0..1
            public float Overcharge;  // 0..1, held past the sweet spot
            public bool Tuck, Brake;
            public float Lean;        // -1..1 steer
            public string Grab;       // trick label, null when not grabbing
            public bool Uber;
            public float UberSpin;    // degrees
            public bool Shove;
            public float WipeoutSpin; // degrees
        }

        Vector3 _bodyScale, _bodyPos, _armPos;
        Quaternion _armRot;
        bool _init;
        float _uberSpin;
        Renderer[] _renderers;
        MaterialPropertyBlock _mpb;
        bool _flashing;
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly Color FlashColor = new Color(1f, 0.55f, 0.15f);

        void Awake() => Init();

        void Init()
        {
            if (_init) return;
            _init = true;
            _renderers = GetComponentsInChildren<Renderer>();
            _mpb = new MaterialPropertyBlock();
            _bodyScale = Body.localScale;
            _bodyPos = Body.localPosition;
            if (Arm != null) { _armPos = Arm.localPosition; _armRot = Arm.localRotation; }
        }

        void Update()
        {
            float dt = Time.deltaTime;
            bool ubering = Tricks != null && Tricks.IsUbering;
            _uberSpin = ubering && Board.State == RiderState.Air ? _uberSpin + dt * 1200f : 0f;

            var p = new PoseInput
            {
                State = Board.State,
                Charging = Board.ChargeTime > 0f,
                JumpCharge = Board.JumpCharge,
                Overcharge = Mathf.Clamp01((Board.ChargeTime - Board.SweetSpotTime) / (Board.SweetSpotWidth * 3f)),
                Tuck = Board.IsTucking,
                Brake = Board.IsBraking,
                Lean = Board.CurrentInput.Move.x,
                Grab = Tricks != null ? Tricks.CurrentGrab : null,
                Uber = ubering,
                UberSpin = _uberSpin,
                Shove = Rival != null && Rival.IsShoving,
                WipeoutSpin = Time.time * 400f,
            };
            ApplyPose(p, dt);
            UpdateFlash();
        }

        /// <summary>Snap to a pose with no blending. Works in edit mode (used by the headless pose preview).</summary>
        public void SnapPose(PoseInput p)
        {
            Init();
            ApplyPose(p, -1f);
        }

        /// <summary>Blend toward the pose for <paramref name="p"/>; dt &lt; 0 snaps.</summary>
        void ApplyPose(PoseInput p, float dt)
        {
            float Blend(float rate) => dt < 0f ? 1f : 1f - Mathf.Exp(-rate * dt);

            float squash = 1f;
            Quaternion localRot = Quaternion.identity;
            switch (p.State)
            {
                case RiderState.Grounded:
                    // Crouch deepens to a full tuck at the sweet spot, then eases up when held past it.
                    if (p.Charging) squash = 1f - 0.38f * p.JumpCharge + 0.15f * p.Overcharge;
                    else squash = p.Tuck ? 0.7f : 1f;
                    localRot = p.Brake ? Quaternion.Euler(0f, 60f, -10f) : Quaternion.Euler(0f, 0f, -p.Lean * 18f);
                    break;
                case RiderState.Air:
                    if (p.Grab != null) squash = 0.65f;
                    if (p.Uber) localRot = Quaternion.Euler(0f, 0f, p.UberSpin) * Quaternion.Euler(p.UberSpin * 0.5f, 0f, 0f);
                    break;
                case RiderState.Wipeout:
                    localRot = Quaternion.Euler(80f, p.WipeoutSpin, 0f);
                    squash = 0.8f;
                    break;
            }

            transform.localRotation = Quaternion.Slerp(transform.localRotation, localRot, Blend(14f));
            Vector3 target = new Vector3(_bodyScale.x, _bodyScale.y * squash, _bodyScale.z);
            Body.localScale = Vector3.Lerp(Body.localScale, target, Blend(16f));
            Body.localPosition = new Vector3(_bodyPos.x, _bodyPos.y * Mathf.Lerp(1f, squash, 0.8f), _bodyPos.z);

            if (Arm != null)
            {
                bool grab = p.Grab != null && p.State == RiderState.Air;
                Vector3 armPos = p.Shove ? _armPos + new Vector3(0.45f, 0.1f, 0f) : grab ? _armPos + new Vector3(0f, -0.55f, 0.15f) : _armPos;
                Quaternion armRot = p.Shove ? Quaternion.Euler(0f, 0f, 90f) : grab ? Quaternion.Euler(30f, 0f, 0f) : _armRot;
                Arm.localPosition = Vector3.Lerp(Arm.localPosition, armPos, Blend(20f));
                Arm.localRotation = Quaternion.Slerp(Arm.localRotation, armRot, Blend(20f));
            }
        }

        /// <summary>Ember pulse on the whole rider after an IGNITE aura knock (D3.17).</summary>
        void UpdateFlash()
        {
            float t = Rival != null ? Rival.AuraFlash : 0f;
            if (t <= 0f && !_flashing) return;
            _flashing = t > 0f;
            float pulse = _flashing ? Mathf.Clamp01(t / 0.5f) * (0.6f + 0.4f * Mathf.Sin(Time.time * 40f)) : 0f;
            foreach (var r in _renderers)
            {
                if (r.sharedMaterial == null || !r.sharedMaterial.HasProperty(BaseColorId)) continue;
                r.GetPropertyBlock(_mpb); // keep other blocks (IgniteFX board emission)
                _mpb.SetColor(BaseColorId, Color.Lerp(r.sharedMaterial.GetColor(BaseColorId), FlashColor, pulse));
                r.SetPropertyBlock(_mpb);
            }
        }
    }
}
