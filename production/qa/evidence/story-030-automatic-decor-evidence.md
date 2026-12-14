# Evidence: Story 030 — Automatic decor

**Date**: 2026-12-14 · **Render**: URP, SiegePreview player · **Resolution**: 1280×720

## Retained captures

In `production/qa/evidence/story-030-automatic-decor/`. Launch the SiegePreview player with
`--decor-demo build|near|gate|far|test|review|courtyard|cutaway|draws`. `stamp.txt` holds the hashes of the code and data the
captures were taken from; none has changed since.

| Image | Observed |
|---|---|
| `build.png`, `far.png` | Pennants on the towers, banner above the gatehouse, unlit torches, trees outside and in the courtyard; default and far camera |
| `near.png` | Gatehouse close up: the banner hangs above the passage, arch and portcullis clear; one unlit torch on each side |
| `gate.png` | Plain gate: one unlit torch on each wall point, no banner |
| `test.png` | A wave running: gatehouse and walkway torches lit |
| `review.png` | After a gate breach: torches unlit, rubble at the gate, no torches floating there |
| `courtyard.png` | Trees inside the closed courtyard, clear of the walls |
| `cutaway.png` | Decor above the cut hidden |
| `draws.png` | The draw-call measurement scene |
| `option-clumps-0.05.png` | Rejected option: `tree_clump_chance` 0.05; the owner kept 0.15 |

## Automated checks

`validation.log` (not kept in git) ends with `RESULT: PASS`. The full EditMode suite passes, 119 of 119 (`editmode.xml`).

AC-10: 12.77 ms for the 100-point stroke against 12.54 ms at commit `66a99bd` (+1.9%, limit +10%). Decor adds 11 to 15 draw calls
in six runs (budget 16); five of the runs are in `draw-calls.txt`.

## Known limits

- The captures use one wall colour; the other three façade and roof pairings (AC-4) have not been seen on screen.
- Motion (AC-7), the Win and Lose states, and "decor changes no clicks, paths or fire" (AC-9) rest on the owner's yes, 2026-12-14.

## Sign-off

- [x] Approved: owner sign-off on the decor look, 2026-12-14.
