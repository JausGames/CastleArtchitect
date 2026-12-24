# Story 083: Rewards: pick 1 of 3

> **Epic**: game-modes
> **Status**: Ready
> **Layer**: Feature
> **Type**: Logic
> **Estimate**: L
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-23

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

- Assets/Scripts/Siege/ (new reward model and effects), TowerFireController.cs, TowerFireSettings.cs, HealthModel.cs
- Assets/Scripts/Building/ (cost modifiers via story 080's rule)
- Assets/Data/ (new rewards data file and its .md)
- Assets/Scripts/UI/Hud/RewardPickerSlot.cs and RewardsListSlot.cs: its HUD slots from UX story 065 (replace the placeholder bodies;
  the picker fits its three cards into the width the centre gives, about 700 px at UI scale 150 %)
- Assets/Tests/EditMode/Siege/Editor/

Launch the game and Unity only through `tools/run-hidden.ps1` (`CLAUDE.md`, "Never interrupt the user's screen").

## Test Evidence

**Story Type**: Logic
**Required evidence**: EditMode tests per reward; screenshots of the picker, a reroll and the active list, in
`production/qa/evidence/story-083-rewards/`

**Status**: [ ] Not yet created
