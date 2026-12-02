# Keep Garage Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** A PlateUp code mod that returns every garage crate taken into a run back to the HQ garage, so garage rewards are no longer one-shot.

**Architecture:** In HQ, a host-only system runs right after vanilla `BeginRestaurant`. Every frame it records which `CUpgrade` crates sit on the loadout pedestals (`CItemPedestal`). On the frame `BeginRestaurant` deletes them and starts the transition to the kitchen, it recreates each deleted crate as a bare `CUpgrade { ID, IsFromLevel }` + `CPersistThroughSceneChanges` entity. That is exactly what a save load creates (`PackSaveUpgrades.V3.Load`). Vanilla `GrantUpgrades` then turns it back into a crate, and `SetUpItems` drops it into the garage inbox, because it has no slot. The decision of which crates to return is a pure function with unit tests.

**Tech Stack:** C# netstandard2.1 against the game's Managed DLLs (`KitchenMods` loader, Unity.Entities). xunit tests on net8.0. GNU make + dotnet.

**Spec:** `docs/superpowers/specs/2026-12-03-keep-garage-design.md`

## Global Constraints

- Folder `keepgarage/`, project `PlateUpKeepGarage`, namespace `PlateUpKeepGarage`. Log prefix `[PlateUp Keep Garage]`, `Mod.Name = "PlateUp Keep Garage"`. `version.txt` starts at `0.1.0`.
- Build structure copied from `moremoney/` (Makefile with a `test` target, `local.mk.example`, csproj with the version const and deploy target, a tests project, `.gitignore`, `research/decompile.sh`, `README.md`, `CHANGELOG.md`), renamed.
- No Harmony, no KitchenLib, no changes to game files or saves. Built-in `KitchenMods` loader only (`IModInitializer`, `IModSystem`).
- Systems use `EntityQuery` + `EntityManager`, never `Entities.ForEach`, because there is no DOTS codegen.
- Runs on the host only, in the simulation.
- Don't touch the Workshop, end-of-run rewards (`CreateEndgameReward`), or the pedestal count.

## Review Focus

