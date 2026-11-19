namespace Snowbound
{
    /// <summary>
    /// Drives the LAN partner's rider from the inputs in its state packets. Shoves never come through here: the
    /// partner's machine detects them and sends a <see cref="ShoveHit"/> (DECISIONS D3.12).
    /// </summary>
    public class NetInputSource : RiderInputSource
    {
        int _uberCount = -1;

        public void Apply(RiderInputState s, int uberCount)
        {
            bool uber = State.UberPressed || (_uberCount >= 0 && uberCount != _uberCount);
            _uberCount = uberCount;
            s.UberPressed = uber;
            s.ShovePressed = false;
            s.ShoveHeld = false;
            State = s;
        }
    }
}
