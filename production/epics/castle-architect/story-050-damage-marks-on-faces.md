# Story 050: Damage marks on the face

> **Epic**: castle-architect
> **Status**: Complete
> **Layer**: Presentation
> **Type**: Visual/Feel
> **Estimate**: M
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-28

## Context

**GDD**: `design/game-brief.md` (siege damage you can read on the castle)
**Art**: `design/art/art-bible.md` §2.5 (damage keeps its colour in Lose), §3.1 (no feature under 0.05 units), §7 (damage tiers)
**Builds on**: story 037 (siege on grid points), 043 to 047 (bevelled walls and houses), 048 (house styles: plaster, stone base, timber framing)
**ADR Governing Implementation**: N/A (minimal — no ADRs)
**Engine**: Unity 6000.3.10f1 | **Risk**: HIGH (a first attempt inside story 048 failed after seven rounds)

**Goal:** every chip and crack on a wall or house shows on the face of the block it marks, on real irregular boards, as it does on the
regular test grids.

Today `HealthDamageView.DrawPatch` and `DrawShards` put each patch, rim and shard at `shortest * patch_centre` (0.42 in
`Assets/Data/Siege/SiegeLookData.json`) from the grid point, along one of four fixed world axes picked from the attack direction. That only
works where a face sits at about 0.5 shortest edges, square to an axis.

### What the failed attempt measured

Story 048 tried to fix this by tuning and lost it after seven rounds. Only `production/qa/evidence/story-048-house-styles/slice3b-mark-diagnosis.log` remains. Facts:

1. **Faces are not where the fixed distance assumes.** Face distance along a world axis on generated boards, in shortest edges: min
   0.32–0.38, 10th percentile 0.48, median 0.59–0.60, 90th percentile 0.84–0.87, max 1.55–1.74. At `patch_centre` 0.42 the patch is
   hidden inside the block on 69–74% of faces; at 0.5 on 43–48%, and those that show stand out as red bars. At 0.21 (before story 048)
   almost every mark was hidden, on walls too. Regular fixtures put every face at about 0.50, so fixture checks pass and real boards do not.
2. **Coincident faces.** Cell meshes hold faces at the grid point (distance 0, facing both ways). A "nearest surface" probe trips on them.
3. **Overhang.** Wall pieces are warped to the quad and reach past the quarter outline (one case: solid to 0.279 while the outline ended at
   0.085). A ray started at the outline misses the real face.
4. **Faces off the axes.** Many faces are 30–45° off ±x/±z. An axis-aligned patch about 0.06 wide is then partly buried and partly proud by
   about ±0.03. The fixed axis is the root cause.
5. **Far blocks.** Along a ray: solid to about 0.22, air to about 0.40, solid again from 0.44. Placement landed on the next block's face.
6. **Board edge.** Edge points have no cell outward, but a patch was still drawn there.
7. **A moving target.** The rule for "a face with air beside it" changed between rounds (angle cones, then exact quarter ownership), and the
   count of faces tested went from about 800 to 470 to 1,400 per board. Narrowing it hid failures. `Surroundings.Inside` (in
   `WallSeamValidation.Damage.cs`) can read solid where coincident faces overlap.

### Owner decisions (2026-12-24; the first four accepted as proposed)

