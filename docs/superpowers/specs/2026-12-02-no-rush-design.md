# PlateUp No Rush — design

## Intent

A PlateUp code mod that means you can never lose a run because customers ran out of patience, so you can serve everyone one by one without hurrying. Patience timers still count down and show on screen, but they stop at zero and nothing happens after that: no life is lost and no group walks out.

## Goals

- **Queue timer** (the shared timer for customers waiting outside, `UpdateQueuePatience`): drains as usual and stops at empty. It never creates a `CLoseLifeEvent`.
- **Seated group timers** (`UpdateCustomerImpatience`, every active `CPatience` on a customer group): drain as usual and stop at empty. The group never gets `CGroupStartLeaving`, never creates `CLoseLifeEvent`, and never triggers `DestroyTableIfLeave`.
- Follows the plateup_nomess build structure exactly (details under Constraints).

## Non-goals

- Freezing or slowing timers. They drain exactly as in vanilla.
- Effects that happen *before* zero, such as low-patience fires (`CustomersWithLowPatienceSetFires`) and the queue's "urgent" state. These still happen.
- Other ways to lose: quitting, the demo's day-7 end, and so on.

## Anti-goals

- A timer that still slips through on a lag spike or a harsh modifier stack (rain, snow, darkness, a long queue). It must hold every frame.
- Changing game files or saves, or depending on another mod (Harmony, KitchenLib).

## Constraints

- Uses the game's built-in `KitchenMods` loader with `IModInitializer` and `IModSystem`. Runs on the host only, like No Mess.
- Systems run without DOTS codegen, so it uses `EntityQuery` + `EntityManager`, not `Entities.ForEach`.
- Build structure is copied from `../plateup_nomess`, renamed to `PlateUpNoRush`: `Makefile`, `local.mk(.example)`, `version.txt` (starts at `0.1.0`), csproj with the version const and the deploy target, `README.md`, `CHANGELOG.md`, `.gitignore`, `research/decompile.sh`. Log prefix is `[PlateUp No Rush]`.

## Approaches

1. **Hold the timer just above zero (chosen).** A small system runs right before each vanilla timer system. For every active timer that is about to cross zero this frame, it lifts `RemainingTime` to a tiny floor that one frame's drain can't get through. The vanilla `< 0` / `<= 0` check never fires. Small, with no copied game logic, so it should hold up through game updates.
2. *Replace both timer systems* with copies that clamp at exactly 0. The behaviour is exact, but it copies about 150 lines of game logic and is fragile when the game or other mods change. Rejected.
3. *Harmony patch.* Not available without an extra dependency. Rejected.

## How it works (decided)

- `Mod.cs`: logs `PlateUp No Rush <version> loaded`, the same as No Mess.
- A queue guard system `[UpdateBefore(typeof(UpdateQueuePatience))]` targets the `SQueueMarker` entity's `CPatience`. If it is `Active` and could reach `< 0` this frame, it raises `RemainingTime` to the floor.
- A seated guard system `[UpdateBefore(typeof(UpdateCustomerImpatience))]` targets customer groups with an active `CPatience` and without `CGroupLeaving` / `CGroupStartLeaving`, and does the same. Note that `CCustomerSettings.AddPatience` clamps to `[0, StartTime]` and the vanilla check is `<= 0`, so the floor must be strictly positive.
- **Floor:** based on this frame's `Time.DeltaTime` and an upper bound on that timer's drain rate, with a safety margin of at least 2×. A small constant minimum applies too. On screen it reads as empty.
- Logs once on the first save of each kind ("Held queue patience at zero", "Held customer patience at zero"). Further saves aren't logged.

## Left to the builder

- Check which system group `UpdateQueuePatience` and `UpdateCustomerImpatience` run in, and put the guards in the same group with `[UpdateInGroup]`. `UpdateBefore` across groups is ignored.
- Choose the exact rate bound for each timer. Queue: `num7 * num4 * num3 / factor` from `UpdateQueuePatience`, or `LastUpdateRate` × the player modifier × a margin. Seated: `dt * 4 * playerFactor / Patience[reason]`, with the ×4 coming from "watched in room". Check what `Factor` does when it is divided by.
- Testing is manual in-game: let the queue sit at the door and let a table wait. The bars should empty and stay empty, lives shouldn't change, and the log lines should appear.
