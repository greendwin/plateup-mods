# Changelog

All notable changes to PlateUp Mod Loader are documented here. The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and the project follows [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [0.1.1] - 2026-12-26

### Added

- **Update** on a mod you rolled back: returns to the newer version without waiting for the next one.

### Changed

- Remove needs a second press, because it also deletes the mod's settings.
- When two games run from the same folder, only the first one manages the mods. The second shows the list and says why.

### Fixed

- If the loader can't read its saved state, it no longer forgets which mods you dismissed or rolled back.
- Unplugging the controller closes the window. Before, it stayed open until you used the mouse or F7.
- Holding up or down no longer jumps many rows after a slow frame.
- A right-click no longer runs the highlighted command. Only the menu's confirm button does, not the interact button.
- A loader whose folder was renamed no longer installs a second copy of itself.

### Removed

- The star on the pause-menu button: the game drew it as garbled symbols. The window still says when there are new mods or a restart is needed.

## [0.1.0] - 2026-12-25

### Added

- **Automatic updates**: checks GitHub for new versions at launch and every hour, and updates the mods you have enabled, itself included. Your `.cfg` files are kept. Changes apply the next time you launch the game.
- **Mod window**: install, dismiss, disable, enable, remove or roll back each mod, with the keyboard, a controller or the mouse. Open it with **Mod Loader** in the pause menu, or F7.
- **Pause-menu star**: blue when there are new mods to install, amber when a restart is needed.