| Question | Decision |
|---|---|
| Rotated marks | Patches, rims and shards turn with the face, so most are no longer square to the grid axes. Accepted for the look before slice 2; the look gate still judges it on screen. There was no fallback: an axis box cannot sit flush on a face 30–45° off the axis (fact 4) |
| Stand-out | The patch front stands 0.025 shortest edges past the face (setting `patch_stand_out`, range 0.02–0.03), so it clears timber beams that stand out 0.02. The rim front stands at half that |
| No face found | No mark on that side, counted in the log. Never a guessed position |
| Fit along the face (2026-12-24, after slice 2's first oracle runs) | Slide each patch along its face to fit, skip the side as "no room" when nothing fits; not shrink the patch. See "Fit along the face" under The rule |
| Stone under the patch (2026-12-26, "From the stone") | The patch and rim stand out from the surface the patch mostly covers (the median over the patch); a groove under it counts as a recess. The finder and the oracle both measure from there |
| Surface beside the patch (2026-12-27, "drop") | The oracle no longer tests the surface beside a patch. It failed 99.9% of patches on seeds 5, 7 and 11, for grooves, corners and wall ends beside good patches. The stand-out, measured from the stone under the patch, is the measure |
| Buried back (2026-12-27, "correct") | The oracle also accepts a back when the ray to its own face and the ray farther in both show solid stone. A surface inside a house mesh misled the old test (seed 11, point 48: 16 false failures) |
| Crack size on houses (2026-12-27, "Shrink to fit") | Changes "not shrink the patch" of 2026-12-24, for cracks on houses only. Where the full crack patch does not fit, it gets shorter, down to a chip's height, stays centred in its panel (last, at chip size, it may go where a chip goes) and keeps its rim; at chip size the rim may be half as wide. Chips and wall cracks keep their size. No patch goes over a window pane (found at the look gate) |
| Wall through the grid point (2026-12-27, "Yes, if open in front") | A face through the grid point counts when there is open air in front of it. Faces inside the castle at the point stay ignored. The count of marks is taken again |
| Look of slice 2 (2026-12-27, "approved") | Turned marks on plaster, stone, framed and wall faces at Chip and Crack, `slice2/look/look-sheet.png` in the evidence folder |
| Seed 11 (2026-12-27) | Run once: repeatability is shown on seeds 5 and 7 |
| Story 048 | Its AC-5 ("damage marks can be seen on all three styles") moves to this story, so 048 can close without it (048 records the move, 2026-12-23; confirmed 2026-12-24). AC-3 and AC-8 cover all three styles |

## The rule

These definitions are fixed before any code changes and do not move during the story (fact 7). A change to any of them needs the owner's
approval and a new count of faces tested.

- **Block:** a wall or house block at a grid point and level, as `HealthDamageView` marks it today.
- **Face of a block:** where a horizontal ray from inside the block, at the mark's height, first leaves the block's own solid for air. Hits
  within 0.02 shortest edges of the grid point are ignored (fact 2), unless the face there has open air in front (owner, 2026-12-27). The ray starts at the grid point, not at the quarter outline (fact 3),
  and only the triangles drawn for this block count (fact 5).
- **Free face:** a face with no castle geometry within 0.10 shortest edges in front of it, along its normal. Geometry the face itself stands proud with by less than `patch_stand_out` (a lip the patch front covers, such as a groove 0.006 deep) does not count (owner decision 2026-12-24).
- **Which face:** the attacked face is the free face hit by the ray toward the attacker (the side `GuessedSide` and `FaceOf` pick today).
  A chip's second patch is the free face hit by the opposite ray. A crack's four patches come from rays at that direction and every 90°
  after it. Two rays landing within one
  patch width on the same face give one patch.
- **Normal:** the face's horizontal normal at the hit, read from the hit triangle, not the ray direction.
- **Fit along the face** (owner decision 2026-12-24, "Yes, fit and skip"): the patch, with its rim on a crack, slides along its face from the hit,
  in steps of 0.02 shortest edges up to 0.5 each way, to the nearest spot where all of it sits on the face and the face is free. "Sits on the face":
  over a 9 by 9 grid of the patch (owner, 2026-12-28: the code has used 9 by 9 since slice 2; it was 5 by 3), the surface behind lies no more than `patch_stand_out` in front of the face and no more than 0.03 behind it (so
  corners it would hang past, and frames standing out farther than the patch, fail it). The patch centre stays over the block's own triangles. A side
  where no spot fits gets no mark and is logged as "no room" (or "not free" when the face is not free where the ray hit it). Patch size does not change, except a crack's on a house, which shrinks to fit (owner, 2026-12-27).

## Scope

- **In:** Placement and turn of the Kiln Core patches, crack rims and crack shards on wall and house blocks, at the Chip and Crack tiers,
  on authored walls and houses (all three house styles) and on the dual-mesh fallback with authored walls off. The face finder, the checks,
  and one new setting in `SiegeLookData.json`.
- **Out:**
  - Towers and gates: they have their own plans (`TowerDamagePlan`, `GatewayPatches`, story 045 and 046) and must not change
  - The keep: story 049 moves its patches with its new pieces, and may reuse this story's face finder
  - Breach scars, rubble chunks, aprons and roof holes
  - Stairs and columns: unchanged, listed in the log
  - Any rule change: health, damage tiers, which side is attacked, enemy paths and access
  - New mark shapes, sizes or colours

## Approach

Each slice leaves the game working.

1. **Face finder and oracle, no visual change.** Write the face finder and the oracle, and run the oracle on today's placement. It must
   fail on real boards, with numbers close to fact 1. That is the first proof that it sees the problem.
2. **Placement.** `DrawPatch` and `DrawShards` take a face (point, normal) instead of an axis. Each box turns to the normal; its front sits
   at `patch_stand_out` past the face and the rest is buried behind it. Shards stand on the top of the attacked face, their foot buried in
   the block. **Look gate:** the owner approves turned marks on plaster, stone, a framed face and a wall, at both tiers.
3. **Checks and evidence.**

Work to do:

1. **The face finder** is one small class beside `HealthDamageView`, with no `MonoBehaviour`, so the checks can call it on a castle
   without the siege running. It reads the triangles drawn for one block; if `DualCastleView` merges blocks into one mesh, keep a per-block
   triangle range rather than probe the merged mesh.
2. **The oracle does not call the face finder.** It reads only the drawn mark boxes and the castle meshes with marks removed. For each
   patch it casts a 9 by 9 grid of rays from outside, well in front of the patch front and inward along the patch's own normal:
   - **Shows:** the ray hits the patch before any castle geometry on at least 90% of samples (at least 75% on framed faces, where beams may
     cross it).
   - **Sits on the face:** the patch front stands past the stone under the patch (the median surface over it) by `patch_stand_out` ± 0.01. No
     sample shows the patch floating more than 0.06 off the surface. (Changed 2026-12-26 and 2026-12-27, owner: the surface beside the patch is
     no longer tested.)
   - **Buried back:** a ray from the opposite side never reaches the patch's back before the castle (the back does not come out of a thin wall). A
     back also passes when the ray to its own face and the one farther in both show solid stone (owner, 2026-12-27).
   - **Rims:** the rim border shows on at least half its samples, and its front is between the face and the patch front.
   - **Shards:** each shard's foot is inside the block, and no shard pokes through a roof or a neighbour.
3. **A fixed count.** The checks run on the regular and warped fixtures and on generated boards of seeds 5, 7 and 11. On each board, every
   wall and house block above ground, at Chip and Crack, attacked from 8 directions 45° apart. The log gives, per board, the marks
   expected, drawn, skipped for no free face, and skipped at the board edge. The count of marks tested is the same on every run; a change is
   reported to the owner with its reason, never accepted silently.
4. **Board edge.** A point with no cell outward gets no mark on that side (fact 6), unless the block's own face is really there and free.
5. **Planted faults.** Each check is proven once against a fault planted in a copy of the placement, and the log keeps the result:
   - the old axis placement at 0.42 (must fail on real boards and pass on regular fixtures, as in fact 1)
   - stand-out 0, and stand-out −0.02
   - a ray that skips the first exit and lands on the next block (fact 5)
   - a ray started at the quarter outline (fact 3)
   - a patch turned 30° off the normal (fact 4)
   - a patch drawn at a board-edge point with no face
   - one block type dropped from the selection (the fixed count must catch it)
6. **Towers and gates unchanged.** Their plans and meshes match the story 048 commit, part for part, on the same samples.

## Acceptance Criteria

- [x] AC-1 **Rule frozen:** the definitions of "The rule" are written in the code's doc comments as they are here. The log prints the count
  of marks tested per board, and it is the same on two runs.
  **Met 2026-12-28:**
  - `BlockFaceFinder`'s class comment quotes "The rule" word for word.
  - The check found one difference. The code has sampled "sits on the face" on a 9 by 9 grid since slice 2, where the rule said 5 by 3.
    The owner approved 9 by 9 ("Approve 9 by 9"), and the rule now says so. Every result was already made with 9 by 9, so nothing was rerun.
  - Two fixture runs tested the same 8,533 patches.
- [x] AC-2 **Oracle sees the old fault:** on today's placement the oracle's **Shows** check, on attacks **along the axes** only, fails on
  seeds 5, 7 and 11 and passes on the regular fixture. (Owner decision 2026-12-23: the old placement cannot pass the full oracle even on a
  regular fixture, because 45° attacks snap to an axis and its front stands about 0.04 past the face, outside `patch_stand_out` ± 0.01.
  The full oracle, all 8 directions and every check, stays the bar for AC-3.) **Met 2026-12-23 (owner):** seeds 5, 7 and 11 fail on 84–88%
  of axis patches; five regular fixtures pass; the 146 failures on the other eight are listed per block with their cause in
  `production/qa/evidence/story-050-damage-marks-on-faces/` (window and door frames over the patch, battered bases, one face 45° off the
  axes, and stairs 0.18 in front, before the ray start moved).
- **Oracle ray start (owner decision 2026-12-23):** the oracle's rays start at the free-face clearance, 0.10 shortest edges in front of the
  face (they started 0.30 in front of the patch front). Geometry farther out than a free face guarantees, such as stairs 0.18 away, is left
  to the camera angle. Window and door frames 0.00–0.05 in front still hide a patch: slice 2 moves such marks along the face.
  **Rerun 2026-12-24:** seeds 5, 7 and 11 fail 83.8%, 85.7% and 83.6% of axis patches; regular fixtures 132 of 2,274 (was 146): 90 under
  frames, 12 under batters, 6 at style-tower point 81, and 24 at point 37 where the stairs at 48 reach inside the 0.10 clearance at the
  patch. The finder calls that face free because it tests the clearance with one ray from the face centre: slice 2 tests it over the patch.
- [x] AC-3 **Marks show:** with the new placement, every mark tested passes every oracle check, on fixtures and on seeds 5, 7 and 11, for
  walls and all three house styles, at Chip and Crack. Zero failures. **Met 2026-12-28** (slice 3 reruns, same counts as slice 2):
  0 failures in 8,533 fixture patches (two runs, same count), and 8,226, 9,689 and 7,812 on seeds 5, 7 and 11.
- [x] AC-4 **Turned to the face:** on faces 30–45° off the axes, the patch front is parallel to the face within 3°. **Met 2026-12-28:**
  0 fail in the runs above. A patch planted 30° off the face is caught every time.
- [x] AC-5 **Skipped marks:** every skipped side is listed with its reason. No mark is drawn at a board-edge point without a face.
  **Met 2026-12-28:**
  - Skips are counted per reason.
  - A block with no mark at a tier is listed with its open upright area and its skip reasons.
  - A patch planted at a board-edge side is caught 44, 36 and 8 times on the seeds.
  - Seed 11's 29 plaster blocks have no upright face at the mark height (inner blocks).
  - Framed blocks with open faces but every side "not free" were the open question from slice 2. The owner settled it at the look check
    (AC-8, "Acceptable"): they keep the rule.
- [x] AC-6 **Live updates:** marks equal those of a full redraw after a hit, a tier change, a restore, load, the cutaway moving and
  Build returning. **Met 2026-12-28** (`WallSeamValidation.RunDamageLiveOnly`, `slice3/live-final.log`): 0 differences on three boards
  after each of these steps, and after a block built beside a marked one and a wave starting; a planted stale mark is caught 3 of 3. It
  took two fixes to `HealthDamageView`, both approved by the owner. When the cutaway moves, the marks whose faces moved ("Re-check faces")
  and whose roof rise changed ("Re-check roof too") are redrawn.
  **Since AC-9 (owner "Spread over frames", then "Background thread", 2026-12-28):** in the game the face searches run on worker threads, so a new or
  moved mark appears a few frames after its event, its old drawing shown until then. The check now runs the live view as in the game and compares
  once it has caught up: 0 differences after every step on the final code (`slice3/perf/cap-live.log`, at most 85 frames to catch up), the planted
  stale mark caught 3 of 3, and 818 searches made on worker threads with none failed.
- [x] AC-7 **Regression:**
  - Tower and gate damage match the commit of story 048 (or the last commit before this story), part for part.
  - With authored walls off, marks on the dual mesh also pass AC-3.
  - The house validator (`WallSeamValidation.RunHousesOnly`), the full `WallSeamValidation.Run` and `AccessValidation` pass.
  - Each new check is proven once against its planted fault (Approach, item 5).
  - **Met 2026-12-28** (evidence README, "Slice 3"):
    - Tower and gate dumps from before and after this story are the same line for line: 82 boards and 39,352 parts. The planted
      0.0005 shift is found.
    - With authored walls off: 0 failures on the fixtures and on seeds 5, 7 and 11.
    - Access (83 checks), houses (344) and full (2,425) pass.
    - Every planted fault is caught.
    - All three pass again after the roof fix (houses 344, full 2,425).
- [x] AC-8 **Feel:** the owner approves turned marks at the look gate. From the default camera distance, a chip and a crack can be told apart
  on plaster, stone, framing and wall.
  **Met 2026-12-28: owner "Approved"** the look check on the AC-10 pictures. At the same check, framed blocks whose every side is
  "not free" were accepted ("Acceptable"): they keep the rule.
- [x] AC-9 **Performance:** measured on this PC before and after (older timings came from a faster machine), on the scene of story 047's
  AC-12 during a wave. Record the time to draw one mark, the worst frame of the wave, and draw calls. If the worst frame grows by more than
  1.25 times, or draw calls rise by more than 5, stop and tell the owner.
  **Met 2026-12-28** (evidence README, "AC-9 performance"; files in `slice3/perf/`), after three speed rounds, each approved by the owner when the
  figures crossed the line:
  - **As committed:** the worst frame in Build was about 1,400 ms against 30 ms. The owner chose "Profile and speed up".
  - **Approved fixes:** a faster face finder ("Yes, make the fix") and a fingerprint that skips re-checks whose inputs did not change ("Yes, make it").
  - **Then:** "Spread over frames" (`face_search_budget_ms`, 4 ms), then "Background thread": each search runs on a worker on copies of what it reads.
  - **Final, old against new:**
    - Worst frame in Build, where the marks are drawn: 28.3 / 28.6 / 29.7 ms against 31.6 / 35.0 / 35.7 ms (1.12–1.22 times).
    - Worst frame in Test: 13.3–14.9 ms against 14.0–15.9 ms.
    - Draw calls do not rise: shown renderers 598 → 389 (chip) and 2,018 → 939 (crack), materials 1 and 2 on both sides.
    - Draw one mark, measured with its search on the main thread: chip 0.36 → 7.6 ms, crack 0.70 → 18.3 ms. In the game that search runs on a worker.
  - Oracle, live, access, houses and full give the same results after each fix.
  - The owner's Unity Hub ran during the measures. The final new build also holds story 085.
- [x] AC-10 **Evidence:** screenshots from the siege scene, kept in `production/qa/evidence/story-050-damage-marks-on-faces/`:
  - close-ups at Chip and at Crack on: plaster, a stone base storey, a framed face, and a wall
  - the same views with the old placement, for comparison
  - a mark on a face 30–45° off the axes, close up
  - a damaged castle on a seed 5, 7 or 11 board, near and from far
  - crack rims during Test, and in Lose
  - marks with authored walls off
  - with the logs: the oracle on fixtures and seeds, the planted faults, the house validator, `WallSeamValidation.Run`,
    `AccessValidation` and the performance figures
  - **Met 2026-12-28** (the performance figures: AC-9 above, evidence README "AC-9 performance"): pictures in `slice3/look/` (evidence README, "AC-10 pictures"),
    the old placement from a build with story 050 reverted. In Lose the rims are off: Lose ends the wave, and rims show in Test only.

## Risks

- **Tuning instead of fixing:** the failed attempt moved numbers and narrowed the test set. If the oracle fails, fix the face finder; do not
  change a definition or a threshold without the owner.
- **Turned boxes look wrong:** on a jagged board, marks at many angles may look busy. Show it at the look gate on a real board, not a fixture.
- **Beams:** on framed faces a beam may cross a patch. The 0.025 stand-out clears 0.02 beams; if a patch still hides, move it along the face
  between beams before raising the stand-out.
- **Thin walls:** a 0.22 deep patch may come out of the other side of a thin wall piece. The buried-back check catches it; shorten the depth to
  what the wall allows rather than move the front.
- **Cost:** one ray per side per mark when a tier changes. Many marks at once during a heavy wave may cause a spike; AC-9 measures it.
  It did (about 1.4 s in Build); since AC-9 the searches run on worker threads within a per-frame budget.
- **Story 049 collision:** 049 also changes `HealthDamageView` for the keep. Run them one after the other, never side by side.

## Dependencies

- Depends on: 048 (closed and committed first: house styles and the baseline of AC-7). See the open decision on 048's AC-5.
- Unlocks: story 049 can place keep marks with this face finder; damage pieces in the materials pass.

## Files

Written so far (slice 1):

- `Assets/Scripts/Siege/BlockFaceFinder.cs`
- `Assets/Scripts/DualGrid/Editor/WallSeamValidation.DamageFace.cs`
- `Assets/Scripts/DualGrid/DualCastleView.cs`
- `Assets/Scripts/Siege/SiegeLookSettings.cs`
- `Assets/Data/Siege/SiegeLookData.json`
- `Assets/Data/Siege/SiegeLookData.md`

Slice 2 (commit aa8a775): placement on the faces in `Assets/Scripts/Siege/HealthDamageView.cs`, with the oracle and its fixtures.

Slice 3 (checks and evidence):

- `Assets/Scripts/Siege/HealthDamageView.cs` (the cutaway asks for one `LateUpdate`; `RoofMoved`)
- `Assets/Scripts/DualGrid/Editor/WallSeamValidation.DamageFace.cs` (diagnostics removed; missing-mark report, `-oracleWalls off`, planted faults)
- `Assets/Scripts/DualGrid/Editor/WallSeamValidation.DamageLive.cs` (new: AC-6 live check, AC-7 tower and gate dump)
- `Assets/Scripts/DualGrid/Editor/WallSeamValidation.HouseFraming.cs` (sunk marks planted by moving the drawn marks)
- `Assets/Scripts/Building/Editor/AccessValidation.cs` (`EnemyPathfinder.KindOf` called directly)
- `production/qa/evidence/story-050-damage-marks-on-faces/`

AC-10: `Assets/Scripts/Siege/HouseRoofDemoStage.cs` (stagings `ac11-damage-test` and `ac11-damage-lose`, `[house-damage-patch]` log).

AC-9 (performance, three speed rounds approved by the owner):

- `Assets/Scripts/Siege/BlockFaceFinder.cs` (flat bins; a bin or triangle the ray's segment misses is skipped; a finder can be kept for many searches)
- `Assets/Scripts/Siege/HealthDamageView.cs` (inputs fingerprint; per-frame budget; searches on worker threads, `FaceSearch`)
- `Assets/Scripts/DualGrid/DualCastleView.cs` and `Assets/Scripts/Building/BlockPlacementController.cs` (`CollectCastleMeshes`, `AppendTriangles`)
- `Assets/Scripts/Siege/SiegeLookSettings.cs`, `Assets/Data/Siege/SiegeLookData.json`, `Assets/Data/Siege/SiegeLookData.md` (`face_search_budget_ms`)
- `Assets/Scripts/DualGrid/Editor/WallSeamValidation.DamagePerformance.cs` (new: the AC-9 harness and the face search profile)
- `Assets/Scripts/DualGrid/Editor/WallSeamValidation.DamageEvents.cs` and `WallSeamValidation.DamageLive.cs` (the live check runs the view as in the game)

Launch the game, Unity and Blender only through `tools/run-hidden.ps1` (`CLAUDE.md`, "Never interrupt the user's screen").

## Test Evidence

*Governed by `qa.level`: at `qa.level: minimal` tests are waived, but the screenshots are not.*

**Story Type**: Visual/Feel
**Required evidence**: oracle and validator logs, planted-fault results, performance figures, retained screenshots and owner sign-off in
`production/qa/evidence/story-050-damage-marks-on-faces/`

**Status**: [x] Created 2026-12-28. Everything is in `production/qa/evidence/story-050-damage-marks-on-faces/` (README):
- oracle, validator and planted-fault logs (kept on disk; `*.log` is gitignored)
- performance figures (`slice3/perf/*.csv`)
- screenshots (`slice3/look/`)
- the owner's look sign-off (AC-8)
