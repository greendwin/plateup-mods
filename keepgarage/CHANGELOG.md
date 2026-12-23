# Changelog

All notable changes to PlateUp Keep Garage are documented here. The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and the project follows [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [0.1.2] - 2026-12-24

### Fixed

- **Only one of two crates came back.** The inbox shows one crate at a time, and a crate still waiting in its queue when the run started stayed hidden until the game was restarted. Waiting crates now queue up again on the next HQ visit. Crates hidden by this bug were not lost: they are in the save and show up after a restart.

## [0.1.1] - 2026-12-15

### Fixed

- **Crates were never returned.** The mod checked whether a pedestal crate's entity still existed, but a destroyed crate stays alive for a while with only its view link (a system-state component). It now checks whether the entity is still a crate.

## [0.1.0] - 2026-12-03

### Added

- **Garage crates are kept**: every crate on a loadout pedestal when a run starts comes back to the HQ garage inbox. The day-one parcel in the kitchen still arrives, end-of-run reward crates still arrive, and the Workshop still uses up the crates it combines.
