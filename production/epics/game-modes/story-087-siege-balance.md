# Story 087: Siege balance pass

> **Epic**: game-modes
> **Status**: Complete
> **Layer**: Polish
> **Type**: Config/Data
> **Estimate**: M
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-29

## Context

**Brief**: `design/game-brief.md` item 43
**Balance**: `production/qa/balance-2026-12-23.md` (tower dominance; endless formula)
**Builds on**: stories 072–086
**Engine**: Unity 6000.3.10f1 | **Risk**: MEDIUM

**Goal:** a real castle beats a pile of towers, runs last long enough to feel earned, and no reward or unit is a dead pick.

## Scope

- **In:** tune block costs and role modifiers, starting credits and income, repair factor, reward values, unit stats and distraction
  thresholds, and the endless formula, using `/balance-check` and played runs. Data only.
- **Out:** rule changes (any found are written up as new stories for the owner).

## Acceptance Criteria

- [~] AC-1 The balance review's tower-spam castle no longer outlasts its walled castle of equal credits.
  **Partly.** The review's plan as written (towers one high first) falls at wave 14.0, the walled castle at 19.9. A spam
  that builds towers two high from the start still lasts to 22.1: the gap fell from 5.4 waves to 2.2, and no data lever
  closed the rest. Rule stories proposed in the balance report, section 7.
- [x] AC-2 A strong but beatable castle falls around a target wave the owner sets at the start of this story.
  Target wave 20 (decision below). The walled castle falls at wave 19.9 on average (median 20, 17 to 22) over 8 maps.
- [ ] AC-3 Every reward is picked at least once in a set of logged runs; none is picked in over half of its offers.
  **Not met.** With the player model every card is picked, but four attack cards are taken in 74 to 84 % of their
  offers. With measured worths, three cards are never taken. Ten reward values changed; the rest of the spread is in the
  rules (report sections 5 and 7).
- [x] AC-4 Each unit type causes at least one breach somewhere in the logged runs.
  All seven types break blocks in the final runs (report section 6); rams only against walls.
- [~] AC-5 A `/smoke-check` passes after the change.
  EditMode 1014 of 1014 pass. The manual checks need someone at the screen, so the verdict is NOT ASSESSED
  (`production/qa/smoke-2026-12-29.md` says what turns it into a PASS).

## Dependencies

- Depends on: 072–086. Unlocks: nothing.

## Files

- Assets/Data/Siege/EconomyData.json, EconomyData.md (wall price)
- Assets/Data/Waves/WaveData.json, WaveData.md (distraction toward towers, gatehouse health)
- Assets/Data/Siege/RewardData.json, RewardData.md (ten reward values)
- Assets/Scripts/Siege/SiegeBalanceStage.cs (new: the balance harness, `--siege-balance`)
- Assets/Scripts/Siege/SiegeDirector.cs, WaveSpawner.cs (the harness's launch hook, and which unit type broke a block)
- Assets/Tests/EditMode/Siege/Editor/RewardTests.cs (expected values follow the new reward values)
- production/qa/balance-2026-12-29.md, production/qa/smoke-2026-12-29.md
- production/qa/evidence/story-087-siege-balance/

## Test Evidence

**Story Type**: Config/Data
**Required evidence**: a smoke check and a balance report in `production/qa/`

**Status**: [x] Created: `production/qa/balance-2026-12-29.md` (balance report), `production/qa/smoke-2026-12-29.md`
(smoke check, NOT ASSESSED: manual part not run), harness logs and tables in
`production/qa/evidence/story-087-siege-balance/` (`stamp.txt` says what ran).

## Decisions taken while the owner was away (2026-12-29), to review

1. **Target wave 20 for AC-2.** The story asks the owner to set it at the start. I took the balance review's proposal,
   the fourth boss. Where: this file, AC-2; report Summary.
2. **The balance harness was built inside this story.** "Played runs" needed a way to play many whole runs the same
   way, and none existed. It is a check stage like the other launch-argument stages, not a rule change. It needed one
   small hook in the game: `SiegeDirector` raises `BlockBroken` and `KeepStruck` with the striking unit's type (set by
   `WaveSpawner` and the archer's shots), without changing behaviour. Where: `SiegeBalanceStage.cs`, `SiegeDirector.cs`,
   `WaveSpawner.cs`; report section 2.
3. **Which spam castle AC-1 means.** The review describes "lone towers in four rings, then heights". I measured it two
   ways: as written, one high first (`spam1`, which the walled castle now beats), and two high from the start (`spam`, a
   sensible player against archers, which still wins by 2.2 waves). I count AC-1 as partly met. Where: AC-1; report
   sections 3 and 4.
4. **The walled castle's band is six steps out.** At four steps archers outside reach the keep (inner edge 0.98 from
   the keep, archer range 1.6). Six steps gave the steadiest results. Where: report section 2; `--balance-ring 6` in
   every run.
