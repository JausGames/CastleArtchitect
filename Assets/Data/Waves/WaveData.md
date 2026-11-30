# WaveData.json schema

Read at runtime by `CastleArchitect.Siege.WaveSet.Parse` (Story 005, Brief MVP feature 5). Keys are snake_case.

| Key | Unit | Meaning |
|---|---|---|
| `walker.speed` | world units / second | Walking speed of the walker enemy. One grid quad is about 0.5 units across. |
| `walker.body_scale` | multiplier | Uniform scale of the placeholder capsule body. |
| `health.gate` | health points | Full health of a gate (an implied door). Gates are the weak points; keep this lowest. |
| `health.wall` | health points | Full health of a wall block. |
| `health.tower` | health points | Full health of a tower block. |
| `health.house` | health points | Full health of a house block. |
| `health.keep` | health points | Full health of the keep. At zero the wave is lost. Values below 1 are raised to 1. |
| `health.chip_below_fraction` | fraction 0 to 1 | A block shows chips once its remaining health is below this fraction of full. |
| `health.crack_below_fraction` | fraction 0 to 1 | A block shows cracks below this fraction. Keep it below the chip fraction. |
| `walker.health` | health points | Health of one walker (Story 007). At zero it dies as killed. Compare with `damage` in `TowerData.json`. |
| `walker.damage` | health points | Damage dealt to the attacked block, gate or keep per strike. |
| `walker.attack_interval` | seconds | Time between strikes; the first strike lands on arrival. |
| `walker.attack_range` | world units | The walker stops this far from the centre of the block or keep it attacks. |
| `waves[]` | | Waves in play order; list at least one. Later entries should escalate. |
| `waves[].enemy_count` | enemies | Walkers spawned during the wave. |
| `waves[].spawn_rate` | enemies / second | Spawn pace; 0 or less spawns the whole wave at once. |
