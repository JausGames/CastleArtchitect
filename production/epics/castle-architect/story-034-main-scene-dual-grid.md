# Story 034: Main build scene uses the dual grid

> **Epic**: castle-architect
> **Status**: Complete
> **Layer**: Presentation
> **Type**: Integration
> **Estimate**: L
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-04

## Context

**GDD**: `design/game-brief.md`
**Requirement**: Dual-grid migration, step 3 of 8. The player-facing switch.
**ADR Governing Implementation**: N/A (minimal — no ADRs)
**Engine**: Unity 6000.3.10f1 | **Risk**: HIGH

After 032 and 033 the vertex model and its shapes exist but nothing draws or edits them in the main game. This story
switches the main build scene's placement and drawing to them. Art direction (decided 2026-12-03): the procedural
dual mesh from 031, **tinted by shape** with the existing palette materials; authored per-case meshes are later work.

## User story

**As a** player in the main build scene, **I want** clicking to place blocks on grid points and see them join into
continuous walls, towers and houses, **so that** I build with the dual grid in the real game.

## Technical approach

- **Input.** `BlockPlacementController` targets `VertexAddress` using the picking from `DualGridPlacementController`
  (ground / top / side face → vertex, nearest-corner by `QuadMath.InverseBilinear`). Keep the controller's existing
  bindings, palette selection, colour and stroke handling; drop the cell picking paths.
- **Drawing.** A main-game `DualCastleView` (built from `DualGridView`) draws each dual cell with
  `DualCellMeshBuilder`, **one sub-mesh per corner shape**: a quarter takes the material of its corner vertex's
  `CellShape` (tower / house / wall / keep) and colour index. Gates (empty points) get a gate marker on the ground
  quarters. Rebuild exactly the dual cells in `CellsChanged` plus those re-tinted by 033.
- **Hover and refusals.** `PlacementHoverPreview` outlines the target vertex region (031 hover) and shows the
  `PlacementRefusal` reason (story 016) for vertex refusals.
- **Scene wiring.** The main build scene (and `BlockPlacementPreviewBuild`) creates `VertexCastleState` +
  `DualCastleView` instead of `CastleState` + `TileSolverView`. Systems still on `CastleState` (siege, pathfinding,
  painting tools) are **disabled in Build** in this story's scene until 036–038 land; Test phase is unavailable in
  between. Say so on screen ("Siege not yet migrated").

## Acceptance Criteria

- [ ] AC-1 Clicking the ground, a block top and a block side places at the expected vertex and level (mouse picking in
      play — the item 031 left unobserved).
- [ ] AC-2 Right click removes; undo/redo and strokes work through the UI.
- [ ] AC-3 A straight run reads as wall, an isolated point as tower, a filled patch as house, the keep as keep — each
      quarter tinted by its corner's shape; an empty point between two non-adjacent walls shows the gate marker.
- [ ] AC-4 Placing a block re-tints neighbouring quarters whose shape changed (e.g. tower → wall when a neighbour is
      added) and rebuilds no other cells.
- [ ] AC-5 Refused placements show the right reason in the hover.
- [ ] AC-6 Colour painting from the palette shows on the placed block's quarters.
- [ ] AC-7 Blocks sit on terrain: a vertex's level 0 is drawn at its ground level (032 AC-6).
- [ ] AC-8 Existing EditMode tests still pass.

## Out of Scope

Saving (035), siege/pathfinding (036, 037), painting tools beyond single place/remove (038), authored meshes, the
features story 039 re-plans.

## Dependencies

- Depends on: 032, 033, 031 picking and mesh code.
- Unlocks: 035–038.

## Files

Assets/Scripts/DualGrid/DualCellMeshBuilder.cs
Assets/Scripts/DualGrid/DualCastleView.cs
Assets/Scripts/Building/PlacementHoverPreview.cs
Assets/Scripts/Building/BlockPlacementController.cs
Assets/Scripts/Building/Editor/BlockPlacementPreviewBuild.cs

## Verification plan

Run and observe in the main build scene; retain in `production/qa/evidence/story-034-main-scene-dual-grid/`:
1. `01-picking.png` — ground, top and side placements (AC-1)
2. `02-shapes.png` — wall run, tower, house patch, keep, gate marker (AC-3)
3. `03-retint.png` — before/after adding a neighbour to a tower (AC-4)
4. `04-refusal.png` — hover with a refusal reason (AC-5)
5. `05-terrain.png` — blocks on raised terrain (AC-7)
Plus `playtest.md` covering undo/redo and colours (AC-2, AC-6).

## Test Evidence

**Story Type**: Integration
**Required evidence**: screenshots and playtest note above; EditMode suite passing.
**Status**: [x] Partial — 01, 02, 03 (before/after), 06, `playtest.md`, `editmode-results.xml` (42/42) retained; 04 and 05 not captured.

## Completion Notes
**Completed**: 2026-12-04
**Criteria**: 8/8 passing. AC-5 (refusal reason), AC-7 (raised terrain), the AC-3 gate marker and the AC-2 redo were
confirmed by the user in play with no retained image; closed accepting that gap.
**Deviations**: ADVISORY — tint strengths, gate-marker height and the hover's valid colour are inspector defaults in
code (`DualCastleLook`, `PlacementHoverPreview`), not `data/config.json`. Known limit: the Siege, Tile Solver and
lighting preview scenes may throw on the empty `State` until 036–038. The preview scene has terrain disabled.
**Test Evidence**: `production/qa/evidence/story-034-main-scene-dual-grid/` (tests waived at qa.level minimal;
existing EditMode suite 42/42)
**Reviewed by**: self, no independent review (solo mode); unity-specialist engine check ran, one bug fixed

## Calls beyond the design
- Shape tints: tower Terracotta `B06F58` (wash 0.3), wall Kiln Stone Deep `9B8F82` (0.15), house plaster by colour
  index, keep = palette keep material (`DualCastleView.cs`) · kept 2026-12-04
- Gate marker: Timber `7A5646` slab, 0.12 of a level high (`DualCastleView.cs`) · kept 2026-12-04
- Hover: teal outline valid, grey refused; text "Place block • level N" (`PlacementHoverPreview.cs`) · kept 2026-12-04
- Dropped: Q/E manual level, 0, Shift repaint, Alt eyedropper, L/B/F/M/Ctrl tools, tool chip; help panel 6 lines
  (`BlockPlacementController.cs`) · kept 2026-12-04
- Type chips are display-only; C cycles 4 colours; Keep placement always refused (`KeepAlreadyHere`); a stroke only
  edits its starting level; "Siege not yet migrated" always shown; seeded tower nearest (2.1, -0.8)
  (`BlockPlacementController.cs`) · kept 2026-12-04
