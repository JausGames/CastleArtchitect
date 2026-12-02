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

Run-to-run noise is large (paint time varied 10–23 ms between runs), but the solve is ~2.5x the story 013
baseline from the 021 merge on. 022 adds nothing measurable. Fails the ≤10% criterion of 021 (and so far 022).
Pre-021 view could not be re-timed in place (it no longer compiles against 021's `HealthDamageView`).

## Screenshots (Siege preview player, `--wave-demo`, `Assets/Scripts/Siege/WaveDemoStage.cs`)
- 018 `01-flank-hover.png`: tower beside a 2-level wall, hovered; 4 flanked wall cells outlined in Chalk. OK.
- 021 `01-walltop.png`, `02-walltop-close.png`, `03-walltop-back.png`, `04-tower-close.png`:
  arrow slits OK; machicolations under the 5-level tower's parapet OK.
  **BUG**: the timber hoarding on the 3-level wall appears only on the two end cells (wrapping the free ends);
  neither long face of the middle cells gets a gallery, so galleries of neighbouring cells do not meet (criterion 2).
- 022 `01-houses.png`, `02-house-against-wall.png`: hipped compact block, L/T houses with valleys, ridge chimneys,
  windows and doors. OK. Stone base vs timber style not distinguishable at this distance; terrace (timber) style not staged.
- 028 `01-terrain-hill.png`, `02-terrain-castle.png`, `03-terrain-walkers.png`: stepped clay terraces, 3 rocks, castle on
  the hilltop on terrain-level ground, walkers approaching and towers firing in Test. OK.

## Not covered
- 024 painting tools and 027 save/load UI: interactive (drag, keys, dialogs); no scripted staging exists. Needs a hands-on
  playtest or demo hooks.
- 021 hoarding burn-through by damage tier; 022 chimney count sweep; 018 damage-per-hit comparison.
