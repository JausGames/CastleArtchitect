# PlacementReasons.json schema

Read at runtime by `CastleArchitect.Building.PlacementReasons.Parse` (story 016, brief building-tool item 14). The hover
shows one of these lines next to the cursor when a placement or repaint is refused. They are data so they can be
localised later.

| Key | Meaning |
|---|---|
| `max_length` | Longest allowed line, in characters (40: one line in the clay tooltip). |
| `reasons[].id` | A `PlacementRefusal` value name in `PlacementRefusal.cs`, exactly. |
| `reasons[].text` | The line the player reads. Sentence case, no full stop, at most `max_length` characters. |

Every `PlacementRefusal` value except `None` needs a line. `Castle Architect/Building/Validate Placement Reasons` fails on
a value with no line, a line that is empty or too long, an `id` that names no value, or a value no test scenario
produces. A story that adds a refusal (battered bases, terrain) adds the value, its line here and its scenario.

## Story 040 notes

`NothingToHoldIt` ("Nothing to hold it up") is returned for a block above level 0 with nothing solid under its point (block or
column) and no block on a neighbouring point of its own level. `KeepNeedsSolidGround` is returned for a keep above level 0 with no
block directly under it.
