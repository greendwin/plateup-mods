namespace PlateUpModLoader.Core
{
    /// <summary>
    /// Keyboard-style auto-repeat for a held button: one step on press, then after <c>delay</c> seconds
    /// one step every <c>interval</c> seconds until it is released.
    /// </summary>
    public class KeyRepeat
    {
        // A slow frame must not jump the list by a page: the steps it missed are dropped.
        private const int MaxSteps = 2;

        private readonly float _delay;
        private readonly float _interval;
        private bool _down;
        private float _wait;

        public KeyRepeat(float delay, float interval)
        {
            _delay = delay;
            _interval = interval;
        }

        /// <returns>How many steps to move this frame.</returns>
        public int Update(bool down, float deltaTime)
        {
            if (!down)
            {
                _down = false;
                return 0;
            }
            if (!_down)
            {
                _down = true;
                _wait = _delay;
                return 1;
            }
            _wait -= deltaTime;
            int steps = 0;
            while (_wait <= 0f && steps < MaxSteps)
            {
                steps++;
                _wait += _interval;
            }
            if (_wait <= 0f)
                _wait = _interval;
            return steps;
        }
    }
}
