# Evidence: Story 043 — Bevelled walls at every height

**Date**: 2026-12-14 · **Render**: URP, SiegePreview player · **Resolution**: 1280x720

## Retained captures (`production/qa/evidence/story-043-stacked-wall-art/`)

| Image | Launch | Shows |
|---|---|---|
| `01-ring.png`, `02-ring2far.png`, `03-ring2low.png` | `--wall-walk-demo ring`, `ring2far`, `ring2low` | Two-block ring: near, far, and low from outside |
| `04-tower.png`, `05-towerout.png` | `--wall-walk-demo tower`, `towerout` | Tower in a two-block wall (setback), inside and outside |
| `06-ring4out.png`, `zoom-1-battered-base.png` | `--wall-walk-demo ring4out` | Four-block ring with its battered base, and a crop of the base from an earlier take of the same view |
| `07-ring1.png` | `--wall-walk-demo ring1` | One-block ring, to compare with story 042 |
| `08-ring-cutaway1.png`, `09-ring4-cutaway3.png` | `ring --cutaway 1`, `ring4out --cutaway 3` | Cutaway view |
| `10-bridge.png`, `13-bridge-below.png` | `--overhang-demo bridge`, `bridge-below` | Bridge from above and below |
| `11-overhang.png`, `12-aqueduct.png` | `--overhang-demo overhang`, `aqueduct` | Overhang and aqueduct on piers |
| `14-siege-damage.png` | `--wall-walk-demo ring --siege-demo late-damage-test` | Damaged ring during a siege, too small to show the stacks (kept for the damage look; see 20) |
| `19-setback.png` | `--wall-walk-demo setbackout` | A run of three points raised to four blocks on the two-block ring: a higher wall on a lower one |
| `20-siege-damage-stacked.png` | `--wall-walk-demo damageout` | Two-block ring in a siege: damage tiers on some points and one whole stack destroyed, leaving a breach |
| `15-ring-walls-off.png`, `16-ring2low-walls-off.png` | as 01 and 03, authored walls off | The old look, for comparison |
| `17-decor-banners.png`, `18-gatehouse.png` | `--decor-demo near`, `--gatehouse-demo build` | Gatehouse, banners and torches |

Images 19 and 20 were added on 2026-12-14 after `/story-done` found the setback and the stacked siege damage missing from AC-11.

`validation.log`: 290 PASS, 0 FAIL. `performance-and-pipeline.md`: AC-4 and AC-10 figures. `stamp.txt` hashes the changed files.

## Sign-off

- [x] Approved — Look of stacked walls (AC-9, after slice 1) — project owner, 2026-12-14
- [x] Approved — Final look with bridges, overhangs and piers (AC-9) — project owner, 2026-12-14
- [x] Accepted — One-block edit 2.56 times slower, 4.02 ms (AC-10) — project owner, 2026-12-14

## Known gaps and deviations

- The gatehouse marker has 4 open edges from before this story; the seam check fails only if authored walls add more.
- Edit and rebuild times come from the Unity editor, not the built player.
