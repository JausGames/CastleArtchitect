# WaveData.json schema

Read at runtime by `CastleArchitect.Siege.WaveSet.Parse` (Story 005, Brief MVP feature 5). Keys are snake_case.

| Key | Unit | Meaning |
|---|---|---|
| `walker.speed` | world units / second | Walking speed of the walker enemy. One grid quad is about 0.5 units across. |
| `walker.body_scale` | multiplier | Uniform scale of the placeholder capsule body. |
| `waves[]` | | Waves in play order; list at least one. Later entries should escalate. |
| `waves[].enemy_count` | enemies | Walkers spawned during the wave. |
| `waves[].spawn_rate` | enemies / second | Spawn pace; 0 or less spawns the whole wave at once. |
