# Story 028: Terrain: elevation and rocks

> **Epic**: castle-architect
> **Status**: Ready
> **Layer**: Foundation
> **Type**: Integration
> **Estimate**: XL
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-02

## Context

**GDD**: `design/game-brief.md`
**Requirement**: Brief building-tool expansion item 26, from the building-tool review with the owner, 2026-12-02


**ADR Governing Implementation**: N/A (minimal — no ADRs)
**ADR Decision Summary**: N/A (minimal — no ADRs)
**ADR Version**: N/A (minimal — no ADRs)

**Engine**: Unity 6000.3.10f1 | **Risk**: HIGH
**Engine Notes**: none (no ADR engine-compatibility analysis at minimal)

**Control Manifest Rules (this layer)**: N/A (minimal — no control manifest)

---

## Acceptance Criteria

- [ ] The grid generator adds a deterministic height per quad from the seed (a gentle hill, data-driven: `hill_count`, `max_terrain_levels`), in whole levels so stacking still uses one level height
- [ ] A raised quad counts as solid ground for placement: level 0 of a block there sits on top of the terrain, and the support rule treats terrain as solid
- [ ] A few rock outcrops (data, `rock_count`) are unbuildable, impassable quads; placement refuses them with the reason *rock* (story 016)
- [ ] Walkers climb one terrain level per step and cannot climb two; the pathfinder cost of uphill steps is data (`uphill_cost`), so high ground is a real defensive position
- [ ] Tower range counts terrain height (`RangeFor(terrainLevel + height)`)
- [ ] The ground mesh shows the terrain steps as bevelled clay terraces in the Tabletop colour (art bible §3.4, §6)
- [ ] Existing preview scenes keep a flat map (terrain off by default in their settings), so earlier stories' validation still passes
- [ ] Retained screenshots: the hill map in Build, a castle on the hilltop, and walkers taking the slope

---

## Implementation Notes

- This touches the grid, placement, pathfinding and towers; land it behind a `GridSettings` flag
- Story 013's columns drop to the terrain top, not to height 0

---

## Out of Scope

- Smooth slopes or sculpting by the player
- Water (story 029)

---

## Files

- Assets/Scripts/Grid/GridGenerator.cs
- Assets/Scripts/Grid/GridData.cs
- Assets/Scripts/Grid/GridSettings.cs
- Assets/Scripts/Grid/GridRenderer.cs
- Assets/Scripts/Building/CastleState.cs
- Assets/Scripts/Building/SupportSolver.cs
- Assets/Scripts/Pathfinding/EnemyPathfinder.cs
- Assets/Scripts/Siege/TowerFireController.cs

## QA Test Cases

*N/A — no qa-lead specs at this tier; implement against the Acceptance Criteria above*

---

## Test Evidence

*Governed by `qa.level`: at `qa.level: minimal` tests are waived (advisory), but the screenshots are not.*

**Story Type**: Integration
**Required evidence**: `validation.log`, pathfinding tests and retained screenshots in `production/qa/evidence/story-028-terrain-elevation/`

**Status**: [ ] Not yet created

---

## Dependencies

- Depends on: `production/epics/castle-architect/story-001-irregular-quad-grid.md`, `production/epics/castle-architect/story-004-enemy-pathfinding.md`, `production/epics/castle-architect/story-013-overhangs-auto-columns.md`, `production/epics/castle-architect/story-016-placement-refusal-reasons.md`
- Unlocks: `production/epics/castle-architect/story-029-moat-drawbridge.md`
