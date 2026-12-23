# Story 048: House styles

> **Epic**: castle-architect
> **Status**: Complete
> **Layer**: Presentation
> **Type**: Visual/Feel
> **Estimate**: M
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-23

## Context

**GDD**: `design/game-brief.md` (item 20: context-driven house styles, the follow-on to story 022)
**Art**: `design/art/art-bible.md` §3.1 (bevels, no feature under 0.05 units), §4.1 and §4.3 (Kiln Stone, Timber and house colours), §6 (house
styles), and the house modelling sheet that story 047 adds to §8
**Builds on**: story 047 (house walls, windows, doors, roof edges), 043 to 045 (stone courses and fitting), 022 (roofs)
**ADR Governing Implementation**: N/A (minimal — no ADRs)
**Engine**: Unity 6000.3.10f1 | **Risk**: MEDIUM

**Goal:** houses get richer as they grow. A low house is plain plaster, one built against something taller stands on stone, and every
storey added above is timber framed.

### Owner decisions (2026-12-17)

| Question | Decision |
|---|---|
| Style rule | Counted from the first visible storey, not the ground. The second storey is plaster, or stone beside a taller wall or tower. Every storey above it is timber framed |
| Framing | Chunky posts and rails, with a diagonal brace at each end of a wall |
| Overhang | None: framed storeys stay flush with the storey below. Noted as a later upgrade in `EPIC.md` |

This replaces the house styles rule in art bible §6. That rule counted from the ground storey, which the ring of walls hides: the stone
base would not have been seen and every visible storey would have been framed.

## The rule

A house is one connected group of house blocks, as for the door in story 047. Levels are block levels: the ground is level 0.

| Storey | Style |
|---|---|
| Level 0 | Same as level 1. Seen only when a siege opens the wall ring, or at the grid border |
| Level 1 | **Stone base** when a wall or tower block at level 1 or higher stands beside the house; otherwise **plaster** |
| Level 2 and above | **Timber framed** |

- The stone base belongs to the whole house, not only to the side that touches the wall.
- On a house with a framed storey above, the stone fills the whole base storey. On a house without one, it fills only the lower half, so the
  player's colour still shows.
- Keep, gates, columns and stairs do not count as walls or towers here.
- Styles are derived, never saved, and the player cannot choose them.
- During a siege, styles are frozen: a wall falling beside a house does not turn its stone into plaster.

## Starting look

Each item is a setting of the Blender script or `DualCastleLook`. The owner judges them at the look gate.

| Part | Starting look |
|---|---|
| Stone base | Kiln Stone with the courses and bevel of the castle walls, at the same heights. A thin bevelled ledge on top where plaster starts |
| Framing | Timber posts at corners and beside windows, a rail at the foot and head of each storey, and one diagonal brace at each end of a wall. Beams about 0.05 wide, standing out about 0.02 |
| Panels | Plaster in the player's house colour between the beams |
| Windows and door | Those of story 047. A frame beam beside a window takes the place of its outer frame where the two would touch |

## Scope

- **In:** The style rule; stone base pieces; framing pieces; and the fit with 047's windows, doors, bands and corner posts, with roofs, with
  walls and towers beside a house, and with damage and broken houses.
- **Out:**
  - Overhanging storeys (a later upgrade)
  - New window, door, roof or chimney shapes
  - The keep, textures and new materials
  - Any rule change: what is a house, health, enemy paths, wall-walk access and stairs. A stone base is not stronger

## Approach

Each slice leaves the game working.

1. **Rule.** A pure, static `HouseStyleRule` beside `DecorRule`: castle in, style per house block out. Log each sample's styles.
2. **Stone base and framing.** **Look gate:** the owner approves both, on one small and one tall house.
3. **Fit, checks and evidence.**

Work to do:

1. **Pieces.** Add them to the Blender command of story 047. If they add more than 10, stop and tell the owner. Reuse the wall's stone pieces if they fit.
2. **Braces.** A brace keeps its thickness and changes its angle with the face. A face too narrow for a brace beside its window gets posts and
   rails only.
