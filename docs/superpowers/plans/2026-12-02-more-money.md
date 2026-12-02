# PlateUp More Money Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** A PlateUp mod that multiplies every increase in the restaurant's money by a ratio (default 2), read from `PlateUpMoreMoney.cfg` next to the DLL.

**Architecture:** One `IModSystem` (`MultiplyEarnings`) remembers the last `SMoney.Amount` it saw, and whenever the amount has risen, it adds `delta × (ratio − 1)`, carrying the fractional remainder. Two pairs of tiny bracket systems run around `ProvideStartingMoney` and `GrantMinimumMoney`. They add whatever those systems changed to the watcher's baseline, so starting money and the minimum top-up are never multiplied. The money math and the config parsing are pure C# (no Unity types) and are unit-tested in a separate xunit project. Everything else is checked by building and in-game.

**Tech Stack:** C# netstandard2.1, Unity.Entities (no DOTS codegen), the game's `KitchenMods` loader, GNU make + dotnet SDK 8 + PowerShell. Tests use xunit on net8.0.

**Spec:** `docs/superpowers/specs/2026-12-02-more-money-design.md`

## Global Constraints

- Folder `moremoney/`. The project, assembly, namespace and game mod folder are `PlateUpMoreMoney`. The mod name is `PlateUp More Money`, and the log prefix is `[PlateUp More Money]`.
- `moremoney/version.txt` = `0.1.0` is the only source of the version.
- The mod DLL depends only on game assemblies. No Harmony, no KitchenLib. xunit is used only by the test project and is never shipped.
- Systems use `GenericSystemBase, IModSystem` with `EntityQuery` + `EntityManager`, never `Entities.ForEach`. They run on the host only.
- The config file is `PlateUpMoreMoney.cfg` with the line `Ratio = 2`. The default ratio is `2`. A missing file gets created with the default. A value that's invalid or ≤ 0 logs a warning and uses 2.
- Never multiply: save loads, the starting money (`ProvideStartingMoney`, +50), or the minimum top-up (`GrantMinimumMoney`). Never touch decreases (spending).
- Verified in the decompiled code: `GameSystemBase`, `RestaurantSystem`, `ProvideStartingMoney` and `GrantMinimumMoney` have no `[UpdateInGroup]`. They are in `SimulationSystemGroup`, the same group as the mod systems, so `[UpdateBefore/After]` works without a group attribute.

## Review Focus

1. **Loading a save, or going from HQ into a restaurant.** `SMoney` appears with its saved value, and that must not count as earnings. The first sighting and any change of the `SMoney` entity re-baseline with no bonus. Checked in Task 2's code and in Task 3's in-game check.
2. **Fractional ratio (1.5), many small payments.** The total should match `ratio × earned` within 1 coin. Pinned by the `Earnings` tests in Task 1.
3. **Ratio below 1 (0.5).** The bonus is negative, but money must never drop below what it was before that payment. Pinned by a Task 1 test.
4. **Config file with comments, spaces, a different case, a comma as the decimal separator, or junk.** It must parse with invariant culture. Junk, ≤ 0, NaN or Infinity fall back to 2. Pinned by the `RatioConfig` tests in Task 1.
5. **Spending and earning in the same frame.** Only the net increase is multiplied. This is accepted by the spec. There's no test for it, but the reviewer should confirm that decreases never produce a bonus.

---

### Task 1: Scaffold + pure money math and config parsing, with tests

**Files:**
- Create: `moremoney/` with `.gitignore`, `Makefile`, `local.mk.example`, `version.txt`, `README.md` and `CHANGELOG.md` (title lines only for now), `research/decompile.sh`, `PlateUpMoreMoney/PlateUpMoreMoney.csproj`, `PlateUpMoreMoney/Mod.cs`. All are copied from `norush/` with `PlateUpNoRush` → `PlateUpMoreMoney` and `PlateUp No Rush` → `PlateUp More Money`.
- Copy (git-ignored): `norush/local.mk` → `moremoney/local.mk`
- Create: `PlateUpMoreMoney/Earnings.cs`, `PlateUpMoreMoney/RatioConfig.cs`
- Test: `moremoney/PlateUpMoreMoney.Tests/PlateUpMoreMoney.Tests.csproj`, `EarningsTests.cs`, `RatioConfigTests.cs`

