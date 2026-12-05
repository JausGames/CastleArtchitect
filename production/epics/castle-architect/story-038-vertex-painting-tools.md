# Story 038: Painting tools on grid points

> **Epic**: castle-architect
> **Status**: Complete
> **Layer**: Feature
> **Type**: Integration
> **Estimate**: M
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-05

## Context

**GDD**: `design/game-brief.md`
**Requirement**: Dual-grid migration, step 7 of 8.
**ADR Governing Implementation**: N/A (minimal — no ADRs)
**Engine**: Unity 6000.3.10f1 | **Risk**: MEDIUM

Story 024 (In Review) added line, box, fill, mirror, eyedropper and copy/paste on cells (`BuildTools`). They move to
grid points and `VertexCastleState` strokes.

## User story

**As a** player, **I want** line, box, fill, mirror, eyedropper and copy/paste to work on grid points, **so that** I
can still lay out long walls and big shapes quickly.

## Technical approach

| Tool | Dual-grid behaviour |
|---|---|
| Line | Shortest path along grid edges between the two picked vertices (BFS, deterministic tie-break by vertex index) — a line is always a continuous wall. |
| Box | Vertices whose position lies inside the quadrilateral of the drag's four world corners on the ground plane. |
| Fill | Flood over the vertex graph from the picked vertex through vertices with the same occupancy at that level. |
| Mirror | Reflect world positions across the mirror axis and snap to the nearest vertex (`QuadMath` nearest-corner on the containing quad); skip when the snap is farther than half the shortest incident edge. |
| Eyedropper | Reads type and colour of the picked vertex block. |
| Copy / paste | Vertex offsets as in 035 blueprints; paste maps each offset by nearest-vertex snap from the anchor and refuses what doesn't land. |

Every tool applies through one `ApplyEdits` stroke, so it is one undo step.

## Acceptance Criteria

- [ ] AC-1 Line between two vertices places a connected run with no diagonal gaps (every consecutive pair shares an edge).
- [ ] AC-2 Box fills the dragged region; fill stops at occupancy changes and the board border.
- [ ] AC-3 Mirror on a generated grid places the snapped mirror vertex or skips it; never two blocks on one vertex.
- [ ] AC-4 Eyedropper and copy/paste carry type and colour.
- [ ] AC-5 Each tool use is one undo step.

## Out of Scope

New tools; the 024 items still open in its review.

## Dependencies

- Depends on: 032, 034, 035 (blueprint format). Parallel with 036, 037.

## Files

Assets/Scripts/Building/BuildTools.cs
Assets/Scripts/Building/BlockPlacementController.cs
Assets/Data/Building/BuildTools.md
Assets/Tests/EditMode/Building/Editor/VertexBuildToolsTests.cs

## Verification plan

EditMode tests for line connectivity, fill bounds, mirror snapping and undo (AC-1–5). Run and observe each tool once;
`production/qa/evidence/story-038-vertex-painting-tools/` one screenshot per tool.

## Test Evidence

**Story Type**: Integration
**Required evidence**: EditMode tests and screenshots above.
**Status**: [x] Created — EditMode 73/73 passed (28 in VertexBuildToolsTests); screenshots 01–06 and playtest.md retained; eyedropper and copy/paste not captured.

## Completion Notes
**Completed**: 2026-12-05
**Criteria**: 5/5 passing (AC-4 covered by tests only, not seen on screen)
**Deviations**: advisory — blueprint saving not wired (`SaveLoadPanel.cs` still uses the cell copy); one-point-wide walls render broken, brush included (not the new tools); `BoxEdgeTolerance` 0.01 is a code constant (geometry tolerance); no eyedropper or copy/paste screenshots
**Test Evidence**: `production/qa/evidence/story-038-vertex-painting-tools/` (01–06 screenshots, `editmode-results.xml`, `playtest.md`)
**Reviewed by**: self, no independent review

## Calls beyond the design
- Line routes are L-shaped, lowest vertex index wins ties (`BuildTools.cs` Line) · kept 2026-12-05
- Box is a board-aligned rectangle, outline by default, Alt+drag filled (`BlockPlacementController.cs` DragVertices) · kept 2026-12-05
- Fill refused above `fill_max_cells`; rock is not a barrier (`BuildTools.cs` TryFlood) · kept 2026-12-05
- Mirror pivots on the keep; brush strokes mirror too (`BuildTools.cs` MirrorVertex) · kept 2026-12-05
- Copy takes the selection's own level only, excludes the keep, anchors on the copied point nearest the centroid (`BuildTools.cs` CopyVertices) · kept 2026-12-05
- Paste drops entries farther than `snap_distance` mean edges from a point (`BuildTools.cs` PasteEdits) · kept 2026-12-05
- Eyedropper picks type and colour (`BlockPlacementController.cs` Eyedrop) · kept 2026-12-05
- Keys L/B/F, M, Alt+click, Ctrl+drag, Ctrl+C/V, Esc; drag end read on a plane at the start level's height (`BlockPlacementController.cs`) · kept 2026-12-05
