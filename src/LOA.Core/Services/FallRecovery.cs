namespace LOA.Services
{
    /// <summary>
    /// Says when someone has fallen off a raised route with no way back up. Nothing counts until they have been up
    /// there, so a scene entered from the ground is left alone on the way in.
    /// </summary>
    internal sealed class FallRecovery
    {
        // Heights from villa_singular_c: the captive stands at 27.1, the way out at 24.2, the ground below at about 21.5.
        private const float UpperMargin = 1.5f;
        private const float FallDepth = 4.5f;

        // Long enough to have landed, so the move back is not undone by the rest of the fall.
        private const float SettleSeconds = 1f;

        private readonly float _routeHeight;
        private bool _wasUp;
        private float _below;

        public FallRecovery(float routeHeight) => _routeHeight = routeHeight;

        /// <summary>True on the tick they should be put back.</summary>
        public bool Tick(float height, float dt)
        {
            _wasUp |= height >= _routeHeight - UpperMargin;
            if (!_wasUp || height >= _routeHeight - FallDepth)
            {
                _below = 0f;
                return false;
            }

            _below += dt;
            if (_below < SettleSeconds)
            {
                return false;
            }

            _below = 0f;
            return true;
        }
    }
}
