# Story 004: Enemy pathfinding on the quad graph

> **Epic**: castle-architect
> **Status**: Complete
> **Layer**: Core
> **Type**: Logic
> **Estimate**: M
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-11-30

## Context

**GDD**: `design/game-brief.md`
**Requirement**: Brief MVP feature 4

**ADR Governing Implementation**: N/A (minimal — no ADRs)
**ADR Decision Summary**: N/A (minimal — no ADRs)
**ADR Version**: N/A (minimal — no ADRs)

**Engine**: Unity 6000.3.10f1 | **Risk**: HIGH
**Engine Notes**: none (no ADR engine-compatibility analysis at minimal)

**Control Manifest Rules (this layer)**: N/A (minimal — no control manifest)

---

## Acceptance Criteria

- [ ] Enemies path over the quad graph from the map edge towards the keep
- [ ] Wall and tower cells are obstacles; gate cells are passable but breakable weak points
- [ ] When walls fully enclose the keep, the path targets the cheapest block to break (a gate before a wall) rather than failing
- [ ] The path recomputes when the castle changes
- [ ] A test covers: open route, fully walled keep, gate present

---

## Implementation Notes

- Treat breakable blocks as traversable at a high cost so one search covers both walking and breaking through
- Keep the graph read-only for this story; health lives in Story 006

---

## Out of Scope

- Story 005: spawning enemies and phases
- Story 006: damaging blocks
- Climber and ram enemy types

---

## Files

- Assets/Scripts/Pathfinding/PathfindingSettings.cs
- Assets/Scripts/Pathfinding/EnemyPath.cs
- Assets/Scripts/Pathfinding/EnemyPathfinder.cs
- Assets/Scripts/Pathfinding/EnemyPathTracker.cs
- Assets/Tests/EditMode/Pathfinding/Editor/PathfindingTests.cs

## QA Test Cases

*N/A — no qa-lead specs at this tier; implement against the Acceptance Criteria above*

---

## Test Evidence

*Governed by `qa.level`: at `qa.level: minimal` tests are waived (advisory).*

**Story Type**: Logic
**Required evidence**: `Assets/Tests/EditMode/Pathfinding/PathfindingTests.cs`

**Status**: [ ] Not yet created

---

## Dependencies

- Depends on: `production/epics/castle-architect/story-002-block-placement-camera.md`
- Unlocks: `production/epics/castle-architect/story-005-phases-wave-spawner.md`

---

## Completion Notes
**Completed**: 2026-11-30
**Criteria**: 5/5 passing (no deferred items)
**Deviations**: Advisory — test result file `tests/TestResults_20261130_151710.xml` and `Assets/Tests.meta` are not in `## Files`. Engine-review notes left open: the tracker's host (Story 005) must `Dispose()` it in `OnDestroy`; `PathChanged` handlers must not edit the castle; gate cost below wall cost is a tuning convention only; the path recomputes on every paint step.
**Test Evidence**: `Assets/Tests/EditMode/Pathfinding/Editor/PathfindingTests.cs` — 5/5 passed in Unity Test Runner (`tests/TestResults_20261130_151710.xml`); waived at qa.level minimal but written. Lives in an `Editor` folder because the project has no assembly definitions.
**Reviewed by**: self, no independent review

## Calls beyond the design
- Break costs open 1 / gate 15 / wall 50 / tower 60 / house 80 (`PathfindingSettings.cs`) · kept 2026-11-30
- Houses and towers are breakable at a high cost, not impassable (`PathfindingSettings.cs`, `EnemyPathfinder.CostOf`) · kept 2026-11-30
- Path starts at the cheapest map-edge cell; ground level only (`EnemyPathfinder.FindPath`, `KindOf`) · kept 2026-11-30
- Keep cell costs 0 at any height; recompute on every castle change with no delay (`EnemyPathfinder.KindOf`, `EnemyPathTracker`) · kept 2026-11-30
