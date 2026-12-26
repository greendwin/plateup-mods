using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using PlateUpModLoader.Core;
using Xunit;

namespace PlateUpModLoader.Tests
{
    public sealed class ModsFolderTests : IDisposable
    {
        private readonly string _root;
        private readonly string _mods;
        private readonly ModsFolder _f;

        public ModsFolderTests()
        {
            _root = Path.Combine(Path.GetTempPath(), "pumlt-" + Guid.NewGuid().ToString("N"));
            _mods = Path.Combine(_root, "Mods");
            Directory.CreateDirectory(_mods);
            _f = new ModsFolder(_mods);
        }

        public void Dispose()
        {
            _f.Unlock();
            try { Directory.Delete(_root, true); } catch { }
        }

        private static void CopyDll(string folder, string id)
        {
            Directory.CreateDirectory(folder);
            File.Copy(typeof(ModsFolderTests).Assembly.Location, Path.Combine(folder, id + ".dll"), true);
        }

        private string MakeZip(string name, params (string entry, byte[] data)[] entries)
        {
            var path = Path.Combine(_root, name);
            using (var fs = new FileStream(path, FileMode.Create))
            using (var zip = new ZipArchive(fs, ZipArchiveMode.Create))
            {
                foreach (var (entry, data) in entries)
                {
                    var e = zip.CreateEntry(entry);
                    using (var s = e.Open()) s.Write(data, 0, data.Length);
                }
            }
            return path;
        }

        private static byte[] B(string s) => Encoding.UTF8.GetBytes(s);

        private static byte[] DllBytes() => File.ReadAllBytes(typeof(ModsFolderTests).Assembly.Location);

        [Fact]
        public void Scan_SeesEnabledDisabledAndLeftovers()
        {
            CopyDll(Path.Combine(_mods, "A"), "A");
            CopyDll(Path.Combine(_f.DisabledDir, "B"), "B");
            Directory.CreateDirectory(Path.Combine(_mods, ".C.modloader-new"));
            Directory.CreateDirectory(Path.Combine(_mods, ".D.modloader-old"));
            Directory.CreateDirectory(Path.Combine(_mods, "PlateUpModLoader"));

            var s = _f.Scan();
            Assert.Equal(new Dictionary<string, string> { ["A"] = "1.2.3" }, s.Enabled);
            Assert.Equal(new Dictionary<string, string> { ["B"] = "1.2.3" }, s.Disabled);
            Assert.Equal(new[] { "C" }, s.LeftoverNew);
            Assert.Equal(new[] { "D" }, s.LeftoverOld);
        }

        [Fact]
        public void InstallZip_KeepsThePlayersConfig()
        {
            var a = Path.Combine(_mods, "A");
            CopyDll(a, "A");
            File.WriteAllText(Path.Combine(a, "A.cfg"), "mine");
            File.WriteAllText(Path.Combine(a, "stale.txt"), "old");
            _f.InstallZip("A", MakeZip("a.zip", ("Mods/A/A.dll", DllBytes()), ("Mods/A/A.cfg", B("default"))));

            Assert.Equal("mine", File.ReadAllText(Path.Combine(a, "A.cfg")));
            Assert.False(File.Exists(Path.Combine(a, "stale.txt")));
        }

        [Fact]
        public void State_SavedAndReadBack()
        {
            Assert.Null(_f.ReadState());
            _f.WriteState("one");
            _f.WriteState("two");
            Assert.Equal("two", _f.ReadState());
            Assert.Equal(new[] { _f.StatePath }, Directory.GetFiles(_f.DataDir));
        }

        [Fact]
        public void Scan_ReadsLoaderVersion()
        {
            Assert.Null(_f.Scan().LoaderVersion);
            CopyDll(_f.LoaderDir, "PlateUpModLoader");
            Assert.Equal("1.2.3", _f.Scan().LoaderVersion);
        }

