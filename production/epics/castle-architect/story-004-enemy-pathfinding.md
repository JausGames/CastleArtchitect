# Story 004: Enemy pathfinding on the quad graph

> **Epic**: castle-architect
> **Status**: Ready
> **Layer**: Core
> **Type**: Logic
> **Estimate**: M
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: [set by /dev-story when implementation begins]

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

- Assets/Scripts/Pathfinding/*.cs
- Assets/Tests/EditMode/Pathfinding/PathfindingTests.cs

---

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
