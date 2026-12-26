# PlateUp Mod Loader — design

## Intent

One mod that keeps all of this repo's mods installed and up to date. We publish a GitHub Release with every mod's zip and a `manifest.json`. A player installs the loader once by hand. From then on the loader updates the mods they have, offers the ones they don't, and lets them disable, enable, remove or roll back any of them from inside the game.

Why: today each mod is a manual download and a manual update, so players run stale versions and never hear about new mods.

## Goals

- **Release:** `make release` at the repo root builds and tests every mod, writes `manifest.json`, and publishes a GitHub Release on `greendwin/plateup-mods`. Run locally from Git Bash, with no CI.
- **Loader:** an ordinary KitchenMods mod, `PlateUpModLoader`. It checks the manifest in the background, auto-updates installed and enabled mods, offers new ones, and supports Install / Update / Disable / Enable / Remove / Roll back / Dismiss.
- **Changes apply on the next launch.** The loader edits `Mods\` while the game runs, and the UI says "restart to apply".
- **UI:** a "Mod Loader" button at the top of the pause menu, with a badge, opens the loader window. F7 opens the same window anywhere.
- Same conventions as the other mods: the folder is `modloader/`, the project is `PlateUpModLoader`, the log prefix is `[PlateUp Mod Loader]`, the display name is *PlateUp Mod Loader*, and it starts at version `0.1.0`.

## Non-goals

- Loading or unloading mods within the running session (no bootstrapping, no hot reload).
- Managing mods that aren't in our manifest (Workshop mods, other people's mods). These show as "not managed" and are never touched.
- Signing the manifest. sha256 + HTTPS is enough for v1.
- CI builds. The game DLLs can't be in a public repo.
- A restart button. The badge and the window say "restart to apply", and that's all.
- An installer for the loader itself.

## Anti-goals

- Blocking or delaying game startup on the network.
- Leaving a half-written mod folder that the game would load.
- Touching folders the loader doesn't manage, or downgrading a local build whose version is newer than the manifest's.
- Depending on Harmony, KitchenLib or any other mod.

## Constraints (from the game code)

- `ModPreload.LoadMods` reads every DLL with `File.ReadAllBytes` before any mod code runs. Files are never locked, and a running session keeps the code it loaded.
- `FolderModSource` loads every subfolder of `<GameDir>\Mods` **except names that start with `.`**. Within a mod folder it scans only the top-level files and `content\`, and only `*.dll` files become code packs.
- Objects created during `PostActivate` don't survive the game's own loading. Like Blue Shop, the `MonoBehaviour` is (re)created on demand from an `IModSystem` every frame.
- The pause menu (`PlayerPauseView`, `MainMenu : Menu<MenuAction>`) has no extension hooks. `LocalMenuView.CreateForPlayer` rebuilds the protected `Menus` dictionary each time a player opens it. `Redraw()` is public.
- The game's `Managed\` folder ships `Newtonsoft.Json` 13.0, `System.IO.Compression` and `UnityEngine.UnityWebRequestModule`. The loader bundles no DLLs.
- `GameInfo.CurrentScene` / `GameInfo.IsPreparationTime` tell when a day is in progress (`Kitchen` scene and not preparation).

## How it works (decided)

### Release

- Each releasable mod folder has an `about.txt` with `key = value` lines `id`, `name` and `description`. `id` is the folder name under `Mods\` and the assembly name. A folder without `about.txt` isn't released.
- A root `Directory.Build.props` makes builds byte-reproducible (`Deterministic`, plus `PathMap` of the repo root to `/_/`), so an unchanged mod builds to the same DLL from any checkout.
- `tools/release.sh` (Git Bash; needs `gh` signed in and `jq`, and prints `winget install GitHub.cli jqlang.jq` if either is missing):
  1. Refuses a dirty tree, or a HEAD that isn't on `origin`.
  2. Runs `make test` (where a mod has tests) and `make build` in every released mod.
  3. Downloads the previous `manifest.json` from the latest non-pre-release (none on the first release).
  4. For each mod: same version and same DLL sha256 → reuse the previous entry (url, sha256, size), with no upload. Higher version → upload the new zip. Same version but a different DLL → **stop** with `<id>: DLL changed but version.txt is still <v>; bump it`.
  5. Tag `bundle-YYYY.MM.DD`, then `.2`, `.3` and so on if taken. `gh release create` uploads the changed zips and `manifest.json`. `DRAFT=1` makes it a pre-release, which `releases/latest` ignores.
  6. `--dry-run` does steps 2–4 and writes `dist/release/` without publishing.
- Manifest v1:
  ```json
  { "schema": 1, "bundle": "2026.12.16",
    "mods": [ { "id": "PlateUpBlueShop", "name": "PlateUp Blue Shop", "version": "0.1.0",
                "description": "…", "url": "https://github.com/…/PlateUpBlueShop-0.1.0.zip",
                "sha256": "<zip>", "size": 12345, "dllSha256": "<dll>", "minLoader": "0.1.0" } ] }
  ```
  Each zip is the existing `make build` output: `Mods/<id>/<id>.dll`, `README.md`, `CHANGELOG.md`.
- The loader lists itself in the manifest (`PlateUpModLoader`) and self-updates the same way.

### Loader on disk

```
Mods\<id>\                                  enabled mods (the game loads them)
Mods\PlateUpModLoader\PlateUpModLoader.dll  the loader
Mods\PlateUpModLoader\PlateUpModLoader.cfg  optional:  ManifestUrl = <url or file:///…>
Mods\PlateUpModLoader\disabled\<id>\        disabled mods (never scanned by the game)
Mods\PlateUpModLoader\data\state.json       loader state (state.json.bad: a corrupt one, set aside)
Mods\PlateUpModLoader\data\loader.lock      held open by the game that manages the mods
Mods\PlateUpModLoader\data\cache\<id>-<version>.zip
Mods\.<id>.modloader-new  Mods\.<id>.modloader-old   swap leftovers (dot = never loaded; `.new` / `.old` below)
```

- **Install / update `X`:** extract the zip's `Mods/X/*` into `Mods\.X.new`. If `Mods\X` exists, rename it to `.X.old`. Rename `.X.new` to `X`, then delete `.X.old`. The installed folder's top-level `*.cfg` files are copied into `.X.new` first, so an update keeps the player's settings.
- **Recovery at startup** (only by the game that holds the lock, see Read-only mode): if `X` exists, delete any `.X.new`/`.X.old`. If `X` is missing and `.X.old` exists, rename `.X.old` back to `X` and delete `.X.new`. If only `.X.new` exists, delete it. Dot-folders with any other suffix aren't ours and are left alone.
- **Self-update** (`X = PlateUpModLoader`): replace only the top-level files, never the folder, because it holds `disabled\` and `data\`. Each file is written as `<name>.new` and then swapped in with `File.Replace`/`File.Move`. Leftover `*.new` files are deleted at startup. When `Mods\PlateUpModLoader\PlateUpModLoader.dll` is missing (the player renamed the folder), the loader neither updates nor rolls back itself, and logs why: it would create a second copy. When there is a newer version, the loader's row gives the reason in red.
- **Versions on disk** are read from `<folder>\<id>.dll` with `AssemblyName.GetAssemblyName(...).Version`, formatted as `major.minor.build`. The csprojs already set it from `version.txt`. An unreadable DLL counts as `0.0.0`.
- **Adoption is implicit:** a `Mods\<id>` whose id is in the manifest is managed, wherever it came from.
- **Cache:** keep the current and previous zip of each id, and delete older ones. Downloads go to `<file>.part`, are checked for size and sha256, then renamed. A mismatch deletes the file and records the error.

### Loader behaviour

- `state.json`: `manifestEtag`, `manifestJson` (the last good manifest, so offers still show offline), `dismissed` (id → version), `held` (id → version), `lastCheckUtc`, `lastError`.
- **Read-only mode:** the first running game opens `loader.lock` with no sharing and keeps it until it exits. When another game holds the lock, the `Mods` folder can't be written, or `state.json` can't be read, the loader neither checks nor changes nor saves anything: the rows have no actions, and the footer gives a short reason in red, with the details in `Player.log`. Every check (hourly or Check now) first tries again, and on success reads the state anew. A corrupt `state.json` isn't a reason: it is moved to `state.json.bad`, and the state starts fresh (read-only if it can't be moved).
- **Check:** at the first frame the loader host exists, then every hour. It is skipped while a day is in progress and while another check is running. `GET` the manifest URL with `If-None-Match`; a 304 reuses `manifestJson`. Every request has a 30 s timeout. Failures are logged, stored in `lastError`, shown in the window footer, and retried at the next hourly check. There's no badge for them.
- **Auto-update:** for each manifest entry that is **enabled** on disk, has a manifest version greater than the disk version, is not held at exactly that version, and has `minLoader` ≤ the loader's version (not checked for the loader itself, which could then never update): download (or reuse from the cache) and install.
- **Offer:** a manifest entry that is neither enabled nor disabled on disk, has `minLoader` ≤ the loader's version, and isn't dismissed at a version ≥ the entry's.
- **Commands** (from the window):
  - Install (offered) = download + install.
  - Update (enabled, held at the manifest's version, and that is newer than the disk's; also for the loader) = download + install, and clear `held[id]`. It isn't counted in the window's title.
  - Dismiss (offered) = `dismissed[id] = version`.
  - Disable = move to `disabled\`.
  - Enable = move back, then run auto-update.
  - Remove = delete the folder (enabled or disabled) and the cached zips, and set `dismissed[id] = manifest version`. Not available for the loader. It takes two presses: the first turns the button into "Really remove?", a press within 0.4 s of the last one doesn't count (a double-click), and moving to another button or closing the window turns it back.
  - Roll back (a previous zip is cached) = install it, and set `held[id] = current manifest version`.
  - `held` is cleared once the manifest has a higher version.
- **Restart pending:** the enabled set and versions on disk differ from the snapshot taken in `PostActivate`, which is what the game loaded.
- **Row status:** `Enabled`, `RestartToApply`, `Disabled`, `New`, `NotInstalled` (dismissed or removed: listed after the others with Install, and not counted by the badge), `Failed` (the game's `ModPreload.Mods` entry with that name is `FailedDuringLoad`), `NotManaged`. While a download or command runs, the row shows a busy marker and its last error.
- **Badge:** the pause-menu button always says just `Mod Loader`. The window's title says what is pending: `2 new`, `restart to apply`, `2 new, restart to apply`.
- Disk and hashing work runs on one background worker, one job at a time. Results go back to the main thread.
- Logs: `[PlateUp Mod Loader] …` with one line per check result, download, install, move and error.

### UI

- **Pause menu:** a `ModsMainMenu : MainMenu` adds a button labelled with the badge, then calls `base.Setup`. Each frame the host finds `PlayerPauseView`s whose `Menus[typeof(MainMenu)]` isn't ours, swaps ours in by reflection (keeping the original's event handlers), and shows the menu again through `SetMenu`. Pressing the button closes the pause menu and opens the window for that player. If the swap visibly flickers in game, switch to bundling Harmony and postfixing `MainMenu.Setup`.
- **Window:** IMGUI, centred and readable from the couch (Blue Shop sizing). There's one row per manifest mod plus one per not-managed folder (the loader's own row shows only when it has something to say, since the title has its version), each showing the name, description, versions (`0.1.0 → 0.2.0` when an update is staged), status and the available actions. The footer shows the last check time, the last error, and **Check now**.
- **Input:** when opened from the pause menu, the window locks that player (`PlayerLockState.NonPause`) and consumes their input, as Blue Shop's picker does. Up and down pick a row (or Close and Check now), left and right pick an action, confirm runs it, and back closes. Only the menu's confirm button counts, not interact, which is also the right mouse button. The window also closes when the player leaves or their controller is unplugged. Holding up or down moves at most two rows per frame. The mouse always works. **F7** toggles the window in mouse mode, with no player lock. The cursor is made visible while the window is open.

## Left to the builder

- Exact IMGUI layout and colours. It should stay readable at 1080p from a couch.
- Whether `UnityWebRequest` keeps `If-None-Match` across GitHub's redirect. If not, the 2 KB manifest is simply fetched again each time.
- Whether F7 is read through the Input System (`Keyboard.current`) or legacy `Input`. Use whichever works in game.

## Manual tests in the game

- Fresh install with only the loader: the window says `5 new`, and Install writes `Mods\<id>` and says restart. After a restart the mod loads.
- Publish a higher version (a pre-release with the `ManifestUrl` override): it auto-updates, and the badge says restart.
- Disable, restart: the mod doesn't load. Enable, restart: it loads.
- Remove: the folder and its cache are gone, and the mod isn't offered again until a higher version.
- Kill the game during an install (or plant `.X.new` / `.X.old` by hand): the next start recovers.
- Offline launch: no badge, the footer shows the error, and the game is unaffected.
- The pause-menu button appears in HQ and in the kitchen without visible flicker, and F7 works.