        [Fact]
        public void Scan_FolderWithoutDllIsZero()
        {
            Directory.CreateDirectory(Path.Combine(_mods, "A"));
            Assert.Equal("0.0.0", _f.Scan().Enabled["A"]);
        }

        [Fact]
        public void Scan_MissingFoldersDoNotThrow()
        {
            var s = new ModsFolder(Path.Combine(_root, "nope")).Scan();
            Assert.Empty(s.Enabled);
        }

        [Fact]
        public void InstallZip_FreshInstall()
        {
            var zip = MakeZip("a.zip", ("Mods/A/A.dll", DllBytes()), ("Mods/A/README.md", B("hi")), ("Mods/A/sub/x.txt", B("x")), ("Mods/A/sub/", new byte[0]));
            _f.InstallZip("A", zip);
            Assert.True(File.Exists(Path.Combine(_mods, "A", "A.dll")));
            Assert.Equal("hi", File.ReadAllText(Path.Combine(_mods, "A", "README.md")));
            Assert.Equal("x", File.ReadAllText(Path.Combine(_mods, "A", "sub", "x.txt")));
            Assert.False(Directory.Exists(Path.Combine(_mods, ".A.modloader-new")));
            Assert.False(Directory.Exists(Path.Combine(_mods, ".A.modloader-old")));
            Assert.Equal("1.2.3", _f.Scan().Enabled["A"]);
        }

        [Fact]
        public void InstallZip_AcceptsBackslashEntryNames()
        {
            var zip = MakeZip("a.zip", ("Mods\\A\\A.dll", DllBytes()));
            _f.InstallZip("A", zip);
            Assert.True(File.Exists(Path.Combine(_mods, "A", "A.dll")));
        }

        [Fact]
        public void InstallZip_ReplacesExisting()
        {
            CopyDll(Path.Combine(_mods, "A"), "A");
            File.WriteAllText(Path.Combine(_mods, "A", "stale.txt"), "old");
            _f.InstallZip("A", MakeZip("a.zip", ("Mods/A/A.dll", DllBytes()), ("Mods/A/new.txt", B("n"))));
            Assert.False(File.Exists(Path.Combine(_mods, "A", "stale.txt")));
            Assert.True(File.Exists(Path.Combine(_mods, "A", "new.txt")));
            Assert.False(Directory.Exists(Path.Combine(_mods, ".A.modloader-old")));
            Assert.False(Directory.Exists(Path.Combine(_mods, ".A.modloader-new")));
        }

        [Fact]
        public void InstallZip_RejectsEntriesOutsideModFolder()
        {
            CopyDll(Path.Combine(_mods, "A"), "A");
            var before = File.ReadAllBytes(Path.Combine(_mods, "A", "A.dll"));
            var zip = MakeZip("bad.zip", ("Mods/A/A.dll", DllBytes()), ("Mods/B/x.dll", B("x")), ("Mods/A/../../evil.dll", B("e")));
            Assert.Throws<InvalidDataException>(() => _f.InstallZip("A", zip));
            Assert.Equal(before, File.ReadAllBytes(Path.Combine(_mods, "A", "A.dll")));
            Assert.Single(Directory.GetFileSystemEntries(Path.Combine(_mods, "A")));
            Assert.False(Directory.Exists(Path.Combine(_mods, ".A.modloader-new")));
            Assert.False(File.Exists(Path.Combine(_root, "evil.dll")));
        }

        [Fact]
        public void InstallZip_RejectsDotDotInsideModFolder()
        {
            var zip = MakeZip("bad.zip", ("Mods/A/A.dll", DllBytes()), ("Mods/A/../A/y.txt", B("y")));
            Assert.Throws<InvalidDataException>(() => _f.InstallZip("A", zip));
            Assert.False(Directory.Exists(Path.Combine(_mods, "A")));
        }