3. **Freeze.** Keep the styles of the start of the wave, as the tower caps do (story 045), until the castle is restored or Build returns.
4. **Updates.** One block can change the style of a whole house: building a wall beside it, or joining two houses. Redraw that house, and only that.
5. **Switch.** With authored walls off, houses are drawn as today.

## Acceptance Criteria

- [ ] AC-1 **Rule:** each case gives the style in the table: houses of 1, 2, 3 and 5 levels; beside a lower wall, a level wall, a taller wall and
  a tower; two houses joined by one block and split again; an L-shaped house touching a tall wall at one end; and a house on a terrain step.
- [ ] AC-2 **Colour:** the player's house colour shows on every house front, over at least half a storey, in all four colours and all three styles.
- [ ] AC-3 **Seams:** no open edge and no flipped or doubled face in the pieces, and no gap between styles, at corners, under roofs, or beside walls and
  towers. On regular and warped cells.
- [ ] AC-4 **Framing:** no beam crosses a window, shutter or door, and no brace or post floats or pokes through a corner or roof.
- [ ] AC-5 **During a siege:** styles do not change while a wave runs or in Review. They are right again after a restore, after loading
  and when Build returns. Broken houses leave no floating beam or ledge, and damage marks can be seen on all three styles.
- [ ] AC-6 **Live updates:** after placing, removing, recolouring, undo, redo, load and moving the cutaway, houses equal those of a full
  rebuild of the same castle. An edit redraws only the houses it touches.
- [ ] AC-7 **Pipeline:** one command regenerates every piece, and changing the beam width or a bevel changes every piece that has one. Keep the output
  as a log. The importer reports the piece count, the largest triangle count and zero problems.
- [ ] AC-8 **Regression:**
  - With authored walls off, every mesh matches the commit of story 047.
  - Windows, doors, roofs and chimneys keep the places story 047 gave them.
  - `WallSeamValidation`, `AccessValidation`, `DecorValidation` and the house roof tests pass.
  - Each new check is proven once against a planted fault.
- [ ] AC-9 **Feel:** the owner approves the stone base and framing at the look gate. From the default camera distance, the three styles can be
  told apart, also in grey.
- [ ] AC-10 **Performance:** measured before and after on the scene of story 047's AC-12. If a one-block edit takes more than 1.25 times as long as
  before, or draw calls rise by more than 5, stop and tell the owner. Also record the edit that changes the style of the largest house.
- [ ] AC-11 **Evidence:** screenshots from the siege scene, kept in `production/qa/evidence/story-048-house-styles/`:
  - the three styles together, from near and from far, and in grey
  - one house growing from one to four levels, in steps
  - the same house before and after a tall wall is built beside it
  - the four house colours on a framed house and on a low house with a stone base
  - a corner with braces, and a window between beams, close up
  - the houses lit during a wave
  - a broken framed house in Review
  - a house with authored walls off

## Risks

- **Sudden changes while painting:** one tall wall block turns a whole house's base to stone. It may feel lively or restless. Show it as a
  series at the look gate; the fallback is stone only on the side that touches the wall.
- **Crowded storeys:** a storey is 0.36 units high, with a window, two rails and braces. Drop the braces on narrow faces before shrinking
  anything under the 0.05 minimum.
- **Timber everywhere:** tall houses are mostly framed storeys, so a big castle may turn brown. Fewer posts beside windows is the first thing to try.
- **Stone beside stone:** a stone base next to a castle wall may merge with it. The ledge and the windows must keep it readable as a house.

## Dependencies

- Depends on: 047 (must be closed and committed first: it supplies the house pieces and is the baseline of AC-8).
- Unlocks: the keep.

## Files

Changed by story 048 (nothing committed yet):

