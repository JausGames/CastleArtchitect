# Story 047: Bevelled houses

> **Epic**: castle-architect
> **Status**: Complete
> **Layer**: Presentation
> **Type**: Visual/Feel
> **Estimate**: L
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-21

## Context

**GDD**: `design/game-brief.md` (item 20, house and roof variety)
**Art**: `design/art/art-bible.md` §3.1 (bevels, no feature under 0.05 units), §3.2 (house: box and pitched roof with a visible rim),
§4.1 and §4.3 (plaster, roof, Timber and Kiln Stone colours), §6 (roofs and house styles), §8.4 to §8.6 (wall, tower and gate sheets)
**Builds on**: stories 043 to 046 (bevelled walls, details, towers, gates), 022 (roofs), 020 (wall-walks), 030 (torches)
**ADR Governing Implementation**: N/A (minimal — no ADRs)
**Engine**: Unity 6000.3.10f1 | **Risk**: MEDIUM

**Goal:** a house reads as a home at a glance: plaster walls, corner posts, shuttered windows, a door and a chunky roof edge, with
windows that light up when the siege starts.

Today house walls are plain surfaces with no openings. The tile pieces that had windows and timber went with the old cell model.
Roofs, rims and chimneys come from story 022: their shapes are right, but their edges are sharp.

A ground block is a House only when all its neighbours are filled, so a house is ringed by wall blocks and its ground storey is hidden.
**House fronts are seen from the second storey up**, above the ring's wall-walk. The story is judged there.

### Owner decisions (2026-12-17)

| Question | Decision |
|---|---|
| Ground storey | The rule stays: a ground house is ringed by walls. Look-only story |
| Styles | One shared kit now. Timber framing, stone base and the rule that picks a style come in story 048 |
| Windows | Timber frames with open shutters, dark in Build, glowing warmly during a wave |
| Doors | One timber door per house, opening onto the wall-walk where there is one. Look only: it does not change access |

### Starting look

Each item is a setting of the Blender script or `DualCastleLook`. The owner judges them at the look gates.

| Part | Starting look |
|---|---|
| Wall | Smooth plaster in the player's house colour, bevel 0.05, no stone courses. A thin Timber band between storeys |
| Corner post | Timber, about 0.07 wide, standing out about 0.02, at outer corners only |
| Window | One per wall face per storey, about 0.12 wide and 0.15 high, with frame, sill and two open shutters in Timber |
| Glow | The torch flame's colour, only in Test, like the torches |
| Door | Plank door with a Timber frame, about 0.14 wide and 0.24 high, plainer than the stone-framed tower doors |
| Roof rim | The rim of story 022 at the same size, with bevelled edges |
| Chimney | The chimney of story 022 at the same place and size, in bevelled Kiln Stone with a small cap |

## Scope

- **In:** House walls at every level, corner posts, storey bands, windows and their glow, doors, roof rims and chimneys; and the fit of
  what touches a house: walls and towers beside it, roofs at other heights, overhangs, torches, damage marks, rubble and broken roofs.
- **Out, each a later story:**
  - Timber framing, stone base and the style rule (048)
  - Roof surfaces: shape and flat colour stay as story 022 left them; tiles belong to the materials pass
  - The keep, the drawbridge, and wall-top defences (the replacement for 021)
  - Textures, vertex colours and new materials, except one for the glow if the torch's cannot be reused
  - Any rule change: what is a house, roof forms, chimney count and place, health, enemy paths, wall-walk access and stairs

## Approach

Build in this order. Each slice leaves the game working.

1. **Walls.** Plaster walls, corner posts and storey bands. **Look gate:** the owner approves before slice 2.
2. **Openings.** Windows, glow and doors.
3. **Roof edges and chimneys.** **Look gate:** the owner approves the complete house.
4. **Fit, checks and evidence.**

Work to do:

1. **Pieces.** One Blender command writes them, as in stories 043 to 046. Reuse the fitting code of the wall pieces; do not make a
   second one. If the count goes above 20, stop and tell the owner.
2. **Walls.** Houses need their own pieces, since the wall pieces carry stone courses. Their edges must still meet the wall and tower
   pieces beside them.
3. **Openings.** Frames and shutters keep their modelled size. A face too narrow for a window with shutters gets one without; narrower
   still, none. Place windows in the middle of a flat stretch, never across a bend.
