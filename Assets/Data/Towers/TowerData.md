# TowerData.json schema

Read at runtime by `CastleArchitect.Siege.TowerFireSettings.Parse` (Story 007, Brief MVP feature 7). Keys are snake_case.
A tower is a cell the castle classifies as a tower; its height is the number of blocks in its column.

| Key | Unit | Meaning |
|---|---|---|
| `base_range` | world units | Range of a tower one block high. One grid quad is about 0.5 units across; one block is 0.36 units tall. |
| `range_per_height_step` | world units | Range added for each block of height above the first: range = `base_range` + this * (height - 1). |
| `fire_rate` | shots / second | Shots per tower. 0 or less means towers never fire. |
| `damage` | health points | Damage one shot deals to the walker it hits. Compare with `walker.health` in `WaveData.json`. |
| `projectile_speed` | world units / second | Travel speed of a shot. A shot that arrives after its target died hits nothing. |
| `projectile_size` | world units | Diameter of the shot sphere. Visual only. |
| `flank_damage_bonus` | fraction of `damage` | Story 018. A tower flanking a wall deals `damage` * (1 + this) to a walker standing next to that wall (in a quad sharing an edge with a flanked wall cell). 0 turns the bonus off. |
| `flank_min_projection` | cell depths | Story 018. How far beyond a wall cell's outer face (the sides looking toward the nearest map edge) the tower's centre must stand to flank it, in depths of that wall cell across the face. A tower right outside the wall stands about 1 beyond it, one in line with the wall 0, one on the inner face -1. Below 1 so slightly irregular quads still count. |

## Flanking (story 018)

A tower flanks a wall when it touches the wall (shares an edge or a corner with one of its ground wall cells) and
projects beyond the wall's outer face by at least `flank_min_projection`. It flanks every edge-connected wall cell within
its ground reach (the range ring's radius) whose outer face it projects beyond, so a corner tower set out diagonally
flanks both walls, and a tower beside one wall's end flanks that wall but not the one it stands in line with. Hovering
a flanking tower outlines its flanked wall cells in Chalk on the ground (`FlankingRule`, `TowerRangeView`).
