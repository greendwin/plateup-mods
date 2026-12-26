namespace PlateUpModLoader.Core
{
    /// <summary>Remove deletes the player's settings too, so it takes two presses in a row on the same mod.</summary>
    public sealed class RemoveGuard
    {
        /// <summary>The mod whose next Remove runs, or null.</summary>
        public string ArmedId { get; private set; }

        /// <returns>True when the command should run now. The first Remove only arms.</returns>
        public bool Press(string id, ModCommand command)
        {
            bool run = command != ModCommand.Remove || id == ArmedId;
            ArmedId = run ? null : id;
            return run;
        }

        public void Reset() => ArmedId = null;
    }
}