        [Fact]
        public void InstallZip_RejectsZipWithoutDll()
        {
            var zip = MakeZip("nodll.zip", ("Mods/A/README.md", B("x")));
            Assert.Throws<InvalidDataException>(() => _f.InstallZip("A", zip));
            Assert.False(Directory.Exists(Path.Combine(_mods, "A")));
            Assert.False(Directory.Exists(Path.Combine(_mods, ".A.modloader-new")));
        }

        [Fact]
        public void InstallZip_LoaderReplacesFilesOnly()
        {
            var loader = _f.LoaderDir;
            Directory.CreateDirectory(Path.Combine(loader, "disabled", "X"));
            Directory.CreateDirectory(Path.Combine(loader, "data"));
            File.WriteAllText(Path.Combine(loader, "data", "state.json"), "{}");
            File.WriteAllText(Path.Combine(loader, "disabled", "X", "X.dll"), "x");
            File.WriteAllText(Path.Combine(loader, "PlateUpModLoader.dll"), "old");
            File.WriteAllText(Path.Combine(loader, "PlateUpModLoader.cfg"), "keep");

            var zip = MakeZip("l.zip", ("Mods/PlateUpModLoader/PlateUpModLoader.dll", DllBytes()), ("Mods/PlateUpModLoader/README.md", B("r")));
            _f.InstallZip("PlateUpModLoader", zip);

            Assert.Equal(DllBytes(), File.ReadAllBytes(Path.Combine(loader, "PlateUpModLoader.dll")));
            Assert.Equal("r", File.ReadAllText(Path.Combine(loader, "README.md")));
            Assert.Equal("{}", File.ReadAllText(Path.Combine(loader, "data", "state.json")));
            Assert.True(File.Exists(Path.Combine(loader, "disabled", "X", "X.dll")));
            Assert.Equal("keep", File.ReadAllText(Path.Combine(loader, "PlateUpModLoader.cfg")));
            Assert.Empty(Directory.GetFiles(loader, "*.new"));
            Assert.False(Directory.Exists(Path.Combine(_mods, ".PlateUpModLoader.modloader-new")));
        }

        [Fact]
        public void Recover_OldOnlyRestores()
        {
            var old = Path.Combine(_mods, ".A.modloader-old");
            CopyDll(old, "A");
            var log = _f.Recover();
            Assert.True(Directory.Exists(Path.Combine(_mods, "A")));
            Assert.False(Directory.Exists(old));
            Assert.Single(log);
        }

        [Fact]
        public void Recover_OldAndNewRestoresOldDeletesNew()
        {
            CopyDll(Path.Combine(_mods, ".A.modloader-old"), "A");
            Directory.CreateDirectory(Path.Combine(_mods, ".A.modloader-new"));
            _f.Recover();
            Assert.True(File.Exists(Path.Combine(_mods, "A", "A.dll")));
            Assert.False(Directory.Exists(Path.Combine(_mods, ".A.modloader-new")));
        }

        [Fact]
        public void Recover_NewOnlyDeleted()
        {
            Directory.CreateDirectory(Path.Combine(_mods, ".A.modloader-new"));
            _f.Recover();
            Assert.False(Directory.Exists(Path.Combine(_mods, ".A.modloader-new")));
            Assert.False(Directory.Exists(Path.Combine(_mods, "A")));
        }

        [Fact]
        public void Recover_BothWithTargetDeletesLeftovers()
        {
            CopyDll(Path.Combine(_mods, "A"), "A");
            Directory.CreateDirectory(Path.Combine(_mods, ".A.modloader-new"));
            Directory.CreateDirectory(Path.Combine(_mods, ".A.modloader-old"));
            var log = _f.Recover();
            Assert.True(Directory.Exists(Path.Combine(_mods, "A")));
            Assert.False(Directory.Exists(Path.Combine(_mods, ".A.modloader-new")));
            Assert.False(Directory.Exists(Path.Combine(_mods, ".A.modloader-old")));
            Assert.Equal(2, log.Count);
        }

