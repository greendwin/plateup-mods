# PlateUp Mod Loader

A **PlateUp** code mod that keeps the mods from [this repository](https://github.com/greendwin/plateup-mods) installed and up to date, from inside the game. Install it once by hand and it downloads the rest. It uses the game's built-in mod loader and needs no other mods. It only changes files in the game's `Mods` folder, never game files or saves.

## Features

- **Automatic updates.** The loader looks for new versions when the game starts and then every hour, but never while a day is in progress. Mods you have enabled are updated in the background, and so is the loader. Your settings (`.cfg` files) are kept.
- **One window for every mod.** Each mod shows its version, its status and what you can do with it:

  | Action | What it does |
  |---|---|
  | Install | Downloads and installs the mod |
  | Dismiss | Stops announcing a new mod until it has a newer version. It stays at the end of the list, so you can still install it |
  | Disable / Enable | Turns the mod off without deleting it, and back on. Disabled mods aren't updated until you enable them |
  | Remove | Deletes the mod and its settings. Press it twice: the button first asks "Really remove?", and a quick double-click doesn't count as an answer |
  | Roll back | Returns to the previous version, if the loader still has it. The mod then stays there until a version newer than the one you left comes out |
  | Update | Shown after a roll back: returns to the newer version, and automatic updates continue |

- **Changes apply on the next launch.** The game loads mods only when it starts, so nothing changes in the middle of a run.
- **Other mods are left alone.** Mods that aren't from this repository are listed as not managed and never touched. A mod you built yourself with a newer version is never downgraded.
- **One game at a time.** If you run two games from the same folder, the first one manages the mods. The second shows the list without buttons and says why.

The loader manages only your own game. In multiplayer only the host needs the mods.

## Use

Open the pause menu and choose **Mod Loader**, or press **F7** anywhere. The top of the window tells you when there are new mods or when you need to restart the game.

From the pause menu, use the keyboard or controller: up and down to pick a mod, left and right to pick an action, confirm to run it, back to close. Your character stays still while the window is open. The mouse always works. If you open the window with F7, use the mouse.

## Install

1. Open the [latest release](https://github.com/greendwin/plateup-mods/releases/latest) and download **PlateUp Mod Loader** from the links in its notes.
2. Extract the zip into `<GameDir>`, the folder that contains `PlateUp.exe`. You should get `<GameDir>\Mods\PlateUpModLoader\PlateUpModLoader.dll`.
3. Launch the game and accept the mods prompt.
4. Open the pause menu, choose **Mod Loader** and install the mods you want. Then restart the game.

**Check that it loaded.** `%USERPROFILE%\AppData\LocalLow\It's happening\PlateUp\Player.log` should contain `[PlateUp Mod Loader] PlateUp Mod Loader <version> loaded`. Every check, download and change is logged with the same prefix.

**Already have some of these mods?** Leave them where they are. The loader finds them and keeps them updated.

**Uninstall:** close the game and delete `<GameDir>\Mods\PlateUpModLoader\`. Enabled mods stay installed, without updates. Disabled mods are stored inside that folder and are deleted with it, so first enable the ones you want to keep.

**Don't rename the loader's folder.** Outside `Mods\PlateUpModLoader` the loader still manages your mods, but it doesn't update itself. Its row says so when there is a newer version.

## Privacy and safety

The loader only downloads from GitHub: the list of mods (`manifest.json`) and the mods themselves. It sends no information about you or your game. The size and SHA-256 of each download are checked against the list before it is installed. If the game closes in the middle of an update, the next launch cleans up, or puts the old version back.

## Configuration

Not needed for normal use. To read the list from somewhere else, for example to test a pre-release, create `<GameDir>\Mods\PlateUpModLoader\PlateUpModLoader.cfg`:

```
ManifestUrl = https://github.com/greendwin/plateup-mods/releases/download/<tag>/manifest.json
```

A `file:///C:/...` address works too. Restart the game after editing the file.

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
make build      # build + dist\PlateUpModLoader-<version>.zip (same as `make`)
make test       # run the unit tests (no game needed)
make check-refs # check that the game has every API the DLL uses (part of build and deploy)
make deploy     # build and copy the DLL into <GameDir>\Mods (close the game first)
make clean
```

## Developer notes

- **Layout:** `Core/` is plain C# without Unity, and unit-tested. `ModsFolder` does every disk operation, and `Planner` turns the manifest, the saved state and the disk into updates and window rows. The rest is a thin Unity shell: `LoaderHost` (created on demand from an ECS system), `Updater` (checks, downloads, commands), `Worker` (one background thread for disk work), `LoaderWindow` (IMGUI) and `PauseMenuHook`.
- **Why it can edit `Mods\` while the game runs:** the game reads every DLL into memory at startup, so the files aren't locked. It skips folders whose name starts with a dot, so an update is prepared in `Mods\.<id>.modloader-new` and swapped in with renames. Leftovers are cleaned up at the next start.
- **Files:** `disabled\<id>\` holds disabled mods. `data\state.json` holds the last manifest and the dismissed and held versions. `data\cache\` holds the current and previous zip of each mod, which is what Roll back uses. `data\loader.lock` is held open by the game that manages the mods.
- **Read-only mode:** when another game holds the lock, the `Mods` folder can't be written, or `state.json` can't be read, nothing is checked, changed or saved, so the player's choices aren't overwritten. The next check (hourly, or **Check now**) tries again. A corrupt `state.json` is renamed to `state.json.bad`, and the loader starts afresh; if it can't be renamed, that is read-only mode too.
- **Keep the default manifest URL on schema 1.** Released loaders reject any other schema, so they could not update themselves to a loader that understands a new one. Publish a new schema under another file name.
- **Pause menu:** the game has no hook for extra buttons and rebuilds its menus every time one opens. `PauseMenuHook` replaces the game's `MainMenu` with `ModsMainMenu` by reflection, in `LateUpdate`, before the frame is drawn. The new menu takes over the original's event handlers, which the game attaches only when it creates its menus. If a game update breaks this, the hook logs it and turns itself off, and F7 still works.
- **The game's class library lacks some netstandard2.1 members**, such as `string.Split(char)`. Code that uses them compiles but fails in the game. `make check-refs` finds them.
- **Releases:** see "Release" in the [root README](https://github.com/greendwin/plateup-mods#release).
