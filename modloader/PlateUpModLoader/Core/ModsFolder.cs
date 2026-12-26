using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;

namespace PlateUpModLoader.Core
{
    /// <summary>Every disk operation of the loader, rooted at the game's Mods folder.</summary>
    public sealed class ModsFolder
    {
        public const string LoaderId = "PlateUpModLoader";

        // ".X.modloader-new": the dot keeps the game from loading it, and the rest marks it as ours.
        private const string NewSuffix = ".modloader-new";
        private const string OldSuffix = ".modloader-old";

        public string ModsDir { get; }
        public string LoaderDir { get; }
        public string DisabledDir { get; }
        public string DataDir { get; }
        public string CacheDir { get; }
        public string StatePath { get; }
        public string ConfigPath { get; }

        public ModsFolder(string modsDir)
        {
            ModsDir = modsDir;
            LoaderDir = Path.Combine(modsDir, LoaderId);
            DisabledDir = Path.Combine(LoaderDir, "disabled");
            DataDir = Path.Combine(LoaderDir, "data");
            CacheDir = Path.Combine(DataDir, "cache");
            StatePath = Path.Combine(DataDir, "state.json");
            ConfigPath = Path.Combine(LoaderDir, LoaderConfig.FileName);
        }

        // ---- scanning -------------------------------------------------------------------

        public DiskSnapshot Scan()
        {
            var s = new DiskSnapshot();
            foreach (var dir in SubDirs(ModsDir))
            {
                var name = Path.GetFileName(dir);
                if (name.StartsWith(".", StringComparison.Ordinal))
                {
                    if (TryLeftoverId(name, NewSuffix, out var n)) s.LeftoverNew.Add(n);
                    else if (TryLeftoverId(name, OldSuffix, out var o)) s.LeftoverOld.Add(o);
                }
                else if (!IsLoader(name))
                    s.Enabled[name] = ReadVersion(dir, name);
            }
            foreach (var dir in SubDirs(DisabledDir))
            {
                var name = Path.GetFileName(dir);
                if (!name.StartsWith(".", StringComparison.Ordinal)) s.Disabled[name] = ReadVersion(dir, name);
            }
            var loaderDll = Path.Combine(LoaderDir, LoaderId + ".dll");
            if (File.Exists(loaderDll)) s.LoaderVersion = ReadVersion(LoaderDir, LoaderId);
            s.LeftoverNew.Sort(StringComparer.Ordinal);
            s.LeftoverOld.Sort(StringComparer.Ordinal);
            return s;
        }

        public string ReadVersion(string folder, string id)
        {
            try
            {
                var an = AssemblyName.GetAssemblyName(Path.Combine(folder, id + ".dll"));
                return ModVersion.FromAssembly(an.Version);
            }
            catch (Exception)
            {
                return "0.0.0";
            }
        }

        private static IEnumerable<string> SubDirs(string dir) =>
            Directory.Exists(dir) ? Directory.GetDirectories(dir).OrderBy(d => d, StringComparer.Ordinal) : Enumerable.Empty<string>();

        /// <summary>".X.modloader-new" with NewSuffix gives X; an empty id is not a leftover.</summary>
        private static bool TryLeftoverId(string folderName, string suffix, out string id)
        {
            id = null;
            if (folderName.Length <= 1 + suffix.Length || !folderName.EndsWith(suffix, StringComparison.Ordinal)) return false;
            id = folderName.Substring(1, folderName.Length - 1 - suffix.Length);
            if (IsSafeId(id)) return true;
            id = null;
            return false;
        }

        // ---- install --------------------------------------------------------------------