4. **Window rule.** A face gets no window where a wall, tower, stair, roof or other house covers it. Derive it from the castle, in a fixed order.
5. **Door rule.** A house here is one connected group of house blocks. Its door goes on a face beside a wall top at the same floor height.
   Prefer a walkway that `AccessRule` can reach, then the widest face, then the lowest point index. No such face, no door. The door replaces that
   face's window and keeps clear of torches, stairs and tower doors.
6. **Colour.** The four house colours keep working, with recolouring. Where two colours meet in one cell, keep the split of today.
7. **Glow.** Follow the phase as `DecorView` does for torches. Windows of a destroyed block go out with it.
8. **Switch.** With authored walls off, houses are drawn as today, and roofs, rims and chimneys too.

## Acceptance Criteria

- [x] AC-1 **Coverage:** with authored walls on, every visible house wall is drawn from pieces, except parts sliced by the cutaway.
  The validation log counts procedural leftovers: 0 in every sample.
- [x] AC-2 **Seams:** no open edge and no flipped or doubled face in the pieces, and no gap where a house meets its neighbours. On
  regular and warped cells, for: houses of 2, 3 and 5 levels; narrow, compact, L and T shapes; a house beside a taller wall, a lower wall, an octagon
  tower and another house; an overhang; a terrain step; a courtyard; and the grid border.
- [x] AC-3 **Windows:** no window or shutter is cut by a corner, roof, wall, stair or another opening. Each sample's log lists faces, windows, and
  faces left blank with the reason. The same castle always gives the same windows.
- [x] AC-4 **Doors:** at most one door per house, always with its foot on a wall top. `AccessRule` gives the same runs, tower doors and stairs as
  before.
- [x] AC-5 **Glow:** windows are dark in Build and Review and lit in Test; correct after a wave ends, after a restore and after loading. In Test,
  enemies, damage marks and the keep still stand out, checked in grey and in the three colour-blind views of story 010.
- [x] AC-6 **Roofs:** roof forms, chimney count and chimney positions equal those of story 022 for the same castles. Rims and chimneys join
  the roof without gaps or floating parts.
- [x] AC-7 **Siege and fit:** a broken house leaves no floating post, window, door, rim or chimney, and broken roofs still show
  their torn edge. Damage marks and rubble on houses can be seen, not buried. Torches and hover preview sit correctly.
  *Accepted limit (owner, 2026-12-21): rubble is never drawn on a broken house, because the existing breach rule clears a breach where an access
  stair forms and records none above ground level. See Implementation progress and `owner-signoff.md`.*
- [x] AC-8 **Pipeline:** one command regenerates every piece, and changing a bevel setting changes every piece that has one. Keep the
  output as a log. The importer reports the piece count, the largest triangle count and zero problems. A window has at most 150 triangles
  and a door at most 200.
- [x] AC-9 **Live updates:** after placing, removing, recolouring, undo, redo, load, siege destruction and moving the cutaway, house walls, openings, rims and
  chimneys equal those of a full rebuild of the same castle.
- [x] AC-10 **Regression:**
  - With authored walls off, every mesh matches the commit of story 046.
  - With authored walls on, everything that does not touch a house matches it.
  - `WallSeamValidation`, `AccessValidation`, `DecorValidation` and the house roof tests pass.
  - Each new check is proven once against a planted fault.
- [x] AC-11 **Feel:** the owner approves the look twice: the walls after slice 1, and the complete house after slice 3.
- [x] AC-12 **Performance:** measured before and after on the four-tower ring of story 045 with a 3-level house of at least 12 house points inside.
  Record full rebuild, one-block edit, triangles and draw calls. If a one-block edit takes more than 1.25 times as long as
  before, or draw calls rise by more than 10, stop and tell the owner. The 100-point stroke of story 022 stays within 10% of its time before this story.
- [x] AC-13 **Evidence:** screenshots from the siege scene, kept in `production/qa/evidence/story-047-bevelled-houses/`:
  - a house from near and from far, in Build and during a wave
  - a window, the door and the roof edge close up
  - the four house colours
  - narrow, compact, L and T houses
  - a house beside a taller wall, beside a tower, and beside a house of another height
  - a house rising from one to three levels, in steps
  - a damaged house, and a broken one in Review
  - a cutaway through a house
  - a house with authored walls off

## Risks

