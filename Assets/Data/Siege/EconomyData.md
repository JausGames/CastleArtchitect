# EconomyData.json schema

Read at runtime by `CastleArchitect.Building.EconomySettings.Parse` (story 080, brief item 36). Siege only: Sandbox has no
credits and no prices. Keys are snake_case. Starting values come from the balance review
`production/qa/balance-2026-12-23.md`, section 2; story 087 tunes them.

## Formulas

```
block_cost  = max(0, round(base_cost × height_factor^level + role_modifier[role]))
castle_value = Σ block_cost of each block
             + column_cost    × support columns
             + gatehouse_cost × completed gatehouses
             + water_cost     × water points enemies can reach from the board edge
edit_price  = castle_value after the edit − castle_value before it
```

- `level` is 0 on the block's own ground. `role` is the block's inferred shape (tower, wall or house) after the edit.
  The keep costs nothing.
- `round` takes halves up (20.5 → 21), as in the balance table.
- An edit's price includes the repricing of other blocks whose role it changes: a block placed next to a lone tower turns
  both into walls, and the price can be negative (credits come back).
- Stairs and gates are free. A gatehouse costs `gatehouse_cost` from the edit that completes it.
- A water point is priced when it borders ground that enemies can walk to from the board edge without breaking anything.
  Blocks, support columns, rock, gates, gatehouses, water and steps of more than one terrain level stop them.
- Anything that has faced a wave (standing when one started or ended) counts 0: removing it refunds nothing, and undo
  and redo of edits from before the wave move no credits for it.
- Undo, redo and the Restore button are priced like any other edit, so undo then redo moves no credits.

### Repairs (story 082)

```
repair_cost = ceil(cost × repair_factor × missing_health / max_health)
```

- `cost` is the damaged piece's `block_cost` at its level and current role. Pieces with no block cost use the balance
  review's rule (section 7): a gatehouse uses `gatehouse_cost`, a support column `column_cost`, the keep
  `keep_repair_value`; gates, drawbridges and stairs repair for free.
- A repair puts the piece back to full health. It changes no block, so it is paid on its own, not as an edit, and it is
  not on the undo history.
- Rubble (a destroyed block's breach) is cleared for free. Rebuilding on it is an ordinary placement at full price.
- `wave_income` is paid after each wave the keep survives.

### Challenges (story 085)

- Each boss wave of a Siege run carries one challenge: kill every enemy within `kill_seconds`, lose no tower, or lose no
  house. The run seed and wave number put the three in an order; the first one the castle can fail is drawn (no tower or
  house to lose skips that one). The choice is fixed when Test starts.
- Met: `challenge_bonus` is paid when the keep survives the wave, before the wave income, so interest counts it. Missed:
  nothing is lost. A wave that brings the keep down pays nothing.
- The kill time is game time from the start of Test (pause stops it). A unit that leaves the field without being killed
  (a sapper that blows up, a ram that gives up) means not every enemy was killed.
- Lost means destroyed: a tower or house block standing when Test starts is gone when the wave ends. A damaged one, or a
  house that became a wall because a neighbour fell, is not lost.

### Story 087 tuning (2026-12-29)

`role_modifier.wall` went from -6 to -9: a ground wall block now costs 1 credit instead of 4 (one level up, 3 instead of 6).
Towers keep their price (18 on the ground).

Why: the balance harness (`--siege-balance`, report `production/qa/balance-2026-12-29.md`) played a walled castle (a band of
walls two points thick, six steps out, a gatehouse and the same towers inside) against a tower-spam castle with the same
credits, 8 maps each. With walls at 4 the band cost about 290 credits, five waves of income, and the walled castle fell at
wave 19.8 on average while the spam fell at 25.2. Of every lever tried (tower price, wall price, tower and gate health,
archer damage and range, unit shares, distraction), cheaper walls were the only one that lifted the walled castle without
lifting the spam: raising the tower price dropped the walled castle more than the spam, because its towers are also the
ones it needs. A token price of 1 keeps a wall from being free, so filling the board with walls still costs something;
-10 (free) measured the same within a wave.

What it did not do: the walled castle still falls about 3 waves before a sensible spam (towers two high, so archers cannot
outrange them). The gap is in the rules (towers give all the defence; walls only delay, and units raid round them), not in
these numbers. The report proposes the rule stories.

| Key | Unit | Meaning |
|---|---|---|
| `base_cost` | credits | `base` in the formula: the price of a ground block before its role modifier. |
| `height_factor` | multiplier per level | Each level up multiplies the base by this. Above 0. |
| `role_modifier.tower` | credits | Added to a tower block's price (a ground tower costs 18). |
| `role_modifier.wall` | credits | Added to a wall block's price (a ground wall costs 1, a wall block one level up 3; story 087). |
| `role_modifier.house` | credits | Added to a house block's price (a ground house costs 8). |
| `column_cost` | credits per column | Each derived support column. It shows in the price of the block that needs it. |
| `gatehouse_cost` | credits per gatehouse | Charged once, by the edit that completes the gatehouse. |
| `water_cost` | credits per point | Each moat point enemies can reach. Unreachable water is free. |
| `starting_credits` | credits | Credits at the start of a Siege run. |
| `wave_income` | credits per wave | Paid after each wave by story 082. |
| `repair_factor` | multiplier | Story 082: a repair costs this share of the piece's cost for the health it is missing. 1.0 repays the whole cost for a piece at zero health. 0 or more. |
| `keep_repair_value` | credits | Story 082: the keep's cost in the repair formula (it has no block cost): a full keep repair at `repair_factor` 1.0 costs this. |
| `challenges` | block | Story 085. May be left out as a whole: there are then no challenges. |
| `challenges.challenge_bonus` | credits | Paid for a met challenge. From the balance review, section 2. Whole number, 0 or more. |
| `challenges.kill_seconds` | seconds | The time the "kill every enemy" challenge allows, the same on every boss wave. Above 0. A first guess for story 087 to tune. |

Every value except `height_factor` and `repair_factor` must be a whole number of 0 or more, apart from the role modifiers, which may be negative.
A block's price never goes below 0, whatever the modifier.
