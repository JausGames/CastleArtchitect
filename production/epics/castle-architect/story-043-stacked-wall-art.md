# Story 043: Bevelled walls at every height

> **Epic**: castle-architect
> **Status**: Complete
> **Layer**: Presentation
> **Type**: Visual/Feel
> **Estimate**: L
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-14

## Context

**GDD**: `design/game-brief.md`
**Art**: `design/art/art-bible.md` §3.1 (bevel at least 8% of the shortest dimension, no feature under 0.05 units), §8.1, §8.4
(wall modelling sheet)
**Builds on**: story 042, whose proof passed: "finish the wall set (stacks and overhangs), then move on to materials, houses
and towers"
**ADR Governing Implementation**: N/A (minimal — no ADRs)
**Engine**: Unity 6000.3.10f1 | **Risk**: MEDIUM

**Goal:** a wall has the same bevelled, moulded look whether it is one block high, stacked, a bridge, or a pier.

Today `WallPieceSelector.Select` returns -1 for any wall quarter with a block above or below it, so every stacked wall falls
back to the flat procedural prism. Most real castles have stacked walls, so most walls still show the old look.

### What has to be drawn

| Half | State | Look |
|---|---|---|
| Top | Nothing above | As in 042: roof with a bevelled edge |
| Top | Wall above, faces line up | Open top, groove half at the joint |
| Top | Other block above, or the face does not continue upward | Open top, sharp joint |
| Bottom | Standing on the ground | As in 042: flat underside, sharp edge |
| Bottom | Wall below, faces line up | Open bottom, groove half at the joint |
| Bottom | Other block below, or the face does not continue downward | Open bottom, sharp joint |
| Bottom | Air below (bridge or overhang) | Closed flat underside with a bevelled edge |

Piers (`CellShape.Column`) already go through the wall path, so they use the same pieces.

### Expected piece count

A rough enumeration of neighbour layouts on 2026-12-14 (a count of cases, no real meshes) gave these upper bounds.
Layouts the game cannot build are included, so the real number should be lower.

| Joint between levels | Underside of overhangs | Top | Bottom | Total |
|---|---|---|---|---|
| No groove | Sharp | 74 | 42 | 116 |
| Groove | Sharp | 110 | 78 | 188 |
| **Groove** | **Bevelled** | 110 | 114 | **224** |

The last row is the plan. The script writes every piece, so the extra pieces cost generation and import time, not
modelling. If the real count goes above 224, stop and tell the owner before exporting.

### Starting look

Owner judges these at the visual gate (AC-9). Each must be a setting of the Blender script.

- **Groove between levels:** same width and depth as the groove in the middle of a block, so stone courses stay equal
  from bottom to top. Without it, the middle courses of a stack would be twice as tall.
- **Bevelled undersides:** same bevel size as the top edge, on overhangs only. Walls on the ground keep a sharp foot.
- Bevel, groove, taper and triangle limits stay as in 042 (`wall_modules.py` defaults, 200 triangles per half).

## Scope

- **In:** Wall quarters and piers at every level: stacks, corners, junctions, bridges, overhangs, setbacks (a higher wall on a
  lower one), ground steps, and walls touching towers, houses, gatehouses, the keep and the grid border.
- **Out, each a later story:**
  - Crenels, stairs, tower doors and battered-base flares. They stay procedural and only have to sit correctly (AC-6)
  - Towers, houses, gatehouse and keep art
  - Textures, vertex colours and new materials
  - Arches, corbels and vertical stone joints

## Approach

Build in this order. Each slice leaves the game working, and slice 1 is checked by the owner before slice 2 starts.

1. **Stacks on the ground.** Add the "covered" states and the level joint.
2. **Air.** Add bevelled undersides, bridges, overhangs and piers.
3. **Checks and evidence.**

Work in each slice:

1. **Piece selection.** `WallPieceSelector` picks the top and bottom codes separately. Each half looks at its own level and
   the one level it touches, including the next, previous and diagonal quarters there.
   - An edge is bevelled only where it is convex: of the four quarter-blocks around it, only this one is solid. A wall with
     a neighbour overhanging it gets no top bevel there.
   - A joint groove is drawn only where this wall and the one above both show a face on the same line.
   - The middle groove, the joint groove, the top or bottom bevel and the corner bevel can each end at a different place, so
     each needs its own "continues" or "tapers" flag. A feature its neighbour does not continue tapers to sharp before the
     shared plane, as in 042.
2. **Piece codes.** The 7-bit code and the `2 * CodeCount` slots cannot hold the new states. Extend or replace them, and keep
   one definition of the layout shared by name between `DualWallModuleSet.cs` and `wall_modules.py`.
3. **Level information.** `DualCellMask` says whether a quarter above or below is solid, not whether it is drawn with wall
   pieces. `DualCastleView.Rebuild` must pass that too, and must count the level as "not a wall piece" when it is the
   procedurally drawn cut level of the cutaway view.
4. **Blender script.** Generate the new pieces from the same settings and the same command.
5. **Import and closure check.** `CheckClosure` must allow open edges at y = 1 on a covered top and at y = 0 on a covered
   bottom, and nowhere new. An incomplete set still turns every wall procedural.
6. **Seam check.** Add the new layouts as a separate sample list, so the stored 042 procedural dump still compares.

## Acceptance Criteria

- [ ] AC-1 **Coverage:** every Wall and pier quarter at every level uses authored pieces, except on the cut level of the
  cutaway view. The log of the seam check lists how many wall quarters stayed procedural: 0 in every sample.
