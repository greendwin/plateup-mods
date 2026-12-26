using System;
using System.Collections.Generic;
using System.Linq;

namespace PlateUpModLoader.Core
{
    /// <summary>Pure decisions: what to update, what to offer, what the window shows.</summary>
    public static class Planner
    {
        private const string LoaderName = "PlateUp Mod Loader";

        private static bool IsLoader(string id) => string.Equals(id, ModsFolder.LoaderId, StringComparison.OrdinalIgnoreCase);

        /// <summary>Null when the mod isn't enabled, and for a loader whose folder was renamed: an update would make a second copy.</summary>
        private static string DiskVersion(DiskSnapshot disk, string id)
        {
            if (IsLoader(id)) return disk.LoaderVersion;
            return disk.Enabled.TryGetValue(id, out var v) ? v : null;
        }

        /// <summary>The player rolled back from exactly this version.</summary>
        private static bool IsHeld(LoaderState s, ManifestEntry e) =>
            s.Held.TryGetValue(e.Id, out var held) && ModVersion.Compare(held, e.Version) == 0;

        public static List<ManifestEntry> AutoUpdates(Manifest m, LoaderState s, DiskSnapshot disk, string loaderVersion, ISet<string> busy)
        {
            var result = new List<ManifestEntry>();
            if (m == null) return result;
            ManifestEntry loader = null;
            foreach (var e in m.Mods)
            {
                if (busy != null && busy.Contains(e.Id)) continue;
                var onDisk = DiskVersion(disk, e.Id);
                if (onDisk == null) continue;
                if (ModVersion.Compare(e.Version, onDisk) <= 0) continue;
                if (IsHeld(s, e)) continue;
                if (!IsLoader(e.Id) && ModVersion.Compare(e.MinLoader, loaderVersion) > 0) continue;
                if (IsLoader(e.Id)) loader = e; else result.Add(e);
            }
            if (loader != null) result.Add(loader);
            return result;
        }

        public static List<ManifestEntry> Offers(Manifest m, LoaderState s, DiskSnapshot disk, string loaderVersion)
        {
            var result = new List<ManifestEntry>();
            if (m == null) return result;
            foreach (var e in m.Mods)
            {
                if (IsLoader(e.Id)) continue;
                if (disk.Enabled.ContainsKey(e.Id) || disk.Disabled.ContainsKey(e.Id)) continue;
                if (ModVersion.Compare(e.MinLoader, loaderVersion) > 0) continue;
                if (s.Dismissed.TryGetValue(e.Id, out var d) && ModVersion.Compare(d, e.Version) >= 0) continue;
                result.Add(e);
            }
            return result;
        }

        public static void ClearStaleHolds(Manifest m, LoaderState s)
        {
            if (m == null) return;
            foreach (var id in s.Held.Keys.ToList())
            {
                var e = m.Find(id);
                if (e != null && ModVersion.Compare(e.Version, s.Held[id]) > 0) s.Held.Remove(id);
            }
        }

        public static bool RestartPending(DiskSnapshot loadedAtStart, DiskSnapshot now)
        {
            if (loadedAtStart.LoaderVersion != now.LoaderVersion) return true;
            if (loadedAtStart.Enabled.Count != now.Enabled.Count) return true;
            foreach (var kv in loadedAtStart.Enabled)
                if (!now.Enabled.TryGetValue(kv.Key, out var v) || v != kv.Value) return true;
            return false;
        }

