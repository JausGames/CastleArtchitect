# Story 044: Bevelled wall details

> **Epic**: castle-architect
> **Status**: Complete
> **Layer**: Presentation
> **Type**: Visual/Feel
> **Estimate**: L
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-15

## Context

**GDD**: `design/game-brief.md`
**Art**: `design/art/art-bible.md` §3.1 (bevel at least 8% of the shortest dimension, no feature under 0.05 units), §3.2 (square
crenel rhythm), §8.1, §8.4 (wall modelling sheet)
**Builds on**: story 043 (bevelled walls at every height), 020 (crenels, stairs, tower doors), 019 (battered bases)
**ADR Governing Implementation**: N/A (minimal — no ADRs)
**Engine**: Unity 6000.3.10f1 | **Risk**: MEDIUM

**Goal:** everything that sits on a wall looks moulded like the wall itself, and building feels as quick as before.

Story 043 gave walls bevels and stone courses. Their details are still plain boxes and flat slopes that
`DualCastleView` builds in code, so they now look unfinished next to the walls.

### What changes

| Detail | Today (`DualCastleView.cs`) | Starting look |
|---|---|---|
| Crenel | Sharp box, two per open side (`AddCrenelLine`) | Same size and spacing; bevelled top and vertical edges |
| Crenels at an outer corner | The boxes of the two sides overlap | One corner crenel, as tall as the others |
| Stair | One sharp box per step and landing (`AddStair`) | Bevelled step fronts and outer edges; no joint lines on the sides |
| Tower door | Timber box in three stone boxes (`AddTowerDoor`) | One bevelled stone frame; timber door with two or three modelled planks |
| Battered base | Flat slope, sharp corner cone (`RefreshBatter`) | Slope with a small rounded ledge at the top; the corner bevel runs down the outer corner; sharp foot |

Sizes and positions keep their current settings in `DualCastleLook`. Bevel sizes are new settings of the Blender script:
about 0.025 units on crenels, doors and the ledge, and 0.015 on steps, which are only about 0.07 high. The owner judges
these at the visual gates (AC-8).

## Scope

- **In:** Crenels, stairs, tower doors and battered-base flares on walls at every height, and faster one-block edits.
- **Out, each a later story:**
  - Tower, house, gatehouse and keep art, including tower crowns and gatehouse plinths
  - The flare around a battered **tower**: it stays procedural until towers are modelled, because tower corners are still sharp
  - Wall-top defences: arrow slits, hoardings, machicolations (021 needs a new story)
  - Textures, vertex colours and new materials
  - Any rule change: where crenels, doors, stairs and flares appear stays as in 019 and 020. The corner crenel only replaces
    crenels that already stand there

## Approach

Build in this order. Each slice leaves the game working.

1. **Faster edits, then crenels.** The owner checks the look before slice 2 starts.
2. **Stairs and tower doors.**
3. **Battered bases.**
4. **Checks and evidence.**

Work to do:

1. **Faster edits.** Do this first, so the gain is measured before more detail is added.
   - Skip redrawing a cell when nothing that decides its mesh changed: the mask, the wall quarters here, above and below, the
     shape and colour of each quarter, gate markers, ground heights, and whether it is the cut level.
   - Skip `RecalculateNormals` when every face in the cell comes from an authored piece.
2. **Blender pieces.** One command writes every detail piece, like `wall_modules.py`. Only a handful are needed: crenel, corner
   crenel, step, landing, door frame, door, flare side, flare end and flare corner. If the count goes above 20, stop and tell
   the owner.
3. **Fitting a piece.** Details are stretched to fit irregular cells. Keep the bevel at its modelled size and stretch only the
   part between the bevels, so a wide stair and a narrow one get the same edge.
4. **Detail set.** A data asset with one named slot per piece, filled and checked by an importer like `WallModuleImporter`. If a
   piece is missing, that kind of detail is drawn as today.
