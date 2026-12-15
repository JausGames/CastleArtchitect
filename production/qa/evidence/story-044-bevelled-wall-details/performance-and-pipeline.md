# Story 044, slice 1: performance and pipeline figures

Measured in the editor (batch mode) by `CastleArchitect.DualGrid.Editor.WallSeamValidation.MeasureOnly`, which runs 3 passes of 10 timed runs each. Every stage was run twice. The figures are medians: of the 6 pass medians for a one-block edit, and of the 2 run medians for a full rebuild. Triangle and draw-call counts include cells, details (crenels, doors, stone) and flares.

| Ring | Authored walls | Stage | One-block edit (ms) | Full rebuild (ms) | Triangles | Draw calls |
|---|---|---|---|---|---|---|
| 3 high | on | before (2154d5d) | 4.22 (3.98 to 5.76) | 16.05 | 9,908 | 170 |
| 3 high | on | skip only | 2.17 (2.00 to 2.89) | 15.52 | 9,908 | 170 |
| 3 high | on | skip and crenels | 2.20 (2.13 to 2.35) | 16.84 | 11,720 | 170 |
| 4 high | on | before (2154d5d) | 6.25 (6.21 to 6.43) | 26.80 | 13,136 | 242 |
| 4 high | on | skip only | 3.45 (3.38 to 3.56) | 25.78 | 13,136 | 242 |
| 4 high | on | skip and crenels | 3.69 (3.52 to 4.65) | 25.64 | 14,948 | 242 |
| 3 high | off | before | 1.57 | 6.79 | 2,092 | 170 |
| 3 high | off | skip and crenels | 1.17 | 6.81 | 2,092 | 170 |
| 4 high | off | before | 2.59 | 12.02 | 2,728 | 242 |
| 4 high | off | skip and crenels | 2.12 | 11.70 | 2,728 | 242 |

The target was a one-block edit on the 3-block ring with walls on at or under 3.14 ms. The result is 2.20 ms. The crenel pieces add 1,812 triangles (details go from 1,120 to 2,932 on the 3-high ring) and no draw calls. Full rebuilds do not change beyond the noise, as expected: the skip saves only on edits. The 4-high ring uses the game's batter settings.

## Pipeline

- Command: `blender -b -P tools/asset-pipeline/blender/wall_details.py -- --out <folder> [--bevel 0.025] [--segments 1]`, started through `tools/run-hidden.ps1`.
- Pieces (bevel 0.025): WallDetailCrenel has 20 vertices and 30 triangles, geometry 8e39664ae180. WallDetailCrenelCorner has 30 vertices and 43 triangles, geometry 778ad3134124. The budget is 64 triangles each.
- AC-6: rerun with `--bevel 0.03` to a scratch folder outside the project. Both pieces changed: 939324b1b965 and 1ec556894f85, with the same counts.
- With `--segments 2` the script exits 1 because the corner piece reaches 80 triangles, over the 64 budget. That is why the pieces use one bevel facet.
- Import: `CastleArchitect.DualGrid.Editor.WallDetailImporter.Import` reports 2 of 2 pieces, most triangles 43, 0 problems.

## After slice 2 (stairs and tower doors)

Same method: `MeasureOnly` run twice, 3 passes each. The rings have a stair but no towers, so their doors are not measured.

| Ring | Authored walls | Before (2154d5d) | Skip only | Skip and crenels | After slice 2 |
|---|---|---|---|---|---|
| 3 high, one-block edit (ms) | on | 4.22 | 2.17 | 2.20 | 2.35 (2.21 to 2.50) |
| 3 high, full rebuild (ms) | on | 16.05 | 15.52 | 16.84 | 16.46 |
| 3 high, triangles / draw calls | on | 9,908 / 170 | 9,908 / 170 | 11,720 / 170 | 11,840 / 170 |
| 4 high, one-block edit (ms) | on | 6.25 | 3.45 | 3.69 | 3.78 (3.64 to 3.87) |
| 4 high, full rebuild (ms) | on | 26.80 | 25.78 | 25.64 | 26.10 |
| 4 high, triangles / draw calls | on | 13,136 / 242 | 13,136 / 242 | 14,948 / 242 | 15,108 / 242 |
| 3 high, edit / rebuild / triangles | off | 1.57 / 6.79 / 2,092 | | 1.17 / 6.81 / 2,092 | 1.23 / 6.93 / 2,092 |
| 4 high, edit / rebuild / triangles | off | 2.59 / 12.02 / 2,728 | | 2.12 / 11.70 / 2,728 | 2.15 / 12.02 / 2,728 |