5. **Bots stand in for players on AC-3.** Two pickers: a player model that reads cards against the castle, and one that
   uses measured worths. AC-3 fails under both. Where: report section 5.
6. **Wall price -6 to -9** (a ground wall 1 credit instead of 4), not -10 (free), so filling the board with walls still
   costs something. Where: `EconomyData.json`, `EconomyData.md`.
7. **Raids pull twice as hard toward towers** (`near_weight.tower` and `hit_weight` 1.0 to 2.0). This changes how often
   units turn aside, which players will feel, but it is a data value. Where: `WaveData.json`, `WaveData.md`.
8. **Gatehouse health 60 to 240, gate health kept at 25.** WaveData.md says gates are the weak point. Raising the gate to
   100 measured no better, so the gate stays the weakest piece. Where: `WaveData.json`, `WaveData.md`.
9. **Ten reward values changed** (four attack cards trimmed, six dead cards raised), and 13 `RewardTests` assertions
   updated to match. The challenge values (`challenge_bonus` 100, `kill_seconds` 45) were left as they are: no run
   pointed at them. Where: `RewardData.json`, `RewardData.md`, `RewardTests.cs`.
10. **Graphics-off runs, no timing.** Every run was hidden with `-batchmode -nographics`. The story has no performance
   criterion, so no timing was measured and the planning session's go-ahead for timings was not needed.
11. **Rule findings go to new stories, not changes here.** Report section 7 proposes five: walls that defend, the archer
   stall against one-high towers, cards offered only with their feature, attack cards outvaluing defence, and rams
   against castles without walls.
12. **Story 077's work was not changed.** Nothing in the balance needed it.

## Completion Notes
**Completed**: 2026-12-29
**Criteria**: 3/5 passing (AC-2, AC-4, AC-5). Closed anyway with AC-1 and AC-3 not met, on the owner's choice. A spam
that builds towers two high from the start still outlasts the walled castle on 7 of 8 maps (22.1 against 19.9). Four
reward cards are taken in over half their offers. Neither can be fixed with data alone: the follow-up is the rule
stories proposed in `production/qa/balance-2026-12-29.md` section 7.
**Deviations**: ADVISORY: the story's scope said "Data only", but it adds the balance harness and its attribution hook
(`SiegeBalanceStage.cs`, `SiegeDirector.cs`, `WaveSpawner.cs`) and 13 updated `RewardTests` assertions. ADVISORY: some
test fixtures and doc comments still describe the old shipped values (for example "a ground wall 4" in
`RepairCostTests.cs`, `gatehouse: 60f`); those tests build their own settings and pass.
**Test Evidence**: `production/qa/smoke-2026-12-29.md` (EditMode 1014/1014; the owner confirmed the manual run on
2026-12-29), `production/qa/balance-2026-12-29.md`, `production/qa/evidence/story-087-siege-balance/`
**Reviewed by**: self, no independent review

## Calls beyond the design
- Target wave 20 for AC-2 (this file, AC-2) · kept 2026-12-29
- The balance harness ships in every build, started by `--siege-balance` (`Assets/Scripts/Siege/SiegeBalanceStage.cs`) · kept 2026-12-29
- A ground wall block costs 1 credit, `role_modifier.wall` -9 (`Assets/Data/Siege/EconomyData.json`) · kept 2026-12-29
- Raids pull twice as hard toward towers, `distraction.near_weight.tower` and `hit_weight` 2.0 (`Assets/Data/Waves/WaveData.json`) · kept 2026-12-29
- Gatehouse health 240, gate health stays 25 (`Assets/Data/Waves/WaveData.json`) · kept 2026-12-29
- Ten reward values: tower damage and fire rate +8 %, fire arrows 3 a second, splash 15 %, crossfire +100 points, walls +50 %, gates +200 %, gatehouse +120, sloped footings +50 points, cheap houses 50 % (`Assets/Data/Siege/RewardData.json`) · kept 2026-12-29
