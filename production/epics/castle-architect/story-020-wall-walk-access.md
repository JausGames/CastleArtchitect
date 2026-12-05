# Story 020: Wall-walk access: stairs and tower doors

> **Epic**: castle-architect
> **Status**: Draft (re-plan needed, story 039)
> **Layer**: Feature
> **Type**: Integration
> **Estimate**: L
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-02

## Re-plan decision (story 039, 2026-12-05)

**Decision**: Re-plan. Re-plan stairs and tower doors for the dual mesh. Rewrite acceptance criteria before building.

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

- [ ] **Rule**: every walkway (exposed wall top) must be reachable from the ground inside the castle: through a tower door onto the walkway, a stair against an inner wall face, or a house roof terrace at the same level. Reachability is computed from occupancy
- [ ] Where a walkway is unreachable, the solver adds a stair automatically on the inner face (the side away from the nearest spawn edge) at the cheapest cell, like columns: derived, never stored, deterministic
- [ ] Where a tower stands on a walkway, it gets a door opening onto it
- [ ] If no inner face has room for a stair, the walkway is drawn without crenels and its towers fire at `unmanned_fire_factor` (data): an unreachable rampart cannot be defended. The hover preview says so
- [ ] Stairs block enemies like walls (they are inside the castle) and have their own health in data
- [ ] `ValidateSolver()` covers: a ring wall that gets one stair, a wall reached by a tower door, a wall with no room for a stair, and undo/redo
- [ ] Retained screenshots: a ring wall with its auto stair, and a tower door onto a walkway

---

## Implementation Notes

- Reuse the terrace stair mesh (`AddTerraceStairs`) where possible
- Stairs are derived state like columns and gates

---

## Out of Scope

- Defenders walking on walls
- Interior stairs inside towers

---

## Files

- Assets/Scripts/Building/AccessRule.cs (new)
- Assets/Scripts/Building/CastleState.cs
- Assets/Scripts/TileSolver/TileSolverView.cs
- Assets/Scripts/Pathfinding/EnemyPathfinder.cs
- Assets/Scripts/Siege/TowerFireController.cs
- Assets/Data/Towers/TowerData.json
- Assets/Data/Waves/WaveData.json

## QA Test Cases

*N/A — no qa-lead specs at this tier; implement against the Acceptance Criteria above*

---

## Test Evidence

*Governed by `qa.level`: at `qa.level: minimal` tests are waived (advisory), but the screenshots are not.*

**Story Type**: Integration
**Required evidence**: `validation.log` and retained screenshots in `production/qa/evidence/story-020-wall-walk-access/`

**Status**: [ ] Not yet created

---

## Dependencies

- Depends on: `production/epics/castle-architect/story-003c-context-driven-buildings.md`, `production/epics/castle-architect/story-013-overhangs-auto-columns.md`, `production/epics/castle-architect/story-004-enemy-pathfinding.md`
- Unlocks: none
