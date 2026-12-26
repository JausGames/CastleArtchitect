# Story 083: Rewards: pick 1 of 3

> **Epic**: game-modes
> **Status**: Complete
> **Layer**: Feature
> **Type**: Logic
> **Estimate**: L
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-27

## Context

**Brief**: `design/game-brief.md` item 39; decisions log in `EPIC.md` ("Siege")
**UX**: the reward picker in `design/ux/` (UX stories 058–066)
**Builds on**: story 080 (credits), 082 (between waves), 072 and 073 (unit types), 007 and 018 (tower fire, flanking), 017, 019, 023
**Balance**: starting values in `production/qa/balance-2026-12-23.md` (the balance review, written once the owner approves it)
**Engine**: Unity 6000.3.10f1 | **Risk**: MEDIUM

**Goal:** after each wave the player picks 1 of 3 rewards, and each pick changes how the next castle is built and defended.

Towers are inferred from the shape and can turn into walls, so every reward is global or tied to a shape rule, never to one block.

## The rule

- After each survived wave: three rewards offered, drawn from the list by a stream seeded per run. Pick one.
- **Reroll** for `reroll_cost` credits (rising with each reroll in the same offer, setting); rewards can make rerolls free or cheaper.
- A reward lasts the whole run, or a number of waves shown on it. Taking the same reward again stacks where the list says so.
- Active rewards are listed in the HUD.

## Reward list (owner, 2026-12-23: keep all)

| Category | Rewards |
|---|---|
| Attack | +X% tower damage; +X% range; +X% fire rate; fire arrows (damage over time); splash (hits units near the target); piercing (extra damage to brutes and rams); towers of 3 levels or more shoot two arrows; bigger flanking bonus |
| Defence | +X% wall health; +X% gate health; gatehouses: more health and a bigger fire bonus; bigger battered-base bonus; more keep health per storey; climbers can't pass walls of 2 levels or more |
| Economy | +X credits per wave; interest: +10% of unspent credits after each wave; repairs cost half; houses cost less; free or cheaper rerolls |
| For a few waves | next wave's units 20% slower; towers deal double damage next wave; a free full repair after the next wave |

Every value is a setting in a rewards data file.

## Acceptance Criteria

- [ ] AC-1 Each reward has a unit test that its effect applies, stacks as listed, and ends after its duration.
- [ ] AC-2 The offer never shows the same reward twice, nor one that cannot apply (for example a climber reward before climbers appear).
- [ ] AC-3 Rerolls cost what the HUD shows; a free-reroll reward makes the next reroll cost 0.
- [ ] AC-4 Offers are deterministic for a run seed.
- [ ] AC-5 The rewards are switchable from outside, for Sandbox (079).
- [ ] AC-6 The picker and the active list follow the UX spec; screenshots retained.

## Dependencies

- Depends on: 080, 082 (when offers appear), UX stories 058 (widgets) and 065 (HUD split), 072 and 073 (unit-specific rewards). Unlocks: 079, 086, 087.

## Files

- Assets/Data/Siege/RewardData.json, RewardData.md (+ .meta): the 22 rewards, offer size, reroll prices, interest cap, burn tick
- Assets/Scripts/Siege/RewardSettings.cs (new): parse the data file, `RewardDef`, `RewardEffect`
- Assets/Scripts/Siege/RunRewards.cs (new): active rewards, stacking, durations, `RewardModifiers`, `WaveIncome`, Sandbox `Set`/`Clear`
- Assets/Scripts/Siege/RewardOffer.cs (new): seeded 1-of-3 offer, eligibility, rerolls and their price
- Assets/Scripts/Siege/RewardsDemoStage.cs (new): `--rewards-demo picker|reroll|list|offers|fight|keys` evidence stage
- Assets/Scripts/Siege/RewardCombat.cs (new, fix round): the tower reward rules (`RewardCombat`, `BurnTicker`) the tower fire and the tests share
- Assets/Scripts/Siege/SiegeDirector.cs: reward data, offer after each survived wave, wave pay, `--rewards`; building paused while the
  picker shows (and the frame it closes in); `ClimbRuleFor`