**Interfaces:**
- Produces, in namespace `PlateUpMoreMoney`. Both are `public static`, with no `UnityEngine`/`Unity.*` usings:
  - `Earnings.Bonus(int delta, float ratio, ref float remainder) -> int`. It returns 0 when `delta <= 0`. Otherwise `exact = delta * (ratio - 1) + remainder` and `bonus = (int)Math.Floor(exact)`, with the remainder set to `exact - bonus`. When `ratio < 1`, it clamps so that `bonus >= -delta`.
  - `RatioConfig.DefaultRatio = 2f` (const), `RatioConfig.FileName = "PlateUpMoreMoney.cfg"` (const), and `RatioConfig.DefaultFileText` (const string): a `#` comment line explaining the ratio, then `Ratio = 2`.
  - `RatioConfig.TryParse(string text, out float ratio) -> bool`. It skips blank lines and `#` comments, finds the `ratio` key (case-insensitive, `=` with optional spaces) and parses with `CultureInfo.InvariantCulture`. It returns false, with `ratio = DefaultRatio`, when the key is missing, unparsable, ≤ 0, NaN or Infinity.
- The test csproj (net8.0, xunit + xunit.runner.visualstudio + Microsoft.NET.Test.Sdk) compiles `../PlateUpMoreMoney/Earnings.cs` and `../PlateUpMoreMoney/RatioConfig.cs` with `<Compile Include=... Link=...>`. It doesn't reference the mod project or the game DLLs, so the tests run without `GAME_DIR`.

- [ ] **Step 1:** Scaffold `moremoney/` from `norush/` as listed above. `Mod.cs` stays the copied version for now (it logs that it loaded). Add a Makefile target `test: ; "$(DOTNET)" test PlateUpMoreMoney.Tests -nologo -v:minimal`, add it to `.PHONY`, and add a `make test` line to the header comment. Make sure the test project directory isn't inside `PlateUpMoreMoney/`, so the mod's SDK glob doesn't pick it up.
- [ ] **Step 2:** Write the failing tests:

```csharp
// EarningsTests
[Fact] void Double_AddsDelta()           { float r = 0; Assert.Equal(18, Earnings.Bonus(18, 2f, ref r)); }
[Fact] void Decrease_NoBonus()           { float r = 0; Assert.Equal(0, Earnings.Bonus(-30, 2f, ref r)); Assert.Equal(0, Earnings.Bonus(0, 2f, ref r)); }
[Fact] void RatioOne_NoBonus()           { float r = 0; Assert.Equal(0, Earnings.Bonus(25, 1f, ref r)); }
[Fact] void OnePointFive_CarriesRemainder()
{   float r = 0; int total = 0;
    for (int i = 0; i < 10; i++) total += Earnings.Bonus(3, 1.5f, ref r);   // 10 × 1.5
    Assert.Equal(15, total); }
[Fact] void Half_NeverBelowPrevious()
{   float r = 0; int b = Earnings.Bonus(5, 0.5f, ref r);
    Assert.InRange(b, -5, 0); Assert.InRange(5 + b, 0, 5); }
[Fact] void Ten_ScalesLarge()            { float r = 0; Assert.Equal(900, Earnings.Bonus(100, 10f, ref r)); }

// RatioConfigTests: each asserts the bool result and the ratio
TryParse("Ratio = 3")                    -> true,  3
TryParse("# comment\n\n  ratio=1.5  ")   -> true,  1.5
TryParse("RATIO = 2.25\r\n")             -> true,  2.25
TryParse("Ratio = 1,5")                  -> false, 2     // invariant culture only
TryParse("Ratio = 0") / "Ratio = -1" / "Ratio = NaN" / "Ratio = Infinity" / "Ratio = abc" / "" -> false, 2
TryParse(RatioConfig.DefaultFileText)    -> true,  2
```

- [ ] **Step 3:** Run `make test` in `moremoney/`. Expected: it fails to compile because `Earnings` and `RatioConfig` aren't defined yet.
- [ ] **Step 4:** Implement `Earnings.cs` and `RatioConfig.cs` to the interfaces above.
- [ ] **Step 5:** Run `make test`. Expected: all tests pass. Then run `make build`. Expected: 0 errors and `Created dist/PlateUpMoreMoney-0.1.0.zip`.
- [ ] **Step 6:** Commit: `feat(moremoney): scaffold mod with earnings math and ratio config`.

### Task 2: Config loading + earnings watcher systems

**Files:**
- Modify: `moremoney/PlateUpMoreMoney/Mod.cs`
- Create: `moremoney/PlateUpMoreMoney/MultiplyEarnings.cs`, `moremoney/PlateUpMoreMoney/ExcludeGrants.cs`

**Interfaces:**
- Consumes: `Earnings.Bonus`, `RatioConfig.*` (Task 1).
- Produces:
  - `Mod.Ratio` (`internal static float`, set in `PostActivate` before anything logs `loaded`)
  - `MultiplyEarnings.Exclude(int change)` (`internal`, adds `change` to the baseline)