        [Fact]
        public void Recover_DeletesLoaderNewFiles()
        {
            Directory.CreateDirectory(_f.LoaderDir);
            File.WriteAllText(Path.Combine(_f.LoaderDir, "PlateUpModLoader.dll.new"), "x");
            File.WriteAllText(Path.Combine(_f.LoaderDir, "PlateUpModLoader.dll"), "y");
            var log = _f.Recover();
            Assert.False(File.Exists(Path.Combine(_f.LoaderDir, "PlateUpModLoader.dll.new")));
            Assert.True(File.Exists(Path.Combine(_f.LoaderDir, "PlateUpModLoader.dll")));
            Assert.Single(log);
        }

        [Fact]
        public void Recover_LeavesOtherPeoplesDotFoldersAlone()
        {
            CopyDll(Path.Combine(_mods, "B"), "B");
            foreach (var n in new[] { ".A.old", ".A.new", ".B.old", ".B.new" })
                CopyDll(Path.Combine(_mods, n), "Backup");
            Assert.Empty(_f.Recover());
            Assert.False(Directory.Exists(Path.Combine(_mods, "A")));
            foreach (var n in new[] { ".A.old", ".A.new", ".B.old", ".B.new" })
                Assert.True(File.Exists(Path.Combine(_mods, n, "Backup.dll")), n);
        }

        [Fact]
        public void Recover_OddFolderNamesAreSkipped()
        {
            foreach (var n in new[] { ".modloader-new", "..modloader-old", "...modloader-new", "....modloader-old", "Plain" })
                Directory.CreateDirectory(Path.Combine(_mods, n));
            File.WriteAllText(Path.Combine(_root, "sentinel.txt"), "s");
            var log = _f.Recover();
            var s = _f.Scan();
            Assert.Empty(log);
            Assert.Empty(s.LeftoverNew);
            Assert.Empty(s.LeftoverOld);
            foreach (var n in new[] { ".modloader-new", "..modloader-old", "...modloader-new", "....modloader-old", "Plain" })
                Assert.True(Directory.Exists(Path.Combine(_mods, n)), n);
            Assert.True(Directory.Exists(_mods));
            Assert.True(File.Exists(Path.Combine(_root, "sentinel.txt")));
        }

        [Theory]
        [InlineData("Mods/A//x.dll")]
        [InlineData("Mods/A///srv/s/x.dll")]
        [InlineData("C:/x.dll")]
        [InlineData("Mods/A/x:ads")]
        [InlineData("/Mods/A/x.dll")]
        [InlineData("Mods/A/./x.dll")]
        [InlineData("Mods\\A\\\\x.dll")]
        public void InstallZip_RejectsPathTricks(string evil)
        {
            CopyDll(Path.Combine(_mods, "A"), "A");
            var before = File.ReadAllBytes(Path.Combine(_mods, "A", "A.dll"));
            var rootBefore = Directory.GetFileSystemEntries(_root).Length;
            var zip = MakeZip("evil.zip", ("Mods/A/A.dll", DllBytes()), (evil, B("e")));
            var rootWithZip = Directory.GetFileSystemEntries(_root).Length;

            Assert.Throws<InvalidDataException>(() => _f.InstallZip("A", zip));

            Assert.Equal(before, File.ReadAllBytes(Path.Combine(_mods, "A", "A.dll")));
            Assert.Single(Directory.GetFileSystemEntries(Path.Combine(_mods, "A")));
            Assert.Equal(new[] { "A" }, Directory.GetDirectories(_mods).Select(Path.GetFileName).ToArray());
            Assert.Equal(rootWithZip, Directory.GetFileSystemEntries(_root).Length);
            Assert.True(rootWithZip > rootBefore);
            Assert.False(File.Exists(Path.Combine(Path.GetPathRoot(_root), "x.dll")));
            Assert.False(File.Exists(Path.Combine(Path.GetPathRoot(_root), "evil.dll")));
        }