- **Low houses show no front:** a one-level house is only a roof inside a wall ring, so this story changes nothing there but the rim and chimney.
  That follows from the decision to keep the rule. Show one at the second look gate so the owner can judge it.
- **Small openings:** a storey is 0.36 units high. Frame, sill and shutters near the 0.05 minimum may crowd a window; drop the
  sill first, then the shutters on narrow faces.
- **Door against the access rule:** the rule counts a wall-walk as reached by a house only when the house's top is level with it. A walk with a
  door from a taller house may therefore still get a stair. Keep both, and show a case at the second look gate.
- **Too much glow:** many lit windows could hide enemies at night. Make the brightness a setting, and lower it before dropping windows.
- **Many small parts:** windows could multiply triangles and draw calls in a large castle. Merge them with the house walls where possible.

## Dependencies

- Depends on: 046 (must be closed and committed first: it is the baseline of AC-10 and changes the same files), 045, 044, 043, 030, 022 and 020 (Complete).
- Unlocks: 048 (house styles), then the keep.

## Files

- Assets/Scripts/DualGrid/DualCastleView.cs
- Assets/Scripts/DualGrid/DualCellMeshBuilder.cs
- Assets/Scripts/DualGrid/DualHousePieceSet.cs
- Assets/Scripts/DualGrid/DualHouseOpeningRule.cs
- Assets/Scripts/DualGrid/DualHouseOpeningView.cs
- Assets/Scripts/DualGrid/DualHouseRoofView.cs
- Assets/Scripts/DualGrid/DualWallModuleSet.cs
- Assets/Scripts/DualGrid/Editor/HousePieceImporter.cs
- Assets/Scripts/DualGrid/Editor/WallSeamValidation.Houses.cs
- Assets/Scripts/DualGrid/Editor/WallSeamValidation.HousePerformance.cs
- Assets/Scripts/DualGrid/Editor/WallSeamValidation.HouseFit.cs
- Assets/Scripts/DualGrid/Editor/WallSeamValidation.HouseLifecycle.cs
- Assets/Scripts/DualGrid/Editor/WallSeamValidation.HouseCoverage.cs
- Assets/Scripts/DualGrid/Editor/WallSeamValidation.HouseCaps.cs
- Assets/Scripts/DualGrid/Editor/WallSeamValidation.Details.cs
- Assets/Scripts/Siege/HouseRoofDemoStage.cs
- Assets/Scripts/Siege/SiegeDirector.cs
- Assets/Scripts/Building/BlockPlacementController.cs
- Assets/Scripts/Building/DecorRule.cs
- Assets/Data/DualModules/WallModules.asset
- Assets/Data/DualModules/HousePieces.asset
- Assets/Art/Buildings/House/ (20 generated FBXs)
- tools/asset-pipeline/blender/house_pieces.py
- tools/asset-pipeline/blender/wall_modules.py (opt-in house profile sampling; default wall outputs unchanged)
- design/art/art-bible.md (§8.7, approved house walls)
- Matching Unity `.meta` files for new scripts and assets

Launch the game, Unity and Blender only through `tools/run-hidden.ps1` (`CLAUDE.md`, "Never interrupt the user's screen").

## Test Evidence

*Governed by `qa.level`: at `qa.level: minimal` tests are waived, but the screenshots are not.*

**Story Type**: Visual/Feel
**Required evidence**: `validation.log`, performance figures, retained screenshots and owner sign-off in
`production/qa/evidence/story-047-bevelled-houses/`

**Status**: [x] Created: `production/qa/evidence/story-047-bevelled-houses-evidence.md` and `production/qa/evidence/story-047-bevelled-houses/`. Both owner look gates approved; every automated check passes after the 2026-12-21 terrain-stack fix; all 13 criteria met, AC-7 with the owner-accepted rubble limit (2026-12-21).

## Implementation progress

### Current state — 2026-12-21, terrain fix and re-verification on a new machine

**Terrain-stack fix.** The two `final-terrain-stack-validation.log` failures (five-level houses, terrain unit 0.18, step +1, regular and warped) were a real
builder bug. A neighbour's occupancy span is computed as `ground+(level+1)*h`, the quarter's own top as `ground+level*h+h`; in float32 these differed by one
ulp at five levels (1.98 against 1.98000014). The slab loop then ended at 1.98, the exact `head==top` test failed, the storey mask's continuation was not
applied, and a top-cap bevel was emitted inside the continuing house. `DualCellMeshBuilder` now snaps neighbour boundaries within 1e-5 of the quarter's
own bottom or top, or of each other, and probes above/below at the same tolerance. The runtime view builds spans the same way, so stepped-terrain houses
were affected in play as well as in the fixture. `fixed-terrain-stack-validation.log`: 648 PASS. `rerun-terrain-stack-validation.log` keeps the failing
diagnostics from before the fix.

