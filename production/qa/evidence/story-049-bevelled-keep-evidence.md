# Story 049 evidence: bevelled keep

Updated: 2026-12-29. Branch `claude/story-049-bevelled-keep-e00e30`, base `0be234e` (story 050 closed). Every run below was hidden
(`tools/run-hidden.ps1`); every player launch used `--mode sandbox` with its run save and best score in a scratch folder.

Owner look gates: slice 1 (stone) approved, slice 2 (complete keep) approved ("Approve, go to slice 3"). The final look of slice 3 (door,
damage, Win and Lose) approved on 2026-12-29 ("Approve the look as is"), with the damage marks on the keep's ground storey only.

## Sign-off

| Role | Subject | Status | Date |
|---|---|---|---|
| Owner | AC-12 slice 1: the bevelled stone keep (`slice1/`) | [x] Approved | 2026-12-28 |
| Owner | AC-12 slice 2: the complete keep with roof, door, windows and flag (`slice2/`) | [x] Approved | 2026-12-28 |
| Owner | Final look (`final/`); AC-6 accepted with damage marks on the keep's ground storey only | [x] Approved | 2026-12-29 |

## Checks

| Check | Result | Log (in `story-049-bevelled-keep/checks/`) |
|---|---|---|
| Keep validation, `WallSeamValidation.RunKeepOnly` (AC-1, 3, 5, 8, 9, 10) | 62 PASS, 0 FAIL | `keep-validation.txt` |
| Full `WallSeamValidation.Run` (includes the keep checks) | 2486 PASS, 0 FAIL | `wall-seam-validation.txt` |
| `RunHousesOnly` | 344 PASS, 0 FAIL | `houses-validation.txt` |
| `AccessValidation` | 83 PASS, 0 FAIL | `access-validation.txt` |
| `DecorValidation` | 32 PASS; the 66a99bd timing check needs `-decorBaselineMs` (see below) | `decor-validation.txt`, `decor-paired.txt` |
| EditMode tests (house roof tests included) | 1014 of 1014 passed | `editmode-summary.txt` |
| Story 050 face oracle on the keep fixtures | 39 verdicts PASS, 0 FAIL; planted faults caught (dropped keep, patch in the open, on a window, turned off the face) | `oracle-keep.txt` |
| `--keep-validate` in the player (story 023 rules, AC-4) | 29 PASS, 0 FAIL | `keep-validate.txt` |
| AC-11 reference dumps against `0be234e` | walls off identical; walls on differ only round the keep | `ac11-reference-diff.txt` |
| AC-9 bevel proof (re-export with other bevels) | every bevelled piece changes, the course (no bevel) does not | `bevel-proof.txt`, `bevel-proof-export.txt` |
| AC-13 paired timings, 4 pairs | edits within 1.25x, draw calls +1 | `perf/ac13-summary.txt` |

The first full `WallSeamValidation.Run` failed 4 checks (`wall-seam-first-run-failures.txt`). Two were the reference comparison counting the
cells round the keep, which this story redraws; they are now left out of it, as towers, gates and houses already are. Two were real gaps between a
tower and the keep beside it: the tower drew no neck toward the keep. A tower beside the keep now takes its neck from the keep's column, as two
towers beside each other do. The second run passes.

## Acceptance criteria

**AC-1 Coverage.** 124 keeps drawn from pieces on square, warped and generated boards (points with 2 to 5 neighbours), 1 to 4 storeys: 0 drawn
from cells, 0 procedural leftovers, 0 with the cut through each level. A planted missing piece is caught.

