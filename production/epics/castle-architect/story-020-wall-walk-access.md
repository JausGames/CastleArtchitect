# Story 020: Wall-walk access: stairs and tower doors

> **Epic**: castle-architect
> **Status**: Complete
> **Layer**: Feature
> **Type**: Integration
> **Estimate**: L
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-13

## Re-plan decision (story 039, 2026-12-05)

**Decision**: Re-plan. Re-plan stairs and tower doors for the dual mesh. Rewrite acceptance criteria before building.

**Resolved (2026-12-13)**: acceptance criteria rewritten for the dual grid, approved by the owner. An unreachable run costs visual only: `unmanned_fire_factor` is dropped and towers fire normally. One stair point reaches any height. `AddTerraceStairs` and `ValidateSolver()` no longer exist: the stair mesh is new and the checks go in a new editor validation.

## Context

**GDD**: `design/game-brief.md`
**Requirement**: Brief building-tool expansion item 18, from the building-tool review with the owner, 2026-12-02


**ADR Governing Implementation**: N/A (minimal — no ADRs)
**ADR Decision Summary**: N/A (minimal — no ADRs)
**ADR Version**: N/A (minimal — no ADRs)

**Engine**: Unity 6000.3.10f1 | **Risk**: MEDIUM
**Engine Notes**: none (no ADR engine-compatibility analysis at minimal)

**Control Manifest Rules (this layer)**: N/A (minimal — no control manifest)

---

## Acceptance Criteria

- [x] **AC-1 Rule**: a *walkway* is the top block of a Wall point (no block above it). Walkways that touch along a grid edge at the same level form a *run*. A run is reachable when it touches a Tower point that has a block at the run's level (that tower gets a door onto the run), touches a House top at the run's level, or has a derived stair. Reachability is computed from the blocks, never stored
- [x] **AC-2 Stair**: an unreachable run gets one derived stair on an empty ground point next to one of its wall points. The point must be farther from the map edge (border distance) than that wall point, and not a block, column, rock, gate, gatehouse or another stair. Pick the point farthest from the edge, ties to the lowest vertex index. The stair climbs from its own ground to the run's level, at any height. Derived like columns: never saved, never in undo; the same castle always gives the same stairs
- [x] **AC-3 No room**: when no point qualifies, the run is drawn without crenels and the hover preview says it cannot be defended. Towers fire normally; no placement is refused
- [x] **AC-4 Siege**: a stair blocks enemies like a wall (pathfinder Wall kind) and has its own health, `stair_health`, in `WaveData.json`. During Test stairs are frozen like columns, and a destroyed stair stays broken
- [x] **AC-5 Updates**: doors and stairs appear and disappear on place, remove, undo, redo and load. Save files are unchanged
- [x] **AC-6 Validation**: a new editor validation, writing `validation.log`, covers: a ring wall gets one stair; a run reached by a tower door gets none; a run with no room has no stair and no crenels; undo and redo
- [x] **AC-7 Evidence**: retained screenshots in `production/qa/evidence/story-020-wall-walk-access/`: a ring wall with its stair, and a tower door onto a walkway

---

## Implementation Notes

- Keep the rule pure, next to `SupportRule` and `BatterRule` (`AccessRule`), so the castle, view, hover preview, pathfinder and health model call one function
- Stairs are derived state like columns and gates; the stair mesh is new (the old terrace stair mesh is gone)

---

## Out of Scope

- Defenders walking on walls
- Interior stairs inside towers

---

## Files

- Assets/Data/Waves/WaveData.json
- Assets/Data/Waves/WaveData.md
- Assets/Scripts/Building/AccessRule.cs
- Assets/Scripts/Building/BatterRule.cs
- Assets/Scripts/Building/Editor/AccessValidation.cs
- Assets/Scripts/Building/PlacementHoverPreview.cs
- Assets/Scripts/Building/QuadTopology.cs
- Assets/Scripts/Building/VertexCastleState.cs
- Assets/Scripts/Building/VertexClassifier.cs
- Assets/Scripts/DualGrid/DualCastleView.cs
- Assets/Scripts/Pathfinding/EnemyPath.cs
- Assets/Scripts/Pathfinding/EnemyPathfinder.cs
- Assets/Scripts/Siege/HealthModel.cs
- Assets/Scripts/Siege/HealthSettings.cs
- Assets/Scripts/Siege/SiegeDirector.cs
- Assets/Scripts/Siege/WallWalkDemoStage.cs
- Assets/Scripts/Siege/WaveSet.cs
- Assets/Scripts/UI/StatsPanel.cs

## QA Test Cases

*N/A — no qa-lead specs at this tier; implement against the Acceptance Criteria above*

---

## Test Evidence

*Governed by `qa.level`: at `qa.level: minimal` tests are waived (advisory), but the screenshots are not.*

**Story Type**: Integration
**Required evidence**: `validation.log` and retained screenshots in `production/qa/evidence/story-020-wall-walk-access/`

**Status**: [x] validation.log (79 checks) and ring.png, tower.png, noroom.png retained

---

## Dependencies

- Depends on: `production/epics/castle-architect/story-003c-context-driven-buildings.md`, `production/epics/castle-architect/story-013-overhangs-auto-columns.md`, `production/epics/castle-architect/story-004-enemy-pathfinding.md`
- Unlocks: none

---

## Completion Notes
**Completed**: 2026-12-13
**Criteria**: 7/7 passing (AC-3 hover note and AC-4 siege read from the validation, not watched in the running game; the screenshots show the ring stair, the tower door and the flat no-room top)
**Deviations**: None blocking. Crenels were added to every reachable walkway (owner's choice, since no wall top had them). Nine changed files were not on the original Files list (classifier, topology, batter rule, hover preview, health settings, stats panel and others) because each had to recognise a stair point; all are now listed. Advisory: crenel, door and stair sizes are Inspector fields on `DualCastleLook` (like story 019's look values), not in the data file. `validation.log` is ignored by git.
**Test Evidence**: waived at qa.level minimal; validation.log and screenshots in production/qa/evidence/story-020-wall-walk-access/
**Reviewed by**: self, no independent review

## Calls beyond the design
- Levels count from each point's own ground; touching the keep does not make a run reachable; one door per touching walkway point; a stair's climb and the level above must be clear; a stair beside several walls climbs to the lowest-index one (`AccessRule.cs`) · kept 2026-12-13
- `stair_health` 40 (`WaveData.json`); a frozen stair outlives its wall; a broken stair's crenel gap stays until Test ends; a stair point is not enclosed ground (`VertexCastleState.cs`, `StatsPanel.cs`) · kept 2026-12-13
- Two crenels per open side, 0.28 level high, not toward gatehouses, hidden when the cutaway is at or below the walkway; four steps per level in two lanes; light stone frames and timber doors; hover note "no room for a stair, cannot be defended" (`DualCastleView.cs`, `PlacementHoverPreview.cs`) · kept 2026-12-13
