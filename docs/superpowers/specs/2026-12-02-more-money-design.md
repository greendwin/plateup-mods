# PlateUp More Money — design

## Intent

A PlateUp code mod that multiplies the money you earn by a ratio you set, 2× by default, so a run has more money to spend.

## Goals

- Every time the restaurant's money (`SMoney.Amount`) goes up from earnings, add `(ratio − 1) ×` that increase on top. This covers customer payments, drinks, satisfaction bonuses, nightly grants, pay-after-use appliances, and income from other mods.
- The ratio is read at startup from a text file next to the DLL. If the file is missing, the mod creates it with the default value of 2.
- Follows the No Mess / No Rush build structure exactly. The folder is `moremoney/` and the project is `PlateUpMoreMoney`. The log prefix is `[PlateUp More Money]`.

## Non-goals

- Making the "+$" popups or the end-of-day money breakdown show the multiplied amounts. They keep showing the vanilla amounts.
- Changing prices or costs.
- A settings menu inside the game.

## Anti-goals

- Multiplying money that isn't earned: loading a save, the starting money (`ProvideStartingMoney`, +50), or the minimum-money top-up (`GrantMinimumMoney`). Spending money is never touched.
- Changing game files or saves, or depending on another mod (Harmony, KitchenLib).

## Constraints

- Uses the game's built-in `KitchenMods` loader with `IModInitializer` and `IModSystem`, and runs on the host only. Uses `EntityQuery` + `EntityManager` with no DOTS codegen, the same as the other mods.

## Approaches

1. **Watch the money total (chosen).** One system remembers the last amount it saw. When the amount goes up, it adds the extra. That's one small system, and it covers every income source, including new ones. The cost is that popups and breakdowns show vanilla numbers, and if money is spent and earned in the same frame, only the net gain is multiplied (rare and small).
2. *Scale each income source where it happens.* The popups would match, but it means handling 7+ systems, several of which are code-generated jobs we can't hook into cleanly. Rejected.

## How it works (decided)

- `Mod.cs` reads the ratio from `PlateUpMoreMoney.cfg` next to the DLL (one line: `Ratio = 2`). It logs `PlateUp More Money <version> loaded, ratio <r>`. An invalid value or a value ≤ 0 logs a warning and falls back to 2.
- `MultiplyEarnings` system: if `SMoney` exists and it has a baseline, then `delta = Amount − last`. When `delta > 0`, it adds `delta × (ratio − 1)` and keeps the fractional remainder for next time, so 1.5× is exact over time. Then it stores the new amount as the baseline. A ratio below 1 reduces earnings, and that works the same way.
- **Baseline resets** (no multiplying on that frame): when the system first sees `SMoney`, when the `SMoney` entity changes (save load or new run), and on the frames when starting money or the minimum top-up are given.
- Logs once on the first multiplied increase.

## Left to the builder

- How to find the DLL's folder: use `Assembly.Location`, and fall back to `<GameDir>/Mods/PlateUpMoreMoney/` if it's empty.
- How to detect the starting-money and minimum-top-up frames. For example, order the watcher right after those systems and re-baseline when they changed the amount, or check `SProvided` appearing.
- Which group and order to run in, so the watcher sees each increase once per frame.
- Testing is manual in-game. Serve a group: the money should go up by twice the popup amount. Load a save: the money shouldn't change. Start a new run: you should get +50, not +100.
