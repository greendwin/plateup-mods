using System;
using System.Collections.Generic;
using System.Linq;
using PlateUpModLoader.Core;
using Xunit;

namespace PlateUpModLoader.Tests
{
    public class PlannerTests
    {
        private const string L = "PlateUpModLoader";

        private static Manifest M(params (string id, string ver, string minLoader)[] mods)
        {
            var m = new Manifest { Schema = 1, Bundle = "b" };
            foreach (var (id, ver, min) in mods)
                m.Mods.Add(new ManifestEntry { Id = id, Name = id, Version = ver, MinLoader = min ?? "0.0.0", Description = "d" });
            return m;
        }

        private static DiskSnapshot Disk(Dictionary<string, string> enabled = null, Dictionary<string, string> disabled = null) =>
            new DiskSnapshot { Enabled = enabled ?? new Dictionary<string, string>(), Disabled = disabled ?? new Dictionary<string, string>() };

        private static Dictionary<string, string> D(params (string, string)[] p) => p.ToDictionary(x => x.Item1, x => x.Item2);
        private static ISet<string> Set(params string[] s) => new HashSet<string>(s);
        private static readonly ISet<string> None = new HashSet<string>();
        private static readonly IReadOnlyDictionary<string, string> NoErrors = new Dictionary<string, string>();
        private static List<string> Ids(List<ManifestEntry> l) => l.Select(e => e.Id).ToList();

        [Fact]
        public void AutoUpdates_UpdatesOlderEnabled() =>
            Assert.Equal(new[] { "A" }, Ids(Planner.AutoUpdates(M(("A", "0.2.0", null)), new LoaderState(), Disk(D(("A", "0.1.0"))), "0.1.0", None)));

        [Fact]
        public void AutoUpdates_NeverDowngrades() =>
            Assert.Empty(Planner.AutoUpdates(M(("A", "0.1.0", null)), new LoaderState(), Disk(D(("A", "0.2.0"))), "0.1.0", None));

        [Fact]
        public void AutoUpdates_SkipsDisabled() =>
            Assert.Empty(Planner.AutoUpdates(M(("A", "0.2.0", null)), new LoaderState(), Disk(disabled: D(("A", "0.1.0"))), "0.1.0", None));

        [Fact]
        public void AutoUpdates_SkipsHeldAtThatVersion()
        {
            var s = new LoaderState(); s.Held["A"] = "0.2.0";
            var disk = Disk(D(("A", "0.1.0")));
            Assert.Empty(Planner.AutoUpdates(M(("A", "0.2.0", null)), s, disk, "0.1.0", None));
            Assert.Equal(new[] { "A" }, Ids(Planner.AutoUpdates(M(("A", "0.3.0", null)), s, disk, "0.1.0", None)));
        }

        [Fact]
        public void AutoUpdates_LoaderIgnoresItsOwnMinLoader() // or it could never reach the version it needs
        {
            var disk = Disk(); disk.LoaderVersion = "0.1.0";
            Assert.Equal(new[] { L }, Ids(Planner.AutoUpdates(M((L, "0.2.0", "0.2.0")), new LoaderState(), disk, "0.1.0", None)));
        }

        [Fact]
        public void AutoUpdates_SkipsLoaderMissingFromItsFolder() // it would become a second copy next to the renamed folder
        {
            var m = M((L, "0.2.0", null));
            Assert.Empty(Planner.AutoUpdates(m, new LoaderState(), Disk(), "0.1.0", None));
            var row = Planner.Rows(m, Held(L, "0.2.0"), Disk(), Disk(), None, id => new List<string> { "0.0.1" }, "0.1.0", None, NoErrors).Single(r => r.Id == L);
            Assert.Empty(row.Commands);
        }

        [Fact]
        public void Rows_LoaderMissingFromItsFolder_SaysWhyItIsNotUpdated()
        {
            ModRow Row(string version, DiskSnapshot disk) => One(M((L, version, null)), new LoaderState(), disk, disk, L);
            var renamed = Disk();
            var normal = Disk(); normal.LoaderVersion = "0.1.0";
            Assert.Equal("Can't update: the loader's folder must be named PlateUpModLoader", Row("0.2.0", renamed).Error);
            Assert.Null(Row("0.1.0", renamed).Error); // nothing to update
            Assert.Null(Row("0.2.0", normal).Error);
        }

