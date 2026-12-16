# Story 045, slice 1 (shaft): performance

Measured in the editor (batch mode) by `CastleArchitect.DualGrid.Editor.WallSeamValidation.MeasureOnly -measurePath <file>`, run twice before
the runtime change (code of commit c4f2b1b), twice after the first, grid-shaped version of slice 1, and twice after the octagon version. Each run measures 3 times, 10 timed runs each. Figures are the median of
those 6 medians, with their range. Draw calls are one per non-empty sub-mesh, an upper bound.

The ring is the 24-point 4-block ring with four 5-block towers: two in the ring, with doors, and two free-standing inside it.
Five blocks leave room under the six-level limit to place a block on top of a tower.

| Ring with four towers | Walls | Before | Grid shape (rejected) | Ratio | Octagon | Ratio to before |
|---|---|---|---|---|---|---|
| One block placed beside the ring (ms) | on | 4.65 (4.48 to 4.78) | 4.90 (4.77 to 4.97) | 1.05 | 3.08 (3.03 to 3.18) | 0.66 |
| One block placed on top of a tower (ms) | on | 6.07 (5.98 to 6.18) | 6.81 (6.75 to 6.90) | 1.12 | 3.97 (3.91 to 4.03) | 0.65 |
| Full rebuild (ms) | on | 27.68 (27.18 to 27.85) | 32.52 (32.10 to 32.70) | 1.17 | 20.52 (20.15 to 21.28) | 0.74 |
| Triangles | on | 16,996 | 22,684 | 1.33 | 20,708 | 1.22 |
| Draw calls | on | 329 | 329 | 1.00 | 253 | 0.77 |
| One block placed beside the ring (ms) | off | 2.38 (2.18 to 2.75) | 2.41 (2.34 to 2.67) | 1.01 | 1.56 (1.48 to 1.65) | 0.66 |
| Full rebuild (ms) | off | 13.66 (13.17 to 14.96) | 13.71 (13.50 to 16.12) | 1.00 | 10.50 (10.17 to 11.19) | 0.77 |
| Triangles / draw calls | off | 2,956 / 329 | 2,956 / 329 | 1.00 | 2,956 / 329 | 1.00 |

Both one-block edits stay under the 1.25 limit of AC-10. The rings without towers, walls on:

| Ring | One-block edit, before / grid shape / octagon (ms) | Full rebuild, before / grid shape / octagon (ms) | Triangles / draw calls, both |
|---|---|---|---|
| 3 blocks high | 2.19 / 2.25 / 1.48 | 15.13 / 15.58 / 12.50 | 11,840 / 170 |
| 4 blocks high | 4.67 / 4.56 / 2.94 | 25.45 / 26.20 / 19.45 | 16,086 / 242 |

The grid shape added no pieces; the octagon adds 5 (78 to 142 triangles each). A tower is one object with one sub-mesh per material
instead of one per cell and level, so draw calls fall.

The octagon's first measurement was slower than the limit (6.81 and 8.68 ms in one run of the full validation), because each cell asked
for more block shapes. The view now works out each block's shape once per redraw. That also speeds up rings without towers and the
procedural look, so the gain is not due to the octagon itself.

## With the octagon foot (final code of slice 1, 2026-12-15)

Same method, two more runs (median of 6 medians, with their range), after the octagon foot and the review fixes.

| Ring with four towers | Walls | Before | Octagon with foot | Ratio to before |
|---|---|---|---|---|
| One block placed beside the ring (ms) | on | 4.65 | 3.08 (2.93 to 3.74) | 0.66 |
| One block placed on top of a tower (ms) | on | 6.07 | 3.98 (3.92 to 4.66) | 0.66 |
| Full rebuild (ms) | on | 27.68 | 21.50 (20.81 to 23.74) | 0.78 |
| Triangles | on | 16,996 | 20,972 | 1.23 |
| Draw calls | on | 329 | 253 | 0.77 |
| One block placed beside the ring (ms) | off | 2.38 | 1.60 (1.54 to 1.68) | 0.67 |
| Full rebuild (ms) | off | 13.66 | 10.81 (10.22 to 22.40) | 0.79 |
| Triangles / draw calls | off | 2,956 / 329 | 2,956 / 329 | 1.00 |

