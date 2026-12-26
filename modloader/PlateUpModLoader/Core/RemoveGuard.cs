namespace PlateUpModLoader.Core
{
    /// <summary>Remove deletes the player's settings too, so it takes two separate presses in a row on the same mod.</summary>
    public sealed class RemoveGuard
    {
        /// <summary>Seconds. A press sooner after the last one is a double-click, not an answer to "Really remove?".</summary>
        private const float MinPause = 0.4f;

        private float _lastPress;

        /// <summary>The mod whose next Remove runs, or null.</summary>
        public string ArmedId { get; private set; }

        /// <param name="now">In seconds, from any start.</param>
        /// <returns>True when the command should run now. The first Remove only arms.</returns>
        public bool Press(string id, ModCommand command, float now)
        {
            bool run = command != ModCommand.Remove || (id == ArmedId && now - _lastPress >= MinPause);
            _lastPress = now;
            ArmedId = run ? null : id;
            return run;
        }

        public void Reset() => ArmedId = null;
    }
}