        [Fact]
        public void AutoUpdates_RespectsMinLoader() =>
            Assert.Empty(Planner.AutoUpdates(M(("A", "0.2.0", "0.2.0")), new LoaderState(), Disk(D(("A", "0.1.0"))), "0.1.0", None));

        [Fact]
        public void AutoUpdates_LoaderLast()
        {
            var m = M((L, "0.2.0", null), ("A", "0.2.0", null));
            var disk = Disk(D(("A", "0.1.0"))); disk.LoaderVersion = "0.1.0";
            Assert.Equal(new[] { "A", L }, Ids(Planner.AutoUpdates(m, new LoaderState(), disk, "0.1.0", None)));
        }

        [Fact]
        public void Planner_AutoUpdates_SkipsBusyIds()
        {
            var m = M(("A", "0.2.0", null), ("B", "0.2.0", null));
            var r = Planner.AutoUpdates(m, new LoaderState(), Disk(D(("A", "0.1.0"), ("B", "0.1.0"))), "0.1.0", Set("A"));
            Assert.Equal(new[] { "B" }, Ids(r));
        }

        [Fact]
        public void Offers_NotOnDisk()
        {
            var m = M(("A", "0.1.0", null));
            Assert.Equal(new[] { "A" }, Ids(Planner.Offers(m, new LoaderState(), Disk(), "0.1.0")));
            Assert.Empty(Planner.Offers(m, new LoaderState(), Disk(disabled: D(("A", "0.1.0"))), "0.1.0"));
        }

        [Fact]
        public void Offers_NeverOffersLoaderOrUnmetMinLoader()
        {
            var m = M((L, "0.2.0", null), ("A", "0.1.0", "0.5.0"));
            Assert.Empty(Planner.Offers(m, new LoaderState(), Disk(), "0.1.0"));
        }

        [Fact]
        public void Offers_DismissedUntilHigher()
        {
            var s = new LoaderState(); s.Dismissed["A"] = "0.1.0";
            Assert.Empty(Planner.Offers(M(("A", "0.1.0", null)), s, Disk(), "0.1.0"));
            Assert.Equal(new[] { "A" }, Ids(Planner.Offers(M(("A", "0.1.1", null)), s, Disk(), "0.1.0")));
        }

        [Fact]
        public void ClearStaleHolds_ClearsOnHigher()
        {
            var s = new LoaderState(); s.Held["A"] = "0.2.0"; s.Held["B"] = "0.2.0";
            Planner.ClearStaleHolds(M(("A", "0.3.0", null), ("B", "0.2.0", null)), s);
            Assert.False(s.Held.ContainsKey("A"));
            Assert.True(s.Held.ContainsKey("B"));
        }

        [Fact]
        public void RestartPending_VersionChange() =>
            Assert.True(Planner.RestartPending(Disk(D(("A", "0.1.0"))), Disk(D(("A", "0.2.0")))));

        [Fact]
        public void RestartPending_Disabled() =>
            Assert.True(Planner.RestartPending(Disk(D(("A", "0.1.0"))), Disk(disabled: D(("A", "0.1.0")))));

        [Fact]
        public void RestartPending_LoaderStaged()
        {
            var start = Disk(); start.LoaderVersion = "0.1.0";
            var now = Disk(); now.LoaderVersion = "0.2.0";
            Assert.True(Planner.RestartPending(start, now));
        }

        [Fact]
        public void RestartPending_SameIsFalse() =>
            Assert.False(Planner.RestartPending(Disk(D(("A", "0.1.0"))), Disk(D(("A", "0.1.0")), D(("B", "1.0.0")))));

        private static readonly Func<string, List<string>> NoCache = id => new List<string>();

