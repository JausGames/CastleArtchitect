# BuildTools.json schema

Read at runtime by `CastleArchitect.Building.BuildToolSettings.Parse` (story 024, brief building-tool item 22). Tuning
for the painting tools: line, box, fill, mirror, eyedropper, copy/paste. A missing or non-positive value falls back to the
default in `BuildTools.cs`.

| Key | Meaning |
|---|---|
| `fill_max_cells` | Largest region one fill click may paint. A click whose empty region is bigger is not enclosed (outside the walls), and the fill is refused, so it never floods the map. |
| `box_max_cells` | Largest box a box drag or a Ctrl+drag selection may cover (counted filled). A bigger box is refused. |
| `clipboard_max_cells` | Most blocks one Ctrl+C keeps. |
| `snap_distance` | How far a mirrored or pasted cell centre may be from the nearest quad centre, in mean cell edge lengths, before that cell is dropped as off the board. On grid points (story 038) it applies to paste only: each pasted block snaps to the nearest grid point and is dropped when that is farther than this many mean edge lengths. Mirror on grid points snaps inside the containing quad and skips when the snap is farther than half the shortest incident edge (fixed by the story, not tunable). |

Wired by `Castle Architect/Building/Create Preview Scene` (and so the Siege preview scene). A scene built before story 024
has no file and uses the defaults, with a warning in the log.
