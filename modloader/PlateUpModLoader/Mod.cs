using System;
using System.Collections.Generic;
using KitchenMods;
using PlateUpModLoader.Core;
using UnityEngine;

namespace PlateUpModLoader
{
    /// <summary>
    /// Entry point. The game's mod loader (KitchenMods) instantiates every IModInitializer
    /// and injects every IModSystem found in the DLL; this class runs startup recovery and logs that the mod loaded.
    /// </summary>
    public partial class Mod : IModInitializer
    {
        public const string Name = "PlateUp Mod Loader";
        // Version is generated from version.txt (see GenerateVersionConst in the csproj).

        internal static ModsFolder Folder;
        /// <summary>What was on disk when the game started, taken before Recover().</summary>
        internal static DiskSnapshot LoadedAtStart;
        /// <summary>Mods that failed during load; filled on the host's first frame.</summary>
        internal static HashSet<string> FailedAtLoad = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        public void PostActivate(KitchenMods.Mod mod)
        {
            // A loader failure must never break the game's mod loading.
            try
            {
                Folder = new ModsFolder(FolderModSource.ModsFolder);
                LoadedAtStart = Folder.Scan();
                var refused = Folder.TryLock(out var cause);
                if (refused == null) Recover();
                else Log(cause == null ? refused : $"{refused} ({cause.Message})");
                Log($"{Name} {Version} loaded, {LoadedAtStart.Enabled.Count + LoadedAtStart.Disabled.Count} managed folders");
            }
            catch (Exception e)
            {
                Log($"Startup failed: {e}");
            }
        }

        private static bool _recovered;

        /// <summary>
        /// Cleans up after a cut-off install, once. Only for the game that holds the lock: another game's
        /// half-done install looks the same as a cut-off one. Never throws.
        /// </summary>
        internal static void Recover()
        {
            if (_recovered) return;
            _recovered = true;
            try
            {
                foreach (var line in Folder.Recover())
                    Log(line);
            }
            catch (Exception e)
            {
                Log("Recovery failed: " + e.Message);
            }
        }

        public void PreInject() { }

        public void PostInject() { }

        internal static void Log(string msg) => Debug.Log($"[{Name}] {msg}");
    }
}