        [Fact]
        public void Remove_LoaderCaseVariantThrows()
        {
            Directory.CreateDirectory(_f.LoaderDir);
            Assert.Throws<InvalidOperationException>(() => _f.Remove("plateupmodloader"));
            Assert.True(Directory.Exists(_f.LoaderDir));
        }

        [Fact]
        public void Scan_LoaderCaseVariantIsNotListed()
        {
            Directory.CreateDirectory(Path.Combine(_mods, "plateupmodloader"));
            Assert.Empty(_f.Scan().Enabled);
        }

        [Fact]
        public void DisableEnable_RoundTrip()
        {
            CopyDll(Path.Combine(_mods, "A"), "A");
            _f.Disable("A");
            Assert.False(Directory.Exists(Path.Combine(_mods, "A")));
            Assert.True(Directory.Exists(Path.Combine(_f.DisabledDir, "A")));
            _f.Enable("A");
            Assert.True(Directory.Exists(Path.Combine(_mods, "A")));
            Assert.False(Directory.Exists(Path.Combine(_f.DisabledDir, "A")));
        }

        [Fact]
        public void Enable_TargetExistsThrows()
        {
            CopyDll(Path.Combine(_mods, "A"), "A");
            CopyDll(Path.Combine(_f.DisabledDir, "A"), "A");
            Assert.Throws<IOException>(() => _f.Enable("A"));
            Assert.Throws<IOException>(() => _f.Disable("A"));
        }

        [Fact]
        public void Remove_DeletesFoldersAndCache()
        {
            CopyDll(Path.Combine(_mods, "A"), "A");
            CopyDll(Path.Combine(_f.DisabledDir, "A"), "A");
            Directory.CreateDirectory(_f.CacheDir);
            File.WriteAllText(_f.CachePath("A", "0.1.0"), "z");
            File.WriteAllText(_f.CachePath("B", "0.1.0"), "z");
            _f.Remove("A");
            Assert.False(Directory.Exists(Path.Combine(_mods, "A")));
            Assert.False(Directory.Exists(Path.Combine(_f.DisabledDir, "A")));
            Assert.False(File.Exists(_f.CachePath("A", "0.1.0")));
            Assert.True(File.Exists(_f.CachePath("B", "0.1.0")));
        }

        [Fact]
        public void Remove_LoaderThrows()
        {
            Assert.Throws<InvalidOperationException>(() => _f.Remove("PlateUpModLoader"));
        }

        [Fact]
        public void TryLock_SecondFolderIsRefusedUntilTheFirstLetsGo()
        {
            var second = new ModsFolder(_mods);
            Assert.Null(_f.TryLock(out _));
            Assert.Null(_f.TryLock(out _)); // the host object may be recreated in the same game
            Assert.Equal("Another PlateUp! is running and manages the mods", second.TryLock(out _));
            _f.Unlock();
            Assert.Null(second.TryLock(out _));
            second.Unlock();
        }

