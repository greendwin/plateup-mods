# PlateUp mods

Small code mods for **PlateUp**, one per folder. Each one uses the game's built-in mod loader (`KitchenMods`) and needs no other mods. They change the game in memory only, never game files or saves. Each runs on the host: in multiplayer only the host needs it, and it affects everyone in that lobby.

| Mod | Version | What it does |
|---|---|---|
| [Blue Shop](blueshop/README.md) | 0.1.0 | Ping a blueprint card to pick any basic blueprint from a list |
| [Keep Garage](keepgarage/README.md) | 0.1.1 | Garage crates you take into a run come back to the garage |
| [More Money](moremoney/README.md) | 0.1.0 | Multiplies the money you earn (2× by default, configurable) |
| [No Mess](nomess/README.md) | 0.1.0 | No floor messes from customers, spills or the Halloween trick |
| [No Rush](norush/README.md) | 0.1.0 | Customer patience never runs out, so nobody walks out |

## The mods

### Blue Shop

Lets you choose your blueprints instead of hoping the shop rolls them. Ping a for-sale blueprint card in the kitchen and a list opens with every basic blueprint, with pictures and prices. Pick one and the card turns into it; you buy it as usual by holding interact. The price keeps the card's discount. Free, decoration and special-event cards can't be changed, and upgraded blueprints still come from the blueprint desk. Works with local split-screen: only the player who pinged is held in place while the list is open.

### Keep Garage

Makes garage crates reusable. A crate on a loadout pedestal still arrives as a day-one parcel, and a copy goes back to the garage inbox at HQ, however the run ends. So your collection grows from run to run. End-of-run reward crates and the Workshop work as in vanilla.

### More Money

Multiplies the money you earn by a ratio you choose, 2× by default. Fractions like 1.5 work. It covers customer payments, drinks, bonuses, nightly grants and income from other mods. Starting money and spending are not touched. Set the ratio in the mod's config file (see its README).

### No Mess

Removes the floor messes that slow you down. Customers, spill-causing appliances and the Halloween "constant mess" trick no longer leave dirty patches. Floor patches that help you (faster floors) still appear.

### No Rush

Stops customer patience from ending your run. Queue and table patience bars still drain but stop at empty, so you never lose a life to patience and nobody walks out. Effects before empty, such as low-patience table fires, still happen.

## Install

Copy a mod's DLL into `<GameDir>\Mods\<ModName>\`, where `<GameDir>` is the folder that contains `PlateUp.exe`. Then launch the game and accept the mods prompt. Each mod's README has the exact folder name and the log line that shows it loaded.

## Build

Every mod builds the same way, from its own folder, with the .NET SDK and GNU make. First set your game path once in a git-ignored `local.mk` (copy `local.mk.example`). Then:

```
make build      # build + dist\<Mod>-<version>.zip
make test       # unit tests, where the mod has them (no game needed)
make deploy     # build and copy the DLL into <GameDir>\Mods (close the game first)
```

See each mod's README for details and developer notes.

## Release

One GitHub Release carries the zip of every new or updated mod, plus the `manifest.json` that the mod loader reads. You need [GitHub CLI](https://cli.github.com/) and jq (`winget install GitHub.cli jqlang.jq`), a one-time `gh auth login`, and a `local.mk` in every mod folder. Run these from the repo root in Git Bash:

```
make release-dry        # build, test and write dist/release/, publish nothing
make release DRAFT=1    # publish a pre-release, which players don't get
make release            # publish for everyone
make release-test       # test the manifest builder
```

`make release` needs a clean working tree and a pushed commit. It shows the tag, the files and the notes, and asks before publishing. If a mod's DLL changed since the last full release but its `version.txt` didn't, it stops and names the mod to bump. A mod is part of the release when its folder has an `about.txt`.

## License

[MIT](LICENSE)
