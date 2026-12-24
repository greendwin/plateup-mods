# PlateUp Mod Loader Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** `make release` publishes every mod plus `manifest.json` to GitHub Releases, and an in-game `PlateUpModLoader` mod keeps the player's mods updated, offers new ones, and can disable, enable, remove or roll back each one. Changes apply on the next launch.

**Architecture:** A Git Bash release script (jq + gh) builds the manifest and reuses the previous release's assets for unchanged DLLs. The loader has a pure, unit-tested core in `modloader/PlateUpModLoader/Core/` (no Unity): version math, manifest/state JSON, a `ModsFolder` that does every disk operation (tested against temp folders), and a `Planner` that turns manifest + state + disk into actions and window rows. A thin Unity shell on top runs a host `MonoBehaviour` (UnityWebRequest, hourly checks, one background worker), an IMGUI window, and a pause-menu button swapped in by reflection.

**Tech Stack:** C# netstandard2.1 against PlateUp's `Managed` DLLs (Newtonsoft.Json 13, System.IO.Compression, UnityWebRequest), the built-in `KitchenMods` loader, Unity IMGUI, xunit on net8.0, GNU make, Git Bash + `jq` + `gh`.

**Spec:** `docs/superpowers/specs/2026-12-16-mod-loader-design.md`

## Global Constraints

- Folder `modloader/`, project `PlateUpModLoader`, namespace `PlateUpModLoader`, display name `PlateUp Mod Loader`, log prefix `[PlateUp Mod Loader]`, version `0.1.0` in `modloader/version.txt`.
- Repo `greendwin/plateup-mods`. Default manifest URL `https://github.com/greendwin/plateup-mods/releases/latest/download/manifest.json`.
- Release tags `bundle-YYYY.MM.DD`, then `bundle-YYYY.MM.DD.2`, `.3`, … Pre-release with `DRAFT=1`.
- Manifest `schema` is `1`. Entry fields: `id, name, version, description, url, sha256, size, dllSha256, minLoader`.
- Disk layout, swap protocol, recovery rules, cache policy, offer/auto-update/held/dismissed rules: exactly as in the spec's "How it works". Each task below quotes the parts it implements.
- Network timeout 30 s. Check interval 1 hour. No checks while `GameInfo.CurrentScene == SceneType.Kitchen && !GameInfo.IsPreparationTime`.
- Hotkey F7. Pause-menu button: `Mod Loader`, plus a coloured star (see the spec).
- Built-in `KitchenMods` only. No Harmony, no KitchenLib, no bundled DLLs. `Core/` files reference no `UnityEngine`/game types (Newtonsoft.Json is allowed).
- Mirror `blueshop/` for the csproj, Makefile, `local.mk.example`, tests project, README and CHANGELOG layout.
- Never publish a release (`gh release create`) without the user's explicit go-ahead in the conversation.

## Review Focus

- **Two game instances, or two checks overlapping** (a manual "Check now" during the hourly check) → only one check runs at a time, and a second install of the same id waits behind the first on the single worker. Test: `Planner_AutoUpdates_SkipsBusyIds` (Task 7).
- **The manifest lists an id with path characters** (`../x`, `a\b`, `.hidden`) → the entry is rejected at parse time and nothing outside `Mods\` is touched. Test: `Manifest_RejectsUnsafeIds` (Task 5).
- **A zip whose entries aren't under `Mods/<id>/`, or that tries `..` traversal** → install fails with an error, and `Mods\<id>` stays as it was. Test: `InstallZip_RejectsEntriesOutsideModFolder` (Task 6).
- **Local dev build newer than the manifest** (`make deploy` 0.2.0 vs released 0.1.0) → never downgraded. Test: `Planner_AutoUpdates_NeverDowngrades` (Task 7).
- **A cached `manifestJson` that is corrupt or from an older schema** → treated as no manifest: no offers, no updates, no exception. Test: `State_CorruptManifestJsonIsIgnored` (Task 5).

---

## Slice 1 — Release

### Task 1: Reproducible builds and `about.txt`

**Files:**
- Create: `Directory.Build.props` (repo root)
- Create: `blueshop/about.txt`, `keepgarage/about.txt`, `moremoney/about.txt`, `nomess/about.txt`, `norush/about.txt`

**Interfaces:**
- Produces: `about.txt` format, one `key = value` per line, keys `id`, `name`, `description`. For example:
  ```
  id = PlateUpBlueShop
  name = PlateUp Blue Shop
  description = Ping a blueprint card to pick any basic blueprint from a list
  ```
  Descriptions are copied verbatim from the root README table. Ids: `PlateUpBlueShop`, `PlateUpKeepGarage`, `PlateUpMoreMoney`, `PlateUpNoMess`, `PlateUpNoRush`.

- [ ] **Step 1: Check that a fresh build of one mod is byte-identical across checkout paths.** Build `norush` with `make -C norush clean build` in this checkout and in a second checkout (`git worktree add <scratch>/wt HEAD`, then copy `norush/local.mk` there). Compare `sha256sum .../PlateUpNoRush/bin/Release/netstandard2.1/PlateUpNoRush.dll`. Expected today: the hashes **differ** (the PDB path is embedded).
- [ ] **Step 2: Add `Directory.Build.props`** with `<Deterministic>true</Deterministic>` and `<PathMap>$(MSBuildThisFileDirectory)=/_/</PathMap>`, and commit it so the worktree gets it too (`git -C <scratch>/wt checkout <new commit>`).
- [ ] **Step 3: Repeat step 1.** Expected: the hashes are **equal**. Then remove the worktree. Also check that `make -C <each mod> test` still passes.
- [ ] **Step 4: Add the five `about.txt` files.**
- [ ] **Step 5: Commit** `build: reproducible DLLs and about.txt for release metadata`.

### Task 2: `tools/release.sh` builds the manifest (dry run) with fixture tests

**Files:**
- Create: `tools/release.sh`, `tools/test-release.sh`, `tools/fixtures/` (fixture manifests)
- Create: `Makefile` (repo root) with targets `release` (`bash tools/release.sh $(if $(DRAFT),--draft)`), `release-dry` (`bash tools/release.sh --dry-run`), `release-test` (`bash tools/test-release.sh`)

**Interfaces:**
- Produces: `tools/release.sh` has a pure step callable on its own:
  `bash tools/release.sh --merge <prev-manifest.json|-> <current.tsv> <tag> <bundle>` prints the new manifest to stdout, or exits 2 with the error on stderr.
  `current.tsv` holds one mod per line: `id\tname\tversion\tdescription\tzipPath\tzipSha256\tzipSize\tdllSha256`. `-` means there is no previous manifest.
  New upload URL: `https://github.com/greendwin/plateup-mods/releases/download/<tag>/<id>-<version>.zip`.
  `minLoader` is `0.1.0` for every entry (constant at the top of the script).
