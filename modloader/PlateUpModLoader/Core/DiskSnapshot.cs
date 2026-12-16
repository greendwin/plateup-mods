using System.Collections.Generic;

namespace PlateUpModLoader.Core
{
    /// <summary>What is on disk right now. Keys are mod ids, values are versions.</summary>
    public sealed class DiskSnapshot
    {
        public Dictionary<string, string> Enabled = new Dictionary<string, string>();
        public Dictionary<string, string> Disabled = new Dictionary<string, string>();
        public List<string> LeftoverNew = new List<string>();
        /// <summary>Version of the loader DLL on disk (may be staged ahead of the running one); null when missing.</summary>
        public string LoaderVersion;
        public List<string> LeftoverOld = new List<string>();
    }
}