- [ ] AC-2 **Seams:** the seam check finds no open edge, and no flipped or doubled face beyond the procedural baseline, on
  regular and warped cells, for: a straight wall, L, T and ring at 2, 3 and 6 blocks; a 1-2-3 block staircase; a high wall
  crossing a low one; a bridge with and without piers; an overhang at an inner and an outer corner; a stack across a ground
  step; a stack beside a tower, a house, a gatehouse and the keep; and a stack on the grid border.
- [ ] AC-3 **Catches faults:** the check fails on a mismatched piece in a level joint and on one in an underside.
- [ ] AC-4 **Pipeline:** one command regenerates every piece, and changing the bevel or groove setting changes every piece that
  has one. The importer reports zero missing or invalid pieces and the final piece count.
- [ ] AC-5 **Live updates:** after placing, removing, undo, redo, load and siege destruction in a stack, the cell meshes equal
  those of a full rebuild of the same castle. The check covers the levels above and below the edit.
- [ ] AC-6 **Fit:** crenels, stairs, tower doors, gatehouses, battered bases, banners and torches sit on the new walls with no
  visible gap and nothing floating. Battered walls are checked on a stack of 4 or more, which 042 could not do.
- [ ] AC-7 **Cutaway:** hiding upper levels shows no gap between the capped cut level and the wall below it.
- [ ] AC-8 **Regression:** with authored walls off, cell meshes match commit d29ba12. One-block walls match the 042 look.
- [ ] AC-9 **Feel:** the owner approves the look twice: after slice 1 (stacks), and at the end (with bridges and piers).
- [ ] AC-10 **Performance:** full rebuild time, one-block edit time, triangles and draw calls are recorded before and after on
  the same 24-point ring, 3 blocks high. Draw calls do not rise. If a one-block edit takes more than twice as long as
  before, stop and tell the owner.
  - **Exception accepted by the owner, 2026-12-14:** on that ring a one-block edit takes 4.02 ms instead of 1.57 ms (2.56 times,
    over the limit of 2). Full rebuild 7.36 to 15.96 ms, triangles 972 to 8,788, draw calls unchanged at 145 (upper bound).
    Medians of 10 runs in the Unity editor, not the built game. If edits feel slow in larger castles, first skip redrawing
    cells whose pieces did not change, and skip recalculating normals the authored pieces already have.
- [ ] AC-11 **Evidence:** screenshots from the siege scene, kept in
  `production/qa/evidence/story-043-stacked-wall-art/`: a 2-block ring near and far; a wall of 4 or more with its battered
  base; a setback; a bridge seen from below; the aqueduct; a tower in a stacked wall; a damaged stacked wall during a siege;
  a cutaway view; and the same 2-block ring with authored walls off.

## Risks

- **Battered bases:** the flare stops at half the block height (`BatterFlareHeight` 0.5), exactly where the middle groove is
  cut 0.012 into the wall. This can open a thin gap along the top of the flare. Check it early in slice 1.
- **Vertical corner bevels:** they now run through several levels, and must taper where a higher block fills the corner. A
  setback on an outer corner is the hardest case.
- **More pieces than planned:** the selector, not this table, decides the real count. Print it before generating anything.

## Dependencies

- Depends on: 042 (Complete), 040 (Complete), 019 and 020 (Complete).
- Unlocks: bevelled crenels, stairs and battered bases; then building materials, houses, towers, gatehouse and keep art.

## Files

- Assets/Scripts/DualGrid/DualWallModuleSet.cs
- Assets/Scripts/DualGrid/DualCellMeshBuilder.cs
- Assets/Scripts/DualGrid/DualCastleView.cs
- Assets/Scripts/DualGrid/Editor/WallModuleImporter.cs
- Assets/Scripts/DualGrid/Editor/WallSeamValidation.cs
- Assets/Scripts/Siege/WallWalkDemoStage.cs
- Assets/Scripts/Siege/OverhangDemoStage.cs
- tools/asset-pipeline/blender/wall_modules.py
- tools/asset-pipeline/blender/wall_pieces.txt
- Assets/Data/DualModules/WallModules.asset
- Assets/Art/Buildings/Wall/*.fbx (34 old pieces deleted, 220 new)
- design/art/art-bible.md §8.4 (level joint, underside and foot rows)

## Test Evidence

*Governed by `qa.level`: at `qa.level: minimal` tests are waived, but the screenshots are not.*

**Story Type**: Visual/Feel
**Required evidence**: `validation.log`, performance figures, retained screenshots and owner sign-off in
`production/qa/evidence/story-043-stacked-wall-art/`

**Status**: [ ] Not yet created

## Completion Notes
**Completed**: 2026-12-14
**Criteria**: 11/11 passing (AC-10 time limit exceeded, accepted by the owner)
**Deviations**: AC-8 compares against the stored f0af10c dump, the story names d29ba12; the gatehouse marker has 4 open edges from before this story; AC-10 one-block edit 2.56 times slower (4.02 ms), accepted by the owner
**Test Evidence**: production/qa/evidence/story-043-stacked-wall-art/ (validation.log 290 PASS, screenshots 01-20, performance-and-pipeline.md) and production/qa/evidence/story-043-stacked-wall-art-evidence.md (sign-off)
**Reviewed by**: self, no independent review

## Calls beyond the design
- Six earlier calls kept by the owner · kept 2026-12-14
- Capture views `setbackout` and `damageout`; setback raises three ring points to four blocks; siege damage of 45% and 80% on every second and third ring point with the first destroyed (`Assets/Scripts/Siege/WallWalkDemoStage.cs`) · kept 2026-12-14