        public void InstallZip(string id, string zipPath)
        {
            CheckId(id);
            var newDir = Path.Combine(ModsDir, "." + id + NewSuffix);
            var oldDir = Path.Combine(ModsDir, "." + id + OldSuffix);
            var target = Path.Combine(ModsDir, id);
            var isLoader = IsLoader(id);
            if (isLoader) id = LoaderId;
            var written = new List<string>();
            try
            {
                using (var fs = new FileStream(zipPath, FileMode.Open, FileAccess.Read, FileShare.Read))
                using (var zip = new ZipArchive(fs, ZipArchiveMode.Read))
                {
                    var entries = ValidateEntries(id, zip);
                    if (isLoader)
                    {
                        Directory.CreateDirectory(LoaderDir);
                        foreach (var e in entries.Where(e => e.Rel.IndexOf('/') < 0))
                        {
                            var tmp = Path.Combine(LoaderDir, e.Rel + ".new");
                            written.Add(tmp);
                            Extract(e.Entry, tmp, LoaderDir);
                        }
                    }
                    else
                    {
                        DeleteDir(newDir);
                        Directory.CreateDirectory(newDir);
                        foreach (var e in entries) Extract(e.Entry, Path.Combine(newDir, e.Rel.Replace('/', Path.DirectorySeparatorChar)), newDir);
                        // The player's settings live next to the DLL; an update must not reset them.
                        if (Directory.Exists(target))
                            foreach (var cfg in Directory.GetFiles(target, "*.cfg"))
                                File.Copy(cfg, Path.Combine(newDir, Path.GetFileName(cfg)), true);
                    }
                }
            }
            catch
            {
                DeleteDir(newDir);
                foreach (var f in written) DeleteFile(f);
                throw;
            }

            if (isLoader) SwapLoaderFiles(written);
            else SwapFolder(newDir, oldDir, target);
        }

        private static void SwapFolder(string newDir, string oldDir, string target)
        {
            DeleteDir(oldDir);
            var hadOld = Directory.Exists(target);
            if (hadOld) Directory.Move(target, oldDir);
            try
            {
                Directory.Move(newDir, target);
            }
            catch
            {
                if (hadOld && !Directory.Exists(target)) Directory.Move(oldDir, target);
                DeleteDir(newDir);
                throw;
            }
            try { DeleteDir(oldDir); }
            catch (Exception) { } // installed already; Recover deletes it at the next start
        }

        private void SwapLoaderFiles(List<string> newFiles)
        {
            foreach (var tmp in newFiles)
            {
                var dest = tmp.Substring(0, tmp.Length - ".new".Length);
                if (File.Exists(dest)) File.Replace(tmp, dest, null);
                else File.Move(tmp, dest);
            }
        }

        private sealed class ZipItem
        {
            public ZipArchiveEntry Entry;
            public string Rel;
        }

        /// <summary>Checks every entry before anything is written.</summary>
        private static List<ZipItem> ValidateEntries(string id, ZipArchive zip)
        {
            var prefix = "Mods/" + id + "/";
            var items = new List<ZipItem>();
            foreach (var entry in zip.Entries)
            {
                var name = entry.FullName.Replace('\\', '/');
                if (name.EndsWith("/", StringComparison.Ordinal)) continue;
                var segments = name.Split(new[] { '/' });
                if (Path.IsPathRooted(name) || segments.Any(seg => seg.Length == 0 || seg == "." || seg == ".." || seg.IndexOf(':') >= 0))
                    throw new InvalidDataException("Zip entry escapes its folder: " + entry.FullName);
                if (!name.StartsWith(prefix, StringComparison.Ordinal))
                    throw new InvalidDataException("Zip entry is outside " + prefix + ": " + entry.FullName);
                items.Add(new ZipItem { Entry = entry, Rel = name.Substring(prefix.Length) });
            }
            if (!items.Any(i => i.Rel == id + ".dll"))
                throw new InvalidDataException("Zip has no " + prefix + id + ".dll");
            return items;
        }

