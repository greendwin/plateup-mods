using System;
using System.Collections.Generic;
using System.Linq;
using PlateUpModLoader.Core;
using UnityEngine;

namespace PlateUpModLoader
{
    /// <summary>The loader's host object: lives across scenes and runs everything that needs Update or coroutines.</summary>
    public class LoaderHost : MonoBehaviour
    {
        public static LoaderHost Instance { get; private set; }

        /// <summary>Null until the first frame, and for good when the loader could not start.</summary>
        public Updater Updater { get; private set; }

        /// <summary>Creates the host if it doesn't exist. Idempotent; called from ECS every frame.</summary>
        public static void EnsureExists()
        {
            if (Instance != null)
                return;
            var go = new GameObject("PlateUpModLoader.LoaderHost");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<LoaderHost>();
        }

        private static bool _failedCollected;

        private void Update()
        {
            if (!_failedCollected)
            {
                _failedCollected = true;
                CollectFailedAtLoad();
            }

            if (Mod.LoadedAtStart == null) return; // the startup failed, and Mod logged why
            if (Updater == null) Updater = new Updater(this);
            Updater.Tick();

            if (Input.GetKeyDown(KeyCode.F8)) ToggleFirstMod();
        }

        // TEMPORARY (Task 9): exercises commands until the window exists; removed in Task 10.
        private void ToggleFirstMod()
        {
            var row = Updater.Rows.FirstOrDefault(r => r.Id != ModsFolder.LoaderId && r.Status != ModStatus.NotManaged);
            if (row == null) { Mod.Log("F8: no managed mod"); return; }
            Updater.Run(row.Id, row.Commands.Contains(ModCommand.Disable) ? ModCommand.Disable : ModCommand.Enable);
        }

        // Other mods' PostActivate may run after ours, so the failed set is read on the first frame.
        private static void CollectFailedAtLoad()
        {
            try
            {
                var failed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var m in KitchenMods.ModPreload.Mods)
                    if (m.State == KitchenMods.ModState.FailedDuringLoad && m.Name != null)
                        failed.Add(m.Name);
                Mod.FailedAtLoad = failed;
                Mod.Log($"{failed.Count} mod(s) failed during load");
            }
            catch (Exception e) { Mod.Log("Could not read failed mods: " + e.Message); }
        }
    }
}
