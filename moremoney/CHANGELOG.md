# Changelog

All notable changes to PlateUp More Money are documented here. The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and the project follows [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [0.1.1] - 2026-12-24

### Fixed

- **The config file was ignored.** Reading `PlateUpMoreMoney.cfg` failed in the game, so money was always doubled, whatever `Ratio` said. The ratio you set now applies.

## [0.1.0] - 2026-12-02

### Added

- **Earnings multiplier**: every rise in the restaurant's money is multiplied by a ratio (2× by default). Starting money, Halloween treat money, the minimum top-up and loaded saves are not multiplied, and spending is never touched.
- **Config file**: `PlateUpMoreMoney.cfg` next to the DLL (`Ratio = 2`), created on first launch. Fractions and values below 1 are allowed.