        private static void Extract(ZipArchiveEntry entry, string dest, string baseDir)
        {
            var root = Path.GetFullPath(baseDir).TrimEnd(new[] { Path.DirectorySeparatorChar }) + Path.DirectorySeparatorChar;
            if (!Path.GetFullPath(dest).StartsWith(root, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Zip entry escapes its folder: " + entry.FullName);
            Directory.CreateDirectory(Path.GetDirectoryName(dest));
            using (var src = entry.Open())
            using (var dst = new FileStream(dest, FileMode.Create, FileAccess.Write, FileShare.None))
                src.CopyTo(dst);
        }

        // ---- disable / enable / remove --------------------------------------------------

        public void Disable(string id)
        {
            CheckId(id);
            MoveFolder(Path.Combine(ModsDir, id), Path.Combine(DisabledDir, id));
        }

        public void Enable(string id)
        {
            CheckId(id);
            MoveFolder(Path.Combine(DisabledDir, id), Path.Combine(ModsDir, id));
        }

        private static void MoveFolder(string from, string to)
        {
            if (Directory.Exists(to)) throw new IOException("Target already exists: " + to);
            Directory.CreateDirectory(Path.GetDirectoryName(to));
            Directory.Move(from, to);
        }

        public void Remove(string id)
        {
            if (IsLoader(id)) throw new InvalidOperationException("The loader cannot remove itself.");
            CheckId(id);
            DeleteDir(Path.Combine(ModsDir, id));
            DeleteDir(Path.Combine(DisabledDir, id));
            foreach (var f in CacheFiles(id)) DeleteFile(f.Path);
        }

        // ---- recovery -------------------------------------------------------------------

        public List<string> Recover()
        {
            var log = new List<string>();
            foreach (var dir in SubDirs(ModsDir).ToList())
            {
                var name = Path.GetFileName(dir);
                if (!name.StartsWith(".", StringComparison.Ordinal)) continue;
                var isNew = TryLeftoverId(name, NewSuffix, out var id);
                var isOld = !isNew && TryLeftoverId(name, OldSuffix, out id);
                if (!isNew && !isOld) continue;
                if (!Directory.Exists(dir)) continue; // already handled as a sibling
                var target = Path.Combine(ModsDir, id);
                var oldDir = Path.Combine(ModsDir, "." + id + OldSuffix);
                var newDir = Path.Combine(ModsDir, "." + id + NewSuffix);
                try
                {
                    if (Directory.Exists(target))
                    {
                        DeleteDir(dir);
                        log.Add("Deleted leftover " + name + " (" + id + " is present)");
                    }
                    else if (Directory.Exists(oldDir))
                    {
                        Directory.Move(oldDir, target);
                        log.Add("Restored " + id + " from " + Path.GetFileName(oldDir));
                        if (Directory.Exists(newDir))
                        {
                            DeleteDir(newDir);
                            log.Add("Deleted leftover " + Path.GetFileName(newDir));
                        }
                    }
                    else
                    {
                        DeleteDir(dir);
                        log.Add("Deleted leftover " + name);
                    }
                }
                catch (Exception ex)
                {
                    log.Add("Could not recover " + id + ": " + ex.Message);
                }
            }
            if (Directory.Exists(LoaderDir))
                foreach (var f in Directory.GetFiles(LoaderDir, "*.new"))
                {
                    DeleteFile(f);
                    log.Add("Deleted leftover " + Path.GetFileName(f));
                }
            return log;
        }

        // ---- lock -----------------------------------------------------------------------

        private FileStream _lock;

        /// <summary>
        /// Two running games share these files, so only the one that holds the lock may change them. The
        /// lock is kept until the game exits; the system frees it even after a crash.
        /// </summary>
        /// <param name="cause">What went wrong, for the log; null when another game simply holds the lock.</param>
        /// <returns>Null when this game holds the lock (also when it already did), else the reason for the player.</returns>
        public string TryLock(out Exception cause)
        {
            cause = null;
            if (_lock != null) return null;
            var path = Path.Combine(DataDir, "loader.lock");
            try
            {
                Directory.CreateDirectory(DataDir);
                _lock = new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
                return null;
            }
            catch (IOException) when (File.Exists(path))
            {
                return "Another PlateUp! is running and manages the mods";
            }
            catch (Exception e)
            {
                cause = e;
                return "Can't write to the Mods folder; see Player.log";
            }
        }

        /// <summary>For the tests; a game keeps the lock until it exits.</summary>
        public void Unlock()
        {
            _lock?.Dispose();
            _lock = null;
        }

        // ---- state ----------------------------------------------------------------------

        /// <summary>
        /// Reads the state. A corrupt file is moved to state.json.bad, and the state starts fresh. Throws when
        /// the file can't be read or moved: saving then would lose what the player chose. The message is for the
        /// player, and the inner exception for the log.
        /// </summary>
        public LoaderState LoadState(out bool setAside)
        {
            setAside = false;
            string json;
            try { json = ReadState(); }
            catch (Exception e) { throw new IOException("Can't read state.json; see Player.log", e); }
            if (LoaderState.TryParse(json, out var state)) return state;
            try
            {
                var bad = StatePath + ".bad";
                DeleteFile(bad);
                File.Move(StatePath, bad);
            }
            catch (Exception e) { throw new IOException("Can't set the corrupt state.json aside; see Player.log", e); }
            setAside = true;
            return state;
        }

        /// <summary>The text of state.json, or null when there is none.</summary>
        public string ReadState()
        {
            if (!File.Exists(StatePath)) return null;
            // Shared for deleting: a second game may read while the first one replaces the file.
            using (var fs = new FileStream(StatePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var reader = new StreamReader(fs))
                return reader.ReadToEnd();
        }

        /// <summary>Replaces state.json in one step, so a crash can't leave half a file.</summary>
        public void WriteState(string json)
        {
            Directory.CreateDirectory(DataDir);
            var tmp = StatePath + ".new";
            File.WriteAllText(tmp, json);
            if (File.Exists(StatePath)) File.Replace(tmp, StatePath, null);
            else File.Move(tmp, StatePath);
        }

        // ---- cache ----------------------------------------------------------------------

        public string CachePath(string id, string version) => Path.Combine(CacheDir, id + "-" + version + ".zip");

        public List<string> CachedVersions(string id) => CacheFiles(id).Select(f => f.Version).ToList();

        public void PruneCache(string id, string currentVersion)
        {
            var versions = CachedVersions(id);
            var previous = versions.FirstOrDefault(v => ModVersion.Compare(v, currentVersion) < 0);
            foreach (var v in versions)
                if (v != currentVersion && v != previous) DeleteFile(CachePath(id, v));
        }

        /// <summary>Cached zips of exactly this id, highest version first. "A-B-1.0.0.zip" is not A's.</summary>
        private List<(string Version, string Path)> CacheFiles(string id)
        {
            var res = new List<(string, string)>();
            if (!Directory.Exists(CacheDir)) return res;
            var prefix = id + "-";
            foreach (var f in Directory.GetFiles(CacheDir, "*.zip"))
            {
                var name = Path.GetFileName(f);
                if (!name.StartsWith(prefix, StringComparison.Ordinal)) continue;
                var v = name.Substring(prefix.Length, name.Length - prefix.Length - ".zip".Length);
                if (ModVersion.TryParse(v, out _)) res.Add((v, f));
            }
            return res.OrderByDescending(x => x.Item1, Comparer<string>.Create(ModVersion.Compare)).ToList();
        }

        public bool VerifyDownload(string partPath, long size, string sha256, string finalPath)
        {
            try
            {
                if (new FileInfo(partPath).Length == size &&
                    string.Equals(Sha256.OfFile(partPath), sha256, StringComparison.OrdinalIgnoreCase))
                {
                    DeleteFile(finalPath);
                    File.Move(partPath, finalPath);
                    return true;
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            DeleteFile(partPath);
            return false;
        }

        // ---- helpers --------------------------------------------------------------------

        private static bool IsLoader(string id) => string.Equals(id, LoaderId, StringComparison.OrdinalIgnoreCase);

        private static bool IsSafeId(string id) =>
            !string.IsNullOrEmpty(id) && !id.StartsWith(".", StringComparison.Ordinal) &&
            id.IndexOfAny(new[] { '/', '\\', ':' }) < 0 && !id.Contains("..");

        private static void CheckId(string id)
        {
            if (!IsSafeId(id)) throw new ArgumentException("Unsafe mod id: " + id, nameof(id));
        }

        private static void DeleteDir(string dir)
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }

        private static void DeleteFile(string path)
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }
}
