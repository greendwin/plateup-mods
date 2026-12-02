# PlateUp Keep Garage — design

## Intent

Garage crates stop being one-shot. Taking a crate into a run doesn't use it up, so the player's collection grows run after run and they pick their best two each time.

## Goals

- Any crate on a loadout pedestal when a run starts comes back to the garage. The day-one parcel in the kitchen still arrives as in vanilla (`CreateStartingItems`).
- It works however the run ends: win, lose, or quit.
- Same build structure as the other mods. The folder is `keepgarage/` and the project is `PlateUpKeepGarage`. The log prefix is `[PlateUp Keep Garage]`. (The name was our call.)

## Non-goals

- More than two loadout pedestals.
- Workshop changes: it still uses up 3 crates to make 1.
- End-of-run rewards: `CreateEndgameReward` is untouched, so new garage crates still arrive as in vanilla.

## Anti-goals

- Duplicate crates, meaning a copy made when no run actually started.
- Changing game files or saves, or depending on another mod (Harmony, KitchenLib).

## Constraints

- Uses the built-in `KitchenMods` loader (`IModInitializer`, `IModSystem`) and runs on the host only.
- Uses `EntityQuery` + `EntityManager`, with no DOTS codegen.
- Without Harmony, the mod can't stop `BeginRestaurant` from calling `EntityManager.DestroyEntity(item.HeldItem)` on pedestal crates. It can only react to that delete.
- `DestroyDuplicatedCrates` deletes any crate (`CCrateAppliance`) that shares a `CPosition` with another crate. A returned crate must not keep the pedestal's position.

## Approaches

1. **Recreate right after the game deletes (chosen).** Record the pedestal crates each frame. When the game deletes them at run start, create copies. These are loose saved items, so the game's `SetUpItems` puts them in the garage inbox on the next HQ load. It acts only on a delete that really happened, so it can't duplicate, and it is independent of how the run ends.
2. *Give back on the end-of-run screen* as a `GarageReward` news item. This looks native, but the items would have to be remembered through run saves, and they'd be lost on quitting or a crash. Rejected.
3. *Copy just before the start.* This needs to guess the exact frame `BeginRestaurant` acts, despite its several early-return checks, and a wrong guess makes duplicates. Rejected.

## How it works (decided)

- `Mod.cs` logs `PlateUp Keep Garage <version> loaded`.
- A host-only system in HQ (franchise mode), ordered `[UpdateAfter(typeof(BeginRestaurant))]` in the same group:
  - Every frame, it records each `CItemPedestal` holder's held crate: the entity and its crate data (`CCrateAppliance` and any other crate components).
  - If a recorded crate entity no longer exists and the run start has begun, it creates a new loose crate with the same data, so it lands in the garage inbox.
  - The copy gets no position, or a unique one, so `DestroyDuplicatedCrates` leaves it alone.
  - It skips plants (`Plant` appliances). `BeginRestaurant` already keeps those.
  - It logs one line per returned crate.

## Left to the builder

- Which components make a valid saved crate (`CPersistentItem`, `CCrateAppliance`, `CPersistThroughSceneChanges`, etc.). Mirror the recorded crate and leave out holder and slot links (`CHeldBy`, `CPersistentItemSlot`, `CItem`).
- How to detect that the run start began. For example, `SPerformSceneTransition` appearing, or the crate gone and the layout carrying `SSceneData`.
- Make sure a crate taken off a pedestal by hand isn't treated as deleted. Its entity still exists, so checking that the entity exists covers this.
- Testing is manual in-game:
  - Put a crate on a pedestal and start a run. The parcel arrives on day one.
  - Back at HQ, the crate is in the garage inbox.
  - Take a crate off a pedestal by hand. No copy appears.
  - Finish a run. The reward crate arrives as normal.
