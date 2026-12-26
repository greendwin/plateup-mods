using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Kitchen;
using PlateUpModLoader.Core;
using UnityEngine;
using UnityEngine.Networking;

namespace PlateUpModLoader
{
    /// <summary>
    /// Checks the manifest, downloads and installs updates, and runs the window's commands.
    /// Everything here runs on the main thread, except the jobs given to the worker.
    /// </summary>
    public sealed class Updater
    {
        private const float CheckInterval = 3600f;
        private const int Timeout = 30;

        // Shared by all hosts, so two of them never touch the disk at the same time.
        private static readonly Worker Worker = new Worker();

        private readonly MonoBehaviour _host;
        private readonly ModsFolder _folder = Mod.Folder;
        private readonly HashSet<string> _busy = new HashSet<string>();
        private readonly Dictionary<string, string> _errors = new Dictionary<string, string>();

        private string _manifestUrl = LoaderConfig.DefaultManifestUrl;
        private LoaderState _state = new LoaderState();
        private Manifest _manifest;
        private DiskSnapshot _disk = Mod.LoadedAtStart;
        private Dictionary<string, List<string>> _cached = new Dictionary<string, List<string>>();
        private bool _loaded;
        private float _nextCheck;

        public Updater(MonoBehaviour host)
        {
            _host = host;
            Start(Load());
        }

        public List<ModRow> Rows { get; private set; } = new List<ModRow>();
        /// <summary>What needs the player's attention, or null.</summary>
        public string Pending { get; private set; }
        public DateTime? LastCheckUtc => _state.LastCheckUtc;
        public string LastError => _state.LastError;
        /// <summary>
        /// Why nothing may be changed (another game manages the mods, or the saved state can't be read), or
        /// null. Every check tries again; once null, it stays null.
        /// </summary>
        public string ReadOnlyReason { get; private set; }
        public bool IsChecking { get; private set; }
        public static bool DayInProgress => GameInfo.CurrentScene == SceneType.Kitchen && !GameInfo.IsPreparationTime;

        /// <summary>Called every frame by the host.</summary>
        public void Tick()
        {
            Worker.Drain();
            if (_loaded && Time.realtimeSinceStartup >= _nextCheck) CheckNow();
        }

        /// <summary>Does nothing while another check runs or a day is in progress.</summary>
        public void CheckNow()
        {
            if (!_loaded || IsChecking || DayInProgress) return;
            IsChecking = true;
            Start(Check());
        }

        /// <summary>Runs a command from the mod's row; ignored when the row doesn't offer it or is busy.</summary>
        public void Run(string id, ModCommand cmd)
        {
            var row = Rows.FirstOrDefault(r => r.Id == id);
            if (ReadOnlyReason != null || row == null || _busy.Contains(id) || !row.Commands.Contains(cmd)) return;
            var entry = _manifest?.Find(id);
            // A check may have just dropped the mod from the manifest.
            if (entry == null && (cmd == ModCommand.Install || cmd == ModCommand.Update || cmd == ModCommand.Dismiss || cmd == ModCommand.Remove)) return;
            switch (cmd)
            {
                case ModCommand.Install:
                case ModCommand.Update:
                    Start(Install(entry));
                    break;
                case ModCommand.Dismiss:
                    _state.Dismissed[id] = entry.Version;
                    SaveState();
                    Rebuild();
                    Mod.Log($"Dismissed {id} {entry.Version}");
                    break;
                case ModCommand.Disable:
                    Start(Change(id, "Disabled " + id, "Disable", () => _folder.Disable(id), null));
                    break;
                case ModCommand.Enable:
                    Start(Enable(id));
                    break;
                case ModCommand.Remove:
                    Start(Change(id, "Removed " + id, "Remove", () => _folder.Remove(id), () => _state.Dismissed[id] = entry.Version));
                    break;
                case ModCommand.RollBack:
                    var target = _cached[id].First(v => ModVersion.Compare(v, row.InstalledVersion) < 0); // highest first
                    Start(Change(id, $"Rolled back {id} to {target}", "Roll back",
                        () => _folder.InstallZip(id, _folder.CachePath(id, target)),
                        () => _state.Held[id] = entry?.Version ?? row.InstalledVersion));
                    break;
            }
        }

        // ---- flows ----------------------------------------------------------------------

        private static bool _toldRenamed; // the host may be recreated in the same game

