# Mod Loader Fixes Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Clear the open code follow-ups of PlateUp Mod Loader and add them to the unreleased version 0.1.1.

**Architecture:** Decisions go into `Core/` (pure, tested); `Updater` and `LoaderWindow` stay thin. One read-only mode covers both "another game manages the mods" and "the saved state can't be read".

**Tech Stack:** C# netstandard2.1 against PlateUp's `Managed` DLLs, Unity IMGUI, xunit on net8.0, GNU make, Git Bash.

**Spec:** `docs/superpowers/specs/2026-12-16-mod-loader-design.md`

## Global Constraints

- `Core/` has no Unity references. Disk work runs on the worker.
- The default manifest URL stays on schema 1. `MIN_LOADER` stays one constant in `tools/release.sh`.
- `KeyRepeat` stays a separate copy in each mod; both get the same fix and test.
- Read-only mode: rows have no commands, the footer shows the reason in red, nothing is checked, installed or saved, and Check now or the hourly check tries again. After it succeeds, the state is read afresh before anything else.
- The version stays `0.1.1`, which was never released.

## Review Focus

- The first game crashes: the operating system frees the lock, and the second game takes over at its next check.
- A second game starts while the first is installing: it must not run startup recovery, which would delete the first game's half-extracted folder.
- The loader's host object is recreated in the same game: the lock it already holds must not count as another game.
- The rows change between the two presses of Remove: the second press must not remove a different mod.
- `state.json` is corrupt and can't be set aside: the loader stays read-only, and doesn't overwrite it.

---

### Task 1: Small fixes: held scrolling, unplugged controller, vanished row (f7/ce64eb4, k8/c52b184)

**Files:** Modify `modloader/PlateUpModLoader/Core/KeyRepeat.cs`, `LoaderWindow.cs`, `Updater.cs`; test `KeyRepeatTests.cs`

- [ ] **Step 1:** The same `LongFrame_MovesAtMostTwoSteps` test and cap as in `2026-12-26-blue-shop-fixes.md` §Task 1.
- [ ] **Step 2:** `LoaderWindow.LateUpdate` also hides the window when `IsPlayerDisconnected(_playerId)`.
- [ ] **Step 3:** `Updater.Run` returns when a command needs the manifest entry (Install, Dismiss, Remove, Update) and it is null.
- [ ] **Step 4:** `make -C modloader test build` passes. Commit.

### Task 2: Update a rolled-back mod (j3/d972cba)

**Files:** Modify `Core/ModRow.cs`, `Core/Planner.cs`, `Updater.cs`, `LoaderWindow.cs`; test `PlannerTests.cs`

**Interfaces:** Produces `ModCommand.Update`, first in the row's commands.

- [ ] **Step 1:** Write the failing tests:
  - `Rows_HeldRowOffersUpdate`: A 0.1.0 enabled, manifest 0.2.0, held at 0.2.0 → A's commands start with `Update`; `AutoUpdates` is still empty.
  - `Rows_NoUpdateWhenNotHeldOrDisabledOrUnmetMinLoader`: no `Update` in any of the three.
  - `Rows_HeldLoaderOffersUpdate`: loader 0.1.0 on disk, manifest 0.2.0, held at 0.2.0 → the loader row has `Update`.
- [ ] **Step 2:** Implement in `Planner`. The title's pending text doesn't change.
- [ ] **Step 3:** `Updater`: Update runs `Install(entry)`. A successful install removes `Held[id]` and saves.
- [ ] **Step 4:** `LoaderWindow`: Update has the primary button colour.
- [ ] **Step 5:** `make -C modloader test build` passes. Commit.

### Task 3: Remove needs a second press (i4/eb9913f)

**Files:** Create `Core/RemoveGuard.cs`, `RemoveGuardTests.cs`; modify `LoaderWindow.cs`

**Interfaces:**

```csharp
public sealed class RemoveGuard
{
    public string ArmedId { get; }
    /// True when the command should run now. The first Remove only arms.
    public bool Press(string id, ModCommand command);
    public void Reset();
}
```

- [ ] **Step 1:** Write the failing tests: the first Remove returns false and arms; the second for the same id returns true and disarms; Remove on another id returns false and arms that one; any other command returns true and disarms; after `Reset`, Remove returns false.
- [ ] **Step 2:** Implement it.
- [ ] **Step 3:** `LoaderWindow`: both the controller and the mouse go through `Press`. An armed button says `Really remove?` in red, and the button width allows for it. Reset when the controller's selection changes, when the mouse leaves a button it armed, when the row is busy or no longer offers Remove, and when the window closes.
- [ ] **Step 4:** `make -C modloader test build` passes. Commit.

### Task 4: Read-only mode: second game, unreadable state (s4/330aca3, l4/9e7ee4b)