        [Fact]
        public void Rows_StatusesAndCommands()
        {
            var m = M(("Ena", "0.1.0", null), ("Restart", "0.2.0", null), ("Dis", "0.1.0", null), ("DisSince", "0.1.0", null),
                ("New", "0.1.0", null), ("Fail", "0.1.0", null), ("Gone", "0.1.0", null), ("Dism", "0.1.0", null));
            var s = new LoaderState(); s.Dismissed["Dism"] = "0.1.0";
            var start = Disk(D(("Ena", "0.1.0"), ("Restart", "0.1.0"), ("DisSince", "0.1.0"), ("Fail", "0.1.0")), D(("Dis", "0.1.0")));
            var now = Disk(D(("Ena", "0.1.0"), ("Restart", "0.2.0"), ("Fail", "0.1.0")), D(("Dis", "0.1.0"), ("DisSince", "0.1.0")));
            start.LoaderVersion = now.LoaderVersion = "0.1.0";
            Func<string, List<string>> cache = id => id == "Ena" ? new List<string> { "0.0.9" } : id == L ? new List<string> { "0.0.1" } : new List<string>();

            var rows = Planner.Rows(m, s, start, now, Set("Fail"), cache, "0.1.0", None, NoErrors);
            Assert.Equal(new[] { L, "Dis", "DisSince", "Ena", "Fail", "Gone", "New", "Restart", "Dism" }, rows.Select(r => r.Id).ToArray());
            ModRow R(string id) => rows.Single(r => r.Id == id);

            Assert.Equal(ModStatus.Enabled, R("Ena").Status);
            Assert.Equal(new[] { ModCommand.Disable, ModCommand.Remove, ModCommand.RollBack }, R("Ena").Commands);
            Assert.Equal(ModStatus.RestartToApply, R("Restart").Status);
            Assert.Equal(new[] { ModCommand.Disable, ModCommand.Remove }, R("Restart").Commands);
            Assert.Equal("0.2.0", R("Restart").InstalledVersion);
            Assert.Equal(ModStatus.Disabled, R("Dis").Status);
            Assert.Equal(new[] { ModCommand.Enable, ModCommand.Remove }, R("Dis").Commands);
            Assert.Equal(ModStatus.RestartToApply, R("DisSince").Status);
            Assert.Equal(new[] { ModCommand.Enable, ModCommand.Remove }, R("DisSince").Commands);
            Assert.Equal(ModStatus.New, R("New").Status);
            Assert.Equal(new[] { ModCommand.Install, ModCommand.Dismiss }, R("New").Commands);
            Assert.Null(R("New").InstalledVersion);
            Assert.Equal(ModStatus.New, R("Gone").Status);
            Assert.Equal(ModStatus.NotInstalled, R("Dism").Status);
            Assert.Equal(new[] { ModCommand.Install }, R("Dism").Commands);
            Assert.Equal("0.1.0", R("Dism").AvailableVersion);
            Assert.Equal(ModStatus.Failed, R("Fail").Status);
            Assert.Equal(new[] { ModCommand.Disable, ModCommand.Remove }, R("Fail").Commands);
            Assert.Equal(ModStatus.Enabled, R(L).Status);
            Assert.Equal(new[] { ModCommand.RollBack }, R(L).Commands);
            Assert.Equal("0.1.0", R(L).InstalledVersion);
        }

        [Fact]
        public void Rows_DismissedModThatNeedsANewerLoader_IsNotListed()
        {
            var s = new LoaderState(); s.Dismissed["A"] = "0.1.0";
            var rows = Planner.Rows(M(("A", "0.1.0", "0.2.0")), s, Disk(), Disk(), None, NoCache, "0.1.0", None, NoErrors);
            Assert.Equal(new[] { L }, rows.Select(r => r.Id).ToArray());
        }

        [Fact]
        public void Rows_AvailableVersionAndBusyAndError()
        {
            var m = M(("A", "0.2.0", null), (L, "0.1.0", null));
            var now = Disk(D(("A", "0.1.0")));
            var errors = new Dictionary<string, string> { ["A"] = "boom" };
            var rows = Planner.Rows(m, new LoaderState(), now, now, None, NoCache, "0.1.0", Set("A"), errors);
            var a = rows.Single(r => r.Id == "A");
            Assert.Equal("0.2.0", a.AvailableVersion);
            Assert.True(a.Busy);
            Assert.Equal("boom", a.Error);
            Assert.Null(rows.Single(r => r.Id == L).AvailableVersion);
            Assert.Empty(rows.Single(r => r.Id == L).Commands);
        }

