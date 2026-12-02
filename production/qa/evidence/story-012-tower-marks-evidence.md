# Evidence: Story 012 — Tower marks (kill notches and crown soot)

**Date**: 2026-12-01 · **Render**: URP, SiegePreview player · **Resolution**: 1920x1080

## Retained captures (`production/qa/evidence/story-012-tower-marks/`)

| Image | Launch | Shows |
|---|---|---|
| `01-review-marks.png` | `--lighting-castle --siege-demo tower-marks` | Review with four staged towers: clean, soot only, 2 gold notches, 7 kills (crown band) |
| `01b-review-marks-zoom.png` | crop of 01 | The same four towers close up: notches at the base, crown band at the top, soot on the crenels |
| `02-next-wave-clean.png` | `--lighting-castle --siege-demo tower-marks-next` | The same towers right after the next wave starts: every mark cleared |
| `03-build-baseline.png` | `--lighting-castle` | Build: no floor slabs anywhere |
| `04-next-wave-remarked.png` | `tower-marks-next`, later frame | Marks earned again by real shots and kills in the new wave |

`stamp.txt` hashes the changed files at capture time.

## Sign-off

- [x] Approved — Art direction (notches, crown band and soot read as intended; art bible §4.3, §6) — project owner, 2026-12-01
- [x] Approved — Technical (values in `SiegeLookData.json`, compiles clean, floor scorch removed) — project owner, 2026-12-01

## Known gaps and deviations

- Marks on a destroyed or rebuilt tower were not captured: deferred to a playtest.
- The notches at the base are small and can be hidden behind walls from low camera angles.
- A tower whose height changes loses its marks, including one that loses its top block mid-Test.
- Marks find the tower shaft by TileSolverView piece names; if those names change they silently stop drawing.
- A missing `marks` group in `SiegeLookData.json` loads as zeros without an error.

## Deferred

- How the marks read during real play over several waves needs a playtest.
