# Story 003b: Vertical stacking and multi-height pieces

> **Epic**: castle-architect
> **Status**: Complete
> **Layer**: Core
> **Type**: Integration
> **Estimate**: L
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-11-01

## Context

**GDD**: `design/game-brief.md`
**Requirement**: Brief MVP features 2 and 3 (height), from user feedback 2026-11-01

**ADR Governing Implementation**: N/A (minimal — no ADRs)
**ADR Decision Summary**: N/A (minimal — no ADRs)
**ADR Version**: N/A (minimal — no ADRs)

**Engine**: Unity 6000.3.10f1 | **Risk**: HIGH
**Engine Notes**: none (no ADR engine-compatibility analysis at minimal)

**Control Manifest Rules (this layer)**: N/A (minimal — no control manifest)

---

## Acceptance Criteria

- [ ] Clicking the top face of a block places the new block on top of it; clicking a side face places it next to the block at that height; clicking the ground places it at level 0
- [ ] Height comes from the clicked surface; the Q/E height selection (which today lets the player place a block at any level, floating in the air) is removed along with its HUD line; the maximum height comes from data
- [ ] A block can only be placed at level 0 on the ground or directly on top of an existing block: a placement with an empty cell below it is rejected, including a side-face click at a level above 0
- [ ] One level is shorter than today's 0.72 block height, so a stack of several levels grows gradually instead of shooting up; the level height stays a single data value shared by placement and the tile solver view
- [ ] The tile solver matches top/bottom sides: stacked walls read as one taller wall with no seams or mid-height caps, and a tower can rise from a wall
- [ ] Walls of different heights meet coherently (a step or an end cap, not a gap)
- [ ] Removing a block mid-stack leaves the blocks above in place (no collapse)
- [ ] Corner occupancy, undo/redo and the 256-mask solver validation all still hold across layers
- [ ] Retained screenshots: walls of 1, 2 and 3 levels side by side, and a tower over a wall

---

## Implementation Notes

- `CastleState` already addresses cells by `HeightStep` and builds 8-bit corner masks with top/bottom bits; the work is mostly in picking (raycast to block faces) and in the solver's top/bottom profiles
- Pieces need top and bottom side profiles so vertical neighbours constrain each other, like the horizontal side matching
- "No collapse" is the MVP choice; revisit in story 006 when breaches destroy blocks
- Support rule: enforce it in `CastleState` (not only in the picking code), so undo/redo and later systems cannot create a floating block by placement. Removing a block mid-stack is the only way an unsupported block can exist (see "no collapse").
- Base level height: today `BuildSettings._blockHeight` and `TileSolverView._levelHeight` are both 0.72, set separately. Lower the per-level height (a starting point is roughly half, then tune by eye) and read it from one place so the two can't drift apart. Piece proportions that scale with level height (gate lintel, tower top, corner caps) must still look right at the smaller size.

---

## Out of Scope

- Story 003a: mouse button bindings
- Collapse or physics of unsupported blocks
- Decor pass, final art

---

## Files

- Assets/Scripts/Building/BlockPlacementController.cs
- Assets/Scripts/Building/BuildSettings.cs
- Assets/Scripts/Building/CastleState.cs
- Assets/Scripts/Building/Editor/BlockPlacementPreviewBuild.cs
- Assets/Scripts/Building/BlockPlacementPreview.unity
- Assets/Scripts/TileSolver/TilePieceCatalog.cs
- Assets/Scripts/TileSolver/TileSolverModel.cs
- Assets/Scripts/TileSolver/TileSolverView.cs
- Assets/Scripts/TileSolver/Editor/TileSolverPreviewBuild.cs
- Assets/Scripts/TileSolver/TileSolverPreview.unity
- Assets/Scripts/TileSolver/PreviewTilePieceCatalog.asset

---

## QA Test Cases

*N/A — no qa-lead specs at this tier; implement against the Acceptance Criteria above*

---

## Test Evidence

*Governed by `qa.level`: at `qa.level: minimal` tests are waived (advisory), but the screenshots are not.*

**Story Type**: Integration
**Required evidence**: playtest note or test; retained screenshots in `production/qa/evidence/story-003b-vertical-stacking/`

**Status**: [x] Playtest note, validation log and retained screenshots in `production/qa/evidence/story-003b-vertical-stacking/`

---

## Dependencies

- Depends on: `production/epics/castle-architect/story-003-tile-solver.md`, `production/epics/castle-architect/story-003a-mouse-controls-rework.md`
- Unlocks: `production/epics/castle-architect/story-004-enemy-pathfinding.md`

---

## Completion Notes

**Completed**: 2026-11-01
**Criteria**: 9/9 passing
**Deviations**: ADVISORY: hardcoded preview-scene seeding positions and a 0.05 pick tolerance in `BlockPlacementController.cs` (TD-003).
**Test Evidence**: tests waived at qa.level minimal; `production/qa/evidence/story-003b-vertical-stacking/` holds `validation.log`, `playtest.md` and four screenshots.
**Reviewed by**: self, no independent review (solo mode)
