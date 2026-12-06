# BuildSettings (serialized on the placement controller in the scenes)

Read by `CastleArchitect.Building.BuildSettings`; tuned in the Inspector of the build scene.

| Field | Unit | Meaning |
|---|---|---|
| `_heightStepCount` | levels | Number of levels a point can hold (6). |
| `_maxOverhang` | grid steps | N of the reach rule (story 040, `SupportRule`): an air block is supported up to N grid steps, through blocks on its own level, from a point with something solid under it. Beyond that a derived column is added. A span of up to 2N points between two supports gets none. Currently 2. |

Column health is `health.column` in `WaveData.json` (see `WaveData.md`). Columns use the wall break cost in the pathfinding settings.
