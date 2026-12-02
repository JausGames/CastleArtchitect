# Waves 1–2 test pass — 2026-12-02

Merged `main` (stories 018, 021, 022, 024, 027, 028), plus the terrain ground-level fix in `TileSolverView.cs`
(story 028 question 1: house doors, foundations, ground storeys, terrace and wall-return checks now use
`CastleState.IsGroundLevel` / `GroundLevel` instead of level 0).

## Automated
| Check | Result |
|---|---|
| Compile (Unity 6000.3.10f1, batchmode) | PASS, no compiler errors |
| EditMode tests (`editmode-results.xml`) | PASS 42/42 (pathfinding incl. 8 terrain tests, flanking, save/load 19) |
| `GridPreviewBuild.ValidateGrid` | PASS (1156 quads, checksum 20FA23C8E7666F97) |
| `BlockPlacementPreviewBuild.ValidatePlacement` | PASS |
| `TileSolverPreviewBuild.ValidateSolver` | PASS functionally; timing OVER BUDGET (below) |
| `PlacementReasonsValidation.Validate` (016 + rock / raised ground) | PASS |

## Solver timing (100-cell connected ground stroke, batchmode)
| Build | Solve |
|---|---|
| Story 013 baseline (validation.log) | 17.7 ms |
| `TileSolverView` after 021 merge (cbd7364) | 46.8 ms |
| after 022 merge (36cfd24) | 45.7 ms |
| current main, run 1 / run 2 | 72.6 / 45.8 ms |

Run-to-run noise is large (paint time varied 10–24 ms between runs; a later pair on main gave 46.1 / 43.3 ms).
**Correction:** the first reading of this table blamed the 021 merge. That is wrong: the `solve` figure times
`TileSolverModel` only, not `TileSolverView`, so 021's and 022's view code cannot account for it. Review of every
wave 1–2 diff on the model path (016, 024, 028) found only O(1) additions (terrain level lookups). A pre-wave-1
comparison build was attempted and failed to compile in batchmode, so no bisect point exists. The ~2.5x slowdown
against story 013 is **unexplained**; it is recorded under TD-009 and needs a profiler pass, not a guess.

## Screenshots (Siege preview player, `--wave-demo`, `Assets/Scripts/Siege/WaveDemoStage.cs`)
- 018 `01-flank-hover.png`: tower beside a 2-level wall, hovered; 4 flanked wall cells outlined in Chalk. OK.
- 021 `01-walltop.png`, `02-walltop-close.png`, `03-walltop-back.png`, `04-tower-close.png`:
  arrow slits OK; machicolations under the 5-level tower's parapet OK.
  **BUG (fixed)**: the timber hoarding on the 3-level wall appeared only on the end cells. Cause: outer faces were
  tested on the cell's axis-aligned core faces, so bend and diagonal cells found no outer face and returned early.
  Fix: galleries now run along each joined wall arm, on the side that faces the spawn edge (`OuterFaceMinCosine` −0.25),
  with a short end run on free ends. Re-shot as `05-hoarding-fixed-front.png`, `06-hoarding-fixed-back.png`,
  `07-hoarding-fixed-top.png` (top view: gallery continuous along all four high cells, bend included) and
  028 `04-terrain-castle-after-fix.png`. Galleries of neighbouring cells now meet (criterion 2).
- 022 `01-houses.png`, `02-house-against-wall.png`: hipped compact block, L/T houses with valleys, ridge chimneys,
  windows and doors. OK. Stone base vs timber style not distinguishable at this distance; terrace (timber) style not staged.
- 028 `01-terrain-hill.png`, `02-terrain-castle.png`, `03-terrain-walkers.png`: stepped clay terraces, 3 rocks, castle on
  the hilltop on terrain-level ground, walkers approaching and towers firing in Test. OK.

## Not covered
- 024 painting tools and 027 save/load UI: interactive (drag, keys, dialogs); no scripted staging exists. Needs a hands-on
  playtest or demo hooks.
- 021 hoarding burn-through by damage tier; 022 chimney count sweep; 018 damage-per-hit comparison.
