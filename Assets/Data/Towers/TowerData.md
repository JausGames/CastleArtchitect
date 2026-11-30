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
