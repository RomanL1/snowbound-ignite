using UnityEngine;

namespace Snowbound
{
    /// <summary>Per-frame snapshot of rider intent. Shared by player, AI and autopilot sources.</summary>
    public struct RiderInputState
    {
        public Vector2 Move;        // x: steer / spin, y: +tuck / -brake (air: flip)
        public bool JumpHeld;
        public bool BoostHeld;
        public bool GrabHeld;
        public bool UberPressed;    // edge-triggered
        public bool ShovePressed;   // edge-triggered
    }

    /// <summary>Anything that can drive a rider. Swap the component to swap the brain.</summary>
    public abstract class RiderInputSource : MonoBehaviour
    {
        public RiderInputState State { get; protected set; }

        /// <summary>Clears edge-triggered flags once consumed by FixedUpdate.</summary>
        public void ConsumeEdges()
        {
            var s = State;
            s.UberPressed = false;
            s.ShovePressed = false;
            State = s;
        }
    }
}