The 3-high one-block edit stays under the 3.14 ms target. The stair pieces add 120 triangles per ring (one stair) and no draw calls.

Slice 2 pieces (bevel 0.025, step bevel 0.015): WallDetailStep has 26 vertices and 20 triangles. WallDetailLanding has 24 and 20. WallDetailDoorFrame has 42 and 44. WallDetailDoor has 44 and 40. There are 6 pieces in all, the most triangles in one piece is 44, and the import reports 0 problems. Rerunning with `--bevel 0.03` changes the crenel, corner, frame and door digests. Rerunning with `--step-bevel 0.02` changes the step and landing digests, and the crenel digests stay the same as at slice 1.

## After slice 3 (battered bases), with the straight door frame

| Ring, walls on | Before | Skip only | Crenels | Slice 2 | After slice 3 |
|---|---|---|---|---|---|
| 3 high, one-block edit (ms) | 4.22 | 2.17 | 2.20 | 2.35 | 2.31 (2.25 to 2.34) |
| 3 high, full rebuild (ms) | 16.05 | 15.52 | 16.84 | 16.46 | 16.66 |
| 3 high, triangles / draw calls | 9,908 / 170 | 9,908 / 170 | 11,720 / 170 | 11,840 / 170 | 11,840 / 170 |
| 4 high, one-block edit (ms) | 6.25 | 3.45 | 3.69 | 3.78 | 4.56 (4.38 to 4.71) |
| 4 high, full rebuild (ms) | 26.80 | 25.78 | 25.64 | 26.10 | 27.29 |
| 4 high, triangles / draw calls | 13,136 / 242 | 13,136 / 242 | 14,948 / 242 | 15,108 / 242 | 16,086 / 242 |

The 3-high ring has no battered base, so its figures do not change; its one-block edit stays under 3.14 ms. On the 4-high ring the flares go from 384 to 1,362 triangles. Its one-block edit rises by 0.78 ms, because the flares of the points round every pending flare are redrawn too (a flare piece reads whether its neighbours flare). That is still below the 6.25 ms before story 044. No limit is set for the 4-high ring.

Slice 3 pieces (bevel 0.025, ledge 0.04): WallDetailFlareSide has 26 vertices and 14 triangles, WallDetailFlareEnd 25 and 17, WallDetailFlareCorner 27 and 17. There are 9 pieces in all, and the most triangles in one piece is 44. Rerunning with `--bevel 0.03` changes all three flare digests. The door frame now has its own `--frame-bevel` (0.012): changing it changes the frame digest only.

## Slice 4 (2026-12-15): flare joins, demo views, evidence

Flare pieces are now fitted along their cage lines (`DualWallDetailSet.FitsAlongLines`): two flare pieces sharing an end line across a
quad edge meet exactly, where they stepped by up to 0.016 before. Neighbour flares are still all redrawn after an edit: redrawing only
on a real change was built and measured, and was slower (4-high edit 5.50 ms against 4.82 ms in the same session), so it was taken out.

Median of 6 runs (`WallSeamValidation.MeasureOnly` twice, 3 measures each), 24-point ring, ms:

| Ring | Walls | One-block edit | Full rebuild | Triangles | Draw calls |
|---|---|---|---|---|---|
| 3 high | off | 1.18 | 6.95 | 2,092 | 170 |
| 3 high | on | 2.30 | 16.20 | 11,840 | 170 |
| 4 high | off | 2.20 | 12.30 | 2,728 | 242 |
| 4 high | on | 4.42 | 26.80 | 16,086 (flares 1,362) | 242 |

Final `WallSeamValidation.Run` of this slice: 4-high walls on, edit 4.62 ms, rebuild 27.64 ms.

### After the ledge scaling (`_flareLedgeShare` 0.5)

4-high ring, walls on: one-block edit 4.65 ms (`MeasureOnly`, median of 5.45, 4.65 and 4.57). Final `WallSeamValidation.Run`: 3 high edit 2.24 ms, rebuild 15.56 ms, 11,840 triangles, 170 draw calls; 4 high edit 4.55 ms, rebuild 26.45 ms, 16,086 triangles, 242 draw calls.