**Re-verification after the fix** (this machine, fresh import):

| Check | Result | Evidence |
|---|---|---|
| Terrain stacks | 648 PASS | `fixed-terrain-stack-validation.log` |
| Border/terrain fit | 501 PASS | `fixed-fit-border-step-validation.log` |
| Closed-shell caps | 120 PASS | `fixed-caps-border-validation.log` |
| Tower necks | 1,080 PASS | `fixed-fit-neck-validation.log` |
| Canonical caps | 847 PASS | `fixed-caps-canonical-validation.log` |
| Coverage and live updates | 552 PASS | `fixed-full-coverage-validation.log` |
| Openings | 400 PASS | `fixed-openings-validation.log` |
| Roof/gable geometry | 92 PASS | `fixed-roof-gable-validation.log` |
| Lifecycle | 92 PASS | `fixed-lifecycle-validation.log` |
| House pieces/fitting | 125 PASS | `fixed-house-validation.log` |
| Inherited walls | 2,232 PASS | `fixed-wall-regression.log` |
| Access | 83 PASS | `fixed-access-validation.log` |
| Legacy roof tests | 46 passed, 0 failed | `fixed-roof-tests.xml` |
| Exact story-046 dump (authored off, and authored on away from houses) | Identical SHA-256 `25623EE6…0D74EA` | `fixed-current-roofs-reference.txt` vs `reference-roofs-3476f0f.txt` |
| Decor timing, paired | +1.8% median (limit +10%) | `decor-paired-measurement.log` |

**Performance.** The house performance fixtures use flat grids (`SquareGrid(warped, null)`), where `houseOccupancy` is null and the changed code never
runs, so the 2026-12-19 paired AC-12 result still describes the measured path. It was not re-measured on this machine.

**Decor timing.** This machine runs editor timings about 2.6 times slower than the one that recorded the 12.537 ms `66a99bd` baseline, so that absolute
value no longer applies (`fixed-decor-with-baseline.log`: 33.632 ms, FAIL). `66a99bd` was re-measured here in a worktree with `HouseRoofPerformanceValidation`
(27.974 and 27.350 ms; `decor-baseline-66a99bd-run1/2.txt`). One run against 27.350 ms failed at +12.6% (`fixed-decor-local-baseline.log`). Single
pairs vary by about ±14%, so five alternating pairs were run: +9.9%, −9.9%, +1.8%, +13.7%, −1.5%; median +1.8%, which passes, matching +2.1% on the old
machine. The single-run failures stay retained; the paired median supersedes them.

**Authored walls off.** `final-walls-off.png` (player built with `BuildSiegePlayerWallsOff`, `--house-roof-demo hip`) shows the house drawn as before
this story: procedural walls, the story-022 rim and chimney. With walls off the demo stage puts the house at level 0 and uses pitch 48°, so it is not
framed like the walls-on captures. The asset toggle was restored after the build.

**Final screenshot review (2026-12-21).** All 21 `final-*` captures were inspected with their player logs; every log has zero errors and
exceptions, and its staging line matches the intended form, neighbour class (Wall, Tower) and damage tier. Every AC-13 item is covered; the evidence
report lists what each image shows. Observations, none blocking:

- **Cutaway:** the cut storey shows bare plaster. `DualHouseOpeningView` draws openings only below the cut (`face.Level<cut`), by design; no rule in this
  story or the art bible says otherwise. The owner may want windows kept on the cut storey.
- **Stepped one-point houses** show almost no windows: each bent face stretch is 0.23 to 0.26 units wide, and rule 3 leaves faces that narrow blank, with
  the reason logged.
- **Colours:** the roof shows four distinct tints and the plaster shows rose and sage clearly; cream `#E5CDB8` and grey-beige `#D6C8B7` are hard to tell
  apart in shade, as the palette's low contrast implies.

**AC-5 and AC-7 captures (2026-12-21).** A fresh player build gave:

