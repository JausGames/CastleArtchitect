# Story 042 AC-7: rebuild time and draw calls

## Rebuild time (editor)

Same castle for both columns: the single-level, 24-point wall ring (points 3..7 square) on the regular 11x11 grid built by
`WallSeamValidation` (`Assets/Scripts/DualGrid/Editor/WallSeamValidation.cs`, method `Measure`). Unity 6000.3.10f1 editor (Mono,
batch mode), `Stopwatch`, 10 runs after one warm-up. Not a player profile. Figures are from the last validation run.

| | Before (procedural, no module set) | After (authored pieces) |
|---|---|---|
| Full rebuild of the view (`Bind`), median | 2.40 ms (min 2.30, max 2.53) | 3.67 ms (min 3.60, max 3.83) |
| One block placed, state plus view, median | 0.78 ms | 1.11 ms |
| Cell meshes | 33 | 33 |
| Sub-meshes (material slots) | 33 | 33 |
| Vertices | 792 | 2400 |
| Triangles | 396 | 1252 |

Earlier runs of the same command gave full rebuild 2.41 to 2.61 ms before (one outlier median of 5.13) and 3.72 to 4.14 ms after,
and one block placed 0.79 to 2.11 ms before and 1.13 to 1.99 ms after. The one-block figure is noisy. The full rebuild is about
1.1 to 1.5 ms slower with authored walls.

## Draw calls (player)

Measured in a development build of the Siege preview scene, same castle and camera (`--wall-walk-demo ring1`: the 24-point
single-level ring with its stair, crenels and the keep). `ProfilerRecorder` "Draw Calls Count", "SetPass Calls Count" and
"Triangles Count" in `ProfilerCategory.Render`, mean over 60 frames after 150 frames of settling, one process per run. Authored
walls off was done by clearing `DualCastleView._wallModules` after scene load. Whole frame, so it includes the ground, UI, shadow
passes and every other object.

| Run | Walls | Draw calls | SetPass calls | Triangles |
|---|---|---|---|---|
| 1 | on | 500.5 | 94.0 | 73664 |
| 1 | off | 477.6 | 88.0 | 68570 |
| 2 | on | 477.5 | 88.0 | 72834 |
| 2 | off | 477.6 | 88.0 | 68554 |
| 3 | on | 477.7 | 88.0 | 72832 |
| 3 | off | 477.6 | 88.0 | 68556 |

Run 1 "on" is higher than the repeats; I have no explanation (probably the frame state was still settling) and report it rather than
drop it. In the two repeats the draw calls are the same with walls on and off (477.5 to 477.7 against 477.6) and triangles rise by
about 4280 (68555 to 72833). These figures were taken before the last changes to the Blender script
(groove ramp and bevel fan; the per-piece maximum went from 39 to 49 triangles); the draw-call count does not depend on triangle
counts. The instrumentation (a runtime script and an editor build method) was deleted from the project afterwards.
