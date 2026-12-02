# PlateUp No Rush

A **PlateUp** code mod that stops customer patience from ever ending your run, so you can serve everyone one by one without hurrying. It uses the game's built-in mod loader and needs no other mods. It changes the game in memory only, never game files or saves.

## Features

- **No patience losses.** The queue's patience bar and seated customers' patience bars still drain as usual, but they stop at empty. You never lose a life to patience, and nobody walks out. Effects that happen before empty still happen, for example low-patience table fires.

The mod runs on the host. In multiplayer only the host needs it, and it affects everyone in that lobby.

## Install

1. Put `PlateUpNoRush.dll` into `<GameDir>\Mods\PlateUpNoRush\`, where `<GameDir>` is the folder that contains `PlateUp.exe`. Create the `Mods` folder if it doesn't exist. You can also build it with `make` (below).
2. Launch the game and accept the mods prompt.
3. **Check that it loaded.** `%USERPROFILE%\AppData\LocalLow\It's happening\PlateUp\Player.log` should contain `[PlateUp No Rush] PlateUp No Rush <version> loaded`. It should also contain `Held queue patience at zero` / `Held customer patience at zero` once a bar first hits empty.

**Uninstall:** delete `<GameDir>\Mods\PlateUpNoRush\`.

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
make build      # build + dist\PlateUpNoRush-<version>.zip (same as `make`)
make deploy     # build and copy the DLL into <GameDir>\Mods (close the game first)
make clean
```

Without make, pass the path yourself:

```
dotnet build PlateUpNoRush -c Release -p:GameDir="X:\...\PlateUp\PlateUp"
```

Add `-p:Deploy=false` to skip copying the DLL into the game.

## Developer notes

- **Mod loading:** the game's `KitchenMods` loader reads every DLL in `<GameDir>\Mods\<Name>\` (and Workshop items). It creates every `IModInitializer` and adds every `IModSystem` class to the ECS world, in `SimulationSystemGroup` unless the class has `[UpdateInGroup]`, then sorts the group, so `[UpdateBefore]` / `[UpdateAfter]` work. Systems run without DOTS codegen, so use `EntityQuery` + `EntityManager`, not `Entities.ForEach`.
- **How it works:** vanilla subtracts patience and checks for zero in the same update, so nothing can catch the timer exactly at zero. Instead, a guard system runs right before each vanilla timer system. It raises any active `CPatience.RemainingTime` below a per-frame floor up to that floor (`PatienceFloor.cs`). The floor is twice the most this frame's update can subtract, with a minimum of `1e-4`, so the zero check never fires. A companion system (`CapQueuePatience` / `CapCustomerPatience`) runs right after the vanilla system and sets a lifted timer back to `1e-4`, so the bar stays at empty even after a frame hitch, when the floor is larger than the real drain.
- **`HoldQueuePatience.cs`** runs before `UpdateQueuePatience` and guards the `SQueueMarker` singleton's `CPatience`. When it drops below 0, vanilla resets the timer and creates a `CLoseLifeEvent`. Floor: `2 · (dt + negative boost seconds) · max(LastUpdateRate, 20 / QueuePatienceTime) · playerFactor`. 20 = darkness ×2 · snow ×2 · queue-length cap ×5.
- **`HoldCustomerPatience.cs`** runs before `UpdateCustomerImpatience` and guards customer groups not already leaving. It is ordered after `CustomersOnFireLosePatience`, which also drains patience and so must not run between the guard and `UpdateCustomerImpatience`. At `<= 0`, vanilla adds `CGroupStartLeaving` and either a `CLoseLifeEvent` or broken table parts (`DestroyTableIfLeave`). Floor: `2 · dt · 4 · playerFactor / Patience[reason]`, where ×4 is "watched in the room". Thinking and Eating have no active patience timer, so they are never touched.
- **Research:** `research/decompile.sh <GameDir>` decompiles the relevant game assemblies into `research/decompiled/`, which is git-ignored. It needs `dotnet tool install -g ilspycmd`.
