using System;
using System.IO;
using PlateUpModLoader.Core;
using Xunit;

namespace PlateUpModLoader.Tests
{
    public sealed class FolderOpeningTests : IDisposable
    {
        private const string OtherGame = "Another PlateUp! is running and manages the mods";
        private const string Unreadable = "Can't read state.json; see Player.log";

        private readonly string _root = Path.Combine(Path.GetTempPath(), "pumlt-" + Guid.NewGuid().ToString("N"));
        private readonly ModsFolder _f;
        private readonly ModsFolder _other;
        private int _recovered;

        public FolderOpeningTests()
        {
            Directory.CreateDirectory(_root);
            _f = new ModsFolder(_root);
            _other = new ModsFolder(_root);
        }

        public void Dispose()
        {
            _f.Unlock();
            _other.Unlock();
            try { Directory.Delete(_root, true); } catch { }
        }

        private FolderOpening Open(string lastReason = null) => FolderOpening.Open(_f, () => _recovered++, lastReason);

        private void SaveHeld(string version)
        {
            var s = new LoaderState();
            s.Held["A"] = version;
            _f.WriteState(s.ToJson());
        }

        private FileStream HoldState() => new FileStream(_f.StatePath, FileMode.Open, FileAccess.Read, FileShare.None);

        [Fact]
        public void FreeFolder_IsManagedAndRecovered()
        {
            SaveHeld("0.2.0");
            var o = Open();
            Assert.Null(o.ReadOnlyReason);
            Assert.Equal("0.2.0", o.State.Held["A"]);
            Assert.Equal(1, _recovered);
            Assert.Empty(o.Log);
            Assert.Equal(OtherGame, _other.TryLock(out _));
        }

        [Fact]
        public void OtherGamesFolder_ShowsItsStateButChangesNothing()
        {
            SaveHeld("0.2.0");
            Assert.Null(_other.TryLock(out _));
            var o = Open();
            Assert.Equal(OtherGame, o.ReadOnlyReason);
            Assert.Equal("0.2.0", o.State.Held["A"]);
            Assert.Equal(0, _recovered);
            Assert.Equal(new[] { "Read-only: " + OtherGame }, o.Log);
        }

        [Fact]
        public void OtherGamesCorruptState_IsLeftAlone()
        {
            _f.WriteState("{");
            Assert.Null(_other.TryLock(out _));
            Assert.Equal(OtherGame, Open().ReadOnlyReason);
            Assert.Equal("{", File.ReadAllText(_f.StatePath));
            Assert.False(File.Exists(_f.StatePath + ".bad"));
        }

        [Fact]
        public void OtherGamesUnreadableState_KeepsThatGameAsTheReason()
        {
            SaveHeld("0.2.0");
            Assert.Null(_other.TryLock(out _));
            using (HoldState())
            {
                var o = Open();
                Assert.Equal(OtherGame, o.ReadOnlyReason);
                Assert.Null(o.State);
            }
        }

        [Fact]
        public void OtherGameCloses_TheNextOpenManagesAndReadsAnew()
        {
            SaveHeld("0.2.0");
            Assert.Null(_other.TryLock(out _));
            var first = Open();
            SaveHeld("0.3.0"); // the other game saved something before it closed
            _other.Unlock();
            var o = Open(first.ReadOnlyReason);
            Assert.Null(o.ReadOnlyReason);
            Assert.Equal("0.3.0", o.State.Held["A"]);
            Assert.Equal(1, _recovered);
            Assert.Equal(new[] { "The mods can be managed now" }, o.Log);
        }

        [Fact]
        public void LockedState_IsReadOnlyUntilItIsFreed()
        {
            SaveHeld("0.2.0");
            FolderOpening o;
            using (HoldState())
            {
                o = Open();
                Assert.Equal(Unreadable, o.ReadOnlyReason);
                Assert.Null(o.State);
                Assert.StartsWith("Read-only: " + Unreadable + " (", Assert.Single(o.Log));

                Assert.Empty(Open(o.ReadOnlyReason).Log); // the same reason isn't told every hour
            }
            o = Open(o.ReadOnlyReason);
            Assert.Null(o.ReadOnlyReason);
            Assert.Equal("0.2.0", o.State.Held["A"]);
            Assert.Equal(new[] { "The mods can be managed now" }, o.Log);
        }

        [Fact]
        public void CorruptState_IsSetAsideAndTheModsAreManaged()
        {
            _f.WriteState("{");
            var o = Open();
            Assert.Null(o.ReadOnlyReason);
            Assert.Empty(o.State.Held);
            Assert.True(File.Exists(_f.StatePath + ".bad"));
            Assert.Equal(new[] { "The saved state was corrupt: kept as state.json.bad, starting afresh" }, o.Log);
        }

        [Fact]
        public void UnusableFolder_IsReadOnlyWithTheCauseInTheLog()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_f.DataDir));
            File.WriteAllText(_f.DataDir, "a file where the folder should be");
            var o = Open();
            Assert.Equal("Can't write to the Mods folder; see Player.log", o.ReadOnlyReason);
            Assert.StartsWith("Read-only: " + o.ReadOnlyReason + " (", Assert.Single(o.Log));
            Assert.Equal(0, _recovered);
        }
    }
}
