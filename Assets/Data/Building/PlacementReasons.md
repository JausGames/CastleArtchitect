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

## Story 029 notes

`Water` is returned for a block or keep placed on or above a water point. The others are returned when the Moat tool cannot dig:
`AlreadyWater`, `MapBorder`, `RockCannotBeDug`, `UnevenGround` (the cells around the point are at different terrain levels), and
`KeepInTheWay`, `BlockInTheWay` and `ColumnInTheWay` (something stands on the point, at any level).

## Story 040 notes

`NothingToHoldIt` ("Nothing to hold it up") is returned for a block above level 0 with nothing solid under its point (block or
column) and no block on a neighbouring point of its own level. `KeepNeedsSolidGround` is returned for a keep above level 0 with no
block directly under it.

## Story 080 notes

`NotEnoughCredits` ("Not enough credits") is returned in Siege when an edit, undo or redo costs more credits than the player
has (`CreditLedger`). The hover adds the numbers after the line: "Not enough credits: 24 needed, 18 left". The line stays
short because the numbers do not count against `max_length`.

## Story 081 notes

`ClosedWallNeedsGate` ("A closed wall needs a gate") is Test's refusal, not a placement's: placing never returns it. A ring of
blocks with no gate leaves no way from the board edge to the keep (`GateRule`), so `SiegeDirector.StartWave` refuses, in Siege and
in Sandbox, and the phase panel shows this line under its chips (read through `PlacementHoverPreview.Line`). When water alone cuts
the keep off, the water line shows instead.