        [Fact]
        public void Rows_NotManagedListed()
        {
            var now = Disk(D(("Foo", "1.0.0")));
            var rows = Planner.Rows(M(("A", "0.1.0", null)), new LoaderState(), now, now, None, NoCache, "0.1.0", None, NoErrors);
            var foo = rows.Single(r => r.Id == "Foo");
            Assert.Equal(ModStatus.NotManaged, foo.Status);
            Assert.Empty(foo.Commands);
        }

        [Fact]
        public void Rows_ReadOnlyHasNoCommands()
        {
            var m = M(("Ena", "0.1.0", null), ("Dis", "0.1.0", null), ("New", "0.1.0", null));
            var now = Disk(D(("Ena", "0.1.0")), D(("Dis", "0.1.0")));
            var rows = Planner.Rows(m, new LoaderState(), now, now, None, id => new List<string> { "0.0.1" }, "0.1.0", None, NoErrors, readOnly: true);
            Assert.Equal(new[] { L, "Dis", "Ena", "New" }, rows.Select(r => r.Id).ToArray());
            Assert.All(rows, r => Assert.Empty(r.Commands));
        }

        [Fact]
        public void Rows_NullManifest()
        {
            var now = Disk(D(("Foo", "1.0.0")), D(("Bar", "1.0.0")));
            var rows = Planner.Rows(null, new LoaderState(), now, now, None, NoCache, "0.1.0", None, NoErrors);
            Assert.Equal(new[] { L, "Bar", "Foo" }, rows.Select(r => r.Id).ToArray());
            Assert.Equal("PlateUp Mod Loader", rows[0].Name);
            Assert.All(rows.Skip(1), r => { Assert.Equal(ModStatus.NotManaged, r.Status); Assert.Empty(r.Commands); });
        }

        private static ModRow One(Manifest m, LoaderState s, DiskSnapshot start, DiskSnapshot now, string id, ISet<string> failed = null, Func<string, List<string>> cache = null) =>
            Planner.Rows(m, s, start, now, failed ?? None, cache ?? NoCache, "0.1.0", None, NoErrors).Single(r => r.Id == id);

        [Fact]
        public void Rows_NewRowCarriesOfferedVersion() =>
            Assert.Equal("0.3.0", One(M(("A", "0.3.0", null)), new LoaderState(), Disk(), Disk(), "A").AvailableVersion);

        [Fact]
        public void Rows_InstalledSinceStart_RestartToApplyWithEnabledCommands()
        {
            var r = One(M(("A", "0.1.0", null)), new LoaderState(), Disk(), Disk(D(("A", "0.1.0"))), "A");
            Assert.Equal(ModStatus.RestartToApply, r.Status);
            Assert.Equal(new[] { ModCommand.Disable, ModCommand.Remove }, r.Commands);
        }

        [Fact]
        public void Rows_ReEnabledSameSession_IsEnabled()
        {
            var start = Disk(D(("A", "0.1.0")));
            Assert.Equal(ModStatus.Enabled, One(M(("A", "0.1.0", null)), new LoaderState(), start, Disk(D(("A", "0.1.0"))), "A").Status);
            Assert.False(Planner.RestartPending(start, Disk(D(("A", "0.1.0")))));
        }

        [Fact]
        public void Rows_FailedWithChangedVersion_IsRestartToApply() =>
            Assert.Equal(ModStatus.RestartToApply,
                One(M(("A", "0.2.0", null)), new LoaderState(), Disk(D(("A", "0.1.0"))), Disk(D(("A", "0.2.0"))), "A", Set("A")).Status);

        [Fact]
        public void Rows_RollBackAbsentWhenOnlyNewerCached()
        {
            var now = Disk(D(("A", "0.2.0")));
            var r = One(M(("A", "0.2.0", null)), new LoaderState(), now, now, "A", null, id => new List<string> { "0.2.0", "0.3.0" });
            Assert.DoesNotContain(ModCommand.RollBack, r.Commands);
        }

