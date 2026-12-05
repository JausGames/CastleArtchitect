# Story 029: Moat and drawbridge

> **Epic**: castle-architect
> **Status**: Draft (re-plan needed, story 039)
> **Layer**: Feature
> **Type**: Integration
> **Estimate**: L
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-02

## Re-plan decision (story 039, 2026-12-05)

**Decision**: Re-plan. Re-plan moat and drawbridge for the point model. Rewrite acceptance criteria before building.

## Context

**GDD**: `design/game-brief.md`
**Requirement**: Brief building-tool expansion item 27, from the building-tool review with the owner, 2026-12-02


**ADR Governing Implementation**: N/A (minimal — no ADRs)
**ADR Decision Summary**: N/A (minimal — no ADRs)
**ADR Version**: N/A (minimal — no ADRs)

**Engine**: Unity 6000.3.10f1 | **Risk**: HIGH
**Engine Notes**: none (no ADR engine-compatibility analysis at minimal)

**Control Manifest Rules (this layer)**: N/A (minimal — no control manifest)

---

## Acceptance Criteria

- [ ] The player digs a moat by removing at ground level (right-click on bare ground) with the moat tool selected; a moat cell is water one level deep, drawn as a flat glazed water plane
- [ ] Walkers cannot cross water; they path around it, and if no route exists they attack the nearest gate or drawbridge
- [ ] A gate or gatehouse whose outer side faces a moat cell gets a **drawbridge** across that cell, by rule; the drawbridge is the only crossing and is breakable (data health). A destroyed drawbridge leaves the water impassable until rebuilt in Build
- [ ] Moat cells cannot hold blocks; placement refuses with the reason *water*
- [ ] Moat cells are saved by story 027 and undoable
- [x] Art bible §3.4 defines the water and drawbridge look (amended and approved by the owner 2026-12-02); the build matches it
- [ ] Retained screenshots: a ringed moat with a drawbridge in Build, and walkers queued at the drawbridge in Test

---

## Implementation Notes

- A moat cell is a new `CellOccupant`; keep pathing and placement on one rule
- On terrain (story 028), water only fills quads at the lowest local level

---

## Out of Scope

- Flowing water, rivers
- Raising and lowering the drawbridge by the player

---

## Files

- Assets/Scripts/Building/CastleState.cs
- Assets/Scripts/Building/CellClassifier.cs
- Assets/Scripts/Building/BlockPalette.cs
- Assets/Scripts/Pathfinding/EnemyPathfinder.cs
- Assets/Scripts/TileSolver/TileSolverView.cs
- Assets/Scripts/Grid/GridRenderer.cs
- Assets/Scripts/Siege/HealthModel.cs

## QA Test Cases

*N/A — no qa-lead specs at this tier; implement against the Acceptance Criteria above*

---

## Test Evidence

*Governed by `qa.level`: at `qa.level: minimal` tests are waived (advisory), but the screenshots are not.*

**Story Type**: Integration
**Required evidence**: Pathfinding tests and retained screenshots in `production/qa/evidence/story-029-moat-drawbridge/`

**Status**: [ ] Not yet created

---

## Dependencies

- Depends on: `production/epics/castle-architect/story-017-gatehouses.md`, `production/epics/castle-architect/story-028-terrain-elevation.md`
- Unlocks: none
