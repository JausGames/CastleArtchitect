# Story 050 slice 1: face finder and oracle, old placement (no visual change)

Run with `bash run-oracle.sh fixtures seed5 seed7 seed11` (one Unity call per board through tools/run-hidden.ps1; seeds twice, A and B).

- `compile.log`, `compile.exit`: the compile check (`commands.smoke`, with the editor path of this PC). Exit 0, no `error CS`.
- `oracle-fixtures.log`: the oracle on the regular and warped fixtures on today's placement, two runs in one call (count compared).
- `oracle-seed5-old-placement-A.log` / `-B.log` (and seed7, seed11): the oracle on a generated board, two separate calls; the `COUNT` lines of A and B must be equal.
- `*.progress`: time per 20 blocks (draw, finder and oracle seconds).
- `*-unity.log`: the Unity editor log of each call. Its "Destroy may not be called from edit mode" lines come from the existing `DualCastleView.OnDestroy` when the editor check releases a view (`WallSeamValidation.Release`), not from this story.
- `*.axis`: one line per patch on an axis attack that fails Shows, with what hides it ("hidden by [...]": the ray start inside a mesh, or the mesh hit before the patch and how far in front of the face).
- `*.disagree`: faces where the finder (the block's own triangles) and the oracle's rays (the whole castle) disagree.
- `before-ac2/`, `before-stairs/`, `before-raystart/`: the logs of the earlier runs, kept for comparison.

## Results, 2026-12-24 (rays start 0.10 in front of the face, the free-face clearance)

AC-2, the Shows check on axis attacks only, on today's placement:

| Board | Axis patches | Fail Shows | Verdict |
|---|---|---|---|
| seed 5 | 3,986 | 3,340 (83.8%) | FAIL, as AC-2 requires |
| seed 7 | 5,010 | 4,294 (85.7%) | FAIL, as AC-2 requires |
| seed 11 | 4,306 | 3,598 (83.6%) | FAIL, as AC-2 requires |
| regular fixtures | 2,274 | 132 (5.8%) | straight, step, keepbeside, towerhouse and mixed pass; the other eight fail on the blocks below |
| warped fixtures | 2,064 | 1,394 (67.5%) | FAIL |

Seed counts: A and B identical for seeds 5, 7 and 11. Fixtures: "COUNT OF MARKS TESTED IDENTICAL ACROSS 2 RUNS". Every exit code 0, no `error CS`.

The 132 regular-fixture failures (146 with the old ray start; the move cleared 14 stair cases at T, ring and ring2):

- 90 under window and door frames, 0.00–0.05 in front of the face: plain-house 48, 59, 61, 71; style-beside 48, 49, 59, 71; style-onwalls 59; style-tower 48, 49, 60.
- 24 at point 37 next to the stairs at 48 (L, T, ring, ring2): the ray start lies inside the stairs, so the stairs reach within 0.10 of the face where the patch sits. The finder still calls that face free because its free check casts one ray from the face centre only. Slice 2 should test the clearance over the patch area.
- 12 under the battered bases at style-beside 51, 62, 73.
- 6 at style-tower point 81, whose face lies inside neighbouring cells and the batter.

## Engine check (unity-specialist, read only) — fixes for slice 2

Nothing breaks a criterion today. Before the finder places marks:

- `BlockFaceFinder.IsFree` reuses `_hits` while `Find` loops over it: give it its own `_freeHits` list. Test the clearance over the patch area, not one ray from the face centre.
- The finder works in the view's local space: place marks through `view.transform.TransformPoint`, and have the oracle assert the view transform is identity.
- `DualCastleView.CollectBlockTriangles` / `CollectCastleTriangles` allocate a new list per call: reuse fields. Guard `Array.IndexOf` returning -1. Note the bucket-order dependence in a comment.
- `patch_stand_out` has no range check in `SiegeLookSettings`.
- `RunDamageFaceOnly` needs `-quit` on its command line (run-oracle.sh passes it).

## Slice 2: placement on the faces, generated boards (in progress)

Run with `SUB=slice2 TAG=final bash run-oracle.sh seed5 seed7 seed11`; logs `slice2/oracle-seed*-final-A.log` and `-B.log`. Repeatability shown on seeds 5 and 7; seed 11 run once (owner, 2026-12-27). A and B are the same on both seeds, line for line apart from the time stamp.

`main` moved between the runs, with story 050's own files unchanged from start to end:

| Run | Started | `main` at the start |
|---|---|---|
| seed 5 A | 2026-12-26 23:59 | 73c88c5 |
| seed 5 B | 2026-12-27 00:30 | 7b6a69d |
| seed 7 A | 2026-12-27 17:40 | 25d1ac5 |
| seed 7 B | 2026-12-27 18:22 | bbd9353 |
| seed 11 A | 2026-12-27 19:02 | bbd9353 |

| Board | Patches | Fail Shows | Fail stand-out | Rims fail | Shard pokes | Back comes out | Fail "surface beside the patch" |
|---|---|---|---|---|---|---|---|
| seed 5 | 7,040 | 0 | 0 | 0 | 0 | 0 | 7,036 (99.9%) |
| seed 7 | 8,410 | 4 | 0 | 0 | 0 | 0 | 8,402 (99.9%) |
| seed 11 | 7,410 | 0 | 0 | 0 | 0 | 16 | 7,402 (99.9%) |

- The 4 Shows failures on seed 7 are one place: point 800, levels 0 and 1, chip, attacks from 90 and 270 degrees. 72 of 81 rays show (89%) and 9, one edge column, start inside cell q432. The patch is fitted 0.160 shortest edges wide but drawn 0.191 wide, because nothing is drawn thinner than 0.05 (`CastleVisualStyle.MinFeature`) and this cell's shortest edge is about 0.26. Fixed after these runs: the fit uses the drawn size. Rechecked with `-oraclePoints` (point 800 and a spread of others, 538 patches, `slice2/fitmin-seed7-points.log`): 0 fail Shows. No full board has run with this fix yet.
- The 16 "back comes out" on seed 11 are one stone house block, point 48 level 0 (`slice2/fitmin-seed11-point48.log.fails`, BACKRAY lines). They look like a false alarm of the oracle: from the back of the patch to its own face the ray meets nothing until it leaves the face 0.192 on, and the rays straight up, down and farther in leave a solid first too. Only the two slanted upward rays first meet a side facing down inside the house mesh, which the test reads as open air. **Owner, 2026-12-27: "correct".** The test now also accepts a back when the ray to its own face and the one farther in both show solid stone.
- **Owner, 2026-12-27: "drop"** the "surface beside the patch" rule; the stand-out check, measured from the stone under each patch, stays as the measure. The logs named above still have the old rule. What it measured: On the 538 seed 7 wall patches above, of 38,736 samples beside a patch 63% are within 0.01 of the face, 14% lie 0.01 to 0.025 behind it (the depth of the course grooves), 12% meet nothing within 0.5, 7% lie farther behind and 4% stand in front. One sample off fails the patch, so all 538 fail.

### Look gate, first try 2026-12-27: not ready, cracks are missing on plaster and framed faces

Pictures in `slice2/look/first-try/` (`look-sheet.png` beside story 048's). Launched with `--mode sandbox` (Siege mode puts the reward screen over the castle), `--house-roof-demo walls-ac11-damage` or `walls-ac11-damage-chip`, story 048's cameras (framed: point 8, camera 305,16,2.6), and `--run-save-file` / `--best-score-file` pointed away from the player's own files: without them a staged launch in Siege mode writes the player's run save.

- Chips show on plaster, stone and framed faces; the wall chip's patches are not on the side photographed. Cracks show on stone and wall faces only: plaster and framed faces have none on the sides photographed, so the worse damage shows less than the lighter one. Story 048 had crack patches on plaster. Likely cause, as on seed 7 below: with its rim a crack patch is 0.28 shortest edges wide and over 0.6 of a block tall, and does not fit between beams, doors and windows. **Owner, 2026-12-27: "Shrink to fit"** for cracks on houses, never below chip size, keeping a rim.
- The oracle does not report this: a side with no mark is counted as skipped, not as a failure, so "0 fail Shows" covers only the patches drawn. On seeds 5, 7 and 11 no plaster block (36, 12 and 29) has a single patch.
- Seed 7, house blocks only (`slice2/houses-seed7.log`, new "sides" counts by style): plaster 0 patches at both tiers, every side "no face" or board edge. The 3 plaster blocks with an outer wall of their own have it exactly at the grid point (distance 0.000), and the rule ignores hits within 0.02 of the point (fact 2). **Owner, 2026-12-27: such a wall counts "if open in front".**
- Same run, framed cracks: 0 patches of 960 sides, 184 of them "not free" (a face is there, but the crack patch does not fit clear of beams and windows). Framed chips: 72 patches.

### After the owner's four decisions, 2026-12-27: house blocks of seed 7

`slice2/near-seed7-houses.log` (`-oracleBoards seed7 -oraclePoints houses`, exit 0), against `slice2/houses-seed7.log` before. PASS: 462 patches, 0 failures in every check. This run covers house blocks only, not walls and not the other boards.

| Sides drawn | Before | After | Of these, on a wall through the grid point |
|---|---|---|---|
| Plaster chip | 0 | 26 | 26 |
| Plaster crack | 0 | 40 | 40 |
| Framed chip | 72 | 78 | 6 |
| Framed crack | 0 | 72 | 0 |
| Stone chip | 46 | 94 | 48 |
| Stone crack | 84 | 152 | 64 |

- Shrink to fit: framed cracks were drawn at step 1 (68) and step 4, chip size with the thin rim (4). Plaster cracks all fit at full size; 4 of 152 stone cracks shrank one step.
- Still without a mark: 160 framed crack sides and 25 framed chip sides are "not free", 13 framed chip sides have "no room".
- Planted fault for the corrected back test: 420 backs moved into the open, 420 caught. On seed 11 point 48 (`slice2/decided-seed11-point48.log`): 18 patches, 0 failures (16 false ones before), 18 of 18 planted backs caught.
- Finder time on these blocks went from 86 s to 202 s, because a crack may try up to five sizes. For AC-9.

### Look gate, second to fourth try, 2026-12-27: ready for the owner

Same launch as the first try; the wall is photographed from camera 330,22,2.2 for both tiers (`chip-wall`, `crack-wall-side`), because its chip is not on the side of 60,22,2.2. Taken in the Review phase, where the crack rim is not drawn: it shows only during an attack.

- Second try (`slice2/look/second-try/`): cracks on plaster, stone and wall, still none on the framed house, although its chips fit the same panels. The shrinking crack was also moved up toward the chip's place, and with its rim it then ran into the beam above. It now stays centred in the panel.
- Third try (`slice2/look/third-try/`): cracks on the framed house, but two crack patches sat on window panes, inside the frames. The panes were not among the triangles the finder gets. They are now, and a patch over one is never free: it slides onto the wall or is skipped. The oracle has its own check for it ("patch over a window pane", read from the pane mesh) with a planted fault.
- Fourth try (`slice2/look/`, sheet `look-sheet.png`): a chip and a taller crack on plaster, stone, framed and wall faces, no patch on a window. **Owner, 2026-12-27: "approved".**

Seed 7's house blocks on the version of the fourth try (`slice2/window-seed7-houses.log`, exit 0): PASS, 550 patches, 0 failures. Framed cracks went from 72 to 160 sides (144 at the first step down, 16 at chip size with the thin rim), and "not free" framed crack sides from 160 to 68. Plaster and stone counts did not change. Planted faults: 492 of 492 backs in the open and 104 of 104 patches on windows caught. Finder time 222 s (86 s before the owner's decisions). Walls, the fixtures and the full boards: next section.

### Final runs of slice 2, 2026-12-27 to 28: all pass

The approved version on every board (`slice2/final-*.log`, all exit 0, no compile errors). The four story 050 files are the same in every run (md5 72bad579).

| Run | Patches | Failures | Planted backs in the open, caught | Planted patches on windows, caught | Finder time |
|---|---|---|---|---|---|
| fixtures, 25 boards | 8,533 | 0 | 6,045 of 6,045 | 712 of 712 | not totalled |
| seed 5, runs A and B | 8,226 | 0 | 7,764 of 7,764 | 88 of 88 | 737 s, 738 s |
| seed 7, runs A and B | 9,689 | 0 | 9,141 of 9,141 | 104 of 104 | 922 s, 931 s |
| seed 11, one run (owner's choice) | 7,812 | 0 | 7,216 of 7,216 | 40 of 40 | 677 s |

- A and B of seeds 5 and 7 are identical apart from the start time in the first line, detail files included.
- Other sessions committed to main during the runs, so they did not all compile the same code around story 050. Main at the end of each run: fixtures and seed 5 A 4d9da14, seed 7 A b59e31b, seed 11 A, seed 5 B and seed 7 B f06eacf. The results of A and B are the same all the same.
- **Not covered by "0 failures": sides with no mark.** They are counted, not failed. Plaster has marks on seed 5 (42 chip and 72 crack sides, 36 blocks) and seed 7 (26 and 40, 12 blocks), but on seed 11 its 29 plaster blocks still have none: every side is "no face". Most likely right: all 29 look like inner blocks of a house. Each draws only 8 to 20 triangles, and no wall is nearer than 0.54 shortest edges in any of the 8 directions, while a plaster block with a wall of its own has it at the grid point (SIDES lines in `slice2/final-seed11-A.log.fails`). Not proven: the log does not say which way those 8 to 20 triangles face, so the oracle still has to count upright ones. Three blocks do have a wall at the grid point and still show no mark at either tier: seed 5 plaster 1200 level 0 and framed 311 level 2, and seed 7 framed 634 level 2 (framed 305 level 2 shows a crack but no chip). Framed sides with a face but no fit, "not free": 44 cracks on seed 5, 68 on seed 7, 24 on seed 11.

## Slice 3: checks and evidence, 2026-12-28

Logs in `slice3/`. Every run went through `tools/run-hidden.ps1` on `main` 23a9674, with the slice 3 changes uncommitted. All exited 0 with no compile errors. Unity logs over 20 MB were cut down to their errors and their last 300 lines.

### Checking-tool faults from the slice 2 regressions: fixed

- `AccessValidation.cs` looked up `EnemyPathfinder.KindOf` as a non-public method. Story 074 made it public, so the lookup found nothing and the run crashed. It now calls the method directly.
- `WallSeamValidation.HouseFraming.cs` planted its sunk marks as a stand-out of -0.15. Slice 2's finder refuses such a face, so no mark was drawn and there was nothing to catch. The check now draws the marks, then moves each patch and rim inward by its own depth. A new check makes sure there were marks to move: 9 patches and rims, buried 2, unseen 6, caught.

### Regressions

| Validator | First run | Final code |
|---|---|---|
| `AccessValidation.Run` | `slice3/access.log`: PASS, 83 checks | does not use the damage view |
| `WallSeamValidation.RunHousesOnly` | `slice3/houses.log`: PASS, 344 checks | `slice3/houses-final.log`: PASS, 344 checks |
| `WallSeamValidation.Run` | `slice3/full.log`: PASS, 2,425 checks | `slice3/full-final.log`: PASS, 2,425 checks |

The first full run started after the cutaway fix below. The first house run started 13 s before it, so it may not have compiled it. Both reran after the roof fix.

### AC-6 live updates: `WallSeamValidation.RunDamageLiveOnly` (new, `WallSeamValidation.DamageLive.cs`)

The check binds the game's own live damage view to the siege's events (the `LiveSiege` rig of story 045). After each step it compares every block's live mark with a fresh view's full redraw. It runs on style-beside-regular, style-beside-warped and plain-house-regular.

- Two marks are equal when both are shown or both hidden, and when they match part for part: same name, mesh size and world matrix, within 1e-4.
- Where marks differ, the live view is made to redraw every mark and they are compared again. If they are then equal, the view missed the event.
- The redraw uses the side the live mark was drawn from, because a mark keeps its side until the block is hit again.

What the runs found:

- **First runs** (`slice3/live-first-try.log`, `live-diag.log`, `live.log`): equal after a hit, a tier change, a restore and a load.
  - The cutaway moving: 90 of 760 shown marks differed, and 0 after the forced redraw. When the cut moves, the castle view rebuilds the cut level and the level under it, but `HealthDamageView.OnCutawayChanged` only showed or hid marks.
  - "Build returning": 109 marks differed, but the fault was in the check. Those compares ran after a new wave started. A new wave forgets the attack sides, so the redraw guessed a side where the live mark rightly kept its own. Each step is now compared and counted on its own.
- **Owner, 2026-12-28: "Re-check faces".** `OnCutawayChanged` now asks for one `LateUpdate`, which redraws every mark whose faces moved, as a built block already does. That left 3 differences (`live-fixed2.log`): roof holes (story 022) on top house blocks of the warped board, because the roof rise changes with the cut.
- **Owner: "Re-check roof too".** `LateUpdate` now also redraws a mark whose roof rise changed (`RoofMoved`, the same test `OnCastleChanged` already made).
- **Final run (`slice3/live-final.log`): PASS.**
  - 0 differences after a hit, a tier change, a restore, a load, Build returning, a block built beside a marked one and a wave starting (138 block comparisons each), and after the cutaway moving (760).
  - Planted stale mark, caught 3 of 3: a block built beside a marked ground block, compared before the view's next frame.

### AC-7 tower and gate against the code before this story

`RunTowerGateDamageDump` ran twice: once on `main` and once in a temporary worktree at aa8a775 with story 050's three commits reverted (aa8a775, 4730cd8, 7b3ae2b). Logs: `slice3/tower-gate-after.log` and `tower-gate-before.log`.

- Covered: towers, gates of 10 kinds, narrow towers, stacked towers and gatehouses, and styled towers on both warps, at chip and crack from 8 sides. In all, 82 boards, 4,992 marks and 39,352 parts.
- **The two dumps are the same line for line**, apart from the time stamp.
- Planted fault: the first tower part moved 0.0005 in x (the `.planted` files), found as exactly one differing line.
- The worktree was then unregistered from git. Its folder `.claude/worktrees/story-050-before` could not be deleted ("Filename too long" in the copied Library) and is left for the owner to delete.

### Oracle, authored walls on and off, with the new planted faults

`RunDamageFaceOnly`, with the temporary slice 2 diagnostics removed. The fixtures ran twice, and the count of marks tested was identical across the two runs. Each seed ran once. `-oracleWalls off` turns the authored walls off, which leaves the dual-mesh fallback. House blocks are then plain blocks, so the window plants do not apply.

| Run | Log | Patches | Failed | Same count as slice 2 |
|---|---|---|---|---|
| fixtures, 25 boards, 2 runs | `oracle-fixtures.log` | 8,533 | 0 | yes |
| seed 5 | `oracle-seed5.log` | 8,226 | 0 | yes |
| seed 7 | `oracle-seed7.log` | 9,689 | 0 | yes |
| seed 11 | `oracle-seed11.log` | 7,812 | 0 | yes |
| fixtures, walls off | `oracle-fixtures-off.log` | 8,972 | 0 | (new) |
| seed 5, walls off | `oracle-seed5-off.log` | 8,308 | 0 | (new) |
| seed 7, walls off | `oracle-seed7-off.log` | 9,943 | 0 | (new) |
| seed 11, walls off | `oracle-seed11-off.log` | 8,086 | 0 | (new) |

### Planted faults: each check proven once (approach item 5)

Counts are for one run with walls on; walls-off counts are in brackets. None of the planted faults was accepted.

| Planted fault | Check that catches it | Fixtures | Seed 5 | Seed 7 | Seed 11 |
|---|---|---|---|---|---|
| back of the patch in the open | buried back | 6,045 (6,241) | 7,764 (7,912) | 9,141 (9,525) | 7,216 (7,594) |
| patch on a window pane | over a window | 712 | 88 | 104 | 40 |
| stand-out 0 | stand-out | 806 (830) | 700 (707) | 850 (853) | 682 (683) |
| stand-out -0.02 | stand-out | 806 (830) | 700 (707) | 850 (853) | 682 (683) |
| patch turned 30° off the face | AC-4, parallel within 3° | 806 (830) | 700 (707) | 850 (853) | 682 (683) |
| oracle ray that skips the first exit | Shows (the oracle's own face ray) | 806 (830) | 700 (707) | 850 (853) | 682 (683) |
| oracle ray from the quarter outline | Shows | 365 | 273 | 335 | 288 |
| patch at a board-edge side with no face | AC-5, drawn where no face | none on fixtures | 44 (44) | 36 (36) | 8 (8) |

The other planted faults:

- **A block type dropped from the selection**, caught by the fixed count of marks. Tried on towerhouse-regular: dropping plaster, then house, changed the count each time. On the seed runs this plant shows NOT RUN (no fixture board), as expected.
- **Sunk marks, held marks, a floating piece and an unfrozen view**, caught by the house validator's AC-5 checks (`houses.log`).
- **A stale live mark**, caught by the AC-6 check: 3 of 3 (`live-final.log`).
- **A tower part moved 0.0005**, caught by the AC-7 part-for-part comparison: 1 line of 39,352.

Notes on the counts:

- **Quarter outline:** this plant is tried only where the outline of the vertex's quarters lies in front of the face.
  - Where the outline lies at or past the face, it would find the same face, so it is counted apart: fixtures 441, seeds 325, 425 and 360.
  - With walls off, every outline lies at or past the face, so this plant is proven with walls on only.
  - It is not tried on a wall through the grid point: seeds 102, 90 and 34.
- **Backs that land in another solid** are counted, not planted: fixtures 169, seeds 252, 233 and 266.
- **The old axis placement** (0.42 from the grid point) is proven by slice 1's AC-2 runs (owner decision 2026-12-28).

### Blocks with no mark (new report, not a failure)

A block that gets no patch at a tier from any of the 8 sides gets a `NO MARK` line after its board. The line gives the area of the block's own upright triangles at the mark height that have open air in front, in chip patches. Since the last runs it also gives the finder's skip reasons over those sides. Chip asks 2 rays per side, crack 4.

- **Seed 11's 29 plaster blocks: settled.** None has an upright triangle at the mark height: each has 8 to 20 own triangles, all flat. They are inner blocks of a house, and right to show no mark. Of seed 11's 192 block tiers with no mark, 174 have no upright triangle; the other 18 are wall cracks (see below).
- **Seed 5 and 7 blocks named in slice 2** (`slice3/nomark-seed5.log`, `nomark-seed7.log`, run on those points only):

  | Block | Tiers with no mark | Open area, chip / crack (chip patches) | Finder's skip reasons |
  |---|---|---|---|
  | seed 5 plaster 1200, level 0 | both | 7.2 / 14.5 | NoFace and **BoardEdge** on every side: it stands at the board edge |
  | seed 5 framed 311, level 2 | both | 2.4 / 5.1 | NoFace and **NotFree** only |
  | seed 5 framed 1128, levels 2 and 3 | crack only | 12.5 and 8.3 | NoFace 16, NotFree 16 |
  | seed 7 framed 634, level 2 | both | 2.7 / 6.0 | NoFace and NotFree only |
  | seed 7 framed 305, level 2 | chip only | 3.8 | NoFace 6, NotFree 1, **NoRoom** 9 |

- **Fixtures** (`slice3/nomark-fixtures.log`):
  - Ground walls 51, 62 and 73 of style-beside, on both warps: a chip but no crack, with 5 to 7 chip patches open. Crack rays: NoFace 20, NotFree 12. The house beside them reaches in front of the taller crack.
  - Framed blocks on walls of style-onwalls-warped (points 48, 59, 70 and 71, level 2): no mark at either tier, with 5 to 20 chip patches open. Every side is NoFace or NotFree. On the regular board the same blocks have marks.
- **Wall blocks with a chip but no crack:** seed 5 28, seed 7 37, seed 11 18. With walls off: 27, 37 and 17.

All of these follow the rule: a side with no free face is skipped (owner decision 2026-12-24). Whether framed "not free" faces should take a mark was the open question carried over from slice 2; the owner accepted the rule at the look check (next section).

### AC-10 pictures and the AC-8 look check, 2026-12-28

In `slice3/look/`. Every picture was taken by the game's own `--screenshot` (frames after the start, `--after`), through `tools/run-hidden.ps1`. Each launch used `--mode sandbox`, `--hide-hud`, and run save and best score files in the scratchpad. The Review and Attack panels are not hidden by `--hide-hud`; slice 2's approved pictures show them too.

- **New placement:** a preview player built from `main` at eec6755 plus the new capture hooks in `HouseRoofDemoStage.cs` (`build-look-unity.log`).
- **Old placement:** the same player built in a temporary worktree with story 050's four commits reverted (`old-build-unity.log`). The worktree was removed afterwards.
- Stagings and cameras as in slice 2: `--house-roof-demo walls-ac11-damage` (crack) or `walls-ac11-damage-chip`, `--house-roof-focus` and `--house-roof-camera`.

| Picture | Files | Staging |
|---|---|---|
| close-ups, chip and crack: plaster, stone base, framed, wall, overview | `chip-*.png`, `crack-*.png`; old placement `old-chip-*.png`, `old-crack-*.png`; sheets `compare-chip.png`, `compare-crack.png` | focus 0 / 4 / 8 / 5, cameras 125,20,1.8 / 125,10,1.8 / 305,16,2.6 / 330,22,2.2; overview 125,26,4.0 |
| faces 30–45° off the axes | `angle-plaster-30deg.png` (plaster 162 level 1, front 30.2° off), `angle-house-35deg.png` (659 level 1, 34.6° off), old placement `old-angle-*`; sheet `compare-angle.png` | the angles come from the new `[house-damage-patch]` log lines (`angles-crack-player.log`): every patch with its front yaw, angle off the nearest axis and the camera yaw that faces it |
| crack rims during Test | `rims-test-overview.png`, `rims-test-plaster.png`, `rims-test-wall.png` | new staging `walls-ac11-damage-test`: the same damage, the wave left running |
| Lose | `rims-lose.png` | new staging `walls-ac11-damage-lose`: then the keep falls. Lose ends the wave (phase Review), so the rims are off, as the rule says (Test only) |
| authored walls off | `walls-off-overview.png`, `walls-off-wall.png` | `--house-walls-off` |
| damaged castle on seed 5 and 7 boards, far and near | `seed5-far.png`, `seed7-far.png`, `seed5-near.png`, `seed7-near.png`; sheets `extras.png`, `seed-near.png` | `--seed N --lighting-castle --siege-demo late-damage`, near `--lighting-camera 35,30,4.8` |

- On the angled faces the old placement shows no patch: its axis box sinks into the face. The new one shows the patch lying on the face.
- **Owner, 2026-12-28: look "Approved" (AC-8).**
- **Owner, 2026-12-28: framed blocks whose every side is "not free"** (seed 5 311 and 1128, seed 7 634, the framed blocks on walls of the warped style board) **are "Acceptable"**: they keep the rule.

### AC-9 performance, 2026-12-28: met after three speed rounds the owner approved

Everything is in `slice3/perf/`.

**Method (owner: "Yes, measure so").**

- **Old:** `main` with story 050's commits reverted, built in a temporary worktree (`story-050-old-build.log`). The worktree was removed afterwards.
- **New:** `main` as it was at each round.
- **Harness:** `WallSeamValidation.RunDamagePerformance` in the editor, two runs per side. It uses the house ring of story 047 AC-12 (80 wall and 57 house blocks) and reports:
  - the time to draw one mark, at Chip and at Crack, the median of 10 per block;
  - the renderers, materials and triangles of the shown marks.
- **Bench:** the preview player with `--seed 5 --lighting-castle --siege-demo late-damage-test --lighting-bench 8`, three runs per side, alternating.
  - Each state is held 1.5 s, then measured for 8 s.
  - The castle is damaged as soon as it settles, then the wave starts.
  - `max_ms` is the worst frame.
- **Launches:** all through `tools/run-hidden.ps1`, with `--mode sandbox`, and run save and best score files in the scratchpad.
- **The Unity Hub was running** (the owner's, left alone) during every run. It may skew the timings a little, on both sides.
- **In the final round only, the new build also holds story 085 (f174102).** That story adds the boss-wave logic and no damage-mark code.

**Round 1: as committed (eec6755). Over the line, so the owner was told.** Files `harness-*`, `bench-*`.

| | Old | New |
|---|---|---|
| draw one mark, chip (median) | 0.35–0.43 ms | 9.3–10.7 ms |
| draw one mark, crack (median) | 0.67–0.91 ms | 47.6–57.0 ms |
| worst frame in Build (3 runs) | 30.8 / 29.5 / 29.9 ms | 1,488.9 / 1,364.0 / 1,393.1 ms |

Profile (`profile-new.log`): one crack search cost 76–84 ms. Almost all of it was the finder's rays: about 880 rays against about 8,134 castle triangles.

**The owner's decisions, in order.**

1. "Profile and speed up". Then "Yes, make the fix": a faster finder.
   - The castle triangles go into flat bins. A ray skips a bin its segment misses, and a triangle whose box misses the segment.
   - Same maths, same order of hits.
   - One finder search: 76 → 20–23 ms (`profile-fixed.log`, `final-profile.log`).
2. "Yes, make it": a fingerprint of everything a mark's search reads.
   - It covers the block, its side and tier, the ray start, the patch sizes, its own triangles, the window panes, and every nearby castle mesh.
   - On a re-check with the same fingerprint the faces cannot have moved, so the search is skipped.
3. Round 2 (files `r2-*`): worst Build frame 477 / 651 / 493 ms, still over. The owner chose "Spread over frames": face searches stop at `face_search_budget_ms` (4 ms) a frame.
4. Round 3 (files `r3-*`): 65.8 / 147.5 / 82.4 ms, still over.
   - The floor was single slow searches, which the cap cannot split. Median 16 ms, max 126 ms (`profile-slow.log`).
   - The slow ones are house cracks that try all 6 patch sizes, and walls with a side that has no free face.
   - The owner chose "Background thread".
5. Final: in the game, each search runs on a worker thread (at most 4 at once), on copies of what it reads.
   - The main thread gathers the inputs and fingerprint within the budget.
   - When a search is back, the main thread gathers again. It draws the faces only if the fingerprint is unchanged; otherwise it asks again.
   - The old drawing of a mark stays until its new one is ready.
   - The checks and edit mode search on the main thread, as before. So does a build without threads (WebGL), with the per-frame cap.

**Final round (files `r4-*`): met.**

| | Old (3 runs) | New (3 runs) | New / old |
|---|---|---|---|
| worst frame in Build (marks drawn) | 28.3 / 28.6 / 29.7 ms | 31.6 / 35.0 / 35.7 ms | 1.12 / 1.22 / 1.20 |
| worst frame in Test (the wave) | 13.3 / 14.9 / 14.5 ms | 14.0 / 15.9 / 15.9 ms | 1.05 / 1.07 / 1.10 |
| average frame in Build | 5.75 / 5.72 / 5.61 ms | 5.89 / 5.79 / 5.66 ms | |
| draw one mark, chip (harness median, main thread) | 0.36 / 0.37 ms | 7.8 / 7.5 ms | |
| draw one mark, crack (harness median, main thread) | 0.73 / 0.68 ms | 18.3 / 18.3 ms | |
| shown renderers, chip / crack | 598 / 2,018 | 389 / 939 | fewer |
| materials, chip / crack | 1 / 2 | 1 / 2 | same |
| triangles, chip / crack | 16,744 / 56,504 | 10,892 / 23,988 | fewer |

- **Within the line:** the worst frame grows by 1.12–1.22 times, under 1.25, and draw calls do not rise.
- **Other states:**
  - Review, Menu, Win and Lose stay at 13.6–20.6 ms on both sides.
  - Single runs of either side have outliers of this size: the old side had 70.6 ms in Test in round 3 and 39.6 ms in Menu in round 2.
- **Draw-one-mark:** the harness draws one mark with its search on the main thread (the checks' path), so it shows the whole search. In the game that search runs on a worker.

**Results unchanged, checked after each code change.**

- **The faster finder** (`same-*`):
  - The oracle on fixtures and seeds 5, 7 and 11 is line for line the committed `slice3/oracle-*.log`. The only difference is the "finder skipped" detail added after that commit.
  - The disagree files are byte for byte the same.
  - The live check is byte for byte `live-final.log`.
- **With the fingerprint** (`final-*`):
  - The oracle is line for line the faster-finder run.
  - Live, profile, access 83, houses 344 and full 2,425 all pass.
- **With the worker threads** (`cap-*`, overwriting the per-frame cap's run of the same checks, which also passed):
  - The live check runs capped and threaded, as in the game.
  - After each step it waits for the view to catch up, at most 85 frames with a 1 ms pause between frames, then compares.
  - 0 differences after every step. The planted stale mark is caught 3 of 3.
  - 818 searches ran on worker threads and none failed (a new check).
  - Access 83, houses 344 and full 2,425 pass.
- **AC-6 now reads "after the view catches up":** a new or moved mark appears a few frames after its event (the owner accepted this with "Spread over frames").
