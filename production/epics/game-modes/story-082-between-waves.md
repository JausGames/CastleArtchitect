# Story 082: Between waves: repair, rubble, endless run

> **Epic**: game-modes
> **Status**: In Progress
> **Layer**: Feature
> **Type**: Integration
> **Estimate**: M
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-24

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

- `Assets/Data/Siege/EconomyData.json`
- `Assets/Data/Siege/EconomyData.md`
- `Assets/Scripts/Building/BlockPlacementController.cs`
- `Assets/Scripts/Building/CreditLedger.cs`
- `Assets/Scripts/Building/EconomySettings.cs`
- `Assets/Scripts/Building/RepairRule.cs`
- `Assets/Scripts/Siege/BestScoreStore.cs`
- `Assets/Scripts/Siege/BetweenWaves.cs`
- `Assets/Scripts/Siege/BetweenWavesDemoStage.cs`
- `Assets/Scripts/Siege/CreditsDemoStage.cs`
- `Assets/Scripts/Siege/HealthModel.cs`
- `Assets/Scripts/Siege/SiegeDirector.cs`
- `Assets/Scripts/Siege/SiegePhaseLighting.cs`
- `Assets/Scripts/Siege/SiegeRun.cs`
- `Assets/Scripts/UI/BetweenWavesPanel.cs`
- `Assets/Scripts/UI/EndScreens.cs`
- `Assets/Scripts/UI/PhaseHud.cs`
- `Assets/Tests/EditMode/Building/Editor/CreditCostTests.cs`
- `Assets/Tests/EditMode/Building/Editor/RepairCostTests.cs`
- `Assets/Tests/EditMode/Siege/Editor/BetweenWavesTests.cs`

## Test Evidence

**Story Type**: Integration
**Required evidence**: EditMode tests for repair cost and best score; screenshots of repair, rubble and the run's end screen, in
`production/qa/evidence/story-082-between-waves/`

**Status**: [ ] Not yet created
