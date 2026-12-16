# Story 045: Bevelled towers with crowns and cones

> **Epic**: castle-architect
> **Status**: Complete
> **Layer**: Presentation
> **Type**: Visual/Feel
> **Estimate**: XL (was L; re-estimated at the first look gate, when the shaft became an octagon)
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-16

## Context

**GDD**: `design/game-brief.md`
**Art**: `design/art/art-bible.md` §3.1 (bevels), §3.2 (tower: tall shaft, cap wider than the shaft, below the keep's
shoulder line), §4.1 (Kiln Stone and Terracotta), §8.1, §8.4 (wall modelling sheet)
**Builds on**: stories 043 (bevelled walls at every height) and 044 (bevelled crenels, stairs, doors, battered bases)
**ADR Governing Implementation**: N/A (minimal — no ADRs)
**Engine**: Unity 6000.3.10f1 | **Risk**: MEDIUM

**Goal:** towers look moulded like the walls and stand out from them by their cap: a crenellated crown where a wall-walk
reaches the tower, a cone where none does.

Towers are still drawn in code as flat-sided prisms over their grid point, with a flat top and a banner. After 043 and
044 they are the plainest thing in a castle, and they meet the walls everywhere.

### Owner decisions (2026-12-15)

| Question | Decision |
|---|---|
| Shaft shape | **Regular octagon** with bevelled vertical corners, decided at the first look gate. The grid shape was built first and rejected: on the irregular board it gave 4 to 6 uneven sides and dents |
| Shaft size | Follows the grid point: the same footprint area as the point's own cells give it, times one size setting (starts at 1). About 0.28 to 0.71 units wide, typically 0.50. One size for every tower is not possible: cells differ too much |
| Second shaft gate | The owner looks at the octagon shaft before any caps are built (AC-9) |
| Cap | Both a crenellated crown and a cone, chosen by a rule |
| Cap rule | A crown on a tower that a wall-walk reaches (at least one tower door of story 020 opens into it); a cone on every other tower |
| Shaft surface | The same stone courses as walls: two per level, grooves at the same heights, joint groove between levels |
| Scope | Towers only. The gatehouse is the next story |

### Starting look

Each item is a setting of the Blender script or `DualCastleLook`. The owner judges them at the look gates.

| Part | Starting look |
|---|---|
| Shaft | Regular octagon centred on the grid point, vertical corner bevel of about 0.05 units, wall courses and grooves. Turned once to suit the point's grid lines; building never turns it |
| Wall joint | A wall or house beside the tower narrows into it in its own material and at its own height, so there is no gap (an octagon misses about a third of the joints by itself) |
| Tower on a wall | The wall below keeps its own top, and the octagon stands on it |
| Crown | A moulded ring standing out about 0.06 units past the shaft, with a rounded lower edge, about 0.3 of a level tall, carrying the crenels of story 044 |
| Cone | Terracotta, overhanging the shaft by about 0.06 units, about 0.8 of a level tall, with a bevelled eave and a rounded tip |
| Shaft colour | Terracotta, as before, for shaft, crown and cone. Kiln Stone was compared and not chosen (owner, cap gate, 2026-12-15) |
| Battered tower base | Follows the octagon, not the grid (owner, 2026-12-15): an eight-sided sloped foot, level all round, with the rounded ledge of story 044's bases and the tower's corner bevels running down to a sharp foot. Built in slice 1, before the second look gate |

## Scope

- **In:** Tower shafts at every height, both caps and their rule, battered tower bases, tower doors refitted to the new
  faces, and everything that sits on a tower: banners, kill notches, the crown band, soot, the firing point, damage marks and range
  rings. Towers standing in a wall line, alone, on a wall (setback), over air and on terrain steps.
- **Out, each a later story:**
  - The gatehouse: arch, piers, portcullis, plinths. Its two towers do get the new shaft and cap; the plinths only have to fit
  - Houses and the keep
  - Wall-top defences (the replacement for 021)
  - Textures, vertex colours and new materials
  - Any change to which points are towers or how towers fire

## Approach

Build in this order. Each slice leaves the game working.

1. **Shaft.** First built in the grid's shape; the owner chose a regular octagon at the look gate (2026-12-15). Now: the octagon
   shaft, its wall joints, the tower on a wall and the battered tower base. **Second look gate:** the owner approves the octagon before slice 2.
2. **Caps.** Crown, cone and the rule. **Look gate:** the owner approves both caps and the shaft colour.
3. **Fit.** Doors, gatehouse plinths, and everything that sits on a tower.
4. **Checks and evidence.**

Work to do:

1. **Shaft pieces.** One Blender command writes the octagon pieces, with the bevels and courses of the walls. A tower is drawn as
   one column for its point, not in the quarters of the cells round it, and its pieces keep their modelled bevels at every
   width. The joint with a wall stays sharp and visible, so the tower still reads apart.
