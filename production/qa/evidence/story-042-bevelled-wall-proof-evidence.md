# Evidence: Story 042 — Bevelled wall proof

**Date**: 2026-12-13 · **Render**: URP, SiegePreview player · **Resolution**: 1280x720

## Retained captures (`production/qa/evidence/story-042-bevelled-wall-proof/`)

| Image | Launch | Shows |
|---|---|---|
| `01-walls-on-near.png` | `--wall-walk-demo ring1` | One-block ring with bevelled walls, crenels and a stair |
| `02-walls-on-far.png` | `--wall-walk-demo ring1far` | The same ring from the far camera |
| `03-walls-on-low.png` | `--wall-walk-demo ring1low` | Low, close view along a wall and an inner corner |
| `04-walls-on-tower.png` | `--wall-walk-demo ring1tower` | Four-block tower on the ring, from inside |
| `08-walls-on-tower-outside.png` | `--wall-walk-demo ring1towerout` | The tower's battered base meeting a bevelled wall |
| `05` to `07-walls-off-*.png` | as 01, 03 and 04, authored walls off | The procedural look, for comparison |
| `zoom-1` to `zoom-3-*.png` | crops of 01, 03 and 08 | Inner corner near, inner corner low, tower base |

`stamp.txt` hashes the changed files. `01` was retaken after the last code change; `02`, `03`, `04` and `08` were taken just before
it, with the same wall pieces. That change touched the piece cache, the importer, the checks and the scene build script, not the pieces' shape.

## Sign-off

- [x] Approved — Look of the bevelled walls (AC-8) — project owner, 2026-12-13

## Known gaps and deviations

- AC-3: a new bevel size changes 20 of 34 pieces; the other 14 have no bevel. The wording is still to be settled.
- Only one-block walls use the new pieces; stacked walls stay procedural (out of scope).
- A one-block wall never gets a battered base (`BatterRule` needs a stack above `batter_height`), so AC-5 was checked on a tower beside a wall.
- The dark strip beside the stair's top landing is from story 020; the bevel exposes slightly more of it.
- Draw calls were measured before the last changes to the pieces; one of six runs read about 500 instead of 478, unexplained.