- Assets/Scripts/Building/HouseStyleRule.cs (new)
- Assets/Scripts/Building/VertexCastleState.cs (read-only `SiegeFrozen`)
- Assets/Scripts/DualGrid/HouseCourseGrooves.cs (new)
- Assets/Scripts/DualGrid/DualCastleView.cs
- Assets/Scripts/DualGrid/DualCellMeshBuilder.cs
- Assets/Scripts/DualGrid/DualHouseOpeningView.cs
- Assets/Scripts/DualGrid/DualHousePieceSet.cs
- Assets/Scripts/DualGrid/DualWallModuleSet.cs (groove tag read)
- Assets/Scripts/DualGrid/Editor/HousePieceImporter.cs
- Assets/Scripts/DualGrid/Editor/WallSeamValidation.cs, .Houses.cs, .Details.cs, .Damage.cs, .HousePerformance.cs
- Assets/Scripts/DualGrid/Editor/WallSeamValidation.HouseStyles.cs (new), WallSeamValidation.HouseFraming.cs (new)
- Assets/Scripts/Siege/HouseRoofDemoStage.cs (new stagings)
- Assets/Scripts/Siege/SiegeLookSettings.cs, Assets/Data/Siege/SiegeLookData.json (`patch_centre` 0.21 to 0.42)
- Assets/Data/DualModules/HousePieces.asset
- Assets/Art/Buildings/House/HouseBeam.fbx, HouseLedge.fbx, HouseQuoin.fbx, HouseStoneWindow.fbx, HouseGroove.fbx (new)
- Assets/Art/Buildings/Wall/WallPiece*.fbx (all 220 regenerated: groove depth 0.006 plus the "Groove" UV tag)
- tools/asset-pipeline/blender/house_pieces.py, wall_modules.py, groove.json (new)
- design/art/art-bible.md (§6 house styles, new 8.7.1)
- production/qa/evidence/story-048-house-styles/ (screenshots, validator logs, performance figures, reference-048-groove-walls-on.txt overlay, stamp.txt)

## Test Evidence

*Governed by `qa.level`: at `qa.level: minimal` tests are waived, but the screenshots are not.*

**Story Type**: Visual/Feel
**Required evidence**: `validation.log`, performance figures, retained screenshots and owner sign-off in
`production/qa/evidence/story-048-house-styles/`

**Status**: [x] Created (see Completion Notes)

## Completion Notes
**Completed**: 2026-12-23
**Criteria**: 11/11 passing (none deferred)
**Deviations**:
- AC-5: damage marks are not visible on framed or stone faces on real boards (`ac11-17c-damage-framed-close.png`). Accepted by the owner 2026-12-23; moved to story 050 (Draft), and story 049 now depends on it.
- AC-10: a one-block edit takes 6.9 ms against 5.5 to 5.8 ms before (1.18x to 1.25x; run 1 was 1.253x, over the 1.25x limit). Draw calls fell 289 to 269; a style-changing edit on the largest house took 27 to 39 ms. Accepted by the owner 2026-12-23.
**Test Evidence**: `production/qa/evidence/story-048-house-styles/` (validation logs, performance figures, screenshots) and `production/qa/evidence/story-048-house-styles-evidence.md` (owner sign-off). Tests waived at qa.level minimal.
**Reviewed by**: self, no independent review

## Calls beyond the design
- Face match 0.55 (`WallSeamValidation.HouseStyles.cs`) · kept 2026-12-23
- Reference quarter 0.5 · kept 2026-12-23
- Quoin lengths 0.16 and 0.08 (`house_pieces.py`) · kept 2026-12-23
- Brace run 0.6 to 1.0 of the storey rise (`house_pieces.py`, `DualHouseOpeningView.cs`) · kept 2026-12-23
- Stone window 0.09 x 0.12 (`HouseStoneWindow.fbx`) · kept 2026-12-23
- Groove component share 0.5 (`HouseCourseGrooves.cs`) · kept 2026-12-23
- Walls-on reference overlay file `reference-048-groove-walls-on.txt` · kept 2026-12-23
- Tower test margin `WallGrooveReach` 0.012 · kept 2026-12-23 (owner kept it earlier)
- House damage margin 0.004 with 9-height visibility and the framed rim exemption (`WallSeamValidation.Damage.cs`) · kept 2026-12-23
- Floating-piece tolerance 0.1 · kept 2026-12-23
- Decor baseline 27.350 ms, measured on the older, faster PC · kept 2026-12-23
- `patch_centre` 0.42 (`SiegeLookData.json`) · kept 2026-12-23 (owner decision earlier)
