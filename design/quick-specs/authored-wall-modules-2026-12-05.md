# Quick Design Spec: Authored wall modules per quarter (first slice of story 041)

**Type**: New Small System
**Scope**: A swap mechanism that replaces the procedural prism of a *wall* quarter with an authored mesh module deformed onto the cell's warped quad. Towers, houses, keeps and roofs stay procedural. It does not add crenellations, arrow slits, battered bases or stairs (stories 019, 020, 021 and 022).
**GDD Reference**: none. This uses `design/game-brief.md` ("until authored meshes are built (story 041)") and `production/epics/castle-architect/story-041-authored-dual-meshes.md`.
**Date**: 2026-12-05
**Estimated Implementation**: 24-32 h of code and tests, plus modelling the modules (art time not included)

## Overview

Today `DualCellMeshBuilder` emits flat faces for each occupied quarter of a dual cell. This spec swaps that for pre-modelled modules, one per quarter. A module is chosen by four flags that say which faces that quarter needs. It is placed on the quarter's own frame and bent onto the warped quad with the same bilinear mapping the procedural mesh uses. Quarters whose shape is not Wall, or whose module is missing, keep the procedural geometry. Both kinds sit in the same cell mesh and use the same (shape, colour) submesh buckets, so tinting and save data don't change.

## Core Rules

1. **Authoring unit is the quarter, not the case.** The story's "16 corner cases" become 16 *quarter modules*. The canonical 6 cases in `DualCaseTable` are not used to pick meshes.
2. **Module key.** For a quarter `q` of a cell with mask `(Here, Above, Below)`, a Wall quarter gets four flags:
   - `R` roof open = `q` not in `Above`
   - `U` underside open = `q` not in `Below`
   - `N` wall on the next side = quarter `(q+1)%4` not in `Here`
   - `P` wall on the previous side = quarter `(q+3)%4` not in `Here`

   The key is `R | U<<1 | N<<2 | P<<3`, giving 16 modules. This is exactly the set of faces `DualCellMeshBuilder.Build` emits for a quarter, so the swap changes the look but not the topology.
3. **Module space.** `y` runs 0 to 1 and maps to one level height. `(x, z)` run 0 to 1 and map to the quarter, with `corner = (0,0)`, `nextMid = (1,0)`, `centre = (1,1)` and `previousMid = (0,1)`. For quarter `q`: `unit = corner_q + x*(nextMid_q - corner_q) + z*(previousMid_q - corner_q)`, then `world = QuadMath.Bilinear(corners, unit)`, and `worldY = Bottom(q) + y*levelHeight`. The same module serves all four quarters, so there is no mirroring.
4. **Closure contract (what the modeller must respect).** All geometry stays inside the unit box. Where a flag is false (that side, roof or underside is shared with an occupied neighbour), no geometry crosses that boundary and it is left open, so neighbours join with no gap and no double face. Where a flag is true, the module closes that side itself.
5. **Still procedural in this slice:** border walls on grid-edge quad sides, and the ground-step walls between quarters at different terrain heights.
6. **Fallback.** If the module set has no mesh for a key, or the shape is not Wall, or authored use is switched off, the quarter is built by the existing procedural code. A missing mesh logs one warning per key.
7. **Normals and submeshes.** Authored normals are kept (flat or smooth, as modelled) and rotated with the deformation. Authored quarters go into the same bucket as the procedural quarter would. No new materials, and `DualCastleLook` is unchanged.
8. **Caching.** Module vertices, normals and triangles are read once per set. A rebuild only does the per-vertex bilinear mapping. Rebuild cost stays proportional to the number of changed cells (see `VertexCastleState.CellsChanged`).

## Tuning Knobs

| Knob | Default | Range | Category | Rationale |
|------|---------|-------|----------|-----------|
| `UseAuthoredWall` | on | on/off | gate | Lets us compare against the procedural look and fall back |
| Module triangle budget | 400 | 100-1500 | curve | Each wall point sits in up to 4 quarters per level, so keep rebuilds cheap |
| Module set asset | `Assets/Data/DualModules/WallModules.asset` | - | data | A ScriptableObject mapping the 16 keys to meshes, so the key table is data and not hardcoded |

## Acceptance Criteria

- [ ] **Logic:** for every `(Here, Above, Below)` combination (4096) and every quarter, the module key from rule 2 matches which of the roof, underside and two side faces the procedural builder emits for that quarter. EditMode test in `Assets/Tests/EditMode/DualGrid/`.
- [ ] **Logic:** each of the 16 modules passes the closure contract: every vertex is inside the unit box, and boundary edges lie only on the planes whose flag is false. The triangle count is within the budget.
- [ ] **Integration:** for sample wall layouts (a straight run, a corner, a T, a ring, a stacked two-level wall, one on a ground step), the combined cell meshes have no open edges apart from the intended borders. Quarters with a missing module fall back and the mesh stays closed.
- [ ] **Visual:** screenshots in `production/qa/evidence/story-041-authored-dual-meshes/` of a straight wall, an outer corner, an inner corner and a stacked wall in `DualGridPreview.unity`, on a regular quad and on a warped quad. For each, the authored and procedural versions are shown side by side, with no gaps, flipped faces or stretching at the seams.
- [ ] **Feel:** at the normal game camera distance the authored wall visibly differs from the procedural prism and still reads as a wall of exactly one level height per level.
- [ ] **Regression:** with `UseAuthoredWall` off, the cell meshes are identical to today's. The existing EditMode suite passes, the save format is unchanged, and the (shape, colour) tint buckets are unchanged.

## Affected Systems

| System | Impact | Action Required |
|--------|--------|-----------------|
| `DualCellMeshBuilder` / `DualCastleView` | New authored-quarter path beside the procedural one | Code change in this story |
| Stories 019, 020, 021, 022 | Reuse the module mechanism for towers, houses, roofs and wall tops | Re-plan once this slice proves the approach |
| Story 041 file | Placeholder AC replaced and re-scoped to the wall slice | Update (asked separately) |
| `design/game-brief.md` | Already says procedural until 041 | No action until more shapes are authored |

## Open Questions

- **Modelling detail.** Assumed plain masonry (chamfered edges, corner blocks, course lines) with no crenellations, since wall tops belong to story 021. Confirm or replace this once the modeller starts.
- **Mirror reuse.** 16 modules is the safe count. Mirroring the N and P variants would cut it to about 10 but needs a winding flip. Left out of this slice.
- **Gates.** A gate is an empty level-0 point, so it has no quarter and is unaffected.

## Systems Index

This system is below systems-index tracking threshold. There is no `design/gdd/systems-index.md`, so a quick spec is sufficient.