- **AC-5, met.** `ac5-walkers-1200.png` (`--house-roof-demo walls-hip --siege-phase test --house-roof-far --after 1200`): four walkers approach
  just behind the lit house, with a tower firing. In its grey, protan, deutan and tritan views the walkers read as dark teardrop silhouettes; in protan
  and deutan they are blue on olive ground, and in grey and tritan they are close in value to the trees but distinct in shape. The small panes do not
  overpower them. The views were made with `simulate-vision.ps1`, a port of `simulate-vision.py` (this machine has no numpy or Pillow). Re-run on
  `final-damage-test.png`, it reproduces all four Python views exactly (0 of 921,600 pixels differ).
- **AC-7, hover: shown.** `HouseRoofDemoStage` gained a capture-only `--house-hover` flag that shows the real placement preview after editing is
  locked. `ac7-hover.png` shows the valid outline on the next storey slot above the house (`v72@3`); it marks the slot the new block would fill, so it
  overlaps the current roof, which would rise.
- **AC-7, rubble: not shown.** `ac7-breach-rubble.png` and `ac7-wide-breach-rubble.png` (the siege's own strike, then Review) and four steep top-down
  views (`ac7-*-top-35/215.png`) show the 3-block column removed, the torn roof edge and access stairs in the gap, but no rubble chunks.

**Why there is no rubble (diagnosed 2026-12-21).** The breach staging now logs the struck point and its mark (`--house-roof-demo walls-breach` and
`walls-wide-breach`): `v324@0 contains=False stair=True shape=Stair healthBreaches=` then `tier=None fraction=1.000; no mark object` (same for `v322@0`).
The rubble is not buried; it is never drawn:

- A ground house point has every neighbour filled. When its column falls, the empty point immediately becomes an access stair, and
  `HealthModel.OnCellsChanged` clears a breach once `IsStair` is true there (rule from story 020). The breach record goes, so `HealthDamageView` draws no
  scar or rubble.
- Upper-storey destruction records no breach at all (`HealthModel.Destroy` records breaches only at level 0), so `final-broken-review` shows the torn
  roof but no rubble.

Both rules predate this story, and this story's scope excludes rule changes to access and stairs. Drawing rubble on a broken house needs a rule change,
for example keeping a breach while a stair that formed during the siege stands on it, which is an owner decision.

**Closed 2026-12-21.** The owner accepted the rubble limit ("Accept limit, close"); no rule was changed. The story is complete. Drawing rubble on broken
houses, which needs a change to the breach rule, is left for a later story if wanted.

### 2026-12-19, commit checkpoint

Slices 1–3 are implemented and both owner look gates are approved. Slice 4 now includes regenerated bevelled cap assets, authored border/terrain/tower-return/gable coverage, lifecycle checks and refreshed native player captures. The kit contains 20 pieces; the importer reports zero problems, the window has 148 triangles and the fitted door has 160.

Latest retained results: house pieces/fitting 125 PASS; canonical caps 847 PASS; closed-shell caps 120 PASS; complete-view coverage/live updates 552 PASS; openings 400 PASS; inherited walls 2,232 PASS; access 83 PASS; decor 33 PASS with the required historical baseline; lifecycle 92 PASS; roof/gable 92 PASS; legacy roof tests 46 passed, 0 failed. The first final decor invocation lacked its baseline argument and failed; `final-decor-with-baseline.log` records the corrected passing invocation.

**Open fit blocker:** `final-terrain-stack-validation.log` records 646 PASS and 2 FAIL. The exposed-world-union area/orientation/normal check fails for five-level houses with terrain unit 0.18 and step +1 on both regular and warped grids. The earlier 648-check terrain pass predates the final cap assets and does not close these failures. AC-2 and story closure remain open.

**Current performance:** paired baseline/current edit 2.6809/3.2553 ms (1.2143x), 100-point stroke 15.4293/16.8016 ms (1.0890x), draw calls 286/289 (+3), full rebuild 22.9101/22.8526 ms and triangles 18,420/22,806. All story stop thresholds pass for this source snapshot; runtime hashes stayed unchanged during measurement.

Refreshed `final-*` captures cover Build/Test near and far, openings/roof details, colours, narrow/L/T/stepped houses, wall/tower/height neighbours, damage, broken Review, cutaway and one-level appearance; damage colour-vision simulations are retained. Final image/log review and the authored-off/non-house exact comparison against `3476f0f` must be refreshed or confirmed for the final cap snapshot. Recheck performance if runtime fixes change that snapshot. This is an in-progress checkpoint, not story acceptance. All earlier entries below describe their historical snapshots.

**2026-12-18 — first owner look gate approved.** Owner response: "accepted". Slice 1 implements plaster walls, outer corner posts and continuous storey bands. Nineteen generated pieces reuse the existing wall selection/fitting code. Timber is merged into one deterministic renderer. Mixed stone/plaster feature continuations and importer cache invalidation were corrected after Unity specialist review. Approval is retained in `production/qa/evidence/story-047-bevelled-houses/owner-signoff.md`; the approved walls are recorded in art bible §8.7. Slice 2 openings checks pass; slice 3 roof edges/chimneys is in progress.

Verification: 107 targeted wall/cache checks, 400 opening checks and 46 existing house-roof tests pass. The full inherited wall run now passes all 2,232 checks after correcting the historical-reference oracle to exclude actual house dependencies while preserving unrelated planted faults. Exact `3476f0f` authored-off and authored-on-away fixture dumps matched the earlier wall snapshot and will be repeated after integration. The slice-two player builds and its retained native screenshots have been inspected.

Performance against the true baseline: edit 1.0593x, draw calls +1, stroke100 0.9495x. The report and logs are in `production/qa/evidence/story-047-bevelled-houses-evidence.md` and `production/qa/evidence/story-047-bevelled-houses/`.

Roof rims/chimneys and the full fit/evidence matrix remain. Horizontal plaster cap bevels and procedural border/terrain-step closures are unfinished requirements. Roof-edge shadow artefacts remain visible for the roof slice. Second-gate approval and story closure remain pending. No commit was made.

**Slice 2 progress:** windows, two-plank doors and Test-only glow are implemented, with 20 total generated pieces (148-triangle window, 160-triangle fitted door). The latest targeted run records 400 PASS, including actual physical door support, effective HDR emission, planted faults, deterministic planning and live/full rebuild comparisons. `slice2-hdr-test.png` confirms warm panes and one door in the compact sample. These do not close the full lifecycle/evidence matrix.

**Performance:** the first full opening measurement exceeded the edit threshold (7.9817 ms vs 2.5084 ms baseline). Roof work paused, the owner was notified and requested continuation. General query/geometry optimizations now pass the fresh paired afternoon measurement: edit 3.1806 ms vs 2.6666 ms (1.193x), stroke100 16.1883 ms vs 15.8175 ms (1.023x), draw calls 289 vs 286 (+3). Logs and unchanged-runtime source hashes are retained. The compact fit cache also passes an independent exact original-fitter oracle after preserving the original floor arithmetic. Roof work has resumed; final performance must be repeated after roof integration.

**Slice 3 progress:** bevelled rims and capped Kiln Stone chimneys are implemented within the 20-piece kit. The 64-check roof oracle preserves exact roof/gable/valley triangle positions and chimney placement/count/top, and rejects planted geometry faults. Legacy roof tests pass 46; latest openings pass 400. Corrected exact OFF/away dumps now include roofs and match story 046. Complete-house Build/Test, door/stair and one-level captures are retained with `stamp-complete-look.txt`. The owner approved the second visual gate with "accepted, continue" on 2026-12-18; slice 4 is authorized.

Roof performance remains open: the batch snapshot passes edit 1.225x, but stroke 1.114x fails. The later exact coverage-guard snapshot still fails the paired limits (edit 3.2734 ms and stroke 17.2528 ms versus baseline 2.5816/15.4173 ms). Failed measurements are retained in the evidence report. Visual approval does not waive performance, border/terrain closure coverage, cap fit, damage/lifecycle checks or the remaining evidence matrix. No commit was made.

**Slice 4 progress:** border/terrain canonical side reuse passes 501 assertions with actual emitted-face provenance and planted faults. Lifecycle validation passes 92 checks through actual director phase callbacks, HealthModel destruction, production JSON save/load and independent pre-damage roof replay. The editor fixture explicitly excludes scene bootstrap/spawning/DecorView integration; native player evidence remains required. The review identified assembled terrain-stack duplicate faces, tower returns, gable plaster and horizontal cap bevels as remaining coverage/fit work. New native damage/Review, stepped and neighbour fixtures are ready for a player build. Both look gates remain approved; story status stays In Progress.
