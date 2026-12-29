# WaveData.json schema

Read at runtime by `CastleArchitect.Siege.WaveSet.Parse` (Story 005, Brief MVP feature 5). Keys are snake_case.

A file is refused, with a message that names the key, when a key below is missing, a wave names a unit type that does not exist,
`strikes` holds another value, or a wave's `formation` is empty or names a side that is not 0 to 5 or `"any"` (story 075). Exceptions: the `health` block and the single keys after it are read as before, missing as zero. The
format before story 071 (a `walker` block with the six walker keys, waves of `enemy_count`) still loads, as walkers only, with no
armour, and logs one line; a file may mix the two wave forms.

**Units (story 071).** `units` holds one entry for each of the seven types: `walker`, `runner`, `brute`, `ram`, `climber`, `sapper`,
`archer`. Every entry has every key below except the five that name one behaviour, each required on the type that has it. The
walker's values are the game's from before story 071; the other six are the first guesses from
`production/qa/balance-2026-12-23.md` §3, to be tuned by stories 072 to 074. The runner and brute behave as walkers with their own
numbers (the brute's armour does the rest); the ram and sapper have their behaviour from story 072, the climber and archer from story
073; the distraction keys drive story 074's raids (the `distraction` block below). The archer's range 1.6 and damage 2 (from 2.0 and 4) are the owner's
pick of 2026-12-24 for the rule "archers shoot the nearest tower in range": in the model of the balance report, §8, they leave a walled
castle 14.0 waves and tower spam 6.0. Range is a cliff: above a 1-high tower's 1.5 archers outrange low towers, at 1.5 or below the rule
changes almost nothing; damage sets how hard the walled castle is.

| Key | Unit | Meaning |
|---|---|---|
| `units.<type>.speed` | world units / second | Walking speed. One grid quad is about 0.5 units across. |
| `units.<type>.body_scale` | half-height, world units | Half the unit's total height (story 010); the walker's 0.09 is 0.5 of a one-block wall (0.36), the top of art bible 3.3 range, for the ~24 px far-camera read. The look is in `SiegeLookData.json`. |
| `units.<type>.health` | health points | Health of one unit (Story 007). At zero it dies as killed. Compare with `damage` in `TowerData.json`. |
| `units.<type>.armour` | health points | Taken off every hit the unit receives, never below `armour_min_damage`. 0 is no armour: every hit counts whole. |
| `units.<type>.damage` | health points | Damage dealt to the attacked block, gate or keep per strike. |
| `units.<type>.attack_interval` | seconds | Time between strikes; the first strike lands on arrival. |
| `units.<type>.attack_range` | world units | The unit stops this far from the centre of the block or keep it attacks. |
| `units.<type>.strikes` | `"any"` or `"gates_walls"` | What the unit may strike. `any`: every block, gate and the keep. `gates_walls` (the ram, story 072): gates, gatehouses, drawbridges, walls and columns only; its route goes round houses and towers while any other route exists, and it never strikes a house, a tower or the keep. |
| `units.<type>.distraction_threshold` | distraction score | Score past which the unit turns on a building near its route (story 074); with a hit weight of 1, about the hits it takes before it turns. 0 means it never turns aside (the ram). |
| `units.<type>.distraction_variation` | fraction 0 to 1 | Each unit's threshold varies by up to this fraction of the type's, either way (story 074): `threshold x (1 + variation x (2u - 1))`, u drawn once per unit from a random stream seeded per wave, in spawn order. |
| `units.<type>.group_size` | units, 1 or more | Story 074: most units of this type on one raid (one building). A unit whose type already has this many on the building does not divert to it, whether its own score or a call tipped it. Required on every type. |
| `units.ram.gate_multiplier` | multiple | Story 072: damage of one strike at a gate, gatehouse or drawbridge is `damage` times this (4 x 5 = 20). Optional on the other types (1). |
| `units.ram.idle_give_up_seconds` | seconds | Story 072: how long the unit may stand in front of something it may not strike (a house, a tower, the keep) before it gives up and leaves the field; not a kill. 0 waits for ever. Required on `ram`, optional on the others (0). |
| `units.sapper.blast_keep_damage` | health points | Story 072: a unit with this above 0 is a sapper. On reaching the first block on its route it destroys it whatever its health, then is gone (not a kill; the block counts as a breach in the Review report). With no block on its route it hurts the keep by this much. Required on `sapper`, optional on the others (0). |
| `units.climber.climb_time_per_level` | seconds | Story 073: a unit with this above 0 is a climber. It goes over a wall (every block of the point wall masonry; never a tower, house, gate or the keep) instead of breaking it, taking this long per block level on the way up (1.5: a 1-high wall 1.5 s, a 3-high 4.5 s). The path search prices a level as the ground it would walk in that time (this times `speed`, in average grid edges, at the open cost), and climbs only where that is cheaper than breaking or going round. `SiegeDirector.ClimbLimit` caps the height climbed (no cap by default; story 083's reward lowers it; 0 makes it a walker). Required on `climber`, optional on the others (0). |
| `units.archer.attack` | `"melee"` or `"ranged"` | Story 073: `ranged` (the archer) stops for the nearest tower within `attack_range` of where it stands, even off its route and over walls, and shoots it until it breaks; with no tower in range it shoots what blocks its route, the keep included, from `attack_range`. Its strikes are shots, the tower shot recoloured (`SiegeLookData.json` `unit_looks` `shot_tint`), that land when they arrive. Required on `archer`, optional on the others (`melee`). |
| `armour_min_damage` | health points | The least a hit does to an armoured unit: a hit is `max(hit - armour, min(hit, armour_min_damage))`, so armour never makes a hit stronger. |
| `distraction` | | Story 074: the distraction score that makes the siege organic. Required whenever the `units` table is there (an old-format file plays without distraction). Every key below is required. The building kinds: a column counts as `wall`; a gatehouse and a drawbridge count as `gate`; the keep is never a distraction target. Only ground-level blocks count. |
| `distraction.near_radius` | world units (grid XZ) | A unit gains score toward each building whose grid point is within this distance of it, every second it is there (0.8 is about 1.5 grid steps). Only while it walks its route, not during a raid or its cooldown, never toward the block it is striking right now, and only toward kinds its type may strike (a ram: gates and walls). |
| `distraction.near_weight.tower` | score / second | Score a second near a tower. |
| `distraction.near_weight.house` | score / second | Score a second near a house: the lures. |
| `distraction.near_weight.wall` | score / second | Score a second near a wall or column. |
| `distraction.near_weight.gate` | score / second | Score a second near a gate, gatehouse or drawbridge. |
| `distraction.hit_weight` | score / hit | Score toward a tower each time that tower's shot hits the unit (when its type may strike towers). With 1, a type's `distraction_threshold` reads as the hits it takes before it turns; with 2 (story 087), half that. |
| `distraction.fade_per_second` | 1 / second | Every score fades exponentially: score x exp(-fade x seconds). 0.15 halves a score in ln 2 / 0.15 = 4.6 s. Scores below 0.001 are dropped. |
| `distraction.cooldown_seconds` | seconds | After a raid ends (its target broke) or the unit gives up, every score of the unit is cleared and for this long it gains no score and diverts to nothing (no bouncing between targets). |
| `distraction.give_up_path_cost` | path cost | A unit drops a target whose approach costs more than this: the cost of its path from where it stands to the target, the target itself free and the one block it breaks into the target's building (the block right before the target on the path) not counted, because a house is always ringed by blocks. 40 is below a wall's break cost (50), so a raid never breaks through a wall to reach a house inside it. |
| `distraction.raid_call_radius` | world units (grid XZ) | When a unit diverts, it calls every other unit within this distance on its route (not raiding, not cooling down, threshold above 0, allowed to strike the target, its type's group on the target not full). |
| `distraction.raid_call_points` | score | A called unit at distance d gains `raid_call_points x chain_factor^depth x (1 - d / raid_call_radius)` toward the target, the nearest the most; one its own threshold passes joins the raid and calls in turn, one step deeper. The unit that diverted on its own score is depth 0. |
| `distraction.raid_call_chain_factor` | multiple, 0 to 1 | Each step of the call chain multiplies the call points by this (owner decision 2026-12-24): a joiner calls too, but weaker. |
| `health.gate` | health points | Full health of a gate (an implied door). Gates are the weak points; keep this lowest. |
| `health.wall` | health points | Full health of a wall block. |
| `health.tower` | health points | Full health of a tower block. |
| `health.house` | health points | Full health of a house block. |
| `health.keep` | health points | Full health of the keep. At zero the wave is lost. Values below 1 are raised to 1. |
| `health.column` | health points | Full health of a support column (story 040), struck where it stands on the ground. When it breaks it stays broken for the Test phase and every block that no longer meets the reach rule falls. Between wall and tower. |
| `health.chip_below_fraction` | fraction 0 to 1 | A block shows chips once its remaining health is below this fraction of full. |
| `health.crack_below_fraction` | fraction 0 to 1 | A block shows cracks below this fraction. Keep it below the chip fraction. |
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
| `formation_window` | seconds | Story 075: every group of a wave starts within this many seconds of the wave's start; group g (from 0) of N starts at g x window / N (1.5 with three groups: 0, 0.5 and 1 s). Also the window of the attack sides set from outside (Sandbox, story 078) and of generated waves (story 084). Required when any wave has more than one group; below 0 refuses the file. Absent, it is 0: every group at once. |
| `waves[]` | | Waves in play order; list at least one. Later entries should escalate. |
| `waves[].mix` | | The wave's units (story 071): a list of `{ "type", "count" }`, spawned in list order, every unit of one entry before the next. |
| `waves[].mix[].type` | unit type | One of the seven `units` names; any other name refuses the file. |
| `waves[].mix[].count` | units | Units of that type in the wave; 0 or more. |
| `waves[].enemy_count` | enemies | Old format, read only when `mix` is absent: that many walkers. |
| `waves[].spawn_rate` | units / second | Spawn pace across the whole mix; 0 or less spawns the whole wave at once. With several groups each spawns at `spawn_rate / N`, so the wave's whole pace stays `spawn_rate`; 0 or less spawns each group whole at its start. |
| `waves[].formation` | | Story 075, optional: how the wave arrives, a list of groups `{ "side" }`. Absent, the wave is one column from any side, as before story 075 (the five preset waves have none). One group is one column from that side; several groups come at once from their sides, each starting within `formation_window`, never one after another. Each type's count of the mix is split evenly over the groups, the remainder to the first groups (7 walkers in 3 groups: 3, 2, 2); within a group the mix spawns in list order. An empty list refuses the file. |
| `waves[].formation[].side` | `0` to `5` or `"any"` | The side of the board the group comes from: its spawn points are the border points of that edge of the hex outline. Side 0 faces 30 degrees from +X toward +Z, counting counter-clockwise seen from above: 1 is the +Z (back) edge, 4 the -Z (front) edge (`CastleArchitect.Pathfinding.BoardSides`). `"any"` takes the cheapest route from the whole border, as a column does. Any other value refuses the file. |

## Endless waves (`endless`, story 084)

Optional. With it, every Siege wave is generated; without it, Siege plays the `waves` in order and then repeats the last one (story
082). Sandbox does not read it. Present, every key below is required and a value out of range refuses the file; it also needs the
`units` table, and `formation_window` when any wave has more than one group. Values from `production/qa/balance-2026-12-23.md` §4
and §5, tuned by story 087.

In generated waves the `waves[]` list is the opening: wave `N` up to the number of preset waves `L` takes the unit count of preset
wave `N` as its budget and its `spawn_rate` as its rate; past `L` the last preset wave is the base. The preset's `mix` types and
`formation` are not used there: the generator splits the budget over the types and sets the groups. The formulas are in the doc
comment of `WaveGenerator` (`Assets/Scripts/Siege/WaveGenerator.cs`). With `k = max(0, N - L)`:

- `budget = count of preset wave min(N, L) x count_growth^k` (x `boss_budget_multiplier` on a boss wave)
- `spawn_rate = min(rate of preset wave L + rate_step x k, rate_cap)` past the preset
- `unit_health = health x (1 + health_step x k)`, `unit_damage = damage x (1 + damage_step x k)`
- `share = min(share_cap, share_cap x (N - first_wave + 1) / share_ramp_waves)`, walkers the rest;
  `count = share x budget / threat`, rounded down, then one more by largest remainder while the spent threat stays within
  `budget + 0.5`

A type with a small share can round to no unit: with the shipped values the brutes are introduced at wave 4 but the first one comes
at wave 5.

| Key (in `endless`) | Unit | Meaning |
|---|---|---|
| `count_growth` | multiple, above 0 | Each wave past the preset multiplies the budget by this once more. |
| `rate_step` | units / second, 0 or more | Spawn rate added per wave past the preset. |
| `rate_cap` | units / second, above 0 | The fastest spawn rate past the preset. |
| `health_step` | fraction, 0 or more | Unit health added per wave past the preset (0.08 is +8% of the type's health each wave). |
| `damage_step` | fraction, 0 or more | Unit damage added per wave past the preset, a sapper's blast included. |
| `share_ramp_waves` | waves, 1 or more | Waves a new type's share takes to reach its cap. |
| `boss_every` | waves, 1 or more | Every this many waves is a boss wave (5: waves 5, 10, 15 and on). |
| `boss_budget_multiplier` | multiple, above 0 | Multiplier on a boss wave's budget. |
| `boss_shares.brute`, `boss_shares.ram` | fraction 0 to 1 | The least share of a boss wave these types take once introduced. |
| `boss_groups` | 1 to 6 | Formation groups of a boss wave. |
| `groups_by_wave` | list | Formation groups of the other waves: `{ "from_wave", "groups" }`, the first from wave 1, each next from a higher wave; a step holds until the next one. |
| `groups_by_wave[].from_wave` | wave number, 1 or more | First wave the step holds for. |
| `groups_by_wave[].groups` | 1 to 6 | Groups from that wave. One group comes from any side; several come from that many sides, taken from an order of the six shuffled from the run seed and the wave number, unreachable sides skipped (with fewer reachable sides there are fewer groups). |
| `max_units` | units, 1 or more | Most units in a wave. A larger wave is scaled down to this and every unit's health multiplied by `count / max_units`. |
| `units.walker.threat` | walker-equivalents, above 0 | Cost of one walker in the budget. Walkers come from wave 1 and take what the other types' shares leave. |
| `units.<type>.first_wave` | wave number, 1 or more | First wave the type has a share of; rewards that need the type are offered from this wave. Required for the six types other than `walker`. |
| `units.<type>.share_cap` | fraction 0 to 1 | Most of a wave's budget the type takes. The caps (or a type's boss share where higher) add up to 1 at most. |
| `units.<type>.threat` | walker-equivalents, above 0 | Cost of one unit of the type in the budget. |

## Story 087 tuning (2026-12-29)

| Key | Was | Now |
|---|---|---|
| `distraction.near_weight.tower` | 1.0 | 2.0 |
| `distraction.hit_weight` | 1.0 | 2.0 |
| `gatehouse_health` | 60 | 240 |

Measured with the balance harness (`--siege-balance`, report `production/qa/balance-2026-12-29.md`), 8 maps per castle, the
walled castle against a tower-spam castle of the same credits.

- **Distraction toward towers doubled.** Units now turn on a tower after half the time near it, or half the hits from it.
  A castle of lone towers along the route draws far more raids than a few towers behind a wall, so this costs the spam
  more than the walled castle: the spam fell 1.4 waves sooner, the walled castle 1.0. It also brings the walled castle's
  fall closer to the target wave, 20 (AC-2).
- **Gatehouse health 60 to 240.** At 60 a gatehouse broke as fast as a wall block (60) and the gate was the cheapest way
  in. At 240, four wall blocks' worth, it costs a gatehouse's 25 credits and two towers to build and repays them. `health.gate`
  stays 25: a plain gate is still the weak point (100 for the gate as well moved the walled castle by under half a wave).
- **Not changed, tried:** tower health (50 and 120), archer damage (4) and range (1.9, and 2.1, past a two-high tower's 2.0, where both castles
  fell by waves 9 to 11), unit share caps (more sappers, fewer climbers or rams), gatehouse fire bonus
  (2.5). Each moved both castles together or made the walled castle worse.
