# PlateUp Keep Garage

A **PlateUp** code mod that makes garage crates reusable. A crate you take into a run no longer gets used up: it comes back to the garage, so your collection grows from run to run and you pick your best two each time. It uses the game's built-in mod loader and needs no other mods. It changes the game in memory only, never game files or saves.

## Features

- **Crates come back.** When a run starts, every crate on a loadout pedestal still arrives as a parcel on day one, as in vanilla, and a copy goes back to the garage inbox at HQ. It doesn't matter how the run ends: win, lose or quit.
- **Nothing else changes.** End-of-run reward crates still arrive as usual. The Workshop still uses up the 3 crates it combines into 1. A crate you lift off a pedestal by hand is just moved, not copied. Greenhouse plants are kept by the game already and aren't copied.

The mod runs on the host. In multiplayer only the host needs it, and it affects everyone in that lobby.

## Install

1. Put `PlateUpKeepGarage.dll` into `<GameDir>\Mods\PlateUpKeepGarage\`, where `<GameDir>` is the folder that contains `PlateUp.exe`. Create the `Mods` folder if it doesn't exist. You can also build it with `make` (below).
2. Launch the game and accept the mods prompt.
3. **Check that it loaded.** `%USERPROFILE%\AppData\LocalLow\It's happening\PlateUp\Player.log` should contain `[PlateUp Keep Garage] PlateUp Keep Garage <version> loaded`. When a run starts with crates on the pedestals, it should also contain `Returned <name> to the garage` once per crate.

**Uninstall:** delete `<GameDir>\Mods\PlateUpKeepGarage\`. Crates already returned stay in your garage.

## Build

Requirements:
- .NET SDK 6+ (the unit tests need .NET 8).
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
make build      # build + dist\PlateUpKeepGarage-<version>.zip (same as `make`)
make test       # run the unit tests (no game needed)
make deploy     # build and copy the DLL into <GameDir>\Mods (close the game first)
make clean
```

Without make, pass the path yourself:

```
dotnet build PlateUpKeepGarage -c Release -p:GameDir="X:\...\PlateUp\PlateUp"
```

Add `-p:Deploy=false` to skip copying the DLL into the game.

## Developer notes

- **Mod loading:** the game's `KitchenMods` loader reads every DLL in `<GameDir>\Mods\<Name>\` (and Workshop items). It creates every `IModInitializer` and adds every `IModSystem` class to the ECS world, in `SimulationSystemGroup` unless the class has `[UpdateInGroup]`, then sorts the group, so `[UpdateBefore]` / `[UpdateAfter]` work. Systems run without DOTS codegen, so use `EntityQuery` + `EntityManager`, not `Entities.ForEach`.
- **What a crate is:** a garage crate is a `CUpgrade { ID, IsFromLevel }` entity with `CPersistThroughSceneChanges`. That is all the save keeps (`PackSaveUpgrades`). Vanilla `GrantUpgrades` adds the crate components (`CCrate`, `CPersistentItem`, `CCrateAppliance`), and `SetUpItems` puts a crate without a slot into the garage inbox.
- **How it works:** vanilla `BeginRestaurant` turns pedestal crates into starting items (the day-one parcels) and deletes them, then starts the transition to the kitchen. `ReturnPedestalCrates` runs right after it in HQ. Every frame it records the `CUpgrade` crates held by `CItemPedestal` holders. On the frame a recorded crate's entity has lost its `CUpgrade` (it can't check that the entity is gone: `CLinkedView` is a system-state component, so a destroyed crate lingers with only that until the view system cleans it up) and `SPerformSceneTransition` points at the kitchen, it creates a new bare `CUpgrade` + `CPersistThroughSceneChanges` entity, the same thing a save load creates, and the game rebuilds the crate in the inbox at the next HQ visit. The copy has no position, so `DestroyDuplicatedCrates` ignores it. While any transition is in progress it records nothing, so each crate is returned once. The pure decision (`CrateReturn.cs`) has unit tests.
- **Inbox queue:** the inbox shows one crate and marks the rest `CInInboxQueue`. The mark outlives the inbox and its queue when the scene is cleared, and `SetUpItems` skips marked crates, so they would stay hidden until a restart. HQ keeps running during the transition fade, so this hit the second returned crate. `RequeueInboxCrates` removes the mark just before `ClearScene`.
- **What is never copied:** a crate lifted off a pedestal (its entity is still a `CUpgrade`), plants (vanilla keeps them) and speedrun starts (vanilla skips the pedestals and deletes nothing).
- **Research:** `research/decompile.sh <GameDir>` decompiles the relevant game assemblies into `research/decompiled/`, which is git-ignored. It needs `dotnet tool install -g ilspycmd`.
