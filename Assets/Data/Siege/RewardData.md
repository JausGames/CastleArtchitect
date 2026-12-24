# RewardData.json schema

Read at runtime by `CastleArchitect.Siege.RewardSettings.Parse` (story 083, brief item 39). Every reward value lives here,
none in C#. Keys are snake_case. Starting values come from the balance review `production/qa/balance-2026-12-23.md`,
section 6 (the "suggested value" column); story 087 tunes them. The same file serves Siege (offers) and Sandbox (story 079
switches rewards on and off through `RunRewards.Set`).

## How rewards play

- After each survived Siege wave, `RewardOffer` shows `offer_size` different rewards, drawn from a stream seeded by the run
  seed and the offer's number (the waves survived). The same run offers the same cards; rerolling one offer never moves the
  next. A reward is not offered when it is already held at `max_stacks`, or when it names `needs_units` and none of those
  unit types has appeared in the waves played so far (the next wave included).
- The player picks one. Continue stays locked until a pick. A pick adds one stack; a timed reward starts its `waves` again.
- **Reroll** draws new cards (none of the shown ones while enough others exist). The nth reroll of an offer (counting from 0)
  costs `reroll_cost + reroll_step × n`. A *Quartermaster* reward (`reroll_discount`) makes the first `value × stacks` rerolls
  free and takes `value2` off the rest, rounded up.
- A reward lasts the run, or `waves` cleared waves counted from the next wave. A cleared wave also pays `wave_income`
  (economy file) plus the income rewards plus interest, repairs everything for free when *free_repair* is held, and only then
  counts the timed rewards down.
- Tower rewards read at the moment a shot lands or a tower fires, so a pick takes effect at once. Health rewards change the
  piece's full health and keep its damage as a fraction.

## Keys

| Key | Unit | Meaning |
|---|---|---|
| `offer_size` | cards | Rewards in an offer. 1 or more. |
| `reroll_cost` | credits | The first reroll of an offer. |
| `reroll_step` | credits | Added for each reroll already made in the same offer. |
| `interest_cap` | credits | The most interest adds after one wave. |
| `burn_tick_seconds` | seconds | Time between the damage ticks of fire arrows. Above 0. |
| `rewards[]` | | The list, in the order the data file offers it (also the order of the Sandbox list). |

## Reward keys

| Key | Meaning |
|---|---|
| `id` | Stable key: saves, Sandbox toggles, tests. Unique. |
| `effect` | What it does, one of the effects below. |
| `category` | Attack, Defence, Economy or For a few waves: the card's footer tag, unless it is timed (then "1 WAVE"). |
| `name`, `body` | The card's title and text. The body may use `{pct}` (`value` × 100), `{pct2}` (`value2` × 100), `{n}` (`value`) and `{n2}` (`value2`). |
| `value`, `value2` | The effect's numbers, see below. A fraction is 0.10 for 10 %. |
| `max_stacks` | Times it can be taken. 1 means it does not stack. Default 1. |
| `waves` | Cleared waves it lasts after it is taken. 0 (or missing) means the whole run. |
| `unit_types` | Unit types an effect keyed by type applies to (piercing: `brute`, `ram`). |
| `needs_units` | Offered only once one of these unit types has appeared in the waves played so far. |

## Effects

| `effect` | `value` | `value2` | Stacks |
|---|---|---|---|
| `tower_damage` | + fraction of tower damage | | add |
| `tower_range` | + fraction of tower range (the range rings and the flanking reach follow) | | add |
| `fire_rate` | + fraction of shots per second | | add |
| `fire_arrows` | burn damage a second (ignores armour; ticks every `burn_tick_seconds`) | seconds it burns | damage adds |
| `splash` | fraction of the hit's damage dealt to other units near the target | radius, world units | fraction adds |
| `piercing` | + fraction of damage against `unit_types` | | add |
| `double_shot` | towers of this many levels or more shoot two arrows (the second at the next nearest unit) | | no |
| `flank_bonus` | added to `flank_damage_bonus` (TowerData.json) | | add |
| `wall_health` | + fraction of wall health | | add |
| `gate_health` | + fraction of gate and drawbridge health | | add |
| `gatehouse` | + gatehouse health | + gatehouse fire bonus (WaveData.json `gatehouse_fire_bonus`) | add |
| `batter_bonus` | added to the battered-base health bonus | | add |
| `keep_health` | + keep health for each storey above the first | | add |
| `climb_limit` | the tallest wall, in levels, climbers cross (`SiegeDirector.ClimbLimit`) | the wall height the text says is blocked (text only) | no |
| `wave_income` | credits added to each wave's income | | add |
| `interest` | fraction of unspent credits added after a wave, at most `interest_cap` | | add |
| `repair_discount` | fraction off repair prices (`repair_factor` × (1 − value)) | | no |
| `house_discount` | fraction off house block prices | | no |
| `reroll_discount` | free rerolls in each offer, per stack | fraction off the other rerolls | free adds |
| `slow_units` | fraction off unit speed, climbing time grows in proportion | | no |
| `double_damage` | + fraction of tower damage (1.0 doubles it), multiplies with `tower_damage` | | add |
| `free_repair` | (unused) everything damaged is repaired for free when the wave is cleared | | no |

## Gaps and notes

- `climb_limit` and `piercing` use unit types from stories 072 and 073; both are merged, so they apply now.
- Story 084's wave generator replaces the preset that `SiegeDirector.UnitTypeAppeared` reads for `needs_units`.
- The balance review flags the defence rewards, `flank_bonus` and `cheap_houses` as dead in its model, and the global attack
  rewards as favouring tower spam. The values here are its suggested ones; changing the list is story 087's call.
- Active rewards and a pending offer are not saved yet; story 086 (autosave) must save `RunRewards.Active` (id, stacks, waves left),
  the open offer (index, rerolls made, cards picked or not) and `SiegeDirector.PickerHidden` stays UI only.
