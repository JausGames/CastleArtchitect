# Evidence: Story 044 — Bevelled wall details

**Render**: URP, SiegePreview player · **Resolution**: 1280x720

## Retained captures (`production/qa/evidence/story-044-bevelled-wall-details/`)

| Image | Launch | Shows |
|---|---|---|
| `01-ring.png`, `02-ring2far.png` | `--wall-walk-demo ring`, `ring2far` | Two-block ring with bevelled crenels, near and far |
| `03-crenel-outer.png`, `04-crenel-inner.png` | `--wall-walk-demo crenelout`, `crenelin` | Crenels close up at an outer and an inner corner |
| `05-ring-walls-off.png`, `06-crenel-outer-walls-off.png` | as 01 and 03, authored walls off | The old look, for comparison |
| `07-ring-stair.png`, `14-ring2-stair-far.png` | ring views | Two-block ring with its stair, near and far |
| `08-door-close.png` | `--wall-walk-demo doorclose` | Tower door: stone frame, three planks |
| `09-stair3.png`, `10-stair3-cutaway.png` | `stair3`, `stair3cut` | Three-block stair, and a cutaway through it |
| `12-batter-outer-corner.png`, `13-batter-inner-corner.png` | `batterout`, `batterin` | Four-block battered wall at an outer and an inner corner |
| `12b-batter-outer-corner-walls-off.png` | as 12, authored walls off | The same inner-corner edge with the procedural flares |
| `15-damaged-wall-siege.png` | siege view | Damaged wall, broken stack and rubble during a siege |
| `11`, `16`, `17`, `18` (`*-walls-off*.png`) | authored walls off | Ring, four-block ring with flares, tower door: the old look |

`validation.log` (WallSeamValidation, 1243 PASS), `access-validation.log` (AccessValidation, 83 PASS), `performance-and-pipeline.md`.

## Sign-off

- [x] Approved — Crenel look after slice 1 (AC-8, first gate): single-facet smooth bevels, one L-shaped corner crenel, bevels shrinking together on very short sides (`_bevelShare` 0.9) — project owner, 2026-12-15
- [x] Approved — Door frame: own smaller bevel (0.012), one straight frame across the chord — project owner, 2026-12-15
- [x] Approved — Final look (AC-8, second gate): crenels, stairs, stone door frame with planked door, battered bases with rounded ledge (shots 01–18) — project owner, 2026-12-15
- [x] Decided — Inner-corner edge in shot 12 (also present with procedural flares, 12b): the flare ledge and bevels scale with run width — project owner, 2026-12-15
- [x] Accepted — Small ledge shoulder left at the inner corner in shot 12 (`_flareLedgeShare` 0.5) — project owner, 2026-12-15