1. **Speedrun mode / seeded franchise runs.** `BeginRestaurant` skips the pedestal loop under `Pref.SpeedrunMode` or `CSpeedrun`, so no crate is deleted. Expected: nothing is returned. The existence check covers this: `CrateReturnTests.RunStarting_AllStillExist_ReturnsNone`.
2. **A crate lifted off a pedestal by hand, or swapped for another.** Its entity still exists, so it must not be copied. `CrateReturnTests.RunStarting_AllStillExist_ReturnsNone` and `NotStarting_DeletedCrate_ReturnsNone` cover this.
3. **Greenhouse plants on a pedestal.** Vanilla keeps the plant entity (it isn't deleted), so it must not be copied. The existence check covers it; check in-game in Task 3 step 4.
4. **A double return across the multi-frame transition.** `SPerformSceneTransition` lives for several frames. The system must return each crate once: it clears its snapshot after returning and doesn't take a new one while a transition is in progress. `CrateReturnTests.SecondCallWithClearedSnapshot_ReturnsNone`.
5. **Both pedestals holding the same appliance.** Both must come back (two crates). `CrateReturnTests.TwoDeletedSameId_ReturnsBoth`.

---

### Task 1: Scaffold `keepgarage/` and the pure return logic

**Files:**
- Create: `keepgarage/Makefile`, `keepgarage/local.mk.example`, `keepgarage/version.txt` (`0.1.0`), `keepgarage/.gitignore`, `keepgarage/research/decompile.sh`. These are copies of the `moremoney/` files with `PlateUpMoreMoney` → `PlateUpKeepGarage` and "More Money" → "Keep Garage".
- Create: `keepgarage/PlateUpKeepGarage/PlateUpKeepGarage.csproj`. Copy `moremoney/PlateUpMoreMoney/PlateUpMoreMoney.csproj`, renamed, plus `<Reference Include="$(ManagedDir)\Kitchen.FranchiseMode.dll" Private="false" />` (for `BeginRestaurant`, `CItemPedestal`, `SFranchiseMarker`).
- Create: `keepgarage/PlateUpKeepGarage/CrateReturn.cs`
- Create: `keepgarage/PlateUpKeepGarage.Tests/PlateUpKeepGarage.Tests.csproj`. Copy the More Money tests csproj; compile-link only `../PlateUpKeepGarage/CrateReturn.cs`.
- Create: `keepgarage/PlateUpKeepGarage.Tests/CrateReturnTests.cs`
- Local only, don't commit: `cp moremoney/local.mk keepgarage/local.mk`.

In `research/decompile.sh`, add `Kitchen.FranchiseMode Kitchen.PostgameMode` to the assembly list.

**Interfaces:**
- Produces (no Unity types, so it is testable without the game):

```csharp
namespace PlateUpKeepGarage
{
    public struct SeenCrate
    {
        public int EntityIndex;
        public int EntityVersion;
        public int UpgradeId;     // CUpgrade.ID (the appliance ID)
        public bool IsFromLevel;  // CUpgrade.IsFromLevel
    }

    public static class CrateReturn
    {
        // Crates seen on pedestals last frame that no longer exist, but only while a run start is under way.
        public static List<SeenCrate> ToReturn(IReadOnlyList<SeenCrate> seenLastFrame,
                                               Func<SeenCrate, bool> stillExists,
                                               bool runStarting);
    }
}
```

- [ ] **Step 1: Write the failing tests** in `CrateReturnTests.cs`. Use `C(index, id)` as a helper that builds a `SeenCrate` with version 1.

```csharp
[Fact] public void RunStarting_DeletedCrates_ReturnsThem()
{ var seen = new[] { C(1, 100), C(2, 200) };
  var r = CrateReturn.ToReturn(seen, _ => false, true);
  Assert.Equal(new[] { 100, 200 }, r.Select(c => c.UpgradeId)); }

[Fact] public void RunStarting_AllStillExist_ReturnsNone()
{ Assert.Empty(CrateReturn.ToReturn(new[] { C(1, 100) }, _ => true, true)); }

[Fact] public void NotStarting_DeletedCrate_ReturnsNone()
{ Assert.Empty(CrateReturn.ToReturn(new[] { C(1, 100) }, _ => false, false)); }

[Fact] public void RunStarting_OnlyDeletedOnes()
{ var r = CrateReturn.ToReturn(new[] { C(1, 100), C(2, 200) }, c => c.EntityIndex == 2, true);
  Assert.Equal(100, Assert.Single(r).UpgradeId); }

[Fact] public void TwoDeletedSameId_ReturnsBoth()
{ Assert.Equal(2, CrateReturn.ToReturn(new[] { C(1, 100), C(2, 100) }, _ => false, true).Count); }

[Fact] public void KeepsIsFromLevel()
{ var c = C(1, 100); c.IsFromLevel = true;
  Assert.True(Assert.Single(CrateReturn.ToReturn(new[] { c }, _ => false, true)).IsFromLevel); }

[Fact] public void SecondCallWithClearedSnapshot_ReturnsNone()
{ Assert.Empty(CrateReturn.ToReturn(new SeenCrate[0], _ => false, true)); }
```

- [ ] **Step 2: Run the tests to check they fail**

Run: `cd keepgarage && make test`
Expected: the build fails because `CrateReturn` / `SeenCrate` aren't defined.

- [ ] **Step 3: Implement `SeenCrate` and `CrateReturn.ToReturn`** in `CrateReturn.cs`, as in the Interfaces block. Return an empty list when `!runStarting`. Otherwise return the entries for which `!stillExists(c)`, in input order.

- [ ] **Step 4: Run the tests to check they pass**

Run: `cd keepgarage && make test`
Expected: 7 passed, 0 failed.

- [ ] **Step 5: Commit**

```bash
git add keepgarage
git commit -m "feat(keepgarage): scaffold mod with crate return logic"
```

(`local.mk` is git-ignored, so it won't be added.)

---

### Task 2: `ReturnPedestalCrates` system and `Mod.cs`

**Files:**
- Create: `keepgarage/PlateUpKeepGarage/Mod.cs`. Same shape as `norush/PlateUpNoRush/Mod.cs`: `Name = "PlateUp Keep Garage"`, logs `PlateUp Keep Garage <version> loaded`, `internal static void Log(string)`.
- Create: `keepgarage/PlateUpKeepGarage/ReturnPedestalCrates.cs`

**Interfaces:**
- Consumes: `SeenCrate`, `CrateReturn.ToReturn` (Task 1).
- Game types: `Kitchen.BeginRestaurant`, `CItemPedestal`, `CItemHolder`, `CUpgrade { int ID; bool IsFromLevel }`, `CPersistThroughSceneChanges`, `SPerformSceneTransition { SceneType NextScene }`, `SFranchiseMarker`, `KitchenData.GameData.Main.TryGet<Appliance>(id, out a)`.

- [ ] **Step 1: Implement `public class ReturnPedestalCrates : GenericSystemBase, IModSystem`** with `[UpdateAfter(typeof(BeginRestaurant))]`. Both are in the default `SimulationSystemGroup`, so no `[UpdateInGroup]` is needed.
  - `Initialise`: `RequireSingletonForUpdate<SFranchiseMarker>()`; pedestal query `CItemPedestal` + `CItemHolder`.
  - `OnUpdate`:
    1. `runStarting` = `SPerformSceneTransition` exists and its `NextScene == SceneType.Kitchen`.
    2. `ToReturn(_seen, c => EntityManager.Exists(new Entity { Index = c.EntityIndex, Version = c.EntityVersion }), runStarting)`.
    3. For each result, create an entity with `CUpgrade { ID, IsFromLevel }` + `CPersistThroughSceneChanges` (mirrors `PackSaveUpgrades.V3.Load`; give it no slot and no position, so it goes to the inbox and `DestroyDuplicatedCrates` ignores it). Log `Returned <Appliance.Name or ID> to the garage`.
    4. If any transition is in progress, clear `_seen` and return. Otherwise rebuild `_seen` from every pedestal whose `HeldItem` is non-null and has `CUpgrade`.
  - Same-frame order: on frame N+1, `BeginRestaurant` deletes the crates and creates `SPerformSceneTransition` with immediate `EntityManager` calls, then this system runs and sees both. `_seen` was built at the end of frame N.

- [ ] **Step 2: Build**

Run: `cd keepgarage && make build`
Expected: `Created dist/PlateUpKeepGarage-0.1.0.zip`, with no errors.

- [ ] **Step 3: Run the tests** (they still pass)

Run: `cd keepgarage && make test`
Expected: 7 passed.

- [ ] **Step 4: Commit**

```bash
git add keepgarage/PlateUpKeepGarage
git commit -m "feat(keepgarage): return pedestal crates to the garage after a run starts"
```

---

### Task 3: Docs, deploy and in-game check

**Files:**
- Create: `keepgarage/README.md`. Follow the `norush/README.md` sections: intro, Features, Install (log line `[PlateUp Keep Garage] PlateUp Keep Garage <version> loaded`, and `Returned <name> to the garage` on run start), Build (with `make test`), Developer notes. The notes say how it works: the crate is a `CUpgrade` entity, it is recreated after `BeginRestaurant` deletes it, `GrantUpgrades` and `SetUpItems` file it into the inbox, plants are kept by vanilla, and the Workshop and rewards are untouched.
- Create: `keepgarage/CHANGELOG.md`, in the More Money format, with `## [0.1.0] - 2026-12-03` and an "Added" entry for the garage crate return.

- [ ] **Step 1: Write the README and CHANGELOG**, then rebuild

Run: `cd keepgarage && make build`
Expected: the zip contains `Mods/PlateUpKeepGarage/{PlateUpKeepGarage.dll,README.md,CHANGELOG.md}`.

- [ ] **Step 2: Deploy** (with the game closed)

Run: `cd keepgarage && make deploy`
Expected: `Deployed to .../Mods/PlateUpKeepGarage`.

- [ ] **Step 3: Commit**

```bash
git add keepgarage/README.md keepgarage/CHANGELOG.md
git commit -m "docs(keepgarage): README and changelog for 0.1.0"
```

- [ ] **Step 4: Manual in-game check (the user does this; report the results)**
  - Put a crate on a pedestal and start a run. The day-one parcel arrives, and `Player.log` shows `Returned <name> to the garage`.
  - Go back to HQ. The crate is in the garage inbox.
  - Lift a crate off a pedestal by hand. Nothing is returned (no log line, no extra crate).
  - Put a greenhouse plant on a pedestal and start a run. There is no duplicate plant.
  - Finish a run. The end-of-run reward crate still arrives.
