# Follow-ups

## Blue Shop

Found by the final whole-branch review of the Blue Shop plan (`2026-12-15-blue-shop.md`, commits 06a927d..399855e), and by the in-game testing.

- [ ] **Second simultaneous ping shows the vanilla popup.** When one local player's picker is open, another player's ping falls through to `ShowPingedApplianceInfo` and shows the usual info popup. The plan's Review Focus says it should "do nothing". This is arguably fine; either update the plan/README wording or suppress the ping while busy.
- [ ] **Check in game: vanilla popup behind the panel.** Ruling: performed attempts are skipped by later interaction systems. The body of the `InteractionSystem` lambda isn't in the decompiled code, so this is unconfirmed. Ping a card with "require ping for blueprint info" on and check that no popup shows behind the panel.
- [ ] **Held scroll can jump after a frame hitch.** `KeyRepeat.Update` turns one slow frame into many steps (0.5 s ≈ 15 rows). Cap the steps per frame (1 or 2) or cap `dt` in `PickerMenu.TakeInput`.
- [ ] **Stale card entity across ECS worlds.** `PickerBridge.Card` survives the world being torn down mid-pick, and `EntityManager.Exists` in a new world could match by chance. Clear `PickerBridge` in `ApplyPick.OnDestroy` (or on its first update).
- [ ] **GUIStyle allocations in OnGUI.** `PickerMenu.OnGUI` builds three `GUIStyle`s on every call. Cache them per font size.
- [ ] **`_skipFirstInput` is ineffective.** The opening ping (`SecondaryAction2`) is ignored by the menu anyway, and it happened frames before `Activate`. Remove it or fix its comment.
- [ ] **Icon cache never retries.** `PickerMenu.Icons` keeps a null or destroyed texture forever. Retry when the cached texture is null or destroyed.
- [ ] **No tests for the open/close handshake.** The `PickerBridge` lifecycle (busy, closing before the menu shows, a pending pick on a gone card) has no tests. Pull the decision logic in `PickerMenu.Update` / `ApplyPick.OnUpdate` into a pure class, like `MenuLifecycle`.
- [ ] **decide: changing cards during the day.** Should the picker work during service, when the shop pool may be empty ("No blueprints available")? Options: not discussed yet.
- [ ] **Day start with the menu open.** The menu stays open into service until Back is pressed (ruling: player's choice, no lock leak). Check in game and decide whether it should close when the day starts.
- [ ] **ApplyPick outside the kitchen.** It isn't confirmed that mod systems run in every scene, so `CloseRequested` may not be set after leaving the kitchen. Back still closes the menu. Check in game: open the menu, then quit to HQ.
- [ ] **Decompile script misses Controllers.dll.** `blueshop/research/decompile.sh` doesn't decompile `Controllers.dll`, where the input code lives. Add it to the assembly list.

## Mod Loader

Left over from the Mod Loader plan (`2026-12-16-mod-loader.md`).

- [ ] **Not seen in the game yet:** a check that gets "not modified" (304), the hourly re-check, and skipping checks during a day. Look for `Check:` lines in the log.
- [ ] **Two controllers.** Check that a second local player can still move while the first one has the window open.
- [ ] **`minLoader` is one constant for all mods.** `tools/release.sh` writes `MIN_LOADER=0.1.0` for every mod. Raise it by hand if a mod ever needs a newer loader, or move it to `about.txt`.

Found by the final whole-branch review (minor, deferred):

- [ ] **decide: a way back from Roll back.** A rolled-back mod shows `0.1.0 → 0.2.0` but has no Update action; the player waits for a newer version, or removes and reinstalls it (losing its settings).
- [ ] **decide: confirm Remove.** Remove is one press next to Disable and deletes the mod's `.cfg` too.
- [ ] **An unplugged controller leaves the window open** until it is plugged in again or someone uses the mouse or F7. Also close it when the player is disconnected (`LoaderWindow.TakeInput`).
- [ ] **Two running games share the same files.** Both may download and install at once. Hold a lock file during a check or command.
- [ ] **An unreadable `state.json` is replaced by an empty one**, which forgets dismissed mods and roll-backs. Don't save until a read succeeds (`Updater.Load`).
- [ ] **A renamed loader folder** makes the first self-update create a second copy. Log it and don't update when `Mods\PlateUpModLoader\PlateUpModLoader.dll` is missing.
- [ ] **Dismiss on a row that just left the manifest** throws in `Updater.Run` (logged, harmless). Return when the entry is null.
- [ ] **Keep the default manifest URL on schema 1.** Released loaders reject any other schema, so they could not update themselves to a loader that understands it.
- [ ] **Odd escapes in `tools/release.sh`.** A literal CR inside `tr -d`, a literal newline inside `printf`, joined continuation lines. It works, but an editor could break it.
