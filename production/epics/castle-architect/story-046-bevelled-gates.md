# Story 046: Bevelled gatehouse and gates

> **Epic**: castle-architect
> **Status**: Complete
> **Layer**: Presentation
> **Type**: Visual/Feel
> **Estimate**: L
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-17

## Context

**GDD**: `design/game-brief.md`
**Art**: `design/art/art-bible.md` §3.1 (bevels, no feature under 0.05 units), §3.2 (gate: a wall with a round arch void), §4.1 (Kiln
Stone and Timber), §4.3 (gate hardware `#4A4744`), §8.4 and §8.5 (wall and tower sheets)
**Builds on**: stories 043 to 045 (bevelled walls, details and towers), 017 (gatehouses), 029 (drawbridge), 030 (gate banner and torches)
**ADR Governing Implementation**: N/A (minimal — no ADRs)
**Engine**: Unity 6000.3.10f1 | **Risk**: MEDIUM

**Goal:** every gate reads as a round stone arch, moulded like the walls and towers beside it, and the portcullis shows whether
the castle is at peace or under attack.

Today `DualCastleView.RefreshGatehouse` builds the gatehouse in code: a flat, sharp-edged block with an arch, a flat door and thin
bars. A plain gate, without two towers, has no arch at all: only a low timber strip on the ground.

### Owner decisions (2026-12-16)

| Question | Decision |
|---|---|
| Scope | The gatehouse and plain gates. The drawbridge stays as it is, for a later story |
| Top | Bevelled crenels front and back, so the crenel line of the walls runs on over the passage. The banner stays |
| Stone front | The wall's stone courses, with a thick raised stone ring round the arch |
| Portcullis | Half raised in Build, down during a wave. Look only: no rule changes |

### Starting look

Each item is a setting of the Blender script or `DualCastleLook`. The owner judges them at the look gates.

| Part | Starting look |
|---|---|
| Gatehouse block | Today's size and position: one level high, standing out past the wall faces. Bevel of 0.05 units and grooves at the heights of the walls' courses |
| Arch ring | One smooth ring, about 0.07 wide, standing out about 0.03, down to the ground on both sides, front and back |
| Crenels | The crenel pieces of story 044, in Kiln Stone. The banner's posts stand clear of them |
| Door | Timber planks like the tower doors, filling the arch, with two iron bands |
| Portcullis | Iron bars at least 0.05 thick with small bevels, fewer of them if the arch gets too crowded (today 5 upright and 3 across, about 0.018 thick) |
| Plain gate | The same arch, ring and door in a block as deep as the wall, not standing out; no portcullis. Crenels as on the gatehouse |
| Towers' plinths | As story 045 left them |

## Scope

- **In:** The gatehouse block, arch, ring, door, portcullis and crenels; an arch and door for plain gates; the portcullis's two
  positions; and the fit of everything beside a gate: banner, torches, tower plinths, drawbridge, wall ends, walls built over the
  gate, hover preview, damage marks and rubble.
- **Out, each a later story:**
  - The drawbridge's own look
  - Houses and the keep, wall-top defences (the replacement for 021)
  - Textures, vertex colours and new materials
  - Any rule change: what is a gate or gatehouse, its health, enemy paths, the towers' bonus, and which walkways can be reached.
    The top of a gate is drawn as part of the wall-walk but does not join two walkways in the rules, as today
  - Gates the player can open and close

## Approach

Build in this order. Each slice leaves the game working.

1. **Gatehouse stone.** Block, arch ring, courses and crenels. **Look gate:** the owner approves the stone before slice 2.
2. **Door and portcullis,** with its two positions.
3. **Plain gates.** **Look gate:** the owner approves plain gates, door and portcullis.
4. **Fit, checks and evidence.**

Work to do:

1. **Pieces.** One Blender command writes them, as in stories 043 to 045: half a front (pier, arch and ring; mirrored in the script),
   passage vault, top, door, and the portcullis's bars. If the count goes above 15, stop and tell the owner.
2. **Fitting.** Openings differ in width on the irregular grid. Bevels, ring and bars keep their modelled size; only the parts
   between them stretch. The arch stays round where the opening allows, and the narrowest and widest openings are both checked.
3. **Sides.** The block keeps reaching into the wall or tower on each side, so no gap shows at an octagon or on a skewed cell.
   Measure the overlap with octagon towers, since the old block was sized against grid-shaped ones.
4. **Plain gates.** Draw the arch at every `Gate` point in place of the timber strip. The two wall points need not stand opposite
   each other, so the gate can sit at an angle: the block runs straight between the two openings, as the gatehouse does.
