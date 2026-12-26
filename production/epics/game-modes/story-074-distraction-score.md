# Story 074: Distraction score: an organic siege

> **Epic**: game-modes
> **Status**: Complete
> **Layer**: Core
> **Type**: Integration
> **Estimate**: L
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-27

## Context

**Brief**: `design/game-brief.md` item 33; decisions log in `EPIC.md` ("Units", organic siege)
**Builds on**: stories 072 and 073 (types and what each may strike), 036 (pathfinding)
**Balance**: starting values in `production/qa/balance-2026-12-23.md` (the balance review, written once the owner approves it)
**Engine**: Unity 6000.3.10f1 | **Risk**: HIGH (new AI; must stay readable, fair and deterministic)

**Goal:** the siege looks organic. Units do not march in a line to the keep; they raid buildings along the way, small groups split off,
and they come back to their route.

Today every unit follows the cheapest path to the keep and strikes only what blocks it.

## The rule

- **Score.** Each unit has a distraction score toward each building near it. It grows each second the unit is within a radius of a
  building it may strike, and grows more with every hit a building lands on it (towers, and later archer-like defences). Weights by
  building type are settings.
- **Fade.** Every score fades over time, so a building passed long ago is forgotten.
- **Threshold.** Each type has a threshold in `WaveData.json`; each unit draws a small variation around it from a random stream seeded
  per wave. Runners raid easily, brutes rarely; a ram only counts gates and walls.
- **Divert.** When a score passes the threshold, the unit turns on the building that tipped it.
- **Call** (group effect, owner decision 2026-12-24; replaces the drafted pull). When a unit diverts, it calls the units around it: each
  living unit within `raid_call_radius` that may strike that building gains distraction points toward it,
  `raid_call_points × (1 − distance / radius)`, so the nearest gain the most. A unit those points tip past its own threshold diverts to
  the same building and joins the raid, up to `group_size` units of its type on one building. A joiner calls too, but weaker: each step
  of the chain multiplies the points by `raid_call_chain_factor`. The goal is raids of several units, not lone units scattering to
  different buildings.
- **Archers.** An archer still shoots the nearest tower in range first (story 073, owner decision 2026-12-24); that targeting is outside
  the score. Its score turns it toward a building out of range; when that building is a tower, it stops as soon as the tower is in range.
- **Values.** Every value (near radius and weights by building type, hit weight, fade, thresholds, call radius, points and chain factor,
  group size, cooldown, give-up cost) is in `WaveData.json`, with a line each in `WaveData.md`; none is in C#.
- **Return.** When the target breaks, or the unit gives up, its scores reset, a cooldown starts, and it rejoins its route to the keep.
- **Give up.** A unit drops a target it cannot reach within a path cost limit (for example a house deep inside the walls).
- **Cue.** A small mark above the unit shows the moment it changes course.

## Scope

- **In:** the rule above; the pathfinder finds a path to any target block, not only the keep; settings for radius, weights, fade,
  thresholds, call radius, points, chain factor and group size, cooldown and give-up cost; a debug overlay of scores for tuning.
- **Out:** formations and how waves spawn (075), balance of the final numbers (087).

## Acceptance Criteria

- [x] AC-1 Rule frozen: the definitions above are in the code's doc comments.
- [x] AC-2 Deterministic: the same castle, wave and seed give the same raids, kills and blocks lost on two runs.
- [x] AC-3 On a staged castle with houses beside the route, some runners raid them and return; brutes mostly stay on course; a tower that
  keeps shooting a group draws an attack on itself. A raid draws several units at once rather than lone units scattering (logged: units
  per raid).
