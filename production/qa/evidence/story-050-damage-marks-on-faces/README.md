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