5. **Wall ends.** Walls stop their crenels where they meet a gatehouse (`IsCrenelled`). Do the same for a plain gate.
6. **Portcullis positions.** Follow the phase like `MoatView` does for the drawbridge: up in Build, down in Test and Review. It moves in one
   step unless a short drop is easy to add; say which at the second look gate.
7. **Switch.** With authored walls off, gates and gatehouses are drawn as today.

## Acceptance Criteria

- [ ] AC-1 **Coverage:** with authored walls on, every gatehouse and plain gate is drawn from pieces, except parts sliced by the
  cutaway view. The validation log counts procedural leftovers: 0 in every sample.
- [ ] AC-2 **Seams:** no open edge and no flipped or doubled face in the pieces, and no gap between a gate and the wall or tower
  beside it. On regular and warped cells, for: a gatehouse with its towers on the wall points, and with towers one point further
  along; a plain gate in a straight wall and at an angle; walls of 1 and 3 blocks beside a gate; a wall built over a gate; a
  terrain step beside it; the narrowest and widest openings; and the grid border.
- [ ] AC-3 **Crenels:** the crenel line runs over a gate without overlaps, and without a crenel between wall and gate. A gate
  with blocks on top has no crenels.
- [ ] AC-4 **Portcullis:** half raised in Build, with at least half of the door visible below it; down in Test and Review; and correct after a
  wave ends, after a restore and after loading. The raised part does not show through the top of the block.
- [ ] AC-5 **During a siege:** no new arch appears while a wave runs, even when a fallen wall or stair leaves a gap that the rule
  calls a gate. A broken gate shows its rubble and no floating arch, ring, door or bars.
- [ ] AC-6 **Fit:** banner, torches, plinths, the lowered and raised drawbridge, hover preview, path preview, damage marks and rubble sit correctly, with
  nothing floating or buried.
- [ ] AC-7 **Pipeline:** one command regenerates every piece, and changing a bevel or ring setting changes every piece that has one.
  Keep the output as a log. The importer reports the piece count, the largest triangle count and zero problems. A complete gatehouse
  has at most 1,200 triangles and a plain gate at most 800, without crenels.
- [ ] AC-8 **Live updates:** after placing, removing, undo, redo, load, siege destruction and moving the cutaway, gates, cells, details and
  towers equal those of a full rebuild of the same castle.
- [ ] AC-9 **Regression:**
  - With authored walls off, every mesh matches the commit of story 045 (19f4e26).
  - With authored walls on, everything away from a gate matches it.
  - `WallSeamValidation`, `AccessValidation`, `DecorValidation` and the gatehouse validation of story 017 pass.
  - Each new check is proven once against a planted fault, including the fit checks, which story 045 left unproven.
- [ ] AC-10 **Feel:** the owner approves the look twice: the gatehouse stone after slice 1, and plain gates, door and portcullis after
  slice 3.
- [ ] AC-11 **Performance:** measured before and after on the 24-point 4-block ring with four towers, one gatehouse and one plain
  gate. Record full rebuild, one-block edit, triangles and draw calls. If a one-block edit takes more than 1.25 times as long as
  before, or draw calls rise by more than 5 per gate, stop and tell the owner.
- [ ] AC-12 **Evidence:** screenshots from the siege scene, kept in `production/qa/evidence/story-046-bevelled-gates/`:
  - the gatehouse from the front in Build and during a wave
  - the gatehouse from inside the castle, and from far
  - the arch ring and portcullis close up
  - a plain gate in a straight wall, and one at an angle
  - a wall built over a gate
  - the gatehouse with its drawbridge lowered and raised
  - a damaged gatehouse, and a broken one in Review
  - a cutaway through a gate
  - the gatehouse with authored walls off

## Risks

- **More gates than expected:** every one-point gap between two walls is a gate. The timber strip was easy to miss; a full arch is not, so
  half-built walls will sprout arches while the player is painting. Show this in a short series of screenshots at the second look gate.
- **Banner and crenels:** the banner stands on two posts at the front of the block, exactly where the front crenels go. If they clash, move
  the crenels, not the banner.
- **Thin bars:** today's bars are about 0.018 thick, under the art bible's 0.05 minimum. Thicker bars may fill a narrow arch, so
  their number has to follow the width.
- **Blocks over a gate:** the block is drawn slightly taller than one level to avoid flicker against the wall tops. Under a wall
  built over it, that lift must go.

## Dependencies

