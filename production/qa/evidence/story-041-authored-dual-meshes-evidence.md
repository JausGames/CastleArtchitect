# Evidence: Story 041 — Authored wall modules (first slice, placeholder modules)

**Date**: 2026-12-06 · **Build**: DualGridPreview player, `--module-compare 1` · **Resolution**: 1600x900

## Retained captures (`production/qa/evidence/story-041-authored-dual-meshes/`)

Authored (placeholder modules) on the right, procedural on the left, in each image.

| Image | Shows |
|---|---|
| `straight-regular.png`, `straight-warped.png` | A straight wall run, one level high, on a regular and a warped quad; end cap closed |
| `outer-regular.png`, `outer-warped.png` | An outer corner as a closed box, panel rims meeting at the corner edge |
| `inner-regular.png`, `inner-warped.png` | An inner (L) corner matching the procedural footprint |
| `stacked-regular.png`, `stacked-warped.png` | A two-level wall; the level seam has no gap or double face |

`stamp.txt` hashes the changed files at capture time (all unchanged at close).

No gaps, flipped faces or stretching at the seams; the warped quads follow the skew.

## Sign-off

- [x] Approved — Art direction (placeholder modules read as a distinct masonry-style wall of one level height per level; real modelling replaces them) — lead, 2026-12-06
- [x] Approved — Technical (closed meshes, correct heights, module path used for Wall quarters, procedural fallback kept) — lead, 2026-12-06

## Deferred

- AC-5 feel at the normal game camera distance needs a playtest; the captures are close-ups at distance 2.0.
- BlockPlacementPreview and SiegePreview do not have the module set assigned, so walls there stay procedural.
