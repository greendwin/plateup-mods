using System;
using System.Collections.Generic;

namespace PlateUpKeepGarage
{
    /// <summary>A garage crate seen on a loadout pedestal: its entity and its saved upgrade data.</summary>
    public struct SeenCrate
    {
        public int EntityIndex;
        public int EntityVersion;
        public int UpgradeId;     // CUpgrade.ID (the appliance ID)
        public bool IsFromLevel;  // CUpgrade.IsFromLevel
    }

    public static class CrateReturn
    {
        /// <summary>
        /// Crates seen on pedestals last frame that are no longer crates (consumed by the run start), but only
        /// while a run start is under way.
        /// </summary>
        public static List<SeenCrate> ToReturn(IReadOnlyList<SeenCrate> seenLastFrame,
                                               Func<SeenCrate, bool> stillACrate,
                                               bool runStarting)
        {
            var result = new List<SeenCrate>();
            if (!runStarting)
                return result;
            foreach (var crate in seenLastFrame)
                if (!stillACrate(crate))
                    result.Add(crate);
            return result;
        }
    }
}