5. **Drawing.** Replace the box calls in `AddCrenelLine`, `AddTowerDoor`, `AddStair` and `RefreshBatter`. Keep one mesh object
   per point and the current materials, and use the normals of the pieces.
6. **Switch.** With authored walls off, details are drawn as today too.

## Acceptance Criteria

- [ ] AC-1 **Coverage:** with authored walls on, every crenel, stair, tower door and wall flare uses authored pieces, except
  parts sliced by the cutaway view. The validation log counts procedural leftovers: 0 in every sample.
- [ ] AC-2 **Crenels:** no two crenels overlap, on regular and warped cells, for a straight wall, outer and inner corners, a T, a
  wall end, a single-width ring and the grid border. Crenels still stop where a stair lands and beside towers and gatehouses.
- [ ] AC-3 **Stairs:** a stair of 1, 2 and 3 levels reaches the walkway with no gap or flickering surface at the top landing, and
  no step is thinner than 0.05 units.
- [ ] AC-4 **Doors:** the frame touches the tower face and stands on the walkway, on regular and warped cells and at the grid
  border.
- [ ] AC-5 **Battered bases:** on walls of 4 or more blocks, flares join along straight runs and at inner and outer corners with
  no visible gap, and end cleanly beside stairs, gates, moats and towers. The middle groove above stays open.
- [ ] AC-6 **Pipeline:** one command regenerates every piece, and changing a bevel setting changes every piece that has one. The
  importer reports the piece count, the largest triangle count and zero problems. A crenel has at most 64 triangles and any
  other piece at most 200.
- [ ] AC-7 **Regression:**
  - With authored walls off, the meshes of cells, crenels, stairs, doors and flares match the commit of story 043.
  - With authored walls on, cell meshes match that commit.
  - `WallSeamValidation` and `AccessValidation` pass. `AccessValidation` counts crenels by their index count (30 each), so it
    must be updated for the new pieces without weakening what it checks.
- [ ] AC-8 **Feel:** the owner approves the look twice: after slice 1 (crenels), and at the end.
- [ ] AC-9 **Live updates:** after placing, removing, undo, redo, load, siege destruction, a broken stair and moving the cutaway,
  the meshes of cells, details and flares equal those of a full rebuild of the same castle.
- [ ] AC-10 **Performance:** measured before and after on two 24-point rings, 3 and 4 blocks high.
  - Story 043 measured 4.02 ms for a one-block edit on the 3-block ring. The target is 3.14 ms or less (twice the 1.57 ms of
    procedural walls) with all new details drawn. If it ends above 4.02 ms, stop and tell the owner.
  - Record full rebuild time, triangles and draw calls, **including the detail and flare meshes**. Story 043 counted only the
    cell meshes. Draw calls do not rise.
- [ ] AC-11 **Fit:** torches, banners, damage marks, the hover preview and tower range rings sit correctly on the new details,
  with nothing floating or buried.
- [ ] AC-12 **Evidence:** screenshots from the siege scene, kept in
  `production/qa/evidence/story-044-bevelled-wall-details/`: a 2-block ring with its stair, near and far; crenels close up at an
  outer and an inner corner; a tower door close up; a 3-block stair; a 4-block battered wall close up at an outer corner; a
  damaged wall during a siege; a cutaway through a stair; and the ring with authored walls off.

## Risks

- **Skipped redraws that were needed:** if the list of what decides a cell's mesh misses something, old meshes stay on screen. AC-9
  is the guard, so extend that check before adding the skip.
- **Flares at inner corners:** today two flares pass through each other there, which hides the joint. Bevelled ones could show a
  crease. If so, add an inner-corner piece.
- **Flare ledge over the groove:** the top of the flare sits at half the block height, where the middle groove is cut 0.012
  into the wall. The ledge must end just below the groove or close it fully.