**AC-2 Hero.** Grey views at the default camera angle and distance (`colour-views/0?-storeys-?-default-grey`, `11-castle-default-grey`) and
near (`0?-storeys-?-near-grey`, `10-castle-near-grey`): the keep is a pale square block with window slits; towers are round with cones, houses have
peaked roofs. At equal height it is wider than a tower (`19-beside-tower`). The pole rises above every tower, cone and pennant (item 6;
`--keep-validate` checks the pole against the tower's highest point).

**AC-3 Seams.** 0 open edges that rest on no other face of the keep (18752 open edges are crenel and door feet resting on a face), 0 doubled or
degenerate faces, 0 gaps in 266 joints with walls and houses, and none with a tower beside it (full run). Planted faults caught: necks removed,
ledge narrowed.

**AC-4 Growth.** `--keep-validate` passes (storeys, health and heights as story 023). Its pole check was updated to item 6: the pole now rises
above the tower's cone and pennant, not only its blocks.

**AC-5 Blocks on top.** At 1, 2 and 3 storeys a block on top hides roof and crenels, nothing pokes through, removing it brings them back, and the
live view equals a full rebuild. Shot `18-block-on-top`.

**AC-6 Siege.** Chip and crack at 1 to 4 storeys (`2?-chip-storeys-?`, `3?-crack-storeys-?`) and crack from the back, left and right
(`35`, `36`, `37`). The player log of each shot describes the keep's mark (`[keep-demo] at 1 s` / `at 4 s`): chip draws 2 patches and 2 chunks,
crack 3 patches and 4 chunks (the door side has no room), with crack rims during a wave. The marks stay on the ground storey: the keep is one block
of the grid, and story 050 places a block's marks on its own faces, with the house size ladder (an own call, below). At 3 and 4 storeys they
are small next to the whole keep. The pennant falls with health (full in `04`, 60% in `24`, 20% in `34`) and cannot sink into the roof:
the pole starts at the keep's top, roof tip included, and is at least one block (`pole_margin` 1.0); at 0 health the flag's centre is 0.16 of
it up and the flag 0.28 of a block tall, so its foot stays above the roof tip. In Sandbox a fallen keep is restored at once (story 078), so
nothing of a lost keep is left to float; `41-lose`, `42-lose-close` show the Lose grade with the green roof and flag, `40-win` the Win look.

**AC-7 Colour views.** `colour-views/` holds grey, protan, deutan and tritan views of the castle, the 4-storey keep and a wave
(`simulate-vision.py` of story 047, Machado 2009). The keep stands out from the ground by value and from the trees by value and shape in all four;
in protan and deutan the Verdigris roof turns grey-olive, and the keep still reads by its pale body and square outline.
Item 8: the palette chips are terracotta and shade, and the hover is teal or grey; the keep's yellow material is now used only with authored
walls off (item 9, shots `50`, `51`).

**AC-8 Door.** 58 doors on 124 keeps: 0 on a side the oracle finds blocked, 0 off the ground storey's foot, the surrounded keep has no door, and on
the gate boards the door faces the gate. 4 keeps have no door (every side blocked).

**AC-9 Pipeline.** One command (`tools/asset-pipeline/blender/keep_pieces.py`, slice 1 `export.txt` and `import-unity.txt`) makes the 5 pieces;
the importer reports 0 problems. A re-export with other bevels changes every bevelled piece (digests in `bevel-proof.txt`). A 4-storey keep has
2010 triangles (limit 4000).

**AC-10 Live updates.** Place, undo, redo, remove, grow and shrink, the faced gate removed and built again, cuts at each level and an edit under
the cut, a siege destroying the wall beside it and the siege ending, a load that moves the keep and its undo: each equals a full rebuild. A planted
storey mismatch is caught.

**AC-11 Regression.** With authored walls off the dump of every sample is identical to `0be234e` (SHA256 equal). With them on, 168 baseline lines
and 14 new ones differ, all in the quads round the keep, none away from it. The house dump differs only by the keep's own cell. Full
`WallSeamValidation`, `AccessValidation`, the house roof tests and the EditMode suite pass. `DecorValidation` passes its 32 checks; its timing
check against commit `66a99bd` needs a baseline time from a checkout of that commit, so instead the same validation was paired with `0be234e`
(`decor-paired.txt`): with decor 28.63 ms before and 29.01 ms after (+1.3%, means of two pairs).

**AC-12 Feel.** Both owner gates approved (slice 1 stone, slice 2 complete keep).

**AC-13 Performance.** Four alternating pairs on this PC, the ring scene of story 047 AC-12 with a 4-storey keep, medians of 15 edits:

| Edit | Baseline | Story 049 | Ratio |
|---|---|---|---|
| One block in the ring | 9.07 ms | 7.04 ms | 0.78 |
| One block beside the keep | 4.00 ms | 4.47 ms | 1.12 (one pair 1.35, its baseline run fast) |
| Full rebuild | 75.4 ms | 82.3 ms | 1.09 |

Draw calls: 269 → 272 in the view; the baseline's 2 prism draws of storeys 2 to 4 (KeepStoreyView) are gone, so +1 in all. Triangles of the view
24614 → 26492. The owner's Unity Hub was running afterwards (seen 2026-12-29); it may have been open during the timings, for both builds alike.

**AC-14 Evidence.** `final/`: 1 to 4 storeys near, far and at the default distance; castle near, far and default (grey in `colour-views/`); foot
(`12`), corner turret (`13`), roof (`14`); beside a wall, a house, surrounded (`15` to `17`); block on top (`18`), beside a taller tower (`19`);
a wave (`20`), damaged (`21` to `37`), Win and Lose (`40` to `42`); cutaway (`43`); authored walls off (`50`, `51`). Slices 1 and 2 are in
`slice1/` and `slice2/`. Contact sheets: `final/00-final-contact.png`, and `final/00-damage-marks-close.png` (the keep's marks, cropped).
Staged looks were captured 1200 frames after launch (`--after` counts frames), the 1-storey chip and crack 300, before the wave reaches that
unwalled keep.

## Own calls (for the owner)

- `crenel_sink` 0.02 → 0.06, so crenel feet go below the storey top's 0.05 bevel.
- The door frame and planks sink 0.015 into the foot ledge (its 0.02 bevel).
- The door side is chosen by the 50° sector rule plus a geometric test of points in front of each side (the sector rule alone put doors behind a
  neck or house on warped cells and at points with 3 neighbours).
- The keep uses the house crack ladder of story 050 (patches shrink to fit above the foot); without it no crack patch found a free face. Story
  050's rule itself is unchanged.
- The seam check allows open edges only where they rest on another face of the keep (crenel and door feet).
- A tower beside the keep takes a neck from the keep's column.

## Not done here

- `DecorValidation`'s timing check against `66a99bd` (needs that checkout); paired with `0be234e` instead.
- Damage marks above the keep's ground storey: not in story 050's rule. If the owner wants them, that is a follow-up.