        public static List<ModRow> Rows(Manifest m, LoaderState s, DiskSnapshot loadedAtStart, DiskSnapshot now,
            ISet<string> failedAtLoad, Func<string, List<string>> cachedVersions, string loaderVersion,
            ISet<string> busy, IReadOnlyDictionary<string, string> errors, bool readOnly = false)
        {
            var offers = new HashSet<string>(Offers(m, s, now, loaderVersion).Select(e => e.Id));
            var rows = new List<ModRow>();
            var managed = new HashSet<string>();

            ModRow Make(string id, string name, string description, string installed, ManifestEntry entry, ModStatus status)
            {
                var row = new ModRow
                {
                    Id = id, Name = name, Description = description, InstalledVersion = installed, Status = status,
                    AvailableVersion = entry != null && (installed == null || ModVersion.Compare(entry.Version, installed) > 0) ? entry.Version : null,
                    Busy = busy != null && busy.Contains(id),
                    Error = errors != null && errors.TryGetValue(id, out var err) ? err : null,
                };
                return row;
            }

            bool HasOlderCached(string id, string installed) =>
                cachedVersions != null && (cachedVersions(id) ?? new List<string>()).Any(v => ModVersion.Compare(v, installed) < 0);

            // What the automatic update skips only because of the hold, the player may install.
            bool OffersUpdate(ManifestEntry e) =>
                e != null && IsHeld(s, e)
                && (IsLoader(e.Id) || ModVersion.Compare(e.MinLoader, loaderVersion) <= 0)
                && DiskVersion(now, e.Id) is string onDisk && ModVersion.Compare(e.Version, onDisk) > 0;

            var loaderEntry = m?.Find(ModsFolder.LoaderId);
            var loaderRow = Make(ModsFolder.LoaderId, loaderEntry?.Name ?? LoaderName, loaderEntry?.Description, loaderVersion, loaderEntry, now.LoaderVersion != null && now.LoaderVersion != loaderVersion ? ModStatus.RestartToApply : ModStatus.Enabled);
            if (OffersUpdate(loaderEntry)) loaderRow.Commands.Add(ModCommand.Update);
            if (now.LoaderVersion != null && HasOlderCached(ModsFolder.LoaderId, loaderVersion)) loaderRow.Commands.Add(ModCommand.RollBack);
            if (now.LoaderVersion == null && loaderRow.AvailableVersion != null && loaderRow.Error == null)
                loaderRow.Error = $"Can't update: the loader's folder must be named {ModsFolder.LoaderId}";
            rows.Add(loaderRow);

            var mods = new List<ModRow>();
            var notInstalled = new List<ModRow>(); // dismissed or removed: listed last, so the player can get them back
            if (m != null)
            {
                foreach (var e in m.Mods.Where(e => !IsLoader(e.Id)))
                {
                    managed.Add(e.Id);
                    ModRow row = null;
                    if (now.Enabled.TryGetValue(e.Id, out var ver)) row = EnabledRow(e, ver);
                    else if (now.Disabled.TryGetValue(e.Id, out var dver)) row = DisabledRow(e, dver);
                    else if (offers.Contains(e.Id))
                    {
                        row = Make(e.Id, e.Name, e.Description, null, e, ModStatus.New);
                        row.Commands.AddRange(new[] { ModCommand.Install, ModCommand.Dismiss });
                    }
                    else if (ModVersion.Compare(e.MinLoader, loaderVersion) <= 0)
                    {
                        row = Make(e.Id, e.Name, e.Description, null, e, ModStatus.NotInstalled);
                        row.Commands.Add(ModCommand.Install);
                        notInstalled.Add(row);
                        continue;
                    }
                    if (row == null) continue;
                    mods.Add(row);
                }
            }
            rows.AddRange(mods.OrderBy(r => r.Name, StringComparer.OrdinalIgnoreCase));
            rows.AddRange(notInstalled.OrderBy(r => r.Name, StringComparer.OrdinalIgnoreCase));

            var unmanaged = new List<ModRow>();
            foreach (var id in now.Enabled.Keys.Concat(now.Disabled.Keys))
            {
                if (managed.Contains(id) || IsLoader(id)) continue;
                unmanaged.Add(Make(id, id, null, now.Enabled.TryGetValue(id, out var v) ? v : now.Disabled[id], null, ModStatus.NotManaged));
            }
            rows.AddRange(unmanaged.OrderBy(r => r.Name, StringComparer.OrdinalIgnoreCase));
            if (readOnly) rows.ForEach(r => r.Commands.Clear());
            return rows;

            ModRow EnabledRow(ManifestEntry e, string ver)
            {
                var id = e.Id;
                var status = ModStatus.Enabled;
                if (!loadedAtStart.Enabled.TryGetValue(id, out var startVer) || startVer != ver) status = ModStatus.RestartToApply;
                else if (failedAtLoad != null && failedAtLoad.Contains(id)) status = ModStatus.Failed;
                var row = Make(id, e.Name ?? id, e.Description, ver, e, status);
                if (OffersUpdate(e)) row.Commands.Add(ModCommand.Update);
                row.Commands.Add(ModCommand.Disable);
                row.Commands.Add(ModCommand.Remove);
                if (HasOlderCached(id, ver)) row.Commands.Add(ModCommand.RollBack);
                return row;
            }

            ModRow DisabledRow(ManifestEntry e, string ver)
            {
                var id = e.Id;
                var status = loadedAtStart.Enabled.ContainsKey(id) ? ModStatus.RestartToApply : ModStatus.Disabled;
                var row = Make(id, e.Name ?? id, e.Description, ver, e, status);
                row.Commands.Add(ModCommand.Enable);
                row.Commands.Add(ModCommand.Remove);
                return row;
            }
        }
    }
}
