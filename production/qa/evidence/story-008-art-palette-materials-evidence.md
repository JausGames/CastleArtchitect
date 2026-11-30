# Evidence: Story 008 — Art pass, built-world palette and materials

**Date**: 2026-11-30 · **Render**: URP 17.3, Linear colour space · **Camera**: BuildingGallery scene, 1280x720

## Retained captures (`production/qa/evidence/story-008-art-palette-materials/`)

| Image | Shows |
|---|---|
| `gallery-04.png` | Compact house: terracotta roof variant, plaster walls, single Timber rim and framing |
| `gallery-08.png` | House, wall and tower: Kiln Stone wall and tower, Terracotta tower crown |
| `gallery-09.png` | Gate in wall: Kiln Stone wall, Timber gate door |
| `layout98-far-6u.png` | Restored 98-block layout (grid checksum 7067603127397822751 matched) at the ~6 unit camera |
| `layout98-wide.png` | Same layout, wider view: wall, houses and gate readable by silhouette |
| `timber-close.png` | Close view: one Timber colour on framing and window insets |
| `keep-close.png` | Keep with Verdigris cap |
| `plinth-edge.png` | Tabletop ground, inset grooves, bevelled plinth edge |

`stamp.txt` hashes the changed files at capture time. `ProjectSettings/GraphicsSettings.asset` was re-saved by the editor afterwards; no content was edited by hand.

## Sign-off

- [x] Approved — Art direction (palette, materials match art bible 4.1, 4.3, 6) — lead, 2026-11-30
- [x] Approved — Technical (bevels, groove and plinth geometry, URP and Linear render cleanly, ValidateSolver passes) — lead, 2026-11-30

## Deferred

- Groove weight and feel (dark, broken groove shadows at some angles): needs a playtest.
- CIELAB chroma of Terracotta (33) and roof variants BD8066 / B67462 (~31) exceeds the bible's "<= ~25"; the values are mandated or unchanged by the story.
