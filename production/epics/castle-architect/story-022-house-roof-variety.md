# Story 022: House and roof variety

> **Epic**: castle-architect
> **Status**: Ready
> **Layer**: Presentation
> **Type**: Visual/Feel
> **Estimate**: L
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-02

## Context

**GDD**: `design/game-brief.md`
**Requirement**: Brief building-tool expansion item 20, from the building-tool review with the owner, 2026-12-02


**ADR Governing Implementation**: N/A (minimal — no ADRs)
**ADR Decision Summary**: N/A (minimal — no ADRs)
**ADR Version**: N/A (minimal — no ADRs)

**Engine**: Unity 6000.3.10f1 | **Risk**: MEDIUM
**Engine Notes**: none (no ADR engine-compatibility analysis at minimal)

**Control Manifest Rules (this layer)**: N/A (minimal — no control manifest)

---

## Acceptance Criteria

- [ ] Roof form is chosen from the house footprint: a one-cell-wide chain stays gabled, a compact block of 4+ cells becomes hipped, an L or T footprint gets a valley where two ridges meet
- [ ] Houses get chimneys by rule: one per `chimney_cells` cells of roof (data), on the ridge, placed deterministically from the quad index
- [ ] Two to three house styles (for example timber-framed upper storey, plain plaster, stone ground floor) are chosen by rule from the context (a house against a wall is stone-based, a house on a terrace is timber-framed) and blend with the four façade colours the player already picks
- [ ] The player never picks a style; Shift-click still only recolours
- [x] Art bible §6 describes the roof forms and house styles (amended and approved by the owner 2026-12-02); the build matches it
- [ ] Solve time of a 100-cell stroke does not rise more than 10%
- [ ] Retained screenshots: a gabled chain, a hipped block, an L house with a valley, and each house style

---

## Implementation Notes

- The existing `HouseRoofPlan` / `BuildRoofSpines` already handles chains; extend it rather than replace it

---

## Out of Scope

- Player-chosen styles
- Furnished interiors

---

## Files

- Assets/Scripts/TileSolver/TileSolverView.cs
- Assets/Scripts/TileSolver/CastleVisualStyle.cs
- Assets/Scripts/TileSolver/TilePieceCatalog.cs

## QA Test Cases

*N/A — no qa-lead specs at this tier; implement against the Acceptance Criteria above*

---

## Test Evidence

*Governed by `qa.level`: at `qa.level: minimal` tests are waived (advisory), but the screenshots are not.*

**Story Type**: Visual/Feel
**Required evidence**: Retained screenshots and owner sign-off in `production/qa/evidence/story-022-house-roof-variety/`

**Status**: [ ] Not yet created

---

## Dependencies

- Depends on: `production/epics/castle-architect/story-003c-context-driven-buildings.md`, `production/epics/castle-architect/story-008-art-palette-materials.md`
- Unlocks: none