Rings without towers, walls on: 3 blocks high 1.61 ms per edit and 13.10 ms per rebuild, 4 blocks high 2.99 and 20.23 ms. The foot is one
more piece of 92 triangles per battered tower, in place of the procedural flare, so it adds no draw call.

## With the caps (final code of slice 2, 2026-12-15)

Same method, two runs of three passes (median of 6 medians, with their range). Limits: an edit at most 1.25 times "before", draw calls at
most one per tower more than "before" (333).

| Ring with four towers | Walls | Before | Shaft and foot | With caps | Ratio to before |
|---|---|---|---|---|---|
| One block placed beside the ring (ms) | on | 4.65 | 3.08 | 3.18 (3.11 to 3.34) | 0.68 |
| One block placed on top of a tower (ms) | on | 6.07 | 3.98 | 4.33 (4.08 to 4.61) | 0.71 |
| Full rebuild (ms) | on | 27.68 | 21.50 | 22.48 (22.07 to 22.85) | 0.81 |
| Triangles | on | 16,996 | 20,972 | 21,948 | 1.29 |
| Draw calls | on | 329 | 253 | 257 | 0.78 |
| One block placed beside the ring (ms) | off | 2.38 | 1.60 | 1.69 (1.59 to 1.74) | 0.71 |
| Triangles / draw calls | off | 2,956 / 329 | 2,956 / 329 | 2,956 / 329 | 1.00 |

Complete caps: crown 396 triangles (ring 156, eight crenels of 30), cone 220, budget 400. Each cap adds one draw call.

### DecorValidation timing: over its limit

Both runs of the final sequence FAIL the AC-10 line of story 030: 13.953 and 13.878 ms against 12.537 ms (+11.3% and +10.7%, limit +10%,
13.791 ms). Nine more runs, alternating three variants of the view:

| Variant | Runs (ms) |
|---|---|
| Final code | 13.697, 13.949, 13.979 |
| Without queueing every tower on an edit | 13.576, 13.706, 13.857 |
| Also without asking for caps | 13.694, 13.713, 14.050 |

The ranges overlap, so the cap drawing does not explain it; the timed scene has no authored walls and draws no caps. Slice 1 measured 13.295
to 14.065 ms. Whether story 045 as a whole is slower than commit c4f2b1b, or the machine is, has not been measured.

### DecorValidation timing against c4f2b1b: was really slower, now fixed (slice 4, 2026-12-15)

c4f2b1b ran in its own checkout with its own Library, in turns with the project, on one machine with nothing else running. Figures are
the medians each run of `DecorValidation.Run` prints, in ms, "without decor / with decor". The scene is a 100-point stroke with no
authored walls.

| Pair | c4f2b1b | Story 045 before the fix | c4f2b1b (second session) | Story 045, final code |
|---|---|---|---|---|
| warm-up | 12.234 / 13.412 | 13.506 / 14.187 | 12.580 / 13.272 | 12.164 / 13.077 |
| 1 | 12.742 / 13.644 | 13.038 / 13.753 | 12.604 / 13.317 | 12.158 / 12.841 |
| 2 | 12.464 / 13.113 | 13.234 / 14.095 | 12.570 / 13.421 | 12.228 / 13.260 |
| 3 | 12.474 / 13.313 | 13.149 / 14.059 | 12.651 / 13.800 | 12.420 / 13.034 |
| 4 | 12.574 / 13.281 | 12.976 / 13.897 | 12.399 / 13.460 | 12.120 / 12.803 |
| 5 | 12.532 / 13.247 | 13.049 / 13.748 | 12.735 / 13.710 | 12.109 / 12.796 |
| 6 | 12.758 / 13.376 | 13.260 / 13.932 | 12.592 / 13.293 | 12.420 / 13.020 |
| Median of 1 to 6, with decor | 13.297 | 13.915 (+4.6%) | 13.441 | 12.930 (-3.8%) |

