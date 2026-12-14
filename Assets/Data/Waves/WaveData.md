# WaveData.json schema

Read at runtime by `CastleArchitect.Siege.WaveSet.Parse` (Story 005, Brief MVP feature 5). Keys are snake_case.

| Key | Unit | Meaning |
|---|---|---|
| `walker.speed` | world units / second | Walking speed of the walker enemy. One grid quad is about 0.5 units across. |
| `walker.body_scale` | half-height, world units | Half the walker's total height (story 010); 0.09 is 0.5 of a one-block wall (0.36), the top of art bible 3.3 range, for the ~24 px far-camera read. The look is in `SiegeLookData.json`. |
| `health.gate` | health points | Full health of a gate (an implied door). Gates are the weak points; keep this lowest. |
| `health.wall` | health points | Full health of a wall block. |
| `health.tower` | health points | Full health of a tower block. |
| `health.house` | health points | Full health of a house block. |
| `health.keep` | health points | Full health of the keep. At zero the wave is lost. Values below 1 are raised to 1. |
| `health.column` | health points | Full health of a support column (story 040), struck where it stands on the ground. When it breaks it stays broken for the Test phase and every block that no longer meets the reach rule falls. Between wall and tower. |
| `health.chip_below_fraction` | fraction 0 to 1 | A block shows chips once its remaining health is below this fraction of full. |
| `health.crack_below_fraction` | fraction 0 to 1 | A block shows cracks below this fraction. Keep it below the chip fraction. |
| `walker.health` | health points | Health of one walker (Story 007). At zero it dies as killed. Compare with `damage` in `TowerData.json`. |
| `walker.damage` | health points | Damage dealt to the attacked block, gate or keep per strike. |
| `walker.attack_interval` | seconds | Time between strikes; the first strike lands on arrival. |
| `walker.attack_range` | world units | The walker stops this far from the centre of the block or keep it attacks. |
| `gatehouse_health` | health points | Full health of a gatehouse (story 017): a gate with a tower at the end of each wall side. Higher than `health.gate`, so building one is a real choice. Values below 1 are raised to 1. |
| `gatehouse_fire_bonus` | damage multiplier | Multiplier on a shot's damage from either of the two towers flanking a gatehouse, at a walker attacking that gatehouse (story 017). 1.5 is half again as much; 1 is no bonus, below 1 is raised to 1. Stacks with the wall-flanking bonus in `TowerData.json`. |
| `keep_storey_blocks` | blocks | Blocks in the castle (the keep excluded; every block of a stack counts) that add one storey to the keep (story 023): `storeys = clamp(1 + floor(blocks / keep_storey_blocks), 1, keep_max_storeys)`. Values below 1 are raised to 1. The keep stops one storey lower where a block stands above it on its own point; it never removes a block. |
| `keep_max_storeys` | storeys | Most storeys the keep can have, and the level cap if lower. Values below 1 are raised to 1. |
| `keep_health_per_storey` | health points | Health the keep gains for each storey above the first, added to `health.keep` (which is the one-storey health). Max health is `health.keep + (storeys - 1) * keep_health_per_storey`; the remaining fraction is kept when the storeys change. Below 0 is raised to 0. |
| `batter_height` | blocks | Battered bases (story 019): a wall or tower on the ground is battered when MORE than this many blocks stand on it without a gap (support columns do not count). 3 means a 4-high stack is battered, a 3-high one is not. Below 0 is raised to 0. |
| `batter_width` | fraction 0 to 0.45 | How far a battered base's flared foot reaches into the empty quarter beside it, as a fraction of that quarter. Clamped to 0.45 at most so flares facing each other never meet; below 0 is raised to 0. |
| `batter_health_bonus` | fraction | Extra maximum health of a battered ground-level block: 0.5 is +50% (a 60-health wall becomes 90). The remaining health fraction is kept when a block gains or loses the batter. Below 0 is raised to 0. |
| `stair_health` | health points | Full health of a derived wall-walk stair (story 020), struck where it stands on the ground. It blocks the way like a wall (the wall break cost in the path search); when it breaks it stays broken for the Test phase. Between gate and wall. Values below 1 are raised to 1. |
| `drawbridge_health` | health points | Full health of a derived drawbridge (story 029), struck from the far bank while it is raised. It costs the path search the gate break cost; when it breaks it lies across the water and can be walked over for the rest of the wave. A little over a gate, so a moat roughly doubles the time at the gate. Values below 1 are raised to 1. |
| `waves[]` | | Waves in play order; list at least one. Later entries should escalate. |
| `waves[].enemy_count` | enemies | Walkers spawned during the wave. |
| `waves[].spawn_rate` | enemies / second | Spawn pace; 0 or less spawns the whole wave at once. |