**Files:** Modify `Core/ModsFolder.cs`, `Core/LoaderState.cs`, `Core/Planner.cs`, `Mod.cs`, `Updater.cs`, `LoaderWindow.cs`; test `ModsFolderTests.cs`, `LoaderStateTests.cs`, `PlannerTests.cs`

**Interfaces:**

```csharp
// ModsFolder. The lock is data\loader.lock, open with FileShare.None until the game exits.
/// Null when this game holds the lock (also when it already did), else the reason for the player.
public string TryLock();
/// Reads the state; a corrupt file is moved to state.json.bad first (setAside = true). Throws when it can't be read.
public LoaderState LoadState(out bool setAside);
// LoaderState
public static bool TryParse(string json, out LoaderState state); // false only for corrupt JSON
// Planner.Rows gets a last parameter: bool readOnly = false
```

- [ ] **Step 1:** Write the failing tests:
  - `TryLock_SecondFolderIsRefused`: two `ModsFolder`s on one path; the first gets null, twice; the second gets `Another PlateUp! is running and manages the mods`.
  - `LoadState_MissingIsFresh`, and `LoadState_CorruptIsSetAside` (`{` → a fresh state, `setAside`, `state.json.bad` holds `{`, `state.json` is gone; an older `.bad` is replaced).
  - `LoadState_LockedFileThrows`: `state.json` open with `FileShare.None` → `IOException`, and the file is unchanged.
  - `TryParse` is true for null, empty and `null`; false for `{` and `[]`.
  - `Rows_ReadOnlyHasNoCommands`: every row's commands are empty.
- [ ] **Step 2:** Implement the `Core/` part.
- [ ] **Step 3:** `Mod.PostActivate` runs `Recover()` only when `TryLock()` is null; otherwise it logs the reason.
- [ ] **Step 4:** `Updater`: a flow `Open()` takes the lock (running `Recover` when it is newly gained), then loads the state, and sets `ReadOnlyReason` (null when all is well). `Load` runs it, and `Check` runs it first while read-only and stops if it still is. A second game shows the mods from the state it can read. `Run`, `SaveState` and the offer count respect read-only mode. The reason is logged when it changes.
- [ ] **Step 5:** `LoaderWindow`'s footer shows `ReadOnlyReason ?? LastError`.
- [ ] **Step 6:** `make -C modloader test build` passes. Commit.

### Task 5: A renamed loader folder is not updated (m3/a6f29b1)

**Files:** Modify `Core/Planner.cs`, `Updater.cs`; test `PlannerTests.cs`

- [ ] **Step 1:** Write the failing test `AutoUpdates_SkipsLoaderMissingFromItsFolder`: `LoaderVersion = null`, a newer loader in the manifest → nothing to update, and the loader row offers neither Update nor Roll back. Set `LoaderVersion` in the existing loader tests that rely on the old fallback.
- [ ] **Step 2:** Implement it. `Updater` logs once that the loader isn't in `Mods\PlateUpModLoader` and won't update itself.
- [ ] **Step 3:** `make -C modloader test build` passes. Commit.

### Task 6: Odd escapes in release.sh (l8/6c37132)

**Files:** Modify `tools/release.sh`

- [ ] **Step 1:** The raw CR in `check_refs` becomes `'\r'`, the literal newline in the `printf` format becomes `\n`, and the joined lines are split with `\`.
- [ ] **Step 2:** No CR byte is left in the file. `bash -n tools/release.sh` and `make release-test` pass. Commit.

### Task 7: Docs

**Files:** Modify `modloader/README.md`, `modloader/CHANGELOG.md`, `docs/superpowers/specs/2026-12-16-mod-loader-design.md`; delete `docs/superpowers/todo.md`

- [ ] **Step 1:** Spec and README: the Update action, the second press of Remove, one game at a time, the unreadable or corrupt state, the renamed folder.
- [ ] **Step 2:** README developer notes: keep the default manifest URL on schema 1, because released loaders reject any other schema and could not update themselves.
- [ ] **Step 3:** Add what a player notices to the changelog's 0.1.1. Delete `todo.md`; the board has the list.
- [ ] **Step 4:** Commit.

### Task 8: Check in the game (s8/ac3a036, o2/623f732)

The user plays this before the merge, on DLLs deployed from the branch. The `Check:` lines in `Player.log` show the results. Failures are fixed on the same branch.

- [ ] A successful check, then Check now again: "not modified" (304).
- [ ] Over an hour in the game: a re-check by itself, and none during a day.
- [ ] A second local player moves while the first has the window open.
- [ ] Unplug the controller with the window open: it closes.
- [ ] Roll back a mod, then press Update. Remove a mod: it takes two presses.
- [ ] Start a second game: its list is read-only, with the reason in red.