- Produces: `dist/release/` after `--dry-run`, holding `manifest.json`, the zips that need uploading, and `upload.txt` listing them.

- [ ] **Step 1: Write `tools/test-release.sh`**, which runs `--merge` on fixtures and compares the output with `jq -S`:
  - `no_previous`: prev `-`, 2 mods → both get new URLs with `<tag>`, `schema: 1`, `bundle` set.
  - `unchanged_reused`: prev has `A 0.1.0 dll=aaa url=U1` and current has `A 0.1.0 dll=aaa` → the entry keeps `url: U1` and the previous `sha256`/`size`, and A is not in the upload list.
  - `bumped_uploaded`: prev `A 0.1.0 dll=aaa`, current `A 0.1.1 dll=bbb` → new URL.
  - `changed_not_bumped`: prev `A 0.1.0 dll=aaa`, current `A 0.1.0 dll=bbb` → exit 2, and stderr contains `A: DLL changed but version.txt is still 0.1.0; bump it`.
  - `quote_in_description`: a description containing `"` and `\` → valid JSON that round-trips.
  - `mod_removed_from_repo`: prev has `B`, current doesn't → B isn't in the new manifest.
- [ ] **Step 2: Run** `make release-test`. Expected: FAIL (the script is missing).
- [ ] **Step 3: Implement `release.sh`:** prerequisites (`command -v jq gh`, or print `winget install GitHub.cli jqlang.jq` and exit 1; `--merge` and `--dry-run` need only `jq`, and a dry run without `gh` warns and uses no previous manifest), a `--merge` step written with `jq`, and `--dry-run`. The dry run discovers every `*/about.txt`, runs `make -C <dir> test` when the dir has a `*.Tests` folder, runs `make -C <dir> build`, takes the zip `<dir>/dist/<id>-<version>.zip` and the DLL `<dir>/<id>/bin/Release/netstandard2.1/<id>.dll`, fetches the previous manifest with `gh release download --repo greendwin/plateup-mods --pattern manifest.json --output -` (an empty prev on failure), and writes `dist/release/`.
- [ ] **Step 4: Run** `make release-test` (PASS) and `make release-dry` (it writes `dist/release/manifest.json` with five mods, each pointing at a new upload, since there is no previous release yet).
- [ ] **Step 5: Commit** `feat(release): manifest builder with version-bump guard`.

### Task 3: Publishing

**Files:**
- Modify: `tools/release.sh` (the publish path), `README.md` (a new "Release" section above "License")

**Interfaces:**
- Consumes: `--dry-run` output from Task 2.

- [ ] **Step 1: Implement the publish path.** Refuse a dirty tree (`git status --porcelain`) and a HEAD not on origin (`git branch -r --contains HEAD` is empty). Pick the tag: today's `bundle-YYYY.MM.DD`, else the first free `.N` (`gh release view <tag>` exits non-zero when it's free). Run `gh release create <tag> --target $(git rev-parse HEAD) --title <tag> --notes <generated: one line per mod "name version (new|updated|unchanged)"> [--prerelease] <upload files> dist/release/manifest.json`. Without `--draft`, add `--latest`. Before running `gh release create`, print the tag, the upload list and the notes, and ask `Publish? [y/N]`.
- [ ] **Step 2: Document `make release` / `DRAFT=1` / `release-dry`** and the prerequisites in the README.
- [ ] **Step 3: Verify the guards without publishing.** With a dirty tree, `make release` refuses. `make release-dry` still works.
- [ ] **Step 4: Commit** `feat(release): publish bundles with gh`.
- [ ] **Step 5: Hand over to the user.** Ask them to install `gh` and `jq`, run `gh auth login`, then `make release DRAFT=1`, and confirm that the pre-release has five zips and `manifest.json`. **Don't run it yourself.** Ask whether to promote it with a normal `make release` now or later.

## Slice 2 — Loader core (pure, unit-tested)

### Task 4: Scaffold `modloader/` plus `ModVersion`, `LoaderConfig`, `Badge`

**Files:**
- Create: `modloader/version.txt` (`0.1.0`), `modloader/local.mk.example`, `modloader/Makefile`, `modloader/.gitignore`, `modloader/PlateUpModLoader/PlateUpModLoader.csproj`, `modloader/PlateUpModLoader/Mod.cs`. These are copies of the `blueshop` files with `BlueShop` / `Blue Shop` renamed. Add references to `Newtonsoft.Json.dll`, `System.IO.Compression.dll`, `UnityEngine.UnityWebRequestModule.dll`, `UnityEngine.InputLegacyModule.dll` and `Unity.InputSystem.dll`, all from `Managed`.
- Create: `modloader/PlateUpModLoader/Core/ModVersion.cs`, `Core/LoaderConfig.cs`, `Core/Badge.cs`
- Create: `modloader/PlateUpModLoader.Tests/PlateUpModLoader.Tests.csproj`, which links every `../PlateUpModLoader/Core/*.cs` with a glob and adds NuGet `Newtonsoft.Json` 13.0.3 plus `<Version>1.2.3</Version>`. Task 6 copies the test assembly as a mod DLL with a known version. Also create `ModVersionTests.cs`, `LoaderConfigTests.cs` and `BadgeTests.cs`.

**Interfaces:**
- Produces (namespace `PlateUpModLoader.Core`):
  - `public static class ModVersion`
    - `public static bool TryParse(string s, out System.Version v)`: accepts exactly `major.minor.patch` with non-negative ints.
    - `public static int Compare(string a, string b)`: unparsable values sort lowest, equal to `0.0.0`.
    - `public static string FromAssembly(System.Version v)`: `v.Major.v.Minor.v.Build`, with a missing Build counted as 0. Null gives `"0.0.0"`.
  - `public sealed class LoaderConfig { public const string FileName = "PlateUpModLoader.cfg"; public const string DefaultManifestUrl = "https://github.com/greendwin/plateup-mods/releases/latest/download/manifest.json"; public string ManifestUrl; public static LoaderConfig Parse(string text); }`. Parsing is case-insensitive on the key, ignores `#` lines, and a null or empty value gives the default.
  - `public static class Badge { public static string Label(int newCount, bool restartPending); }`

- [ ] **Step 1: Scaffold.** `make -C modloader build` produces `dist/PlateUpModLoader-0.1.0.zip`. `Mod.cs` logs `PlateUp Mod Loader 0.1.0 loaded`.
- [ ] **Step 2: Write the failing tests:**

```csharp
[Theory] [InlineData("0.1.0","0.1.1",-1)] [InlineData("0.10.0","0.9.9",1)] [InlineData("1.0.0","1.0.0",0)]
[InlineData("garbage","0.0.1",-1)] [InlineData("garbage","0.0.0",0)]
public void Compare(string a, string b, int sign) => Assert.Equal(sign, Math.Sign(ModVersion.Compare(a, b)));
[Fact] public void TryParse_RejectsTwoAndFourParts() { Assert.False(ModVersion.TryParse("1.0", out _)); Assert.False(ModVersion.TryParse("1.0.0.0", out _)); }
[Fact] public void FromAssembly_DropsRevision() => Assert.Equal("0.1.0", ModVersion.FromAssembly(new Version(0, 1, 0, 0)));
[Fact] public void FromAssembly_Null() => Assert.Equal("0.0.0", ModVersion.FromAssembly(null));

[Fact] public void Config_Default() => Assert.Equal(LoaderConfig.DefaultManifestUrl, LoaderConfig.Parse("").ManifestUrl);
[Fact] public void Config_Override() => Assert.Equal("file:///C:/m.json", LoaderConfig.Parse("# x\nmanifesturl = file:///C:/m.json\n").ManifestUrl);
[Fact] public void Config_EmptyValueKeepsDefault() => Assert.Equal(LoaderConfig.DefaultManifestUrl, LoaderConfig.Parse("ManifestUrl =").ManifestUrl);

[Theory] [InlineData(0,false,"Mods")] [InlineData(2,false,"Mods (2 new)")]
[InlineData(0,true,"Mods (restart to apply)")] [InlineData(2,true,"Mods (2 new, restart to apply)")]
public void Badge_Labels(int n, bool r, string s) => Assert.Equal(s, Badge.Label(n, r));
```

- [ ] **Step 3: Run** `make -C modloader test`. Expected: FAIL (types missing).
- [ ] **Step 4: Implement** the three classes.
- [ ] **Step 5: Run** `make -C modloader test`. Expected: PASS. `make -C modloader build` succeeds.
- [ ] **Step 6: Commit** `feat(modloader): scaffold, versions, config, badge`.

### Task 5: `Manifest` and `LoaderState`

**Files:**
- Create: `modloader/PlateUpModLoader/Core/Manifest.cs`, `Core/LoaderState.cs`
- Test: `modloader/PlateUpModLoader.Tests/ManifestTests.cs`, `LoaderStateTests.cs`

**Interfaces:**
- Produces:
  - `public sealed class ManifestEntry { public string Id, Name, Version, Description, Url, Sha256, DllSha256, MinLoader; public long Size; }`
  - `public sealed class Manifest { public int Schema; public string Bundle; public List<ManifestEntry> Mods; public ManifestEntry Find(string id); public static bool TryParse(string json, out Manifest manifest, out string error); }`. Newtonsoft with camelCase names. `TryParse` never throws.
    - It fails (whole manifest) when the JSON is invalid or `schema != 1`.
    - It **drops an entry** (logging the reason into `error`, but still returning true) when the id doesn't match `^[A-Za-z0-9_]+$`, the version doesn't parse, `url` isn't `https://` or `file://`, `sha256` isn't 64 hex characters, or `size <= 0`.
    - A missing `minLoader` means `"0.0.0"`.
  - `public sealed class LoaderState { public string ManifestEtag; public string ManifestJson; public Dictionary<string,string> Dismissed = new(); public Dictionary<string,string> Held = new(); public DateTime? LastCheckUtc; public string LastError; public static LoaderState Parse(string json); public string ToJson(); public Manifest CachedManifest(); }`. `Parse` returns a fresh state for null, empty or corrupt JSON. `CachedManifest()` returns null when `ManifestJson` doesn't parse.

- [ ] **Step 1: Write the failing tests:**
  - `Manifest_ParsesSpecExample`: the spec's JSON example (with a real 64-hex sha) gives one entry, every field matches, and `Size == 12345`.
  - `Manifest_RejectsUnsafeIds`: entries with ids `../x`, `a\\b`, `.hidden` and `""` are dropped, and a valid sibling remains.
  - `Manifest_RejectsSchema2`: `TryParse` is false.
  - `Manifest_InvalidJson`: false, with no exception.
  - `Manifest_DropsBadShaAndHttpUrl`: an `http://` url and a 63-character sha are dropped.
  - `Manifest_MissingMinLoaderIsZero`.
  - `State_RoundTrips`: every field survives `ToJson` → `Parse`.
  - `State_CorruptJsonIsFresh`: `Parse("{")` gives empty dictionaries and a null etag.
  - `State_CorruptManifestJsonIsIgnored`: `ManifestJson = "nope"` → `CachedManifest()` is null.
- [ ] **Step 2: Run the tests.** Expected: FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run the tests.** Expected: PASS.
- [ ] **Step 5: Commit** `feat(modloader): manifest and state models`.

### Task 6: `ModsFolder`, every disk operation

**Files:**
- Create: `modloader/PlateUpModLoader/Core/ModsFolder.cs`, `Core/DiskSnapshot.cs`, `Core/Sha256.cs`
- Test: `modloader/PlateUpModLoader.Tests/ModsFolderTests.cs`, which uses a temp `Mods` dir per test and copies the test assembly (version 1.2.3) as `<id>.dll`.

**Interfaces:**
- Produces:
  - `public sealed class DiskSnapshot { public Dictionary<string,string> Enabled = new(); public Dictionary<string,string> Disabled = new(); public List<string> LeftoverNew = new(); public List<string> LeftoverOld = new(); }`. Keys are ids, values are versions. `Enabled` excludes the loader's own id and dot-folders. A folder without `<id>.dll` gets version `0.0.0`.
  - `public static class Sha256 { public static string OfFile(string path); }`, lowercase hex.
  - `public sealed class ModsFolder`
    - `public const string LoaderId = "PlateUpModLoader";`
    - `public ModsFolder(string modsDir)` exposes `ModsDir`, `LoaderDir`, `DisabledDir`, `DataDir`, `CacheDir`, `StatePath`, `ConfigPath`.
    - `public DiskSnapshot Scan()`
    - `public string ReadVersion(string folder, string id)`: uses `AssemblyName.GetAssemblyName` → `ModVersion.FromAssembly`, and gives `"0.0.0"` on any exception.
    - `public void InstallZip(string id, string zipPath)`: the swap protocol from the spec, or the loader self-update (top-level files only, via `<name>.new` then replace) when `id == LoaderId`. Throws `InvalidDataException` when the zip has no `Mods/<id>/<id>.dll`, or has any entry outside `Mods/<id>/` or containing `..`. On a throw it deletes `.<id>.new` and leaves `Mods\<id>` untouched. Entries in subfolders of `Mods/<id>/` keep their relative paths.
    - `public void Disable(string id)` / `public void Enable(string id)`: moves between `Mods\<id>` and `disabled\<id>`, and throws `IOException` when the target exists.
    - `public void Remove(string id)`: deletes the enabled and disabled folders and `cache\<id>-*.zip`. Throws `InvalidOperationException` for `LoaderId`.
    - `public List<string> Recover()`: the spec's recovery rules plus deleting `*.new` files in `LoaderDir`. Returns one log line per action.
    - `public string CachePath(string id, string version)` → `cache\<id>-<version>.zip`.
    - `public List<string> CachedVersions(string id)`: sorted descending by `ModVersion.Compare`.
    - `public void PruneCache(string id, string currentVersion)`: keeps `currentVersion` and the highest cached version below it.
    - `public bool VerifyDownload(string partPath, long size, string sha256, string finalPath)`: true → the file is renamed to `finalPath`; false → it is deleted.

- [ ] **Step 1: Write the failing tests** (names and assertions):
  - `Scan_SeesEnabledDisabledAndLeftovers`: `Mods\A\A.dll`, `disabled\B\B.dll`, `Mods\.C.new`, `Mods\.D.old`, `Mods\PlateUpModLoader` → `Enabled = {A: "1.2.3"}`, `Disabled = {B: "1.2.3"}`, `LeftoverNew = [C]`, `LeftoverOld = [D]`.
  - `Scan_FolderWithoutDllIsZero`.
  - `InstallZip_FreshInstall`: a zip with `Mods/A/A.dll` + `Mods/A/README.md` → both files are in `Mods\A`, and there's no `.A.new` or `.A.old`.
  - `InstallZip_ReplacesExisting`: an old file `Mods\A\stale.txt` is gone afterwards.
  - `InstallZip_RejectsEntriesOutsideModFolder`: entries `Mods/B/x.dll` and `Mods/A/../../evil.dll` → `InvalidDataException`, the original `Mods\A` is byte-identical, and no `.A.new` remains.
  - `InstallZip_RejectsZipWithoutDll`.
  - `InstallZip_LoaderReplacesFilesOnly`: `disabled\` and `data\` under `LoaderDir` survive, and `PlateUpModLoader.dll` is the new one.
  - `Recover_OldOnlyRestores`: only `.A.old` → `Mods\A` exists.
  - `Recover_NewOnlyDeleted`.
  - `Recover_BothWithTargetDeletesLeftovers`.
  - `Recover_DeletesLoaderNewFiles`.
  - `DisableEnable_RoundTrip`. `Enable_TargetExistsThrows`.
  - `Remove_DeletesFoldersAndCache`: both enabled and disabled copies and `cache\A-0.1.0.zip` are gone, and `cache\B-0.1.0.zip` stays.
  - `Remove_LoaderThrows`.
  - `PruneCache_KeepsCurrentAndPrevious`: cached `0.1.0, 0.2.0, 0.3.0`, current `0.3.0` → `[0.3.0, 0.2.0]` remain.
  - `VerifyDownload_BadShaDeletes` and `VerifyDownload_GoodRenames`.
- [ ] **Step 2: Run the tests.** Expected: FAIL.
- [ ] **Step 3: Implement.** Use `System.IO.Compression.ZipFile`/`ZipArchive`. Normalise entry names with `/` and check the prefix before extracting. Do all moves with `Directory.Move`, which is a rename on the same volume.
- [ ] **Step 4: Run the tests.** Expected: PASS.
- [ ] **Step 5: Commit** `feat(modloader): disk operations with atomic swap and recovery`.

### Task 7: `Planner`, auto-updates, offers, commands and rows

**Files:**
- Create: `modloader/PlateUpModLoader/Core/Planner.cs`, `Core/ModRow.cs`
- Test: `modloader/PlateUpModLoader.Tests/PlannerTests.cs`

**Interfaces:**
- Consumes: `Manifest`, `ManifestEntry`, `LoaderState`, `DiskSnapshot`, `ModVersion`.
- Produces:
  - `public enum ModStatus { Enabled, RestartToApply, Disabled, New, Failed, NotManaged }`
  - `public enum ModCommand { Install, Dismiss, Disable, Enable, Remove, RollBack }`
  - `public sealed class ModRow { public string Id, Name, Description, InstalledVersion, AvailableVersion, Error; public ModStatus Status; public bool Busy; public List<ModCommand> Commands = new(); }`
  - `public static class Planner`
    - `public static List<ManifestEntry> AutoUpdates(Manifest m, LoaderState s, DiskSnapshot disk, string loaderVersion, ISet<string> busy)`: the spec's auto-update rule. Manifest order, with the loader last. Skips ids in `busy`.
    - `public static List<ManifestEntry> Offers(Manifest m, LoaderState s, DiskSnapshot disk, string loaderVersion)`
    - `public static void ClearStaleHolds(Manifest m, LoaderState s)`: removes `held[id]` when the manifest version is greater than the held one.
    - `public static bool RestartPending(DiskSnapshot loadedAtStart, DiskSnapshot now)`: true when the enabled ids or versions differ.
    - `public static List<ModRow> Rows(Manifest m, LoaderState s, DiskSnapshot loadedAtStart, DiskSnapshot now, ISet<string> failedAtLoad, Func<string, List<string>> cachedVersions, string loaderVersion, ISet<string> busy, IReadOnlyDictionary<string,string> errors)`
      - Order: the loader, then manifest mods by name, then not-managed ids by name. Offers that are dismissed don't appear. Manifest entries that were removed don't appear.
      - Commands: Enabled/RestartToApply/Failed get `Disable, Remove` (+`RollBack` when `cachedVersions(id)` has a version below the installed one). Disabled gets `Enable, Remove`. New gets `Install, Dismiss`. NotManaged gets none. The loader gets only `RollBack`.
      - `RestartToApply` = enabled now with a different version than at start, or enabled now but not at start, or disabled now but enabled at start. A mod disabled since start shows `RestartToApply` with commands `Enable, Remove`. The other `RestartToApply` rows use the enabled commands.
      - `Failed` = id in `failedAtLoad` and still enabled with the same version.

- [ ] **Step 1: Write the failing tests.** Use helper builders `M(params (id, ver, minLoader)[])`, `Disk(enabled: ..., disabled: ...)`.
  - `AutoUpdates_UpdatesOlderEnabled`: disk A 0.1.0, manifest A 0.2.0 → [A].
  - `AutoUpdates_NeverDowngrades`: disk A 0.2.0, manifest A 0.1.0 → [].
  - `AutoUpdates_SkipsDisabled`: A is disabled at 0.1.0, manifest 0.2.0 → [].
  - `AutoUpdates_SkipsHeldAtThatVersion`: held A = 0.2.0, manifest 0.2.0 → []. With manifest 0.3.0 → [A].
  - `AutoUpdates_RespectsMinLoader`: entry minLoader 0.2.0, loader 0.1.0 → [].
  - `AutoUpdates_LoaderLast`: the loader and A both need updates → [A, PlateUpModLoader]. The loader's disk version is the `loaderVersion` argument.
  - `Planner_AutoUpdates_SkipsBusyIds`.
  - `Offers_NotOnDisk`: A is not on disk → offered. A is disabled → not offered.
  - `Offers_DismissedUntilHigher`: dismissed A 0.1.0 → not offered at 0.1.0, offered at 0.1.1.
  - `ClearStaleHolds_ClearsOnHigher`.
  - `RestartPending_VersionChange`, `RestartPending_Disabled`, `RestartPending_SameIsFalse`.
  - `Rows_StatusesAndCommands`: one of each status. Assert the `Status` and `Commands` sequence for each, including `RollBack` only when an older version is cached, and the loader row having only `RollBack`/none.
  - `Rows_NotManagedListed`: disk has `Foo`, which isn't in the manifest → NotManaged with no commands.
  - `Rows_NullManifest`: everything on disk is NotManaged, with no exception (offline first run).
- [ ] **Step 2: Run the tests.** Expected: FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run the tests.** Expected: PASS.
- [ ] **Step 5: Commit** `feat(modloader): planner for updates, offers and window rows`.

## Slice 3 — Loader in game (logs only)

### Task 8: In-game spike, the host object and an HTTPS fetch

**Files:**
- Create: `modloader/PlateUpModLoader/LoaderHost.cs` (`MonoBehaviour`), `modloader/PlateUpModLoader/EnsureHost.cs` (`GenericSystemBase, IModSystem` whose `OnUpdate` calls `LoaderHost.EnsureExists()`, as Blue Shop's `ApplyPick` does)
- Modify: `modloader/PlateUpModLoader/Mod.cs`

**Interfaces:**
- Produces: `LoaderHost.EnsureExists()` (static, idempotent, `DontDestroyOnLoad`) and `LoaderHost.Instance`. `Mod` stores `internal static ModsFolder Folder` (from `FolderModSource.ModsFolder`), `internal static DiskSnapshot LoadedAtStart` (the `Scan()` result in `PostActivate`, taken **before** `Recover()`), and `internal static HashSet<string> FailedAtLoad` (names from `ModPreload.Mods` with `State == FailedDuringLoad`, filled on the host's first frame, because other mods' `PostActivate` may run after ours).

- [ ] **Step 1: `Mod.PostActivate`** takes the snapshot, runs `Folder.Recover()` and logs each line, then logs `PlateUp Mod Loader <ver> loaded, <n> managed folders`.
- [ ] **Step 2: Spike in `LoaderHost`.** On the first `Update`, start a coroutine that GETs `LoaderConfig.ManifestUrl` with `UnityWebRequest` (`timeout = 30`) and logs `Fetched manifest: <status>, <bytes> bytes, etag <etag>`. Also log F7 presses, through `UnityEngine.InputSystem.Keyboard.current.f7Key.wasPressedThisFrame` and `UnityEngine.Input.GetKeyDown(KeyCode.F7)` in two separate log lines, to see which one works.
- [ ] **Step 3: Build and deploy** (`make -C modloader deploy`).
- [ ] **Step 4: Hand over to the user for the in-game check.** Launch the game and read `Player.log`. Expected: the loaded line; a 200 from GitHub (if the Task 3 release exists) or a 404 (if it doesn't); a `file:///` override also works; and which F7 API fired. Record the findings in this plan under Task 8 before continuing. If HTTPS fails, stop and report.
- [ ] **Step 5: Commit** `feat(modloader): host object, startup recovery, fetch spike`.

**Findings (in-game, 2026-12-20 and 2026-12-24):**
- HTTPS through `UnityWebRequest` works: `Fetched manifest: 404, 9 bytes` (no release exists yet).
- F7 fires in both `InputSystem` `Keyboard.current.f7Key` and legacy `Input.GetKeyDown`, once each per press. Task 10 can use either, but not both.
- The game's class library lacks some netstandard2.1 members. `string.Split(char, StringSplitOptions)` and `string.TrimEnd(char)` build and pass the net8 unit tests but don't exist in the game (`Config read failed: string[] string.Split(char,System.StringSplitOptions)`). Use the `char[]` overloads. `make -C modloader check-refs`, part of `build` and `deploy`, now fails on any such reference.
- `file:///` override: works, for the manifest and for zips (`Manifest: file:///…`, `Check: manifest local-test, 5 mods`, 2026-12-24).

### Task 9: The update loop

**Files:**
- Create: `modloader/PlateUpModLoader/Updater.cs` (coroutines: check, download), `modloader/PlateUpModLoader/Worker.cs` (one background job at a time, results drained on the main thread)
- Modify: `LoaderHost.cs` (remove the spike and drive the `Updater`)

**Interfaces:**
- Consumes: everything from Tasks 4–7.
- Produces, for Task 10:
  - `Updater.Rows` (`List<ModRow>`, rebuilt after every change)
  - `Updater.BadgeText`
  - `Updater.LastCheckUtc` and `Updater.LastError`
  - `Updater.CheckNow()`
  - `Updater.Run(string id, ModCommand cmd)`
  - `Updater.IsChecking`
- `Worker`: `public void Enqueue(Action job, Action<Exception> done)`. The `done` callback runs on the main thread from `Worker.Drain()`, which `LoaderHost.Update` calls.

- [ ] **Step 1: Implement the check.** Skip it if `IsChecking`, or if a day is in progress (`GameInfo.CurrentScene == SceneType.Kitchen && !GameInfo.IsPreparationTime`). Send `If-None-Match: state.ManifestEtag`. On a 200, `Manifest.TryParse` it; if that succeeds, store the etag and the JSON. On a 304, use `state.CachedManifest()`. On an error, set `LastError` and log it. Then run `ClearStaleHolds`, then run `AutoUpdates` (each download, then `InstallZip`, then `PruneCache`, on the `Worker`). Save `state.json` after each change. Schedule the next check 1 hour after this one finishes.
- [ ] **Step 2: Implement the download.** If `CachePath(id, version)` exists and its `Sha256.OfFile` matches, reuse it. Otherwise use `UnityWebRequest` with `DownloadHandlerFile(<cache>.part)` and `timeout = 30`, then `VerifyDownload` on the worker. A failure sets that row's error and logs `Download of <id> <ver> failed: <reason>`.
- [ ] **Step 3: Implement `Run`.** Install = download + install. Dismiss sets `state.Dismissed`. Disable, Enable (followed by an auto-update pass) and Remove (which also sets dismissed to the manifest version) map to `ModsFolder`. RollBack installs the highest cached version below the installed one and sets `state.Held[id] = manifest version`. Each command logs one line, for example `Disabled PlateUpNoMess`.
- [ ] **Step 4: Temporary console exercise.** Until Task 10 exists, bind F8 to `Run(<first manifest id>, Disable)` and then `Enable`, toggling. Remove this in Task 10.
- [ ] **Step 5: Build, test (`make -C modloader test`) and deploy.**
- [ ] **Step 6: Hand over to the user for the in-game checks.** Use the pre-release via the `ManifestUrl` override and a hand-edited local manifest with a bumped version:
  - an auto-update is downloaded and installed, and the log shows it;
  - a planted `.X.old` recovers at the next start;
  - an offline start logs an error with no hitch;
  - F8 disables a mod, and after a restart it isn't loaded.
- [ ] **Step 7: Commit** `feat(modloader): background checks, downloads and auto-updates`.

## Slice 4 — UI

### Task 10: The loader window

**Files:**
- Create: `modloader/PlateUpModLoader/LoaderWindow.cs` (`MonoBehaviour, IInputConsumer`)
- Create: `modloader/PlateUpModLoader/Core/MenuCursor.cs` and `Core/KeyRepeat.cs`, copied from `blueshop/PlateUpBlueShop/` with the namespace changed, plus `Core/RowCursor.cs`
- Test: `modloader/PlateUpModLoader.Tests/RowCursorTests.cs`, plus the copied `MenuCursorTests.cs` and `KeyRepeatTests.cs`
- Modify: `LoaderHost.cs` (F7 uses the API that worked in Task 8, and the F8 exercise is removed)

**Interfaces:**
- Produces:
  - `LoaderWindow.Open(int playerId)` (controller mode; locks that player)
  - `LoaderWindow.OpenMouse()`, `LoaderWindow.Close()`, `LoaderWindow.IsOpen`
  - `public static class RowCursor { public static int ClampAction(int action, int commandCount); }`: the action index stays valid when a row's commands change after a command runs.

- [ ] **Step 1: Write the failing `RowCursorTests`:** `ClampAction(3, 2) == 1`, `ClampAction(0, 0) == 0`, `ClampAction(-1, 2) == 0`.
- [ ] **Step 2: Run the tests.** Expected: FAIL.
- [ ] **Step 3: Implement `RowCursor`** and copy the Blue Shop cursor files and their tests.
- [ ] **Step 4: Run the tests.** Expected: PASS.
- [ ] **Step 5: Implement the window**, following Blue Shop `PickerMenu` for the input lock, consumer registration, the release on `OnDisable`, `KeyRepeat` and the sizing formula.
  - Rows show `Name`, `Description` (smaller font), `InstalledVersion → AvailableVersion` when they differ, `Status` text, a busy marker, and `Error` in red. Command buttons are clickable and highlighted on the controller cursor.
  - The footer shows `Last check: <local time> | <LastError>` and a **Check now** button.
  - The header shows `PlateUp Mod Loader <ver>` and the badge text when it isn't `Mods`.
  - While open, set `Cursor.visible = true` and `Cursor.lockState = CursorLockMode.None`, and restore both on close.
- [ ] **Step 6: Build and deploy. Hand over to the user for the in-game check:**
  - F7 opens and closes the window, and the mouse works;
  - every command works from the window;
  - the row status changes to "restart to apply".
- [ ] **Step 7: Commit** `feat(modloader): manager window`.

### Task 11: The pause-menu button

**Files:**
- Create: `modloader/PlateUpModLoader/ModsMainMenu.cs`, `modloader/PlateUpModLoader/PauseMenuHook.cs`
- Modify: `LoaderHost.cs` (calls `PauseMenuHook.Update()` every frame)

**Interfaces:**
- Consumes: `Updater.BadgeText`, `LoaderWindow.Open(int)`.
- Produces:
  - `public class ModsMainMenu : MainMenu`. `Setup(int player_id)` calls `base.Setup(player_id)`, then inserts the badge button before the trailing spacer and Continue: it removes and re-adds those two, or rebuilds after `base.Setup` with the button added first. The builder picks whichever looks right. The button runs `RequestAction(PauseMenuAction.CloseMenu)` and then `LoaderWindow.Open(player_id)`.
  - `PauseMenuHook.Update()`: for each active `PlayerPauseView` (from `Object.FindObjectsOfType<PlayerPauseView>()`, throttled to once every 0.25 s while none is active), read the protected `Menus` field through a cached `FieldInfo`. If `Menus[typeof(MainMenu)]` isn't a `ModsMainMenu`, replace it with `new ModsMainMenu(ButtonContainer, ModuleList)` (both read by reflection too), call `CreateSubmenus` as `AddMenu` does, then call `Redraw()`. A reflection failure logs once and turns the hook off; F7 still works.

- [ ] **Step 1: Implement both classes.**
- [ ] **Step 2: Build and deploy. Hand over to the user for the in-game check:**
  - the button appears in HQ and in the kitchen with the right badge;
  - there's no visible flicker;
  - it opens the window for the right player, and a second controller isn't locked;
  - Continue and the other buttons still work.
  If it flickers, report back. The fallback is Harmony, which is a plan change to confirm with the user.
- [ ] **Step 3: Commit** `feat(modloader): Mods button in the pause menu`.

### Task 12: Ship the loader

**Files:**
- Create: `modloader/about.txt` (`id = PlateUpModLoader`, `name = PlateUp Mod Loader`, `description = Keeps these mods installed and up to date, from inside the game`), `modloader/README.md`, `modloader/CHANGELOG.md` (in the format of the other mods)
- Modify: `README.md` (root): a row in the table, a "PlateUp Mod Loader" section, and the Install section rewritten as in the spec ("download PlateUpModLoader from the latest release, extract into `<GameDir>` (the zip has the `Mods\` folder), launch, Esc → Mod Loader"), keeping manual per-mod install as the alternative. Also a note that deleting `Mods\PlateUpModLoader` uninstalls it and deletes the mods it had disabled.
- Modify: `docs/superpowers/todo.md` (a "Mod Loader" section for leftovers)

- [ ] **Step 1: Write the docs and about.txt.**
- [ ] **Step 2: Run** `make release-dry`. Expected: six mods in the manifest, with the five existing ones reused from the previous release when it exists.
- [ ] **Step 3: Run** `make -C modloader test` and `make release-test`, both PASS.
- [ ] **Step 4: Commit** `docs(modloader): README, changelog, release metadata`.
- [ ] **Step 5: Hand over to the user:** `make release DRAFT=1`, then on a clean `Mods\` (only the loader extracted) run the spec's "Manual tests in the game". Then `make release`.