Cause: to find terrain steps, the view asked for the ground level of all four corners of every touched quad, over and over, and each
answer walks the quads round a point. The ground never changes, so the view now works this out once when it is bound. It also no longer
visits its tower points when it has no tower pieces. Runs while looking for it: with only the second change 13.892, 13.533, 13.752, 13.883
(c4f2b1b 13.537, 13.387, 13.210); with both 13.548, 13.087, 12.840, 12.700 (c4f2b1b 13.080, 13.307, 13.317).

c4f2b1b itself now measures 4.6 to 10.1% over the 12.537 ms on record for commit 66a99bd, close to the limit of +10%. Limit and baseline are unchanged.

## Final code after the damage marks (2026-12-15, 17:37 to 17:50)

Caution: a game was using the processor during these runs (total load read once: 22%), so the times are not comparable with the
tables above. Triangles and draw calls do not depend on load and are unchanged.

`MeasureOnly` ran twice, three passes each. Median of the six pass medians, with their range, for the ring of four towers:

| | Walls | Median (range) |
|---|---|---|
| One block placed beside the ring (ms) | on | 3.15 (3.09 to 3.56) |
| One block placed on a tower (ms) | on | 4.15 (4.06 to 4.20) |
| Full rebuild (ms) | on | 24.98 (24.84 to 25.63) |
| Triangles / draw calls | on | 21,948 / 257 |
| One block placed beside the ring (ms) | off | 1.69 (1.63 to 2.65) |
| Full rebuild (ms) | off | 12.89 (12.46 to 13.71) |
| Triangles / draw calls | off | 2,956 / 329 |

`DecorValidation` FAILS its 12.537 ms +10% line in both final runs: 14.657 ms (+16.9%) and 13.844 ms (+10.4%). The other 32 checks pass.
c4f2b1b, run in turns with the final code right after, misses the limit every time too ("with decor", ms):

| Pair | c4f2b1b | Final code |
|---|---|---|
| warm-up | 16.427 | 14.074 |
| 1 | 14.282 | 14.773 |
| 2 | 16.271 | 15.185 |
| 3 | 15.152 | 15.818 |
| 4 | 15.002 | 15.467 |
| 5 | 14.412 | 14.919 |
| 6 | 16.101 | 15.559 |
| Median of 1 to 6 | 15.077 | 15.326 (+1.7%) |

The ranges overlap, so this shows no slowdown larger than the noise, but it cannot replace a passing run on an idle machine. Limit and
baseline are unchanged.

## Final code after the engine review fixes (2026-12-15, 18:26 to 18:32)

A game was still using the processor, so the times are not comparable with the tables from an idle machine. `DecorValidation` was NOT run on
this code for that reason. `MeasureOnly` ran twice, three passes each; median of the six pass medians, with their range:

| Ring of four towers | Walls | Median (range) |
|---|---|---|
| One block placed beside the ring (ms) | on | 3.56 (3.38 to 3.94) |
| One block placed on a tower (ms) | on | 4.59 (4.41 to 4.84) |
| Full rebuild (ms) | on | 26.26 (25.59 to 27.40) |
| Triangles / draw calls | on | 21,948 / 257 |
| One block placed beside the ring (ms) | off | 1.87 (1.81 to 2.60) |
| Full rebuild (ms) | off | 13.47 (12.74 to 14.38) |
| Triangles / draw calls | off | 2,956 / 329 |

Damage marks, one tower with four cracked blocks, a frame in which 20 blocks fall: 79.20 ms before the fix, 6.25 ms after (medians of 12 towers,
both while the game ran).

### DecorValidation on the final code, quiet machine (2026-12-15, 19:05)

Four runs, all PASS (33 PASS, 0 FAIL). With decor: 12.659, 12.667, 12.889 and 12.514 ms against 12.537 ms (+1.0%, +1.0%, +2.8%, -0.2%; limit +10%).