- Assets/Scripts/Siege/RunRewards.cs also holds `WaveRewardPay` (free repair, then income and interest) since the fix round
- Assets/Scripts/Siege/TowerFireController.cs, TowerFireSettings.cs: damage, range, rate, double shot, splash, fire arrows, piercing, flank
- Assets/Scripts/Siege/HealthModel.cs: wall, gate, gatehouse, battered-base and keep-storey health
- Assets/Scripts/Siege/WaveSet.cs, WaveSpawner.cs: slower units
- Assets/Scripts/Building/EconomySettings.cs, CostRule.cs, CreditLedger.cs: house and repair price factors
- Assets/Scripts/Siege/Editor/SiegePreviewBuild.cs, SiegePreview.unity (one line, `_rewardData`)
- Assets/Scripts/UI/Hud/RewardPickerSlot.cs, RewardsListSlot.cs: the picker and the active list (placeholders replaced); the picker's Esc
  goes through the front end's Esc order and its keys wait while Save/Load is open
- Assets/Scripts/UI/Hud/PhaseSlot.cs ("Pick a reward first" / "Choose reward"), HudFrame.cs (`ColumnBottom` counts the right column only),
  HudDemoStage.cs (stub cases for the two slots removed)
- Assets/Tests/EditMode/Siege/Editor/RewardTests.cs (+ .meta): 90 test cases (15 run the rewards where the game uses them)

Launch the game and Unity only through `tools/run-hidden.ps1` (`CLAUDE.md`, "Never interrupt the user's screen").

## Test Evidence

**Story Type**: Logic
**Required evidence**: EditMode tests per reward; screenshots of the picker, a reroll and the active list, in
`production/qa/evidence/story-083-rewards/`

**Status**: [x] Created 2026-12-24: `RewardTests` (76 cases, all 433 EditMode tests pass) and screenshots with a README in
`production/qa/evidence/story-083-rewards/`.

**Fix round** 2026-12-24, after `/story-done` BLOCKED (AC-1 numbers only; typing in Save/Load picked a reward): 15 new
cases run the 13 rewards where the game uses them (real walkers, built castles, the pathfinder, the wave pay), each watched failing
with its rule broken; the weak one-storey keep test replaced; all 741 EditMode tests pass. In the player: a fought wave with and
without combat rewards (evidence 10, 11) and the picker's keys (09): Esc in the Esc order, keys wait for Save/Load, building paused
while the picker shows (owner's call) and for the frame it closes, so 3 no longer also picks the Moat. README "Fix round".

**Gaps** (also in the hand-over): autosave (086) must save `RunRewards.Active` and the open offer; Sandbox (079) switches rewards with
`RunRewards.Set`/`Clear`; 084's generator replaces the preset `SiegeDirector.UnitTypeAppeared` reads for `needs_units`; icons are
letter stamps until reward art exists; the 60 ms card stagger is not done; below 1920 px wide at UI scale 150 % the cards are too
narrow (evidence 08).

## Completion Notes
**Completed**: 2026-12-27
**Criteria**: 6/6 passing
**Deviations**: Advisory, logged as TD-010 and TD-011: the cards are too narrow below 1920 px wide at 150 % UI scale; the UX spec's 60 ms card stagger is not built.
**Test Evidence**: waived at qa.level minimal; `Assets/Tests/EditMode/Siege/Editor/RewardTests.cs` and `production/qa/evidence/story-083-rewards/` are there anyway
**Reviewed by**: self, no independent review

## Calls beyond the design
- Every eligible reward is equally likely (`RewardOffer.cs`) · kept 2026-12-24
- Fire arrows' burn ignores armour (`RewardCombat.cs`) · kept 2026-12-24
- The 22 reward card names (`Assets/Data/Siege/RewardData.json`) · kept 2026-12-24
- A reroll replaces all three cards (`RewardOffer.cs`) · kept 2026-12-26
- Only rewards for unit types that cannot appear are left out of an offer (`RewardOffer.cs`) · kept 2026-12-26
- Free rerolls stack; the reroll discount does not (`RewardData.json`) · kept 2026-12-26
- Fire arrows and splash stack to 3 at most (`RewardData.json`) · kept 2026-12-26
- Double shot's second arrow goes to the next nearest unit, else the same one (`RewardCombat.cs`) · kept 2026-12-26
- Timed rewards count survived waves only (`RunRewards.cs`) · kept 2026-12-26
- Free repair skips rubble (`RunRewards.cs`, `WaveRewardPay`) · kept 2026-12-26
- Interest is counted before the wave income (`RunRewards.cs`, `WaveRewardPay`) · kept 2026-12-26
- Building stays paused for one frame after the picker closes (`SiegeDirector.cs`) · kept 2026-12-26
