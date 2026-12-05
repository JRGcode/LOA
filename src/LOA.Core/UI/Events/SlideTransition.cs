using System;

namespace LOA.UI.Events
{
    /// <summary>
    /// The event window enters from the right and leaves to the left. A page turn uses both slides.
    /// It uses a millisecond clock so multiple ticks in one frame don't speed it up.
    /// </summary>
    public sealed class SlideTransition
    {
        /// <summary>How far the window travels, in Gauntlet units: past the edge of a 1920-wide screen.</summary>
        public const float Distance = 1800f;

        public const int OutMs = 220;
        public const int InMs = 300;

        private enum Phase
        {
            Idle,
            Entering,
            TurningOut,
            Leaving,
            Exited,
        }

        private Action? _swap;
        private int _start;
        private Phase _phase;

        public bool IsRunning => _phase is Phase.Entering or Phase.TurningOut or Phase.Leaving;

        public bool HasExited => _phase == Phase.Exited;

        /// <summary>Starts the incoming part of a turn for a newly opened window.</summary>
        public void Enter(int now)
        {
            if (_phase != Phase.Idle)
            {
                return;
            }

            _start = now;
            _phase = Phase.Entering;
        }

        /// <summary>Starts a turn. <paramref name="swap"/> runs once, while the window is off screen. False if one is running.</summary>
        public bool Start(Action swap, int now)
        {
            if (_phase != Phase.Idle)
            {
                return false;
            }

            _swap = swap;
            _start = now;
            _phase = Phase.TurningOut;
            return true;
        }

        /// <summary>Starts the outgoing slide for the final page.</summary>
        public bool Leave(int now)
        {
            if (_phase != Phase.Idle)
            {
                return false;
            }

            _start = now;
            _phase = Phase.Leaving;
            return true;
        }

        /// <summary>Where the window is now, from 0 (in place). Runs the swap when the window is fully out.</summary>
        public float Offset(int now)
        {
            if (HasExited)
            {
                return -Distance;
            }

            if (!IsRunning)
            {
                return 0f;
            }

            var elapsed = unchecked(now - _start);
            if (_phase is Phase.TurningOut or Phase.Leaving)
            {
                if (elapsed < OutMs)
                {
                    var t = Math.Max(0f, elapsed / (float)OutMs);
                    return -Distance * t * t;
                }

                if (_phase == Phase.Leaving)
                {
                    _phase = Phase.Exited;
                    return -Distance;
                }

                _phase = Phase.Entering;
                _start = now;
                var swap = _swap;
                _swap = null;
                swap?.Invoke();
                return Distance;
            }

            if (elapsed >= InMs)
            {
                _phase = Phase.Idle;
                return 0f;
            }

            var u = 1f - Math.Max(0f, elapsed / (float)InMs);
            return Distance * u * u * u;
        }

        /// <summary>Ends a turn at once, running the swap if it hasn't run yet.</summary>
        public void Finish()
        {
            var swap = _swap;
            _swap = null;
            _phase = _phase is Phase.Leaving or Phase.Exited ? Phase.Exited : Phase.Idle;
            swap?.Invoke();
        }
    }
}
