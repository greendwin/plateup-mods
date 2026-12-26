# PlateUp Blue Shop — design

## Intent

Take the luck out of blueprints. Each night you still get the normal number of blueprint letters. But any opened blueprint card can be turned into **any basic blueprint the current run allows**, picked from a list. The only limits are money and earning upgrades yourself in the run (Research Desk and so on), not what the random roll gave you.

Why: in vanilla you either get the card you need or you don't. Rerolls and cycling still mean clicking until it turns up. The player wants to plan a kitchen and buy what it needs.

## Goals

- **Pinging** an opened, for-sale blueprint card opens a picker menu for the player who pinged it. The list holds every basic blueprint the run allows, with its name and price.
- The menu is driven by that player's controller or keyboard: up/down to move, confirm to pick, cancel to close. That player's character is locked while the menu is open. The other local player keeps playing.
- Picking turns the card into that blueprint at a fair price (see Price). The card can be changed any number of times until it's bought.
- Works in solo and in local split-screen co-op (one PC, two controllers).
- Same build structure as the other mods. The folder is `blueshop/` and the project is `PlateUpBlueShop`. The log prefix is `[PlateUp Blue Shop]`. (The name was our call.)

## Non-goals

- Changing how many letters arrive each night, rerolls, or the every-5th-day decor and special-event letters.
- Upgraded versions in the list. Those still come from the Research Desk or a lucky "upgraded shop" roll.
- Online multiplayer guests picking blueprints. The menu shows on the host's screen only.
- A native-looking menu. It's a plain IMGUI panel (a later version could use the game's own UI pieces).

## Anti-goals

- Blueprints the run doesn't allow: ones filtered out for the menu, theme or missing requirements (`CShopBuilderOption.IsRemoved`), or decorations.
- Making things cheaper than vanilla would. A cheap card must not become an expensive appliance at the cheap price.
- Breaking the vanilla buy flow (hold act), moving cards (grab), or pinging anything that isn't a for-sale card.
- Changing game files or saves, or depending on another mod (Harmony, KitchenLib).

## Constraints

- Uses the built-in `KitchenMods` loader (`IModInitializer`, `IModSystem`) and runs on the host. Uses `EntityQuery` + `EntityManager`, with no DOTS codegen.
- **Act is buying.** Holding act on a card buys it (`PurchaseAfterDuration`), and grab moves it. Ping (`InteractionType.Notify`) is the only free input. It currently shows an info popup (`ShowPingedApplianceInfo`). That popup is lost for for-sale cards, and that's accepted.
- An opened card is an entity with `CApplianceBlueprint { Appliance }`, `CForSale { Price }`, `CPosition` and `CShopEntity` (see `PostHelpers.CreateBlueprintLetter`).
- The allowed pool is the `CShopBuilderOption` entities the game keeps for the nightly letters (`HandleNewShop`).
- Per-player input lock: `InputSourceIdentifier.DefaultInputSource.SetInputLock(playerId, PlayerLockState.NonPause)` / `ReleaseLock`, and an `IInputConsumer` registered with `LocalInputSourceConsumers` that returns `Consumed` while open. `DishSelectionIndicator` is the reference.

## Approaches

1. **Plain IMGUI overlay, driven through the game's input lock (chosen).** An `OnGUI` panel, with input taken from the game's input-consumer mechanism the way the dish selector does it. It's cheap and needs no extra dependencies, and controller support comes from an existing game mechanism. It looks like a debug panel.
2. *A native menu built from the game's UI prefabs (`GridMenu` and similar).* It would look like part of the game, but without KitchenLib we'd have to find and copy prefabs at runtime, which is fragile across game updates. Deferred; a possible v2.
3. *Faster cycling, with no menu.* Still click-until-you-find-it. Rejected.

Opening the menu: ping was chosen over "tap act to open, hold act to buy" (that fights with the hold-to-buy) and over a hotkey (two controllers have no spare button).

## How it works (decided)

