# BuildTools.json schema

Read at runtime by `CastleArchitect.Building.BuildToolSettings.Parse` (story 024, brief building-tool item 22). Tuning
for the painting tools: line, box, fill, mirror, eyedropper, copy/paste. A missing or non-positive value falls back to the
default in `BuildTools.cs`.

| Key | Meaning |
|---|---|
| `fill_max_cells` | Largest region one fill click may paint. A click whose empty region is bigger is not enclosed (outside the walls), and the fill is refused, so it never floods the map. |
| `box_max_cells` | Largest box a box drag or a Ctrl+drag selection may cover (counted filled). A bigger box is refused. |
| `clipboard_max_cells` | Most blocks one Ctrl+C keeps. |
| `snap_distance` | How far a mirrored or pasted cell centre may be from the nearest quad centre, in mean cell edge lengths, before that cell is dropped as off the board. |

Wired by `Castle Architect/Building/Create Preview Scene` (and so the Siege preview scene). A scene built before story 024
has no file and uses the defaults, with a warning in the log.
