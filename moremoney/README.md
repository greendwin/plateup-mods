# PlateUp More Money

A **PlateUp** code mod that multiplies the money you earn by a ratio you choose, 2× by default, so a run has more money to spend. It uses the game's built-in mod loader and needs no other mods. It changes the game in memory only, never game files or saves.

## Features

- **Earnings multiplier.** Money you earn is multiplied by a ratio, 2× by default. That covers customer payments, drinks, satisfaction bonuses, nightly grants, pay-after-use appliances and income from other mods. On-screen popups and the end-of-day breakdown show the normal amounts; your total gets the bonus.
- **Not multiplied:** the starting money, Halloween treat money, the minimum-money top-up, and the money a loaded save already had. Spending is never touched.

The mod runs on the host. In multiplayer only the host needs it, and it affects everyone in that lobby.

## Install

1. Put `PlateUpMoreMoney.dll` into `<GameDir>\Mods\PlateUpMoreMoney\`, where `<GameDir>` is the folder that contains `PlateUp.exe`. Create the `Mods` folder if it doesn't exist. You can also build it with `make` (below).
2. Launch the game and accept the mods prompt.
3. **Check that it loaded.** `%USERPROFILE%\AppData\LocalLow\It's happening\PlateUp\Player.log` should contain `[PlateUp More Money] PlateUp More Money <version> loaded, ratio 2`. It should also contain `Multiplied earnings: +X became +2X` the first time you earn money.

**Uninstall:** delete `<GameDir>\Mods\PlateUpMoreMoney\`.

## Configuration

On first launch the mod creates `<GameDir>\Mods\PlateUpMoreMoney\PlateUpMoreMoney.cfg`:

```
Ratio = 2
```

- Fractions are allowed, for example `Ratio = 1.5`. Use `.` as the decimal point.
- Values below 1 reduce earnings (`0.5` halves them). `1` is vanilla.
- An invalid value, or one that's 0 or less, logs a warning and uses 2.
- Restart the game after editing the file.

## Build

Requirements:
- .NET SDK 8+ (the tests target net8.0; the mod itself targets netstandard2.1).
- GNU make (for example `choco install make`).
- PlateUp installed. The project compiles against `<GameDir>\PlateUp_Data\Managed`.

Set your game path once in a git-ignored `local.mk`:

```
copy local.mk.example local.mk
```
```make
# keep comments on their own lines: make keeps trailing spaces
GAME_DIR = C:/Program Files (x86)/Steam/steamapps/common/PlateUp/PlateUp
```

```
make build      # build + dist\PlateUpMoreMoney-<version>.zip (same as `make`)
make test       # unit tests for the money math and config parsing (no game needed)
make deploy     # build and copy the DLL into <GameDir>\Mods (close the game first)
make clean
```

Without make, pass the path yourself:

```
dotnet build PlateUpMoreMoney -c Release -p:GameDir="X:\...\PlateUp\PlateUp"
```

Add `-p:Deploy=false` to skip copying the DLL into the game.

## Developer notes

- **Mod loading:** the game's `KitchenMods` loader reads every DLL in `<GameDir>\Mods\<Name>\` (and Workshop items). It creates every `IModInitializer` and adds every `IModSystem` class to the ECS world, in `SimulationSystemGroup` unless the class has `[UpdateInGroup]`, then sorts the group, so `[UpdateBefore]` / `[UpdateAfter]` work. Systems run without DOTS codegen, so use `EntityQuery` + `EntityManager`, not `Entities.ForEach`.
- **How it works:** income comes from many vanilla systems, several of them code-generated jobs, so instead of hooking each one, `MultiplyEarnings` watches the `SMoney` singleton. It remembers the last amount it saw (the baseline); when the amount has risen, it adds `(ratio − 1) ×` the rise, carrying the fractional part so 1.5× is exact over time (`Earnings.cs`). When `SMoney` first appears or its entity changes (save load, new run), it only re-baselines. If money is spent and earned in the same frame, only the net rise is multiplied.
- **Exclusions:** `ExcludeGrants.cs` brackets `ProvideStartingMoney` (+50 on a new run), `ProvideTreatMoney` (+250 on a Halloween run) and `GrantMinimumMoney` (top-up to the minimum) with a system right before and right after each. The pair measures what the vanilla system changed and adds it to the watcher's baseline, so it is never multiplied. The watcher is ordered before every bracket: running between a Before and its After would multiply the grant first.
- **Saves:** a full save moves entities to a temp world and back, so `SMoney` gets a new entity and the watcher re-baselines (dropping the carried fraction, under one coin) after each save, not only after a load.
- **Config:** `RatioConfig.cs` parses the file (invariant culture, `#` comments, case-insensitive key); `Mod.cs` locates it next to the DLL and creates it if missing.
- **Research:** `research/decompile.sh <GameDir>` decompiles the relevant game assemblies into `research/decompiled/`, which is git-ignored. It needs `dotnet tool install -g ilspycmd`.