        private IEnumerator Load()
        {
            string config = null;
            var job = Do(() =>
            {
                if (File.Exists(_folder.ConfigPath)) config = File.ReadAllText(_folder.ConfigPath);
            });
            while (!job.Finished) yield return null;
            if (job.Error != null) Mod.Log("Could not read the config: " + job.Error.Message);
            _manifestUrl = LoaderConfig.Parse(config).ManifestUrl;
            if (_manifestUrl != LoaderConfig.DefaultManifestUrl) Mod.Log("Manifest: " + _manifestUrl);
            yield return Open();
            if (_disk.LoaderVersion == null && !_toldRenamed)
            {
                _toldRenamed = true;
                Mod.Log($"The loader isn't in Mods\\{ModsFolder.LoaderId}, so it won't update itself. Rename its folder back to fix that");
            }
            _loaded = true;
        }

        /// <summary>Takes the lock and reads the state, or sets ReadOnlyReason. Then shows what is on disk.</summary>
        private IEnumerator Open()
        {
            string reason = null;
            Exception cause = null;
            LoaderState state = null;
            var setAside = false;
            var job = Do(() =>
            {
                reason = _folder.TryLock(out cause);
                if (reason == null)
                {
                    Mod.Recover();
                    state = _folder.LoadState(out setAside);
                }
                else LoaderState.TryParse(_folder.ReadState(), out state); // just to show the list; the file is the other game's
            });
            while (!job.Finished) yield return null;
            if (job.Error != null && reason == null)
            {
                reason = job.Error.Message;
                cause = job.Error.InnerException;
            }
            if (setAside) Mod.Log("The saved state was corrupt: kept as state.json.bad, starting afresh");
            if (reason != ReadOnlyReason) Mod.Log(reason == null ? "The mods can be managed now" : "Read-only: " + reason + (cause == null ? "" : $" ({cause.Message})"));
            ReadOnlyReason = reason;
            if (state != null)
            {
                _state = state;
                _manifest = _state.CachedManifest();
            }
            yield return Refresh();
        }

        private IEnumerator Check()
        {
            try
            {
                if (ReadOnlyReason != null)
                {
                    yield return Open();
                    if (ReadOnlyReason != null) yield break;
                }
                yield return FetchManifest();
                _state.LastCheckUtc = DateTime.UtcNow;
                Planner.ClearStaleHolds(_manifest, _state);
                SaveState();
                yield return Refresh();
                yield return AutoUpdate();
            }
            finally
            {
                IsChecking = false;
                _nextCheck = Time.realtimeSinceStartup + CheckInterval;
            }
        }

        private IEnumerator FetchManifest()
        {
            using (var req = UnityWebRequest.Get(_manifestUrl))
            {
                req.timeout = Timeout;
                // Without a usable cached manifest a 304 would leave us with nothing.
                if (!string.IsNullOrEmpty(_state.ManifestEtag) && _state.CachedManifest() != null)
                    req.SetRequestHeader("If-None-Match", _state.ManifestEtag);
                yield return req.SendWebRequest();

                if (req.responseCode == 304)
                {
                    _manifest = _state.CachedManifest();
                    _state.LastError = null;
                    Mod.Log("Check: the manifest has not changed");
                    yield break;
                }
                string problem;
                if (req.result != UnityWebRequest.Result.Success) problem = req.error;
                else if (Manifest.TryParse(req.downloadHandler.text, out var manifest, out problem))
                {
                    _manifest = manifest;
                    _state.ManifestEtag = req.GetResponseHeader("ETag");
                    _state.ManifestJson = req.downloadHandler.text;
                    _state.LastError = null;
                    Mod.Log($"Check: manifest {manifest.Bundle}, {manifest.Mods.Count} mods" + (problem == null ? "" : "; skipped " + problem));
                    yield break;
                }
                _state.LastError = problem;
                Mod.Log("Check failed: " + problem);
            }
        }

        private IEnumerator AutoUpdate()
        {
            // Planned again after each install: the player may have changed other mods meanwhile.
            var tried = new HashSet<string>();
            while (true)
            {
                var skip = new HashSet<string>(tried);
                skip.UnionWith(_busy);
                var next = Planner.AutoUpdates(_manifest, _state, _disk, Mod.Version, skip).FirstOrDefault();
                if (next == null) yield break;
                tried.Add(next.Id);
                yield return Install(next);
            }
        }

        private IEnumerator Enable(string id)
        {
            yield return Change(id, "Enabled " + id, "Enable", () => _folder.Enable(id), null);
            yield return AutoUpdate();
        }

        private IEnumerator Install(ManifestEntry e)
        {
            SetBusy(e.Id);
            try
            {
                var zip = _folder.CachePath(e.Id, e.Version);
                string problem = null;
                yield return Download(e, zip, p => problem = p);
                if (problem != null)
                {
                    Fail(e.Id, $"Download of {e.Id} {e.Version} failed: {problem}");
                    yield break;
                }
                var job = Do(() =>
                {
                    _folder.InstallZip(e.Id, zip);
                    _folder.PruneCache(e.Id, e.Version);
                });
                while (!job.Finished) yield return null;
                if (job.Error != null) Fail(e.Id, $"Install of {e.Id} {e.Version} failed: {job.Error.Message}");
                else
                {
                    Mod.Log($"Installed {e.Id} {e.Version}");
                    if (_state.Held.Remove(e.Id)) SaveState();
                }
                yield return Refresh();
            }
            finally { ClearBusy(e.Id); }
        }

