# Story 082: Between waves: repair, rubble, endless run

> **Epic**: game-modes
> **Status**: Ready
> **Layer**: Feature
> **Type**: Integration
> **Estimate**: M
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-23

## Context

**Brief**: `design/game-brief.md` item 38 and the goal; decisions log in `EPIC.md` ("Siege")
**Builds on**: story 080 (credits), 006 (health), 037 (siege), 010 (rubble)
**Engine**: Unity 6000.3.10f1 | **Risk**: MEDIUM

**Goal:** Siege becomes one endless run where damage carries from wave to wave and costs credits to undo.

## Formulas

- `repair_cost = ceil(block_cost × repair_factor × missing_health / max_health)`
- Income after each survived wave: `wave_income` (setting).

## The rule

- After a wave: income is paid. A damaged block can be repaired for `repair_cost`, back to full health. A destroyed block leaves rubble:
  clear it for free, or rebuild the block at its full price.
- "Restore pre-wave castle" is gone in Siege (it stays in Sandbox as Reset).
- Waves never end: after the preset, waves come from the generator (084); until 084 lands, the last preset wave repeats.
- The run ends when the keep falls: an end screen with the score (waves survived) and the best score, then a new run.
- The best score is kept locally between runs.

## Acceptance Criteria

- [ ] AC-1 Repair price matches the formula for chipped and cracked blocks; repairing sets full health and clears the damage marks.
- [ ] AC-2 Rubble can be cleared for free or rebuilt at full price; a rebuilt block is new (refundable until it faces a wave, story 080).
- [ ] AC-3 No restore in Siege; the run goes past wave 5; a keep fall ends it with the score and best shown.
- [ ] AC-4 The best score survives a restart of the game.
- [ ] AC-5 Sandbox is unchanged (regression of 078).

## Dependencies

- Depends on: 080, UX story 065 (HUD split). Unlocks: 083, 085, 086.

## Files

- Assets/Scripts/Siege/SiegeDirector.cs, HealthModel.cs, HealthDamageView.cs (clear marks on repair; coordinate with the art lane)
- Assets/Scripts/Building/ (repair and rubble actions), Assets/Scripts/UI/: its section of the HUD from UX story 065 (which splits `PhaseHud.cs` per screen), EndScreens.cs

Launch the game and Unity only through `tools/run-hidden.ps1` (`CLAUDE.md`, "Never interrupt the user's screen").

## Test Evidence

**Story Type**: Integration
**Required evidence**: EditMode tests for repair cost and best score; screenshots of repair, rubble and the run's end screen, in
`production/qa/evidence/story-082-between-waves/`

**Status**: [ ] Not yet created
