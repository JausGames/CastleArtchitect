# Evidence: Story 022 — House and roof variety

**Date**: 2026-12-13 · **Render**: URP, SiegePreview player · **Resolution**: 1280×720

All captures were retaken after the roof rework of 2026-12-13 (valleys, broken roofs, timber rims, pitch).

## Retained captures

In `production/qa/evidence/story-022-house-roof-variety/`. Launch the SiegePreview player with
`--house-roof-demo <mode> --screenshot <absolute path> --after 90`; add `--house-roof-far` for the distant view.
L, T and the wide arms are staged on a second storey: on the ground, the Walls around an L also close in the point at its inner
corner, which makes it a House and fills the corner.

| Image | Observed |
|---|---|
| `single-current.png` | One House, pyramid roof, no chimney |
| `gable-current.png` | Four points in a row, gabled, one chimney |
| `hip-current.png`, `hip-far-current.png` | Four points around one quad, hipped, one chimney; near and far |
| `l-current.png`, `t-current.png` | One and two valleys, each from an inner corner to the ridge; gabled arm ends with plaster faces |
| `wide-hip-current.png` | Twelve points, hipped, three chimneys |
| `wide-l-current.png`, `wide-l-far-current.png`, `wide-t-current.png` | Two-point-wide arms: valleys at the inner corners, hipped arm ends |
| `wall-current.png`, `tower-current.png` | Roof against a taller Wall and a taller Tower |
| `height-current.png` | Roofs at two levels |
| `colours-current.png` | One footprint in all four façade colours |
| `cutaway-current.png` | Upper roof hidden, cut surface open |
| `damage-current.png` | A cracked House under its roof: Kiln Core shows through |
| `breach-current.png`, `breach-far-current.png` | Same footprint and camera as `hip-current.png`, after a siege strike destroyed one House: torn roof, the rest keeps its shape |
| `wide-breach-current.png` | The same on the `wide-hip-current.png` footprint |

## Automated checks

`Assets/Tests/EditMode/Building/Editor/HouseRoofTests.cs`, on a regular and a warped grid; the full EditMode suite passes (119 of 119).
The valley, breach and chimney tests were seen to fail with those three rules deliberately broken.

| Criterion | Checked |
|---|---|
| AC-2 | Each inner corner of the L, T, wide L and wide T has a valley that reaches its elbow; the other forms have none |
| AC-3 | Roof surface, gable faces and torn edges have no open edge above the eaves and no face that looks down, for all eight forms |
| AC-4 | Chimney counts for 1, 2, 4, 7 and 8 points; no chimney corner above the roof, at the steepest pitch |
| AC-6 | After each of 5 edits (removal, stacking, recolouring), 5 undos, 5 redos and a restore, the roofs equal a fresh build |
| AC-7 | A breach leaves one broken roof, changes no classification, and closes again when rebuilt or restored |

The wall-walk (story 020) and wall-seam (story 042) validations pass. The wall-walk one was amended: it compares a running view with
a fresh one, which knows nothing of the siege, so under a roof the siege left standing it now expects no crenels. All other points
must still match exactly.

## Performance

AC-8 is **met** against the real pre-022 commit: **14.14 ms → 13.25 ms (−6.3%)** for the 100-point stroke, median of five alternating
runs. The roofs add about 2 ms; a saving in shared shape-classification code pays for it. Details in `performance.txt`.

## Checks in the running player

`--house-roof-check play|load|wave --house-roof-check-out <absolute folder>`; results in `check-play.log`, `check-load.log` and
`check-wave.log`, 29 checks, all passed. Roofs are compared triangle by triangle, as a checksum.

| Check | Result |
|---|---|
| Undo and redo (AC-6) | 26 blocks built, 2 stacked and 2 removed with queued mouse clicks, then Ctrl+Z four times and Ctrl+Y four times: the roofs match at every step. Synthetic input through the game's own controls, not a person |
| Save and load (AC-6) | Saved in one process and loaded in a new one, in the game's save format: same roofs. The save panel itself was not clicked |
| Full wave (AC-7) | Wave 1 against a solid castle: 6 breaches, 5 Houses lost, keep destroyed after 47 s. Broken roofs stay through Review and back into Build; restoring brings back the pre-wave roofs |
| Terrain step (AC-3) | `terrain-current.png` and an EditMode test: the roof splits into two at the step, with no open edge |

The wave found a fault, now fixed: walkers break the outer Wall first, which turned the Houses behind it into Walls and took their
roof away before anything hit them, so no roof was ever seen torn. The roof now stays until a block under it falls. The regression
test failed before the fix.

## Known limits

- AC-3: the joins of rims and of roofs against taller neighbours are judged from captures, not by a test.
- AC-4: on a small or narrow roof with no clear point left, the count is kept by a less clear position, as the story allows.
- Broken roofs are not saved: a castle saved after a breach loads with ordinary roofs over the Houses that are left.

## Sign-off

- [x] Owner sign-off on the roof look, 2026-12-13. Given before the wave fix above, which shows the same torn roof in more cases.
