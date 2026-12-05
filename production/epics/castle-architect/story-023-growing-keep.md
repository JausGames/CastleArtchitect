# Story 023: A keep that grows with the castle

> **Epic**: castle-architect
> **Status**: Ready
> **Layer**: Feature
> **Type**: Integration
> **Estimate**: M
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-02

## Re-plan decision (story 039, 2026-12-05)

**Decision**: Retarget. Retarget to the keep vertex.

## Context

**GDD**: `design/game-brief.md`
**Requirement**: Brief building-tool expansion item 21, from the building-tool review with the owner, 2026-12-02


**ADR Governing Implementation**: N/A (minimal — no ADRs)
**ADR Decision Summary**: N/A (minimal — no ADRs)
**ADR Version**: N/A (minimal — no ADRs)

**Engine**: Unity 6000.3.10f1 | **Risk**: MEDIUM
**Engine Notes**: none (no ADR engine-compatibility analysis at minimal)

**Control Manifest Rules (this layer)**: N/A (minimal — no control manifest)

---

## Acceptance Criteria

- [ ] The keep grows by rule from the castle around it: one storey per `keep_storey_blocks` blocks in the castle (data), up to `keep_max_storeys`, keeping its stepped silhouette, Verdigris cap and pennant (art bible §4.3)
- [ ] When the keep grows into a level that holds a player block, it stops one storey lower; it never deletes a block
- [ ] Keep health scales with storeys (`keep_health_per_storey`, data); the HUD keep health shows the new maximum
- [ ] The keep stays the tallest thing on the board where it can: if a tower is higher, the keep's pennant rises on a taller pole instead
- [ ] Undo/redo of the blocks that made the keep grow shrink it again
- [ ] Retained screenshots: the keep at 1, 2 and max storeys

---

## Implementation Notes

- The keep's storeys are derived state, not blocks, so undo works without extra history

---

## Out of Scope

- A multi-cell keep footprint
- Keep interiors

---

## Files

- Assets/Scripts/Building/CastleState.cs
- Assets/Scripts/TileSolver/TileSolverView.cs
- Assets/Scripts/Siege/HealthModel.cs
- Assets/Scripts/UI/PhaseHud.cs
- Assets/Data/Waves/WaveData.json

## QA Test Cases

*N/A — no qa-lead specs at this tier; implement against the Acceptance Criteria above*

---

## Test Evidence

*Governed by `qa.level`: at `qa.level: minimal` tests are waived (advisory), but the screenshots are not.*

**Story Type**: Integration
**Required evidence**: Retained screenshots and playtest note in `production/qa/evidence/story-023-growing-keep/`

**Status**: [ ] Not yet created

---

## Dependencies

- Depends on: `production/epics/castle-architect/story-006-health-win-lose.md`, `production/epics/castle-architect/story-011-art-clay-tile-ui.md`
- Unlocks: none