- **More triangles:** each crenel grows from 10 triangles to as many as 64, and a 24-point ring can carry about 96. That is at
  most about 6,100 triangles for its crenels. If AC-10 fails, use a single-facet bevel on crenels first.

## Dependencies

- Depends on: 043 closed and committed (this story's regression baseline), 019, 020 and 042 (Complete).
- Unlocks: a new story for wall-top defences (replacing 021), then towers and gatehouse, which meet walls everywhere.

## Files

- Assets/Scripts/DualGrid/DualCastleView.cs
- Assets/Scripts/DualGrid/DualWallDetailSet.cs
- Assets/Scripts/DualGrid/DualWallModuleSet.cs
- Assets/Scripts/DualGrid/Editor/WallDetailImporter.cs
- Assets/Scripts/DualGrid/Editor/WallModuleImporter.cs
- Assets/Scripts/DualGrid/Editor/WallSeamValidation.cs
- Assets/Scripts/DualGrid/Editor/WallSeamValidation.Details.cs
- Assets/Scripts/Building/Editor/AccessValidation.cs
- Assets/Scripts/Siege/WallWalkDemoStage.cs
- tools/asset-pipeline/blender/wall_details.py
- Assets/Data/DualModules/WallDetails.asset
- Assets/Data/DualModules/WallModules.asset (link to the detail set)
- Assets/Art/Buildings/Wall/WallDetail*.fbx (9 new)
- design/art/art-bible.md §8.4

## Test Evidence

*Governed by `qa.level`: at `qa.level: minimal` tests are waived, but the screenshots are not.*

**Story Type**: Visual/Feel
**Required evidence**: `validation.log`, performance figures, retained screenshots and owner sign-off in
`production/qa/evidence/story-044-bevelled-wall-details/`

**Status**: [x] Created

## Completion Notes
**Completed**: 2026-12-15
**Criteria**: 11/12 passing; AC-11 partly DEFERRED to a playtest: torches, the banner, the hover outline on a walkway and the tower range ring are seen in the shots, but damage marks on the new details were only judged by eye and the hover preview was not checked on purpose at corners, stairs and flares
**Deviations**: advisory: a one-block edit on the 4-block ring is 4.55 ms (6.25 ms before; no limit was set, the 3-block ring meets its target at 2.24 ms); a small ledge shoulder stays at the inner corner in shot 12, accepted by the owner
**Test Evidence**: production/qa/evidence/story-044-bevelled-wall-details/ (validation.log 1243 PASS, access-validation.log 83 PASS, screenshots 01-18, performance-and-pipeline.md) and production/qa/evidence/story-044-bevelled-wall-details-evidence.md (sign-off)
**Reviewed by**: self, no independent review

## Calls beyond the design
Kept under the owner's "auto accept" for this close, not one by one; those marked * were also signed off in the evidence file.
- * The corner crenel is one L-shaped piece · kept 2026-12-15
- * Bevels shrink together on very short sides, `_bevelShare` 0.9 (`DualWallDetailSet.cs`) · kept 2026-12-15
- * The door has three planks; its frame is one straight piece with its own 0.012 bevel, padded in depth to reach the bent tower face · kept 2026-12-15
- * The flare ledge narrows with the run, `_flareLedgeShare` 0.5 (`DualWallDetailSet.cs`) · kept 2026-12-15
- The ledge is 0.04 wide and ends 0.03 below the middle groove's level, `BatterLedgeDrop` (`wall_details.py`, `DualCastleView.cs`) · kept 2026-12-15
- The stair landing is bevelled at its wall end too (`wall_details.py`) · kept 2026-12-15
- Flares are fitted along their cage lines, so neighbours meet exactly (`DualWallDetailSet.cs`) · kept 2026-12-15
- Details sliced by the cutaway stay plain boxes (`DualCastleView.cs`) · kept 2026-12-15
- Demo views lock editing (`WallWalkDemoStage.cs`) · kept 2026-12-15