2. **Cap pieces.** The same command writes the crown and cone pieces. A cap is fitted to its tower's octagon and keeps its
   modelled bevels at every width.
3. **Cap rule.** Read it from the access rule of story 020: crown if any `AccessDoor` names this tower, else cone. The rule is
   written once, and the view, the decor rule and the tower marks all read it from there.
4. **Live updates.** A cap changes when the tower's doors change. Redraw the tower top only then.
5. **Fit.** Banners stand on the top of the crown or the tip of the cone. The firing point, notches, crown band and soot follow
   the new cap. Damage marks and range rings keep their places.

## Acceptance Criteria

- [x] AC-1 **Coverage:** every tower block at every level is drawn with the authored octagon, except on the cut level of the
  cutaway view. The validation log counts procedural tower blocks: 0 in every sample. On every tower the 8 sides are equal.
- [x] AC-2 **Seams:** no open edge, and no flipped or doubled face beyond the procedural baseline, in the tower columns, the wall
  and house cells and the joints between them, and no gap between a tower and what stands beside or under it. On regular and
  warped cells, for: a free-standing tower of 1, 3 and 6 blocks; a tower in a 2-block wall line; a tower on a wall (setback); a tower beside a
  house; a tower over air; a tower across a terrain step; and a tower on the grid border.
- [x] AC-3 **Cap rule:** for every tower in the validation castles, the cap is a crown exactly when at least one tower door
  opens into it. Placing or removing the wall that reaches a tower switches its cap, and undo switches it back.
- [x] AC-4 **Caps during a siege:** a cap does not switch while a wave runs, even if the wall that reached the tower falls. It
  follows the rule again once the castle is restored after the siege. A tower that falls loses its cap with it.
- [x] AC-5 **Fit:** banners, kill notches, the crown band, soot, the firing point, tower doors, battered tower bases, the
  gatehouse plinths, damage marks and range rings sit on the new towers with no gap and nothing floating or buried.
- [x] AC-6 **Pipeline:** one command regenerates every cap piece, and changing a bevel or overhang setting changes every piece
  that has one. The importer reports the piece count, the largest triangle count and zero problems. A cap has at most 400
  triangles.
- [x] AC-7 **Live updates:** after placing, removing, undo, redo, load, siege destruction and moving the cutaway, the meshes of
  cells, tower columns, caps, flares and doors equal those of a full rebuild of the same castle.
- [x] AC-8 **Regression:**
  - With authored walls off, every mesh matches the commit of story 044.
  - With authored walls on, everything away from towers matches that commit. Only cells and details that touch a tower's point
    may change.
  - `WallSeamValidation`, `AccessValidation` and the decor and tower-mark checks pass.
- [x] AC-9 **Feel:** the owner approves the octagon shaft after slice 1 (the first gate, on the grid shape, changed the shape),
  and the caps and shaft colour after slice 2.
- [x] AC-10 **Performance:** measured on the 24-point 4-block ring with four towers, two reached by the wall-walk and two
  free-standing, before and after. Record full rebuild time, one-block edit time, triangles and draw calls, including caps.
  Draw calls rise by at most one per tower. If a one-block edit takes more than 1.25 times as long as before, stop and tell the
  owner.
- [x] AC-11 **Evidence:** screenshots from the siege scene, kept in `production/qa/evidence/story-045-bevelled-towers/`:
  - a ring with crowned towers, near and far
  - a free-standing coned tower
  - a tower on a wall (setback), and a tower door close up
  - a battered tower base
  - a tower with notches and soot after a wave, and a damaged tower during a siege
  - a cutaway through a tower
  - the gatehouse
  - the same ring with authored walls off

## Risks

- **Tower and wall faces nearly flush:** the octagon is about as wide as a wall, so its faces can sit a hair in front of or
  behind the wall's. Look for flicker and slivers at the joints, and raise them at the second look gate, not later.
- **Doors:** a tower door stands on an octagon side, about 8° off the walkway's direction typically and 22° at worst.
- **Cone height and the keep:** the art bible keeps tower caps below the keep's shoulder line, but towers can be built taller
  than the keep. This story does not change that. Record in the evidence whether a tall coned tower tops the keep, and the owner
  decides whether a later story deals with it.
- **Tower marks:** notch, crown band and soot sizes are set from the point's shortest grid edge (`TowerFireController`), not
  from the octagon's width. Slice 3 takes them from the octagon.

## Dependencies

