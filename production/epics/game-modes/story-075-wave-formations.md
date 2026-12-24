# Story 075: Wave formations and attack sides

> **Epic**: game-modes
> **Status**: Complete
> **Layer**: Core
> **Type**: Integration
> **Estimate**: S
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-24

## Context

**Brief**: `design/game-brief.md` item 34; decisions log in `EPIC.md` ("Units", waves)
**Builds on**: story 071 (waves as unit mixes), 005 (wave spawner)
**Engine**: Unity 6000.3.10f1 | **Risk**: LOW

**Goal:** a wave arrives as one big column or as several groups at once, from chosen sides, never as groups one after another.

## Scope

- **In:** a wave's formation in data: one column, or N groups; each group's side of the board (or "any"); all groups start within a short
  window of each other; the spawn points on a side come from the board edge; an API to set the sides from outside (Sandbox, story 078).
- **Out:** which units each group holds beyond the wave's mix (split evenly by type unless the data says otherwise); the wave generator
  (084).

## Acceptance Criteria

- [x] AC-1 A one-column wave spawns from one side as today.
- [x] AC-2 A three-group wave spawns its groups from three sides within the start window; no group waits for another to finish.
- [x] AC-3 Sides set from outside override the data; a side with no reachable spawn point is refused with a reason.
- [x] AC-4 The path preview (story 014) shows one route per group.
- [x] AC-5 The five preset waves play as before when their data says one column (regression replay).

## Dependencies

- Depends on: 071. Unlocks: 078, 084.

## Files

- Assets/Scripts/Pathfinding/BoardSides.cs
- Assets/Scripts/Siege/WaveFormation.cs
- Assets/Scripts/Siege/WaveFormationDemoStage.cs
- Assets/Scripts/Siege/WaveSet.cs
- Assets/Scripts/Siege/WaveSpawner.cs
- Assets/Scripts/Siege/SiegeDirector.cs
- Assets/Scripts/Pathfinding/EnemyPathfinder.cs
- Assets/Scripts/Pathfinding/EnemyPathTracker.cs
- Assets/Scripts/Pathfinding/PathPreviewView.cs
- Assets/Data/Waves/WaveData.json
- Assets/Data/Waves/WaveData.md
- Assets/Tests/EditMode/Siege/Editor/WaveFormationTests.cs
- Assets/Scripts/Siege/WaveReplayStage.cs (stops at the end of an endless run, story 082's RunOver)

Launch the game and Unity only through `tools/run-hidden.ps1` (`CLAUDE.md`, "Never interrupt the user's screen").

## Test Evidence

**Story Type**: Integration
**Required evidence**: screenshots of a one-column and a three-group wave with their path previews, in
`production/qa/evidence/story-075-wave-formations/`

**Status**: [x] Created — previews, wave shots and logs (01 one column, 02 three groups, 03 sides set from outside), editmode.xml
(121/121), replay-075.log in `production/qa/evidence/story-075-wave-formations/`

## Completion Notes
**Completed**: 2026-12-24
**Criteria**: 5/5 passing (none deferred)
**Deviations**: None. Unity-rewritten .mat, .asset and ProjectSettings files are left out of the commit. Main has since merged 074 and
083, which touch SiegeDirector, WaveSet, WaveSpawner, WaveData and the path files: merge with care.
**Test Evidence**: production/qa/evidence/story-075-wave-formations/ (screenshots, logs, WaveFormationTests 26 tests, replay waves 1-5
byte-identical to story 071)
**Reviewed by**: self, no independent review (Solo mode; QL-TEST-COVERAGE and LP-CODE-REVIEW skipped; engine check by unity-specialist)

## Calls beyond the design
- Board sides 0 to 5: side k covers angles [60k, 60k+60) from grid +X, anticlockwise seen from above; side 1 is the +Z edge (`BoardSides.cs`) · kept 2026-12-24
- Sides set from outside stay in force for every later wave until cleared (`SiegeDirector.TrySetAttackSides`) · kept 2026-12-24
- A side is unreachable only when its whole edge is rock or water cuts its route off; a side walled in by cliffs is accepted (`BoardSides.IsReachable`) · kept 2026-12-24
- Each group spawns at the wave's spawn_rate divided by the number of groups, so the wave keeps its pace (`WaveSpawner.Tick`) · kept 2026-12-24
- Group g starts at g × formation_window / N; formation_window is 1.5 s (`WaveFormation.StartTime`, `WaveData.json`) · kept 2026-12-24
- Each unit type is split evenly over the groups, remainder to the first; the data cannot set another split (`WaveFormation.ShareOf`) · kept 2026-12-24
- Past the last preset wave the path preview follows the repeating wave that comes next (`SiegeDirector.NextWave`) · kept 2026-12-24
- A climber line is drawn for a side only when a group there really gets climbers (`SiegeDirector.ClimberRouteFrom`) · kept 2026-12-24
- Refusal wordings, e.g. "Side 2 is cut off by water: no way from it reaches the keep." (`BoardSides.cs`) · kept 2026-12-24