        [Fact]
        public void Rows_LoaderNamedFolderOnDisk_NoDuplicate()
        {
            var now = Disk(D(("plateupmodloader", "0.1.0")));
            var rows = Planner.Rows(null, new LoaderState(), now, now, None, NoCache, "0.1.0", None, NoErrors);
            Assert.Single(rows);
        }

        private static LoaderState Held(string id, string version)
        {
            var s = new LoaderState(); s.Held[id] = version;
            return s;
        }

        [Fact]
        public void Rows_HeldRowOffersUpdate()
        {
            var m = M(("A", "0.2.0", null));
            var now = Disk(D(("A", "0.1.0")));
            Assert.Equal(new[] { ModCommand.Update, ModCommand.Disable, ModCommand.Remove }, One(m, Held("A", "0.2.0"), now, now, "A").Commands);
            Assert.Empty(Planner.AutoUpdates(m, Held("A", "0.2.0"), now, "0.1.0", None));
        }

        [Fact]
        public void Rows_NoUpdateWhenNotHeldOrDisabledOrUnmetMinLoader()
        {
            var now = Disk(D(("A", "0.1.0")));
            var disabled = Disk(disabled: D(("A", "0.1.0")));
            Assert.DoesNotContain(ModCommand.Update, One(M(("A", "0.2.0", null)), new LoaderState(), now, now, "A").Commands);
            Assert.DoesNotContain(ModCommand.Update, One(M(("A", "0.2.0", null)), Held("A", "0.2.0"), disabled, disabled, "A").Commands);
            Assert.DoesNotContain(ModCommand.Update, One(M(("A", "0.2.0", "0.5.0")), Held("A", "0.2.0"), now, now, "A").Commands);
        }

        [Fact]
        public void Rows_HeldLoaderOffersUpdate()
        {
            var now = Disk(); now.LoaderVersion = "0.1.0";
            Assert.Equal(new[] { ModCommand.Update }, One(M((L, "0.2.0", "0.2.0")), Held(L, "0.2.0"), now, now, L).Commands);
        }

        [Fact]
        public void HeldAndDismissed_AreIndependent()
        {
            var s = new LoaderState(); s.Held["A"] = "0.2.0"; s.Dismissed["A"] = "0.2.0";
            var m = M(("A", "0.2.0", null));
            Assert.Empty(Planner.Offers(m, s, Disk(), "0.1.0"));
            Assert.Empty(Planner.AutoUpdates(m, s, Disk(D(("A", "0.1.0"))), "0.1.0", None));
            s.Held.Clear();
            Assert.Single(Planner.AutoUpdates(m, s, Disk(D(("A", "0.1.0"))), "0.1.0", None));
            s.Dismissed.Clear(); s.Held["A"] = "0.2.0";
            Assert.Single(Planner.Offers(m, s, Disk(), "0.1.0"));
        }

        [Fact]
        public void RestartPending_NewlyEnabledAndRemoved()
        {
            Assert.True(Planner.RestartPending(Disk(), Disk(D(("A", "0.1.0")))));
            Assert.True(Planner.RestartPending(Disk(D(("A", "0.1.0"))), Disk()));
        }

        [Fact]
        public void AutoUpdates_LoaderAlreadyStagedOnDisk_NotReplanned()
        {
            var disk = Disk(); disk.LoaderVersion = "0.2.0";
            Assert.Empty(Planner.AutoUpdates(M((L, "0.2.0", null)), new LoaderState(), disk, "0.1.0", None));
            disk.LoaderVersion = "0.1.5";
            Assert.Single(Planner.AutoUpdates(M((L, "0.2.0", null)), new LoaderState(), disk, "0.1.0", None));
        }

        [Fact]
        public void Rows_LoaderStagedSelfUpdate_ShowsRestartToApply()
        {
            var now = Disk(); now.LoaderVersion = "0.2.0";
            var r = One(M((L, "0.2.0", null)), new LoaderState(), Disk(), now, L);
            Assert.Equal(ModStatus.RestartToApply, r.Status);
            Assert.Equal("0.1.0", r.InstalledVersion);
            now.LoaderVersion = "0.1.0";
            Assert.Equal(ModStatus.Enabled, One(M((L, "0.1.0", null)), new LoaderState(), Disk(), now, L).Status);
        }
    }
}
