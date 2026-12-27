# Story 082: Between waves: repair, rubble, endless run

> **Epic**: game-modes
> **Status**: Complete
> **Layer**: Feature
> **Type**: Integration
> **Estimate**: M
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-27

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

**Status**: [x] Created: `RepairCostTests` (24), `BetweenWavesTests` (26), `run-log.txt`, 7 screenshots (repair, rubble, wave 7, run
over with new best and best kept, Sandbox keep lost, retry)

## Completion Notes
**Completed**: 2026-12-27
**Criteria**: 5/5 passing (confirmed by the owner; `run-log.txt` shows repair paid 13 against formula 13, rubble cleared free and
rebuilt at 18, wave 7 after a preset of 5, best 3 kept on the next launch)
**Deviations**: ADVISORY: `BetweenWavesPanel.cs` draws in the top-right column below `HudFrame.ColumnBottom` instead of through
story 065's `BetweenWavesSlot.cs`. ADVISORY: the File list names `Assets/Scripts/UI/PhaseHud.cs`, which no longer exists (065's HUD
split replaced it). ADVISORY: the staged end screens read "No breach · 0 pieces lost" while the keep has fallen (the demo stages the
fall). The evidence stamp shows 19 files changed after capture by later stories.
**Test Evidence**: `production/qa/evidence/story-082-between-waves/` (integration test waived at qa.level minimal; EditMode 223/223 at
capture, 972/972 on main bbd9353, 2026-12-27)
**Reviewed by**: self, no independent review (QL-TEST-COVERAGE and LP-CODE-REVIEW skipped, solo mode)

## Calls beyond the design
- The end screen reads "The keep has fallen · N waves survived · New best!" with New run (Enter) and Retry this board (R)
  (`EndScreens.cs`) · kept 2026-12-27
- K toggles a Mend tool: click a damaged block to repair it, or rubble to clear it (`BetweenWavesPanel.cs`) · kept 2026-12-27
- Repair all is all or nothing: refused, changing nothing, when the credits do not cover every repair (`BetweenWaves.TryRepairAll`)
  · kept 2026-12-27
- The best score lives in its own file, `siege-best.json` under `Application.persistentDataPath` (`BestScoreStore.cs`) · kept 2026-12-27
