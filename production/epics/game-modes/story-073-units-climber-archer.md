# Story 073: Units II: climber and archer

> **Epic**: game-modes
> **Status**: Ready
> **Layer**: Core
> **Type**: Integration
> **Estimate**: M
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-23

## Context

**Brief**: `design/game-brief.md` item 32; decisions log in `EPIC.md` ("Units")
**Builds on**: story 072
**Engine**: Unity 6000.3.10f1 | **Risk**: MEDIUM (the climber changes what blocks a path)

**Goal:** two enemies that do not have to break their way in.

| Type | Behaviour |
|---|---|
| Climber | Goes over a wall of any height instead of breaking it; each level takes extra time. The path search prices a climb by the wall's height |
| Archer | Stops at its range and shoots any block, the keep included, instead of walking up to it |

## Scope

- **In:** the climb as a path step with a time cost per level (setting in `WaveData.json`), animated as a simple move up and over; the
  archer's stand-off and projectile (the tower shot look, recoloured); their numbers; a climb height limit settable from outside.
- **Out:** the reward "climbers can't pass walls of 2 levels or more" (083 uses the limit this story exposes); models (076).

## Acceptance Criteria

- [ ] AC-1 A climber facing a closed wall climbs it; a taller wall takes visibly longer; it never climbs a tower or the keep.
- [ ] AC-2 The path preview (story 014) shows a climber's route over a wall when climbing is cheaper than going round or breaking through.
- [ ] AC-3 An archer stops at its range and shoots its target until it breaks, then moves on; it damages the keep from range.
- [ ] AC-4 With the climb height limit at 0 the climber behaves as a walker.
- [ ] AC-5 Walkers and the four types of 072 behave as before (regression replay).

## Dependencies

- Depends on: 072 (same files). Unlocks: 074, 083.

## Files

- Assets/Scripts/Siege/Walker.cs, TowerFireController.cs (shot look reuse)
- Assets/Scripts/Pathfinding/EnemyPathfinder.cs, PathPreviewView.cs
- Assets/Data/Waves/WaveData.json, WaveData.md

Launch the game and Unity only through `tools/run-hidden.ps1` (`CLAUDE.md`, "Never interrupt the user's screen").

## Test Evidence

**Story Type**: Integration
**Required evidence**: screenshots of a climb over a low and a tall wall and of an archer at range, in
`production/qa/evidence/story-073-units-climber-archer/`; regression replay log

**Status**: [ ] Not yet created
