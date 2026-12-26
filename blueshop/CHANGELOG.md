# Changelog

All notable changes to PlateUp Blue Shop are documented here. The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and the project follows [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [0.1.1] - 2026-12-26

### Changed

- While one player has the list open, another player's ping on a card that can be changed does nothing. It used to show the usual info popup.

### Fixed

- The list closes when the player's controller is unplugged. It used to stay open and keep the other players from opening theirs.
- Holding up or down no longer jumps many rows after the game stutters.
- A picture that failed to load is tried again the next time the list opens.

## [0.1.0] - 2026-12-16

### Added

- **Pick any basic blueprint**: ping a for-sale blueprint card to open a list of every basic blueprint in the shop pool, with pictures and prices, and turn the card into the one you pick. The price keeps the card's discount. Free, decoration and special-event cards can't be changed. Hold up/down to scroll. Only the pinging player is held in place while the list is open.
