# Story 031 — dual-grid sandbox: run notes (2026-12-03)

Player: `Builds/DualGridPreview/DualGridPreview.exe` (built by `DualGridPreviewBuild.BuildPreviewPlayer`), staged with
`--dual-demo NAME` (`Assets/Scripts/DualGrid/DualGridDemoStage.cs`), captured by `ScreenshotOnArg`. Logs: `log-*.txt`.
Layouts are placed through `DualGridState` directly, not by mouse clicks.

| Shot | Shows | Criteria |
|---|---|---|
| 01-wall-l.png | straight wall run and an L with an outside and an inside corner; no seam at shared edges | AC-5, AC-6 |
| 02-courtyard.png | closed 2-level ring with an open centre | AC-6 |
| 03-diagonal.png | two diagonal corners of one quad: two masses touching at the quad centre | AC-6 |
| 04-valence.png | top-down: block on a valence-3 vertex (3 quads, 6 cells changed), hover region on a valence-5 vertex | AC-4, AC-8 |
| 05-border.png | border vertex (2 incident quads) plus two border neighbours; mass ends flush and closed at the grid edge | AC-9 |
| 06-stepped.png | 3 / 2 / 1-level columns: stepped wall, roofs only on each column's top | AC-12 |
| 07-floating.png | 3-stack with the middle removed: top stays, underside visible from below | AC-13 |
| 08-undo.png | end state of the undo/redo run | AC-14 |

**Undo/redo (AC-14):** 6 placements + 1 removal, then 6 undos and 6 redos; occupancy matched the snapshot at every
step — `EVIDENCE undo/redo 6 steps each way: PASS` (log-undo.txt).

**Main game unaffected (AC-16):** EditMode suite 42/42 passed (`editmode-results.xml`); `ValidateSolver()` logged
"Tile solver validation passed". Main build scene was not opened by hand.

**Not observed:** mouse picking (ground / top / side clicks, refusals in play), byte-identical determinism (AC-15),
a mesh-closure check (AC-10) — no automated tests at qa.level minimal.