        /// <summary>Leaves a verified zip at <paramref name="zip"/>, or reports what went wrong.</summary>
        private IEnumerator Download(ManifestEntry e, string zip, Action<string> failed)
        {
            var part = zip + ".part";
            var cached = false;
            var job = Do(() =>
            {
                cached = File.Exists(zip) && string.Equals(Sha256.OfFile(zip), e.Sha256, StringComparison.OrdinalIgnoreCase);
                if (!cached) Directory.CreateDirectory(_folder.CacheDir);
            });
            while (!job.Finished) yield return null;
            if (job.Error != null) { failed(job.Error.Message); yield break; }
            if (cached) yield break;

            string problem = null;
            using (var req = new UnityWebRequest(e.Url, UnityWebRequest.kHttpVerbGET, new DownloadHandlerFile(part), null))
            {
                req.timeout = Timeout;
                yield return req.SendWebRequest();
                if (req.result != UnityWebRequest.Result.Success) problem = req.error;
            }

            var verified = false;
            job = Do(() =>
            {
                if (problem != null) File.Delete(part);
                else verified = _folder.VerifyDownload(part, e.Size, e.Sha256, zip);
            });
            while (!job.Finished) yield return null;
            if (problem == null && job.Error != null) problem = job.Error.Message;
            if (problem == null && !verified) problem = "the size or checksum does not match the manifest";
            if (problem != null) failed(problem);
            else Mod.Log($"Downloaded {e.Id} {e.Version}");
        }

        /// <summary>One disk operation on one mod, then the state change that goes with it.</summary>
        private IEnumerator Change(string id, string success, string what, Action disk, Action state)
        {
            SetBusy(id);
            try
            {
                var job = Do(disk);
                while (!job.Finished) yield return null;
                if (job.Error != null) Fail(id, $"{what} of {id} failed: {job.Error.Message}");
                else
                {
                    if (state != null)
                    {
                        state();
                        SaveState();
                    }
                    Mod.Log(success);
                }
                yield return Refresh();
            }
            finally { ClearBusy(id); }
        }

        /// <summary>Reads the disk again and rebuilds the rows.</summary>
        private IEnumerator Refresh()
        {
            DiskSnapshot disk = null;
            var cached = new Dictionary<string, List<string>>();
            var ids = new List<string> { ModsFolder.LoaderId };
            if (_manifest != null) ids.AddRange(_manifest.Mods.Select(m => m.Id));
            var job = Do(() =>
            {
                disk = _folder.Scan();
                foreach (var id in ids) cached[id] = _folder.CachedVersions(id);
            });
            while (!job.Finished) yield return null;
            if (job.Error != null) Mod.Log("Could not read the Mods folder: " + job.Error.Message);
            else
            {
                _disk = disk;
                _cached = cached;
            }
            Rebuild();
        }

        // ---- helpers --------------------------------------------------------------------

        private sealed class Job
        {
            public bool Finished;
            public Exception Error;
        }

        private static Job Do(Action action)
        {
            var job = new Job();
            Worker.Enqueue(action, e => { job.Error = e; job.Finished = true; });
            return job;
        }

        private void Start(IEnumerator flow) =>
            _host.StartCoroutine(Flow.Run(flow, e => Mod.Log("Unexpected error: " + e)));

        private void SaveState()
        {
            if (ReadOnlyReason != null) return;
            var json = _state.ToJson();
            Worker.Enqueue(() => _folder.WriteState(json), e => { if (e != null) Mod.Log("Could not save the state: " + e.Message); });
        }

        private void SetBusy(string id)
        {
            _busy.Add(id);
            _errors.Remove(id);
            Rebuild();
        }

        private void ClearBusy(string id)
        {
            _busy.Remove(id);
            Rebuild();
        }

        private void Fail(string id, string message)
        {
            _errors[id] = message;
            Mod.Log(message);
        }

        private void Rebuild()
        {
            Rows = Planner.Rows(_manifest, _state, Mod.LoadedAtStart, _disk, Mod.FailedAtLoad,
                id => _cached.TryGetValue(id, out var versions) ? versions : null, Mod.Version, _busy, _errors, ReadOnlyReason != null);
            int offers = ReadOnlyReason != null ? 0 : Planner.Offers(_manifest, _state, _disk, Mod.Version).Count;
            bool restart = Planner.RestartPending(Mod.LoadedAtStart, _disk);
            Pending = Badge.Pending(offers, restart);
        }
    }
}
