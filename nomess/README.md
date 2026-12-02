# PlateUp No Mess

A **PlateUp** code mod that removes the floor messes that slow you down. It uses the game's built-in mod loader and needs no other mods. It changes the game in memory only, never game files or saves.

## Features

- **No floor mess.** Customers no longer leave dirty patches on the floor, and spill-causing appliances and the Halloween "constant mess" trick don't create them either. Floor patches that help you (faster floors) still appear.

The mod runs on the host. In multiplayer only the host needs it, and it affects everyone in that lobby.

## Install

1. Put `PlateUpNoMess.dll` into `<GameDir>\Mods\PlateUpNoMess\`, where `<GameDir>` is the folder that contains `PlateUp.exe`. Create the `Mods` folder if it doesn't exist. You can also build it with `make` (below).
2. Launch the game and accept the mods prompt.
3. **Check that it loaded.** `%USERPROFILE%\AppData\LocalLow\It's happening\PlateUp\Player.log` should contain `[PlateUp No Mess] PlateUp No Mess <version> loaded`, and `Blocked floor mess` once the first mess is prevented.

**Uninstall:** delete `<GameDir>\Mods\PlateUpNoMess\`.

## Build

Requirements:
- .NET SDK 6+.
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
make build      # build + dist\PlateUpNoMess-<version>.zip (same as `make`)
make deploy     # build and copy the DLL into <GameDir>\Mods (close the game first)
make clean
```

Without make, pass the path yourself:

```
dotnet build PlateUpNoMess -c Release -p:GameDir="X:\...\PlateUp\PlateUp"
```

Add `-p:Deploy=false` to skip copying the DLL into the game.

## Developer notes

- **Mod loading:** the game's `KitchenMods` loader reads every DLL in `<GameDir>\Mods\<Name>\` (and Workshop items). It creates every `IModInitializer` and adds every `IModSystem` class to the ECS world, in `SimulationSystemGroup` unless the class has `[UpdateInGroup]`, then sorts the group, so `[UpdateBefore]` / `[UpdateAfter]` work. Systems run without DOTS codegen, so use `EntityQuery` + `EntityManager`, not `Entities.ForEach`.
- **`Mod.cs`**: `IModInitializer`, only logs the version.
- **`NoFloorMess.cs`**: every floor mess starts as an entity with `CMessRequest { ID, OverwriteOtherMesses }` + `CPosition`. Sources are `GroupHandleEating` (customer mess, or `BuffedFloor` with the buff), `CreateNewSpills` (`CCausesSpills` appliances) and `ConstantMess` (Halloween trick). Vanilla `CreateNewMesses` turns one request per frame into a floor appliance, and `ID == 0` means `AssetReference.CustomerMess`. `NoFloorMess` runs `[UpdateBefore(typeof(CreateNewMesses))]` and destroys requests whose appliance has `CSlowPlayer` with `Factor < 1`. `DeterminePlayerSpeed` multiplies speed by that factor. The result per appliance ID is cached.
- **Research:** `research/decompile.sh <GameDir>` decompiles the relevant game assemblies into `research/decompiled/`, which is git-ignored. It needs `dotnet tool install -g ilspycmd`.