- `Mod.cs` logs `PlateUp Blue Shop <version> loaded`. The menu's `MonoBehaviour` (`OnGUI`) sits on one persistent GameObject, which an ECS system creates on demand: an object made when the mod loads doesn't survive the game's own loading.
- **Ping system** (an `InteractionSystem` with `RequiredType = Notify`, `Appliances` mode, restaurant only). It's possible when the target has `CApplianceBlueprint` + `CForSale`, the price is > 0, and the card is changeable (see below). It records the request (target card and player ID) for the menu. While a menu is open, another local player's ping on a changeable card does nothing and shows no popup; every other ping works as usual. It must run before `ShowPingedApplianceInfo`, or stop it from running, so the vanilla popup doesn't also show. How is left to the builder.
- **Menu:** shows the pool, sorted by name, with each entry's price, and the card's current blueprint marked. It locks the pinging player's input and registers as an input consumer for that player only. Up/down (stick or d-pad) moves, with wrap-around and scrolling. Confirm picks, and cancel or the menu button closes it. It also closes when the card is gone, when the kitchen is left, and when the player signs out or their controller is unplugged. The game clears every card for sale when the day starts, so the menu closes then too, and cards can't be changed during the day. On close it always releases the lock and unregisters.
- **Apply** (back in ECS on the host, next frame): if the card entity still exists and is still for sale, set `CApplianceBlueprint.Appliance` and `CForSale.Price`. If the card was bought, moved into a cabinet or destroyed meanwhile, do nothing.
- **Pool:** `CShopBuilderOption` where `!IsRemoved`, `!SellAsUpgrade`, and it could fill a normal nightly letter: `Staple != NonStaple` or `(Tags & ShoppingTagsExtensions.DefaultShoppingTag) != 0`. Deduplicate by appliance ID.
- **Price:** keep the card's current price ratio: `newPrice = ceil(newBase × card.Price / currentBase)`, where base is `Appliance.PurchaseCost`. This carries over whatever discount the card had: discount cards, the Discount Desk, red envelopes. *(Our call; under the random-prices card the ratio can be odd. That's accepted.)* If `currentBase` is 0, fall back to `newBase × product of (1 − CGrantsShopDiscount.Amount)`.
- **Changeable cards:** for sale, price > 0 (free cards are fixed grants from cards, so they stay as they are), and the current appliance isn't a decoration or special-event item (day-5 letters stay as they are). Cards upgraded by the Research Desk or copied by the Copying Desk can be changed. That's the player's choice. *(Our calls.)*
- **Only a real ping opens the menu.** Under the default setting, vanilla turns just *looking* at a blueprint card into a ping, so the info popup shows on look (`ShowPingedApplianceInfo.ShouldAct` changes `Attempt.Type` from `Look` to `Notify` unless `Pref.RequirePingForBlueprintInfo` is set). Our system runs before `ShowPingedApplianceInfo` and acts only when the type was `Notify` from the start. That way looking at a card still shows the vanilla popup, and only pressing ping opens the picker.
- **Only local players** (`Players.Main.Get(id).IsLocalUser`) can open the menu. When an online guest pings, the vanilla behaviour runs. *(Our call: the host can't read a remote player's input, so nobody could close that menu.)*
- **The list shows the price you'd actually pay**, with the ratio applied. The same blueprint can be put on several cards. *(Our calls.)*
- **On apply, also update `CShowApplianceInfo`** (appliance and price) if the card has it, because that's where the card's displayed name and price come from. Keep the card's `IsCopy` flag.
- The pure parts (pool filter, price math, list navigation) live in plain classes with unit tests, like `keepgarage`.
- Logs one line per change: `Changed <old> to <new> for $<price>`.

## Left to the builder

- How to stop the vanilla ping popup for for-sale cards: system order plus consuming the interaction, or something else.
- How the ping system hands the request to the `MonoBehaviour` and gets the choice back (for example a static queue, or a singleton component).
- Whether the card's look (`BlueprintView`) updates when `CApplianceBlueprint` changes in place. If it doesn't, destroy the card and recreate it at the same position with `PostHelpers.CreateOpenedLetter` / `CreateBlueprintLetter`, with `force_price` set.
- Whether the pool entities exist and are up to date during the day (`ShopOptionGroup` timing). If not, request a rebuild (`CreateShopOptions.SRequestRebuild`) when the menu opens.
- How IMGUI looks: size, font scale and position. It should be readable from the couch.
- **First task: an in-game check** that the overlay draws, that the input lock stops the character and routes input to the menu, and that the card visibly changes. Then build the rest.
- Manual tests in the game:
  - Ping a card and pick a blueprint. The card changes and the price follows the ratio.
  - Buy the card with hold act.
  - Ping with the second controller. Only that player is locked.
  - Cancel closes the menu with no change.
  - The ping popup still shows on owned appliances.
  - Decor letters and free cards don't open the menu.
