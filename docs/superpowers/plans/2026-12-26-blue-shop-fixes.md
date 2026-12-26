# Blue Shop Fixes Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Clear the open code follow-ups of PlateUp Blue Shop and prepare version 0.1.1.

**Architecture:** The open/close decisions of the picker move from `PickerMenu`, `ApplyPick` and `PingOpensPicker` into one pure, tested class, `PickerFlow`, which replaces `MenuLifecycle`. The rest are local fixes.

**Tech Stack:** C# netstandard2.1 against PlateUp's `Managed` DLLs, Unity IMGUI, xunit on net8.0, GNU make.

**Spec:** `docs/superpowers/specs/2026-12-15-blue-shop-design.md`

## Global Constraints

- No Harmony, no KitchenLib, no DOTS codegen, no game file or save changes.
- Pure classes have no game references and are linked into `PlateUpBlueShop.Tests`.
- No code for changing cards during the day: the game's `MorningCleanUpShops` destroys everything for sale when the day starts, and the picker closes when its card is gone.
- `KeyRepeat` stays a separate copy in each mod; both get the same fix and test.

## Review Focus

- The world is torn down with the picker open: the picker closes, and the player's input lock is released.
- The card disappears after a pick, before it is applied: the pick is dropped, and nothing throws.
- A controller is unplugged with the picker open: the picker closes, so other players can open theirs.
- A second player pings a card that can't be changed while the picker is open: the usual popup shows.
- A picture fails to load once: it is tried again the next time the picker opens, not every frame.

---

### Task 1: Cap held scrolling (p6/d9155ba)

**Files:** Modify `blueshop/PlateUpBlueShop/KeyRepeat.cs`; test `blueshop/PlateUpBlueShop.Tests/KeyRepeatTests.cs`

- [ ] **Step 1:** Replace the test `LongFrame_RepeatsSeveralTimes` with:

```csharp
[Fact]
public void LongFrame_MovesAtMostTwoSteps()
{
    var r = new KeyRepeat(0.5f, 0.1f);
    r.Update(true, 0f);
    Assert.Equal(2, r.Update(true, 5f));
    Assert.Equal(0, r.Update(true, 0.05f)); // the rest of the hitch is forgotten
    Assert.Equal(1, r.Update(true, 0.05f));
}
```

- [ ] **Step 2:** `make -C blueshop test` fails on it.
- [ ] **Step 3:** Add `private const int MaxSteps = 2;`. After that many steps, set the wait to one interval.
- [ ] **Step 4:** `make -C blueshop test` passes. Commit.

### Task 2: One tested class for the picker's open/close logic (n9/a6c1517, u5/95776f5, u0/871a3e5)

**Files:**
- Create: `blueshop/PlateUpBlueShop/PickerFlow.cs`, `blueshop/PlateUpBlueShop.Tests/PickerFlowTests.cs`
- Delete: `MenuLifecycle.cs` and its tests
- Modify: `PickerMenu.cs`, `ApplyPick.cs`, `PingOpensPicker.cs`, `PickerBridge.cs`, the tests csproj

**Interfaces:**

```csharp
public enum MenuStep { None, Free, Activate, Close }
public enum CardStep { None, Abandon, Fill, Apply }
public enum PingStep { Ignore, Open, Swallow }
public static class PickerFlow
{
    public static MenuStep Menu(bool active, bool isOpen, bool closeRequested, bool hasEntries, bool ownerPresent);
    public static CardStep Card(bool isOpen, bool hasPick, bool cardValid, bool hasEntries);
    public static PingStep Ping(bool changeableCard, bool localPlayer, bool busy);
}
```

- [ ] **Step 1:** Write the failing tests:
  - `Menu`, not active: closed → `None`; open without entries → `None`; open with entries → `Activate`; open with a close request, with or without entries → `Free`.
  - `Menu`, active: open and owner present → `None`; close requested, not open, or owner absent → `Close`.
  - `Card`: neither open nor a pick → `None`; open or a pick, with an invalid card → `Abandon`; open without entries → `Fill`; closed with a pick → `Apply`; open with entries → `None`.
  - `Ping`: not changeable, or not a local player → `Ignore`, busy or not; both true → `Open` when free, `Swallow` when busy.
- [ ] **Step 2:** Implement `PickerFlow` and make the tests pass.
- [ ] **Step 3:** Use it. `PingOpensPicker.IsPossible` is true for `Open` and `Swallow`; `Perform` does nothing for `Swallow`, so the vanilla popup is skipped too. Outside the kitchen the ping stays impossible.
- [ ] **Step 4:** Add `PickerBridge.Reset()`, which clears every field, and call it from `ApplyPick.OnDestroy`. An active menu then closes on its next `Update`, because the picker is no longer open.
- [ ] **Step 5:** `OwnerPresent()` also requires `!IsPlayerDisconnected(_playerId)`.
- [ ] **Step 6:** `make -C blueshop test build` passes. Commit.

### Task 3: Picker menu cleanups (q7/19b0dfb, u6/1263797, n7/c381647)

**Files:** Modify `blueshop/PlateUpBlueShop/PickerMenu.cs`

- [ ] **Step 1:** Remove `_skipFirstInput`: the ping button isn't a menu button, and the press happened frames earlier.
- [ ] **Step 2:** Build the three `GUIStyle`s in `EnsureStyles(int fontSize)`, only when the font size changes.
- [ ] **Step 3:** When the picker opens, drop cached icons that are null or destroyed, so they are loaded again.
- [ ] **Step 4:** `make -C blueshop build` passes. Commit.

### Task 4: Decompile script, docs and version (g8/cab2b5e)

**Files:** Modify `blueshop/research/decompile.sh`, `blueshop/README.md`, `blueshop/CHANGELOG.md`, `blueshop/version.txt`, `docs/superpowers/specs/2026-12-15-blue-shop-design.md`

- [ ] **Step 1:** Add `Controllers` to the assembly list, and update the README's Research note.
- [ ] **Step 2:** Spec: a second ping on a changeable card does nothing while a picker is open; the game clears cards for sale at day start, which closes the picker.
- [ ] **Step 3:** Version `0.1.1`, with a changelog entry that lists only what a player notices.
- [ ] **Step 4:** Run the script against the game folder; `Controllers/` appears in the output. `make -C blueshop test build` passes. Commit.

### Task 5: Check in the game (h0/e6c0e24, r5/6f1c91c, a0/2dc1012, r1/98dc04d)

The user plays this before the merge, on DLLs deployed from the branch. Failures are fixed on the same branch.

- [ ] With "require ping for blueprint info" on, ping a card: no popup shows behind the picker.
- [ ] Start the day with the picker open: it closes, and the player can move.
- [ ] Quit to HQ with the picker open: it closes, and the player can move.
- [ ] A second player pings a card while the picker is open: nothing happens.
- [ ] Unplug the controller with the picker open: it closes.