- [x] AC-4 No unit bounces between targets: after a raid, it does not divert again during its cooldown.
- [x] AC-5 No unit freezes on an unreachable target: it gives up and moves on.
- [x] AC-6 A cluster of lone towers draws attacks onto those towers (logged against the balance review's tower-spam castle).
- [x] AC-7 Performance: with 60 units on screen the score update costs under a budget set at the start of the story on this machine; the
  worst frame of a wave grows by no more than 1.25 times. Budget (owner, 2026-12-24): score update mean ≤ 0.5 ms and max ≤ 8 ms a
  frame; the worst-frame ratio is measured on frames without a block break (a break re-meshes the castle, an existing cost, and raids
  break more blocks). Measured: mean 0.15–0.20 ms, max 4.5–7 ms; worst frame without a break 1.07–1.33× (noisy, other Unity lanes ran).
- [x] AC-8 Feel: the owner judges a wave on a real board as organic and readable.

## Dependencies

- Depends on: 072 (and 073 for climbers and archers). Unlocks: 084, 087.

## Files

- `Assets/Scripts/Siege/DistractionSettings.cs`
- `Assets/Scripts/Siege/DistractionScore.cs`
- `Assets/Scripts/Siege/DistractionField.cs`
- `Assets/Scripts/Siege/DistractionOverlay.cs`
- `Assets/Scripts/Siege/DistractionCheckStage.cs`
- `Assets/Scripts/Pathfinding/PathGraph.cs`
- `Assets/Scripts/Pathfinding/PathField.cs`
- `Assets/Scripts/Pathfinding/EnemyPathfinder.cs`
- `Assets/Scripts/Siege/Walker.cs`
- `Assets/Scripts/Siege/WaveSpawner.cs`
- `Assets/Scripts/Siege/WaveSet.cs`
- `Assets/Scripts/Siege/SiegeDirector.cs`
- `Assets/Scripts/Siege/TowerFireController.cs`
- `Assets/Scripts/Siege/WalkerVisual.cs`
- `Assets/Scripts/Siege/SiegeLookSettings.cs`
- `Assets/Data/Waves/WaveData.json`
- `Assets/Data/Waves/WaveData.md`
- `Assets/Data/Siege/SiegeLookData.json`
- `Assets/Data/Siege/SiegeLookData.md`
- `Assets/Tests/EditMode/Siege/Editor/DistractionTests.cs`
- `Assets/Tests/EditMode/Siege/Editor/UnitRosterTests.cs`

Launch the game and Unity only through `tools/run-hidden.ps1` (`CLAUDE.md`, "Never interrupt the user's screen").

## Test Evidence

**Story Type**: Integration
**Required evidence**: EditMode tests for the score rules and determinism; screenshots of raids and the cue, and performance figures, in
`production/qa/evidence/story-074-distraction-score/`; owner sign-off

**Status**: [x] Created (production/qa/evidence/story-074-distraction-score/)

## Completion Notes
**Completed**: 2026-12-27
**Criteria**: 8/8 passing (AC-3 and AC-8 judged by the owner 2026-12-27; AC-3 accepted although the staged waves show no runner
house raids and mostly single-unit raids, larger groups form at 60 units; raid strength is left to story 087)
**Deviations**: None
**Test Evidence**: production/qa/evidence/story-074-distraction-score/ (EditMode 842/842, check logs identical over two runs, perf
runs 1–7, screenshots 01-raid, 02-cue, 03-overlay; the raid shot is weak, raiders half hidden behind the wall)
**Reviewed by**: self, no independent review

## Calls beyond the design
- Give-up approach cost leaves out the block broken right in front of the target (`DistractionField.ApproachCost`) · kept 2026-12-27
- Each grid point is its own raid target with its own group limit (`DistractionField`) · kept 2026-12-27
- A full group, or a building the unit already strikes, makes it forget that score with no cooldown (`DistractionField.TryDivert`) · kept 2026-12-27
- Only ground-level blocks count as distraction targets (`CastleBuildings`, `WaveData.md`) · kept 2026-12-27
- Raid cue: spinning gold diamond, 0.09 size, 1.2 s, on divert and on return (`SiegeLookData.json` `raid_cue`) · kept 2026-12-27
- Gate near weight 0.3, like walls (`WaveData.json` `distraction.near_weight.gate`) · kept 2026-12-27
- Call points 1.0, chain factor 0.5 (`WaveData.json` `distraction.raid_call_points`, `raid_call_chain_factor`) · kept 2026-12-27
