using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using PlateUpModLoader.Core;
using UnityEngine;
using UnityEngine.Networking;

namespace PlateUpModLoader
{
    /// <summary>The loader's host object: lives across scenes and runs everything that needs Update or coroutines.</summary>
    public class LoaderHost : MonoBehaviour
    {
        public static LoaderHost Instance { get; private set; }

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
        // SPIKE (Task 8): replaced by Updater in Task 9
        private static bool _spikeStarted;

        private void Update()
        {
            if (!_failedCollected)
            {
                _failedCollected = true;
                CollectFailedAtLoad();
            }

            // SPIKE (Task 8): replaced by Updater in Task 9
            if (!_spikeStarted)
            {
                _spikeStarted = true;
                StartCoroutine(SpikeFetch());
            }

            // SPIKE (Task 8): replaced by Updater in Task 9
            try
            {
                var kb = UnityEngine.InputSystem.Keyboard.current;
                if (kb == null)
                {
                    if (!_noKeyboardLogged) { _noKeyboardLogged = true; Mod.Log("InputSystem Keyboard.current is null (not available)"); }
                }
                else if (kb.f7Key.wasPressedThisFrame)
                    Mod.Log("F7 pressed (InputSystem)");
            }
            catch (Exception e)
            {
                if (!_inputSystemFailLogged) { _inputSystemFailLogged = true; Mod.Log("InputSystem F7 check failed: " + e.Message); }
            }
            try
            {
                if (Input.GetKeyDown(KeyCode.F7))
                    Mod.Log("F7 pressed (legacy Input)");
            }
            catch (Exception e)
            {
                if (!_legacyFailLogged) { _legacyFailLogged = true; Mod.Log("Legacy Input F7 check failed: " + e.Message); }
            }
        }

        // SPIKE (Task 8): log each input-API problem once, not every frame.
        private static bool _noKeyboardLogged, _inputSystemFailLogged, _legacyFailLogged;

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

        // SPIKE (Task 8): replaced by Updater in Task 9
        private static IEnumerator SpikeFetch()
        {
            string url = ManifestUrl();
            using (var req = UnityWebRequest.Get(url))
            {
                req.timeout = 30;
                yield return req.SendWebRequest();
                if (req.result == UnityWebRequest.Result.Success || req.responseCode > 0)
                {
                    long bytes = req.downloadHandler?.data?.LongLength ?? 0;
                    Mod.Log($"Fetched manifest: {req.responseCode}, {bytes} bytes, etag {req.GetResponseHeader("ETag")}");
                }
                else
                {
                    Mod.Log($"Fetch failed: {req.error} ({url})");
                }
            }
        }

        // SPIKE (Task 8): replaced by Updater in Task 9
        private static string ManifestUrl()
        {
            try
            {
                var path = Mod.Folder?.ConfigPath;
                if (path != null && File.Exists(path))
                    return LoaderConfig.Parse(File.ReadAllText(path)).ManifestUrl;
            }
            catch (Exception e) { Mod.Log("Config read failed: " + e.Message); }
            return LoaderConfig.DefaultManifestUrl;
        }
    }
}
