# Story 087: Siege balance pass

> **Epic**: game-modes
> **Status**: Ready
> **Layer**: Polish
> **Type**: Config/Data
> **Estimate**: M
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-23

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

- [ ] AC-1 The balance review's tower-spam castle no longer outlasts its walled castle of equal credits.
- [ ] AC-2 A strong but beatable castle falls around a target wave the owner sets at the start of this story.
- [ ] AC-3 Every reward is picked at least once in a set of logged runs; none is picked in over half of its offers.
- [ ] AC-4 Each unit type causes at least one breach somewhere in the logged runs.
- [ ] AC-5 A `/smoke-check` passes after the change.

## Dependencies

- Depends on: 072–086. Unlocks: nothing.

## Files

- Assets/Data/Waves/WaveData.json, the economy and rewards data files, Assets/Data/Towers/
- production/qa/ (a new balance report)

## Test Evidence

**Story Type**: Config/Data
**Required evidence**: a smoke check and a balance report in `production/qa/`

**Status**: [ ] Not yet created
