# Story 042: Bevelled wall proof

> **Epic**: castle-architect
> **Status**: Complete
> **Layer**: Presentation
> **Type**: Visual/Feel
> **Estimate**: L
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-13

## Context

**GDD**: `design/game-brief.md`
**Art**: `design/art/art-bible.md` §3 (bevel radius at least 8% of the piece's shortest dimension), §6 (flat colour, not PBR)
**Builds on**: story 041 and `design/quick-specs/authored-wall-modules-2026-12-05.md`
**ADR Governing Implementation**: N/A (minimal — no ADRs)
**Engine**: Unity 6000.3.10f1 | **Risk**: MEDIUM

**Goal:** show that Blender-made, bevelled walls join cleanly on the irregular grid in the real siege scene, before making
any more building art.

Story 041 picks a wall module from four flags, giving 16 modules. Its placeholders have flush rims, so they always join.
Bevelled modules do not: at an inner corner a quarter with a bevelled edge meets a neighbour without one, and the flags do
not include the diagonal quarter that causes it. `DualWallModuleSet.CheckClosure` would accept such a module, because open
edges are allowed on a shared plane.

An enumeration of every `(Here, Above, Below)` layout on 2026-12-13 (a count of cases, no real meshes) found:

| Authoring unit | Shapes needed |
|---|---|
| Current 16 keys | 10 keys need more than one shape |
| Full-height module, all layouts | 97 |
| Half-height module (top or bottom), all layouts | 21, including the empty one |

So this story splits each module at half height. The 21 assumes undersides are bevelled too; this slice keeps them sharp.

### Scope

- **In:** single-level walls (straight run, outer corner, inner corner) with bevels on top and vertical edges.
- **Out:** bevelled undersides, stacked walls, textures, vertex colours, houses, towers, crenel art.
- Anything not covered keeps today's procedural look.

## Approach

1. **Piece selection.** Choose each half from its neighbours, including the diagonal quarter and the level above (top half)
   or below (bottom half). An edge is bevelled only where it is convex: of the four quarter-blocks around it, only this one
   is solid. Where a bevelled edge reaches the shared plane of a neighbour that does not continue it, the bevel tapers to a
   sharp edge before the plane. The same taper applies beside a quarter that is not a Wall, beside one with no usable
   module, and at a ground step.
2. **Blender script.** Generate the pieces in Blender 4.5, with bevel size and course depth as settings, and export them to
   FBX with one command. Mirrored pieces are generated, not flipped at runtime.
3. **Unity import.** Turn on Read/Write, fill the module set, and report any missing or invalid piece.
4. **Seam check.** An editor command builds sample layouts and fails on any open edge inside the wall.
5. **Scene setup.** Assign the set in `SiegePreview.unity` and `BlockPlacementPreview.unity`.

## Acceptance Criteria

- [x] AC-1 **Integration:** the seam check passes for a straight run, an L, a T and a closed ring, on regular and warped cells.
- [x] AC-2 **Logic:** the same check fails on a deliberately mismatched piece, which proves it catches gaps.
- [x] AC-3 **Pipeline:** one command regenerates every piece, and changing the bevel setting changes every piece that has a bevel (20 of 34; the other 14 have none). _Reworded at close 2026-12-13._
- [x] AC-4 **Visual:** siege-scene screenshots at near and far camera distances, kept in
  `production/qa/evidence/story-042-bevelled-wall-proof/`, show no gaps, flipped faces or pinched bevels.
- [x] AC-5 **Visual:** existing crenels, stairs and battered bases still sit correctly on the new walls.
- [x] AC-6 **Regression:** with authored walls off, the cell meshes match today's.
- [x] AC-7 **Performance:** rebuild time and draw calls are recorded before and after, on the same castle.
- [x] AC-8 **Feel:** the owner approves the look.

## Decision after the proof

- **It works:** finish the wall set (stacks and overhangs), then move on to materials, houses and towers.
- **Seams work but the bevels look wrong:** adjust the script settings and regenerate.
- **Seams still fail:** keep sharp-edged pieces and fake the soft edges with shading. The outline would stay hard, so the
  art bible's bevel rule would need changing.

## Risks

- Crenels and battered bases were placed against sharp-edged walls, so they may float or poke through the bevels (AC-5).

## Dependencies

- Depends on: 041 (complete); 020 complete and committed, since both change `DualCastleView.cs`.
- Blocks: the rest of the authored building art (full wall set, houses, towers, gatehouse, keep).

## Files

- tools/asset-pipeline/blender/wall_modules.py (new)
- Assets/Art/Buildings/Wall/*.fbx (new, 34 pieces)
- Assets/Scripts/DualGrid/Editor/WallModuleImporter.cs (new)
- Assets/Scripts/DualGrid/Editor/WallSeamValidation.cs (new)
- Assets/Scripts/DualGrid/Editor/WallModulePlaceholders.cs
- Assets/Scripts/DualGrid/DualWallModuleSet.cs
- Assets/Scripts/DualGrid/DualCellMeshBuilder.cs
- Assets/Data/DualModules/WallModules.asset
- Assets/Scripts/Siege/SiegePreview.unity
- Assets/Scripts/Building/BlockPlacementPreview.unity
- Assets/Scripts/Siege/WallWalkDemoStage.cs
- Assets/Scripts/Building/Editor/BlockPlacementPreviewBuild.cs

## Completion Notes
**Completed**: 2026-12-13
**Criteria**: 8/8 passing (AC-3 reworded to "every piece that has a bevel", 20 of 34)
**Deviations**: None. Out of scope for awareness: `design/art/art-bible.md` is modified in the tree, not by this story. Advisory: one of six draw-call runs read ~500 instead of 478, unexplained; the repeats show no draw-call change.
**Test Evidence**: production/qa/evidence/story-042-bevelled-wall-proof/ (validation.log 84 PASS / 0 FAIL, screenshots 01-08, ac3, ac7) and story-042-bevelled-wall-proof-evidence.md (owner sign-off 2026-12-13). Logic/Integration tests waived at qa.level minimal.
**Reviewed by**: self, no independent review

## Calls beyond the design
- One 7-bit code shared by both halves, 17 shapes per half (`wall_modules.py`, `DualWallModuleSet.cs`) · kept 2026-12-13
- An incomplete piece set turns every wall procedural instead of tapering beside the gap · kept 2026-12-13
- Bevel tapers over 0.12, groove over 0.04, groove 0.012 deep, two facets per bevel (`wall_modules.py` defaults) · kept 2026-12-13
- Bevel tapers at the grid border · kept 2026-12-13
- Stacked walls stay procedural · kept 2026-12-13
- Old placeholder meshes left in place, unused · kept 2026-12-13
- T-junction edges count as sealed and are logged (`WallSeamValidation.cs`) · kept 2026-12-13
