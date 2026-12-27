# Story 073: Units II: climber and archer

> **Epic**: game-modes
> **Status**: Complete
> **Layer**: Core
> **Type**: Integration
> **Estimate**: M
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-27

## Context

**Brief**: `design/game-brief.md` item 32; decisions log in `EPIC.md` ("Units")
**Builds on**: story 072
**Engine**: Unity 6000.3.10f1 | **Risk**: MEDIUM (the climber changes what blocks a path)

**Goal:** two enemies that do not have to break their way in.

**Owner decision (balance Q&A, 2026-12-24):** archers shoot the nearest tower in range, not any block. Range 1.6 and damage 2
retune them against `production/qa/balance-2026-12-23.md` §8 (model: walled castle 14.0 waves, tower spam 6.0).

| Type | Behaviour |
|---|---|
| Climber | Goes over a wall of any height instead of breaking it; each level takes extra time. The path search prices a climb by the wall's height |
| Archer | Stops at its range and shoots the nearest tower in range, even off its route and over walls. With no tower in range it shoots what blocks its route, the keep included, from range, instead of walking up to it |

## Scope

- **In:** the climb as a path step with a time cost per level (setting in `WaveData.json`), animated as a simple move up and over; the
  archer's stand-off and projectile (the tower shot look, recoloured); their numbers; a climb height limit settable from outside.
- **Out:** the reward "climbers can't pass walls of 2 levels or more" (083 uses the limit this story exposes); models (076).

## Acceptance Criteria

- [ ] AC-1 A climber facing a closed wall climbs it; a taller wall takes visibly longer; it never climbs a tower or the keep.
- [ ] AC-2 The path preview (story 014) shows a climber's route over a wall when climbing is cheaper than going round or breaking through.
- [ ] AC-3 An archer stops at its range and shoots its target until it breaks, then moves on; it damages the keep from range.
  A tower in range is shot even off its route, over walls (owner decision, balance Q&A 2026-12-24).
- [ ] AC-4 With the climb height limit at 0 the climber behaves as a walker.
- [ ] AC-5 Walkers and the four types of 072 behave as before (regression replay).

## Dependencies

- Depends on: 072 (same files). Unlocks: 074, 083.

## Files

- `Assets/Scripts/Pathfinding/EnemyPath.cs` — modified (`PathStep.ClimbLevels`, `IsClimb`; a climb step is not a break; `ClimbRule`)
- `Assets/Scripts/Pathfinding/EnemyPathfinder.cs` — modified (route with a climb rule; `ClimbHeight`, walls and stairs only)
- `Assets/Scripts/Pathfinding/EnemyPathTracker.cs` — modified (`Climbing(ClimbRule)`, the climber's route, cached)
- `Assets/Scripts/Pathfinding/PathPreviewView.cs` — modified (the climbers' line, when the next wave has climbers and their route differs)
- `Assets/Scripts/Siege/WaveSet.cs` — modified (`climb_time_per_level`, `attack`; `Climbs`, `Ranged`)
- `Assets/Scripts/Siege/UnitSurroundings.cs` — created (what a unit may ask of the board: nearest tower in range, ranged shot)
- `Assets/Scripts/Siege/Walker.cs` — modified (climb legs up and down the wall face; ranged look-ahead, nearest tower in range, ranged strike)
- `Assets/Scripts/Siege/WaveSpawner.cs` — modified (route per unit type, surroundings handed to each unit)
- `Assets/Scripts/Siege/SiegeDirector.cs` — modified (`ClimbLimit`, `ClimberRoute`, `PathFor(UnitStats)`, `NearestTower`, archer shots, `ShowNextWaveForDemo`)
- `Assets/Scripts/Siege/TowerFireController.cs` — modified (`FireUnitShot`: the tower shot recoloured, for archers)
- `Assets/Scripts/Siege/SiegeLookSettings.cs` — modified (`climber_line_colour`, `shot_tint`, `TryGetShotTint`)
- `Assets/Scripts/Siege/UnitDemoStage.cs` — modified (seven-type line-up; `--unit-demo climb-low|climb-tall|archer|preview-climber`; 073 scenarios in `--unit-check`)
- `Assets/Data/Waves/WaveData.json`, `Assets/Data/Waves/WaveData.md` — modified (climber `climb_time_per_level` 1.5; archer `attack: ranged`, range 1.6, damage 2)
- `Assets/Data/Siege/SiegeLookData.json`, `Assets/Data/Siege/SiegeLookData.md` — modified (climber and archer looks, archer shot tint, climbers' line colour)
- `Assets/Tests/EditMode/Siege/Editor/UnitBehaviourTests.cs` — modified (14 tests for 073)
- `Assets/Tests/EditMode/Siege/Editor/UnitRosterTests.cs` — modified (fixtures carry the new keys)

Launch the game and Unity only through `tools/run-hidden.ps1` (`CLAUDE.md`, "Never interrupt the user's screen").

## Test Evidence

**Story Type**: Integration
**Required evidence**: screenshots of a climb over a low and a tall wall and of an archer at range, in
`production/qa/evidence/story-073-units-climber-archer/`; regression replay log

**Status**: [x] Created: `01-climb-low.png`, `02-climb-tall.png`, `03-archer-at-range.png`, `04-preview-climber-route.png`,
`05-lineup-seven.png` (+ `-near`, `-grey`), `unit-check.log` (climb 1 level 1.50 s, 3 levels 4.50 s; limit 0; archers from 1.59–1.60),
`replay-after-073.log` (identical to story 071's), `editmode.xml` 169/169, `stamp.txt`. The two logs are kept as
`unit-check.txt` and `replay-after-073.txt` (the repo ignores `*.log`; copied from the story's worktree at close).

## Completion Notes
**Completed**: 2026-12-27
**Criteria**: 5/5 passing (AC-1 and AC-3 confirmed by the owner; AC-2, AC-4 and AC-5 in `unit-check.txt` and `replay-after-073.txt`,
whose replay is identical to story 071's `replay-after.log`)
**Deviations**: ADVISORY: the two evidence logs matched the `*.log` ignore rule and lived only in the story's worktree; copied in as
`.txt` at close. The evidence stamp shows 18 files changed after capture by later stories (074, 076, 079, 084, 086 and others);
the line-up screenshots show the placeholder shapes from before 076's models.
**Test Evidence**: `production/qa/evidence/story-073-units-climber-archer/` (integration test waived at qa.level minimal; 14 EditMode
tests written anyway; EditMode 169/169 at capture, 972/972 on main bbd9353, 2026-12-27)
**Reviewed by**: self, no independent review (QL-TEST-COVERAGE and LP-CODE-REVIEW skipped, solo mode)

## Calls beyond the design
- Climbing takes 1.5 s per wall level (`WaveData.json` `climb_time_per_level`) · kept 2026-12-27
- The archer's range is 1.6 and its damage 2 (`WaveData.json`) · kept 2026-12-27
- The climb is shown as a move up the wall face, over the top and down the other side (`Walker.cs`) · kept 2026-12-27
- The climbers' route line shows in the preview only when the next wave has climbers and their route differs from the walkers'
  (`PathPreviewView.cs`) · kept 2026-12-27