- Depends on: 045 (Complete, 19f4e26), 044, 030, 029, 020 and 017 (Complete).
- Unlocks: the drawbridge's look, then houses and the keep.

## Files

- Assets/Scripts/DualGrid/DualCastleView.cs
- Assets/Scripts/DualGrid/DualGatePieceSet.cs
- Assets/Scripts/DualGrid/DualWallModuleSet.cs
- Assets/Scripts/DualGrid/Editor/GatePieceImporter.cs
- Assets/Scripts/DualGrid/Editor/WallSeamValidation.cs
- Assets/Scripts/DualGrid/Editor/WallSeamValidation.Details.cs
- Assets/Scripts/DualGrid/Editor/WallSeamValidation.Fit.cs
- Assets/Scripts/DualGrid/Editor/WallSeamValidation.FitFaults.cs
- Assets/Scripts/DualGrid/Editor/WallSeamValidation.GatePerformance.cs
- Assets/Scripts/DualGrid/Editor/WallSeamValidation.Gates.cs
- Assets/Scripts/Building/BlockPlacementController.cs
- Assets/Scripts/Building/Editor/AccessValidation.cs
- Assets/Scripts/Siege/HealthDamageView.cs
- Assets/Scripts/Siege/TowerDamagePlan.cs
- Assets/Scripts/Siege/MoatView.cs
- Assets/Scripts/Siege/SiegeDirector.cs
- Assets/Scripts/Siege/GatehouseDemoStage.cs
- Assets/Scripts/Siege/Editor/DecorValidation.cs
- Assets/Data/DualModules/WallModules.asset
- Assets/Data/DualModules/GatePieces.asset
- Assets/Art/Buildings/Gate/GateStoneBlock.fbx
- Assets/Art/Buildings/Gate/GateStoneRing.fbx
- Assets/Art/Buildings/Gate/GateStoneDoor.fbx
- Assets/Art/Buildings/Gate/GateStoneDoorBands.fbx
- Assets/Art/Buildings/Gate/GateStonePortcullisBar.fbx
- tools/asset-pipeline/blender/gate_pieces.py
- design/art/art-bible.md (§8.6)
- Matching Unity `.meta` files for new assets and scripts

## Test Evidence

*Governed by `qa.level`: at `qa.level: minimal` tests are waived, but the screenshots are not.*

**Story Type**: Visual/Feel
**Required evidence**: `validation.log`, performance figures, retained screenshots and owner sign-off in
`production/qa/evidence/story-046-bevelled-gates/`

**Status**: [x] Created: `production/qa/evidence/story-046-bevelled-gates-evidence.md` and `production/qa/evidence/story-046-bevelled-gates/`.

## Implementation handoff

**Implementation verified:** 2026-12-17. Both owner look gates approved. Gate checks: 690 PASS; full wall regression: 2,231 PASS; inherited fit fault proofs: 223 PASS; access, decor and story-017 gatehouse validation pass. Exact `19f4e26` authored-off and authored-on-away comparisons match. One-block edit is 1.060x baseline with 224 counted draw calls (was 228). Player build and retained siege-scene captures verified.

**Status remains In Progress:** `/story-done` is the separate closure step. No commit was made. Implementation choices, verification limits, screenshots and performance are documented in the evidence report.

## Completion Notes
**Completed**: 2026-12-17
**Criteria**: 12/12 passing (no deferred items)
**Deviations**: Advisory only: other uncommitted files changed in the tree (CLAUDE.md, project.yaml, design/game-brief.md, EPIC.md, .claude/docs/run-and-observe.md, tools/run-hidden.ps1, stories 047-049) belong to other work, not this story.
**Test Evidence**: `production/qa/evidence/story-046-bevelled-gates-evidence.md` and `production/qa/evidence/story-046-bevelled-gates/` (logs, 22 retained captures, owner sign-off, stamp: all files unchanged)
**Reviewed by**: self, no independent review

## Calls beyond the design
- Portcullis moves in one step (no drop animation); Build leaves the lower 55% clear · kept 2026-12-17
- Portcullis is 3–5 uprights plus two crossbars, 0.05 square, following arch width · kept 2026-12-17
- Authored door moved forward behind the portcullis for camera visibility; legacy depth unchanged · kept 2026-12-17
- Five pieces (closed block + separate ring) instead of the proposed half-front/vault/top split · kept 2026-12-17
- Raised drawbridge attachment slides outward to clear the ring; damaged gateways omit generic shards, rubble kept on breach · kept 2026-12-17