- [ ] **Step 1:** In `Mod.PostActivate`, resolve the directory as `Path.GetDirectoryName(typeof(Mod).Assembly.Location)`. If that's empty, fall back to `Path.Combine(Application.dataPath, "..", "Mods", "PlateUpMoreMoney")`.
  - If `PlateUpMoreMoney.cfg` is missing, write `RatioConfig.DefaultFileText` to it.
  - Read the file and call `TryParse`. If it returns false, log `Invalid or missing Ratio in <path>, using 2`.
  - If reading or writing throws, log the exception message and use the default.
  - Set `Ratio`, then log `PlateUp More Money <version> loaded, ratio <r>`, formatted with invariant culture.
- [ ] **Step 2:** Implement `MultiplyEarnings : GenericSystemBase, IModSystem` with no ordering attributes. It's state-based, so the order doesn't matter. Its state is `Entity _moneyEntity`, `int _baseline`, `float _remainder` and `bool _loggedFirst`. Each `OnUpdate`:
  - If the `SMoney` query is empty, set `_moneyEntity = Entity.Null` and return.
  - If the singleton entity differs from `_moneyEntity`, store the new entity, set `_baseline = amount` and `_remainder = 0`, and return.
  - Otherwise `delta = amount - _baseline` and `bonus = Earnings.Bonus(delta, Mod.Ratio, ref _remainder)`. If `bonus != 0`, set `SMoney.Amount = amount + bonus`.
  - The first time a bonus is applied, log `Multiplied earnings: +<delta> became +<delta+bonus>; further ones are not logged`.
  - Set `_baseline` to the final amount.
  - `Exclude(int change)` does `_baseline += change`. It's a no-op while `_moneyEntity == Entity.Null`.
- [ ] **Step 3:** In `ExcludeGrants.cs`, implement four `GenericSystemBase, IModSystem` classes:
  - `ExcludeStartingMoneyBefore` with `[UpdateBefore(typeof(ProvideStartingMoney))]`
  - `ExcludeStartingMoneyAfter` with `[UpdateAfter(typeof(ProvideStartingMoney))]`
  - `ExcludeMinimumMoneyBefore` with `[UpdateBefore(typeof(GrantMinimumMoney))]`
  - `ExcludeMinimumMoneyAfter` with `[UpdateAfter(typeof(GrantMinimumMoney))]`

  Each "Before" stores `SMoney.Amount`, or `int.MinValue` if `SMoney` doesn't exist. Each "After" reads the amount again, and if both reads exist and differ, calls `World.GetOrCreateSystem<MultiplyEarnings>().Exclude(after - before)`. "After" reaches its "Before" with `World.GetOrCreateSystem<...Before>()`. Don't use `RequireForUpdate`: "Before" has to run even when `SMoney` is missing, so "After" can see it being created (and the watcher's first-sighting rule already covers that case).
- [ ] **Step 4:** Run `make test && make build`. Expected: tests pass, 0 errors, zip created.
- [ ] **Step 5:** Commit: `feat(moremoney): multiply money increases by configured ratio`.

### Task 3: Docs + in-game check

**Files:**
- Modify: `moremoney/README.md`, `moremoney/CHANGELOG.md`

- [ ] **Step 1:** Write `README.md` in the same structure and tone as `norush/README.md`:
  - **Features:** "Money you earn is multiplied by a ratio, 2× by default. On-screen popups and the end-of-day breakdown show the normal amounts; your total gets the bonus." Mention that it runs on the host.
  - **Install:** add the load check `[PlateUp More Money] PlateUp More Money <version> loaded, ratio 2`.
  - **Configuration:** `<GameDir>\Mods\PlateUpMoreMoney\PlateUpMoreMoney.cfg`, `Ratio = 2`. Fractions are allowed (`1.5`), with `.` as the decimal point. Values below 1 reduce earnings. Restart the game after editing the file. Starting money, the minimum top-up and loaded saves aren't multiplied.
  - **Build:** add `make test`.
  - **Developer notes:** the watcher and baseline approach, and the exclusion brackets.
- [ ] **Step 2:** `CHANGELOG.md`: `## [0.1.0] - 2026-12-02`, `### Added`, with one bullet for **Earnings multiplier** and one for **Config file**.
- [ ] **Step 3:** Run `make deploy` with the game closed, then check in-game. Ask the user to run these steps if you can't. Expected:
  - (a) `Player.log` has the loaded line with `ratio 2`, and the `.cfg` was created.
  - (b) New run: the money shows the normal starting amount, not double the +50.
  - (c) Serve a group whose popup says +X: the total rises by 2X, and the "Multiplied earnings" log line appears once.
  - (d) Save, quit and reload: the money is unchanged.
  - (e) Set `Ratio = 1.5`, restart and serve: the rise is about 1.5X.
- [ ] **Step 4:** Commit: `docs(moremoney): README and changelog for 0.1.0`.