        [Fact]
        public void TryLock_UnusableFolder_GivesAShortReasonAndTheCause()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_f.DataDir));
            File.WriteAllText(_f.DataDir, "a file where the folder should be");
            Assert.Equal("Can't write to the Mods folder; see Player.log", _f.TryLock(out var cause));
            Assert.NotNull(cause);
        }

        [Fact]
        public void LoadState_MissingIsFresh()
        {
            Assert.Empty(_f.LoadState(out var setAside).Held);
            Assert.False(setAside);
        }

        [Fact]
        public void LoadState_ReadsWhatWasWritten()
        {
            var s = new LoaderState(); s.Held["A"] = "0.2.0";
            _f.WriteState(s.ToJson());
            Assert.Equal("0.2.0", _f.LoadState(out var setAside).Held["A"]);
            Assert.False(setAside);
        }

        [Fact]
        public void LoadState_CorruptIsSetAside()
        {
            _f.WriteState("{");
            File.WriteAllText(_f.StatePath + ".bad", "older");
            Assert.Empty(_f.LoadState(out var setAside).Held);
            Assert.True(setAside);
            Assert.Equal("{", File.ReadAllText(_f.StatePath + ".bad"));
            Assert.False(File.Exists(_f.StatePath));
        }

        [Fact]
        public void LoadState_CorruptThatCannotBeSetAside_Throws()
        {
            _f.WriteState("{");
            Directory.CreateDirectory(_f.StatePath + ".bad"); // nothing can be moved over a folder
            var e = Assert.Throws<IOException>(() => _f.LoadState(out _));
            Assert.Equal("Can't set the corrupt state.json aside; see Player.log", e.Message);
            Assert.NotNull(e.InnerException);
            Assert.Equal("{", File.ReadAllText(_f.StatePath));
        }

        [Fact]
        public void LoadState_LockedFileThrows()
        {
            _f.WriteState("{}");
            using (new FileStream(_f.StatePath, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                var e = Assert.Throws<IOException>(() => _f.LoadState(out _));
                Assert.Equal("Can't read state.json; see Player.log", e.Message);
                Assert.NotNull(e.InnerException);
            }
            Assert.Equal("{}", File.ReadAllText(_f.StatePath));
        }

        [Fact]
        public void PruneCache_KeepsCurrentAndPrevious()
        {
            Directory.CreateDirectory(_f.CacheDir);
            foreach (var v in new[] { "0.1.0", "0.2.0", "0.3.0" }) File.WriteAllText(_f.CachePath("A", v), v);
            File.WriteAllText(_f.CachePath("AB", "0.1.0"), "other");
            _f.PruneCache("A", "0.3.0");
            Assert.Equal(new[] { "0.3.0", "0.2.0" }, _f.CachedVersions("A"));
            Assert.True(File.Exists(_f.CachePath("AB", "0.1.0")));
        }

        [Fact]
        public void CachedVersions_SortedDescendingNumerically()
        {
            Directory.CreateDirectory(_f.CacheDir);
            foreach (var v in new[] { "0.9.0", "0.10.0", "0.2.0" }) File.WriteAllText(_f.CachePath("A", v), v);
            Assert.Equal(new[] { "0.10.0", "0.9.0", "0.2.0" }, _f.CachedVersions("A"));
        }

        [Fact]
        public void VerifyDownload_BadShaDeletes()
        {
            Directory.CreateDirectory(_f.CacheDir);
            var part = Path.Combine(_f.CacheDir, "A-0.1.0.zip.part");
            File.WriteAllText(part, "hello");
            Assert.False(_f.VerifyDownload(part, 5, new string('0', 64), _f.CachePath("A", "0.1.0")));
            Assert.False(File.Exists(part));
            Assert.False(File.Exists(_f.CachePath("A", "0.1.0")));
        }

        [Fact]
        public void VerifyDownload_BadSizeDeletes()
        {
            Directory.CreateDirectory(_f.CacheDir);
            var part = Path.Combine(_f.CacheDir, "A-0.1.0.zip.part");
            File.WriteAllText(part, "hello");
            Assert.False(_f.VerifyDownload(part, 6, Sha256.OfFile(part), _f.CachePath("A", "0.1.0")));
            Assert.False(File.Exists(part));
        }

        [Fact]
        public void VerifyDownload_GoodRenames()
        {
            Directory.CreateDirectory(_f.CacheDir);
            var part = Path.Combine(_f.CacheDir, "A-0.1.0.zip.part");
            File.WriteAllText(part, "hello");
            var sha = Sha256.OfFile(part);
            Assert.Equal("2cf24dba5fb0a30e26e83b2ac5b9e29e1b161e5c1fa7425e73043362938b9824", sha);
            Assert.True(_f.VerifyDownload(part, 5, sha.ToUpperInvariant(), _f.CachePath("A", "0.1.0")));
            Assert.False(File.Exists(part));
            Assert.True(File.Exists(_f.CachePath("A", "0.1.0")));
        }
    }
}
