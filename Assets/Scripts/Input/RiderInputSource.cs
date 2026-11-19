using UnityEngine;

namespace Snowbound
{
    /// <summary>Per-frame snapshot of rider intent. Shared by player, AI and autopilot sources.</summary>
    public struct RiderInputState
    {
        public Vector2 Move;        // x: steer / spin, y: +tuck / -brake (air: flip)
        public Vector2 TrickMove;   // trick-only direction (ignored for board movement; merged into Move in the air)
        public bool JumpHeld;
        public bool BoostHeld;
        public bool GrabHeld;
        public bool TweakHeld;      // held with a grab → tweaked grab
        public float Press;         // flatland press / manual: +1 nose, -1 tail, 0 none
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
