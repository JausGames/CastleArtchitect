# Story 025: Cutaway view by level

> **Epic**: castle-architect
> **Status**: Ready
> **Layer**: Presentation
> **Type**: UI
> **Estimate**: S
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-02

## Re-plan decision (story 039, 2026-12-05)

**Decision**: Retarget. Retarget to the vertex model. Levels are unchanged.

## Context

**GDD**: `design/game-brief.md`
**Requirement**: Brief building-tool expansion item 23, from the building-tool review with the owner, 2026-12-02


**ADR Governing Implementation**: N/A (minimal — no ADRs)
**ADR Decision Summary**: N/A (minimal — no ADRs)
**ADR Version**: N/A (minimal — no ADRs)

**Engine**: Unity 6000.3.10f1 | **Risk**: LOW
**Engine Notes**: none (no ADR engine-compatibility analysis at minimal)

**Control Manifest Rules (this layer)**: N/A (minimal — no control manifest)

---

## Acceptance Criteria

- [ ] When a level is locked (Q/E), everything above it is hidden, and the locked level's tops are drawn with a flat cut cap so the player sees the floor plan
- [ ] Key **X** toggles cutaway on and off independently of the level lock
- [ ] Blocks below the cut level stay fully drawn; columns and arches are cut at the same plane
- [ ] Cutaway is off during Test, and the level lock returns as it was in Build after the wave
- [ ] Retained screenshots: an aqueduct castle at full height and cut at level 2

---

## Implementation Notes

- Hide whole pieces above the cut rather than a shader clip plane, unless the clip is cheaper; measure both

---

## Out of Scope

- Cutting along a vertical plane

---

## Files

- Assets/Scripts/Building/BlockPlacementController.cs
- Assets/Scripts/TileSolver/TileSolverView.cs
- Assets/Scripts/UI/PhaseHud.cs

## QA Test Cases

*N/A — no qa-lead specs at this tier; implement against the Acceptance Criteria above*

---

## Test Evidence

*Governed by `qa.level`: at `qa.level: minimal` tests are waived (advisory), but the screenshots are not.*

**Story Type**: UI
**Required evidence**: Retained screenshots in `production/qa/evidence/story-025-cutaway-view/`

**Status**: [ ] Not yet created

---

## Dependencies

- Depends on: `production/epics/castle-architect/story-013-overhangs-auto-columns.md`
- Unlocks: none
