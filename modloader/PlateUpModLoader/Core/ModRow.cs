using System.Collections.Generic;

namespace PlateUpModLoader.Core
{
    public enum ModStatus { Enabled, RestartToApply, Disabled, New, NotInstalled, Failed, NotManaged }

    public enum ModCommand { Install, Update, Dismiss, Disable, Enable, Remove, RollBack }

    /// <summary>One line of the mod window.</summary>
    public sealed class ModRow
    {
        public string Id, Name, Description, InstalledVersion, AvailableVersion, Error;
        public ModStatus Status;
        public bool Busy;
        public List<ModCommand> Commands = new List<ModCommand>();
    }
}
