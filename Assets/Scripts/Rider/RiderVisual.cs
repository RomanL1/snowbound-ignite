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

        Vector3 _bodyScale, _bodyPos, _armPos;
        Quaternion _armRot;
        float _uberSpin;

        void Awake()
        {
            _bodyScale = Body.localScale;
            _bodyPos = Body.localPosition;
            if (Arm != null) { _armPos = Arm.localPosition; _armRot = Arm.localRotation; }
        }

        void Update()
        {
            float dt = Time.deltaTime;
            float squash = 1f;
            Quaternion localRot = Quaternion.identity;

            switch (Board.State)
            {
                case RiderState.Grounded:
                    if (Board.ChargeTime > 0f)
                    {
                        // Crouch deepens to a full tuck at the sweet spot, then eases up when held past it.
                        float over = Mathf.Clamp01((Board.ChargeTime - Board.SweetSpotTime) / (Board.SweetSpotWidth * 3f));
                        squash = 1f - 0.38f * Board.JumpCharge + 0.15f * over;
                    }
                    else squash = Board.IsTucking ? 0.7f : 1f;
                    if (Board.IsBraking) localRot = Quaternion.Euler(0f, 60f, -10f);
                    else localRot = Quaternion.Euler(0f, 0f, -Board.CurrentInput.Move.x * 18f);
                    break;
                case RiderState.Air:
                    if (Tricks != null && Tricks.CurrentGrab != null) squash = 0.65f;
                    if (Tricks != null && Tricks.IsUbering)
                    {
                        _uberSpin += dt * 1200f;
                        localRot = Quaternion.Euler(0f, 0f, _uberSpin) * Quaternion.Euler(_uberSpin * 0.5f, 0f, 0f);
                    }
                    break;
                case RiderState.Wipeout:
                    localRot = Quaternion.Euler(80f, Time.time * 400f, 0f);
                    squash = 0.8f;
                    break;
            }
            if (Tricks == null || !Tricks.IsUbering) _uberSpin = 0f;

            transform.localRotation = Quaternion.Slerp(transform.localRotation, localRot, 1f - Mathf.Exp(-14f * dt));
            Vector3 target = new Vector3(_bodyScale.x, _bodyScale.y * squash, _bodyScale.z);
            Body.localScale = Vector3.Lerp(Body.localScale, target, 1f - Mathf.Exp(-16f * dt));
            Body.localPosition = new Vector3(_bodyPos.x, _bodyPos.y * Mathf.Lerp(1f, squash, 0.8f), _bodyPos.z);

            if (Arm != null)
            {
                bool grab = Tricks != null && Tricks.CurrentGrab != null;
                bool shove = Rival != null && Rival.IsShoving;
                Vector3 armPos = shove ? _armPos + new Vector3(0.45f, 0.1f, 0f) : grab ? _armPos + new Vector3(0f, -0.55f, 0.15f) : _armPos;
                Quaternion armRot = shove ? Quaternion.Euler(0f, 0f, 90f) : grab ? Quaternion.Euler(30f, 0f, 0f) : _armRot;
                Arm.localPosition = Vector3.Lerp(Arm.localPosition, armPos, 1f - Mathf.Exp(-20f * dt));
                Arm.localRotation = Quaternion.Slerp(Arm.localRotation, armRot, 1f - Mathf.Exp(-20f * dt));
            }
        }
    }
}
