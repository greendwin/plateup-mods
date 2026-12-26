# PlateUp Blue Shop

A **PlateUp** code mod that lets you choose your blueprints. Ping a blueprint card in the kitchen and a list of every basic blueprint opens: pick one and the card turns into it. You no longer have to hope the shop rolls what you need, so the only limits are your money and upgrading blueprints yourself. It uses the game's built-in mod loader and needs no other mods. It changes the game in memory only, never game files or saves.

## Features

- **Pick any basic blueprint.** Ping a blueprint card that is for sale and a list opens with every basic blueprint the shop could offer you, with its picture and price. Move with up/down (hold to scroll), confirm to pick, back to cancel. The card changes on the spot and you buy it as usual, by holding interact.
- **Prices keep the card's discount.** The new price is the new blueprint's base cost scaled by the same ratio as the card's current price, rounded up. A discounted card stays discounted, and a copy card stays a copy.
- **What can't be changed:** free cards, decorations and special-event cards don't open the list. Upgraded blueprints aren't in the list: you still get those by upgrading with the blueprint desk. Blueprints removed from the shop pool aren't in it either.
- **Looking still works.** Just looking at a card shows the usual info popup. Only a real ping opens the list.
- **Split-screen friendly.** Only the player who pinged is held in place while their list is open, and only one list is open at a time: until it closes, another local player's ping on a card that can be changed does nothing.

The mod runs on the host. Only local players (the host's own controllers and keyboard) can open the list; online guests' pings work as in vanilla.

## Install

1. Put `PlateUpBlueShop.dll` into `<GameDir>\Mods\PlateUpBlueShop\`, where `<GameDir>` is the folder that contains `PlateUp.exe`. Create the `Mods` folder if it doesn't exist. You can also build it with `make` (below).
2. Launch the game and accept the mods prompt.
3. **Check that it loaded.** `%USERPROFILE%\AppData\LocalLow\It's happening\PlateUp\Player.log` should contain `[PlateUp Blue Shop] PlateUp Blue Shop <version> loaded`. After a pick it should also contain `Changed <old> to <new> for $<price>`.

**Uninstall:** delete `<GameDir>\Mods\PlateUpBlueShop\`. Cards you already changed stay as they are.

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
make build      # build + dist\PlateUpBlueShop-<version>.zip (same as `make`)
make test       # run the unit tests (no game needed)
make deploy     # build and copy the DLL into <GameDir>\Mods (close the game first)
make clean
```

Without make, pass the path yourself:

```
dotnet build PlateUpBlueShop -c Release -p:GameDir="X:\...\PlateUp\PlateUp"
```

Add `-p:Deploy=false` to skip copying the DLL into the game.

## Developer notes

- **Mod loading:** the game's `KitchenMods` loader reads every DLL in `<GameDir>\Mods\<Name>\`. It creates every `IModInitializer` and adds every `IModSystem` class to the ECS world, then sorts the group, so `[UpdateBefore]` / `[UpdateAfter]` work. Systems run without DOTS codegen, so use `EntityQuery` + `EntityManager`.
- **What a card is:** a blueprint card is an entity with `CApplianceBlueprint { Appliance, IsCopy }`, `CForSale { Price }` and, when it shows its info, `CShowApplianceInfo`. Changing those components in place updates the card's picture and price; it doesn't need to be recreated.
- **The pool:** the list is built from the shop builder's `CShopBuilderOption` entities: not `IsRemoved`, not `SellAsUpgrade`, and either a staple or tagged with the default shopping tag. Entries are sorted by name (`BlueprintRules.cs`, unit-tested).
- **Price rule:** `ceil(newBase × cardPrice / currentBase)`. When the card's current blueprint has no base cost, `newBase × Π(1 − discount)` over every `CGrantsShopDiscount` is used instead. Cards with price 0, or whose appliance is tagged Decoration or SpecialEvent, can't be changed.
- **Ping vs. look:** `PingOpensPicker` is an `InteractionSystem` for `Notify` that runs before `ShowPingedApplianceInfo`. That vanilla system turns a plain look at a blueprint into a `Notify` (when "require ping for blueprint info" is off), so at our point a look is still a look and never opens the list. Performing the ping marks the attempt performed, so the vanilla popup system skips it.
- **The menu:** `PickerMenu` is an IMGUI `MonoBehaviour`, created on demand from ECS (an object made when the mod loads doesn't survive the game's loading). While open it locks the pinging player with `SetInputLock(player, PlayerLockState.NonPause)` and registers as an `IInputConsumer`. Returning `Terminated` from `TakeInput` only swallows that press; it does not unregister, so closing always calls `LocalInputSourceConsumers.Remove` (safe there: the game iterates a copy). Icons come from `PrefabSnapshot.GetSnapshot`, the same picture the card shows, loaded two per frame. `ApplyPick` applies the pick on the ECS side and closes the menu if the card is bought, gone, or the kitchen is left. The game clears every card for sale when the day starts, so the menu closes then too. It also closes when the player's controller is unplugged. The open/close decisions are in `PickerFlow.cs`, unit-tested.
- **Research:** `research/decompile.sh <GameDir>` decompiles the relevant game assemblies into `research/decompiled/`, which is git-ignored. It needs `dotnet tool install -g ilspycmd`. The input code is in `Controllers`.