- Depends on: 044 complete and committed (this story's regression baseline), 043, 020, 019, 012 and 030 (Complete).
- Unlocks: the gatehouse story (arch, piers, portcullis and plinths, between two of these towers).

## Files

- Assets/Scripts/DualGrid/DualCastleView.cs
- Assets/Scripts/DualGrid/DualCellMeshBuilder.cs
- Assets/Scripts/DualGrid/DualTowerPieceSet.cs (new)
- Assets/Scripts/DualGrid/TowerShape.cs (new)
- Assets/Scripts/DualGrid/DualWallDetailSet.cs
- Assets/Scripts/DualGrid/DualWallModuleSet.cs
- Assets/Scripts/DualGrid/Editor/TowerPieceImporter.cs (new)
- Assets/Scripts/DualGrid/Editor/WallSeamValidation.cs
- Assets/Scripts/DualGrid/Editor/WallSeamValidation.Details.cs
- Assets/Scripts/DualGrid/Editor/WallSeamValidation.Towers.cs (new)
- Assets/Scripts/DualGrid/Editor/WallSeamValidation.Caps.cs (new)
- Assets/Scripts/DualGrid/Editor/WallSeamValidation.Fit.cs (new)
- Assets/Scripts/DualGrid/Editor/WallSeamValidation.Damage.cs (new)
- Assets/Scripts/DualGrid/Editor/WallSeamValidation.DamageEvents.cs (new)
- Assets/Scripts/Building/TowerCapRule.cs (new)
- Assets/Scripts/Building/VertexCastleState.cs
- Assets/Scripts/Building/BlockPlacementController.cs
- Assets/Scripts/Building/Editor/AccessValidation.cs
- Assets/Scripts/Siege/TowerDamagePlan.cs (new)
- Assets/Scripts/Siege/HealthDamageView.cs
- Assets/Scripts/Siege/HealthModel.cs
- Assets/Scripts/Siege/TowerFireController.cs
- Assets/Scripts/Siege/TowerMarkView.cs
- Assets/Scripts/Siege/DecorView.cs
- Assets/Scripts/Siege/SiegeLookSettings.cs
- Assets/Scripts/Siege/WallWalkDemoStage.cs
- Assets/Scripts/View/CastleVisualStyle.cs
- Assets/Data/Siege/SiegeLookData.json, SiegeLookData.md
- Assets/Data/DualModules/WallModules.asset, TowerPieces.asset (new)
- Assets/Art/Buildings/Tower/ (nine pieces, new)
- tools/asset-pipeline/blender/tower_pieces.py (new)
- tools/asset-pipeline/blender/wall_details.py
- design/art/art-bible.md (§8.5, tower modelling sheet)

## Test Evidence

*Governed by `qa.level`: at `qa.level: minimal` tests are waived, but the screenshots are not.*

**Story Type**: Visual/Feel
**Required evidence**: `validation.log`, performance figures, retained screenshots and owner sign-off in
`production/qa/evidence/story-045-bevelled-towers/`

**Status**: [x] Created: `production/qa/evidence/story-045-bevelled-towers-evidence.md`

## Completion Notes
**Completed**: 2026-12-16
**Criteria**: 11/11 passing. A one-block edit on the ring with four towers takes 0.68 times as long as before (3.18 ms, was 4.65; limit 1.25), with 257 draw calls (was 329)
**Deviations**: advisory:
- On a six-block coned tower beside the keep the pennant ends 0.14 above the keep's pole; the cone tip stays 0.07 below it. Accepted by the owner, 2026-12-16
- The checks of doors, plinths, notches, crown band, soot and firing point were never proven against a planted fault
- Outside this story, not measured: damage patches on walls and houses are probably buried, and their chunks float on upper levels
**Test Evidence**: production/qa/evidence/story-045-bevelled-towers/ (validation.log 2231 PASS, access-validation.log 83 PASS, decor-validation.log 33 PASS, screenshots 01-38b, performance.md) and production/qa/evidence/story-045-bevelled-towers-evidence.md (sign-off, pipeline check)
**Reviewed by**: self, no independent review

## Calls beyond the design
- A wall only one block high already gives its tower a crown (`TowerCapRule.cs`) · kept 2026-12-16
- Towers cut down to a stump in a siege stay bare, with no cap (`VertexCastleState.cs`) · kept 2026-12-16
- Cones of towers on neighbouring points run into each other (shot 36) · kept 2026-12-16
- Towers on the map border hang slightly over the edge (shot 15) · accepted at the second look gate, 2026-12-15
- Soot covers three crenels, or three eave sides on a cone (`TowerMarkView.cs`) · kept 2026-12-16
- On a cone the gold kill band sits under the eave (`TowerMarkView.cs`) · kept 2026-12-16
- Shots start just outside the cap (`TowerFireController.cs`) · kept 2026-12-16
- The cut level of the cutaway shows no damage or kill marks; they return when the cut moves · kept 2026-12-16
- A damage patch blocked by a wall or door moves to the nearest free side (`TowerDamagePlan.cs`) · kept 2026-12-16
- Loose rubble with nowhere to lie is left out (`TowerDamagePlan.cs`) · kept 2026-12-16
- Walls also remember which side was attacked (`HealthDamageView.cs`) · kept 2026-12-16
