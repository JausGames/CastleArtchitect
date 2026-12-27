# Story 080: Credits and block cost

> **Epic**: game-modes
> **Status**: Complete
> **Layer**: Feature
> **Type**: Logic
> **Estimate**: L
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-27

## Context

**Brief**: `design/game-brief.md` item 36; decisions log in `EPIC.md` ("Siege")
**Builds on**: story 070 (mode), 016 (refusal reasons), 033 (classification), 017 (gatehouses), 029 (moat), 040 (columns), 038 (tools)
**Balance**: starting values in `production/qa/balance-2026-12-23.md` (the balance review, written once the owner approves it)
**Engine**: Unity 6000.3.10f1 | **Risk**: HIGH (every edit, tool and undo now moves credits)

**Goal:** in Siege, building costs credits, the price is known before the click, and nothing can be gained by undoing or removing.

## Formulas

- `block_cost = round(base × height_factor^(level) + role_modifier[role]) + columns_cost`
  - `level` 0 on the ground; `role` is the block's role after the edit (tower, wall, house); `columns_cost` is `column_cost` per support
    column the edit creates.
- Free: stairs, gates. A gatehouse adds `gatehouse_cost` when the edit completes it.
- Moat water: `water_cost` per point on a point enemies can reach from the board edge; 0 on a point they cannot.
- An edit's price is the change in the castle's total value: the sum after the edit minus the sum before. Repricing other blocks whose role
  changes is part of that change.
- All values are settings in a new economy data file, documented beside it.

## The rule

- The price of the edit under the cursor shows before the click, updated live, tools (line, box, fill, mirror, paste) included.
- An edit the player cannot afford is refused with the reason "not enough credits" (story 016).
- **Refunds:** removing a block that has not yet faced a wave gives back what it cost; undo and redo give back or take exactly what the
  edit moved. A block that has faced a wave refunds nothing.
- Starting credits and income per wave are settings (income itself is paid by 082).
- Sandbox: no credits, no prices.

## Acceptance Criteria

- [ ] AC-1 Formulas frozen in doc comments; unit tests for each term on fixtures.
- [ ] AC-2 The shown price equals the credits taken, for single clicks and for every tool, on fixtures and on a seed board.
- [ ] AC-3 An edit that changes a neighbour's role (a tower becoming a wall) is priced by the total value change.
- [ ] AC-4 Undo then redo of any edit leaves credits as before; place then remove before a wave refunds fully; after a wave, nothing.
- [ ] AC-5 No sequence of edits, undos and removals ends with more credits than it started with (a randomised test of 1,000 sequences
  with a fixed seed).
- [ ] AC-6 A gatehouse is charged once, when completed; columns appear in the price of the block that needs them.
- [ ] AC-7 Water on an unreachable point is free; the same water becomes priced if a wall opening makes it reachable before it is placed.
- [ ] AC-8 The credits and price HUD follow the UX spec; screenshots retained.

## Dependencies

- Depends on: 070, UX stories 058 (widgets) and 065 (HUD split). Unlocks: 082, 083, 086.

## Files

- `Assets/Scripts/Building/CostRule.cs`
- `Assets/Scripts/Building/CreditLedger.cs`
- `Assets/Scripts/Building/EconomySettings.cs`
- `Assets/Scripts/Building/BlockPlacementController.cs`
- `Assets/Scripts/Building/VertexCastleState.cs`
- `Assets/Scripts/Building/PlacementRefusal.cs`
- `Assets/Scripts/Siege/SiegeDirector.cs`
- `Assets/Scripts/Siege/CreditsDemoStage.cs`
- `Assets/Scripts/Siege/Editor/SiegePreviewBuild.cs`
- `Assets/Scripts/Siege/SiegePreview.unity`
- `Assets/Data/Siege/EconomyData.json`
- `Assets/Data/Siege/EconomyData.md`
- `Assets/Data/Building/PlacementReasons.json`
- `Assets/Data/Building/PlacementReasons.md`
- `Assets/Tests/EditMode/Building/Editor/CreditCostTests.cs`

Launch the game and Unity only through `tools/run-hidden.ps1` (`CLAUDE.md`, "Never interrupt the user's screen").

## Test Evidence

**Story Type**: Logic
**Required evidence**: EditMode tests (formulas, refunds, the randomised sequence test); screenshots of the price under the cursor and the
refusal, in `production/qa/evidence/story-080-credits-and-cost/`

**Status**: [x] Created: `CreditCostTests` (31, including 1,000 random sequences with a fixed seed), 3 screenshots (price under the
cursor, not enough credits, Sandbox without credits)

## Completion Notes
**Completed**: 2026-12-27
**Criteria**: 8/8 passing (AC-2 and AC-4 confirmed by the owner; AC-1 to AC-7 have EditMode tests; AC-8 accepted by the owner as tech
debt TD-015)
**Deviations**: ADVISORY (logged as TD-015): AC-8 does not follow the UX spec yet. Credits show as "Credits: N" in the help panel, not
as a coin chip in the phase panel, and the price under the cursor is temporary text ("21 credits", "+24 refund") instead of the
`CostLabel` coin widget (`BlockPlacementController.PriceText`). The coin look is still Open Question 3 of the UX spec. The evidence
stamp shows 15 files changed after capture by later stories.
**Test Evidence**: `production/qa/evidence/story-080-credits-and-cost/` (unit tests waived at qa.level minimal, written anyway;
EditMode 972/972 on main bbd9353, 2026-12-27)
**Reviewed by**: self, no independent review (QL-TEST-COVERAGE and LP-CODE-REVIEW skipped, solo mode)

## Calls beyond the design
- Half credits round up (17.5 costs 18) (`CostRule.cs`) · kept 2026-12-27
- A block's price never goes below zero, even when its role modifier outweighs its base (`CostRule.cs`) · kept 2026-12-27
- The keep is free and counts nothing in the castle's value (`CostRule.cs`) · kept 2026-12-27
- Undoing a placement after a wave refunds nothing, and redoing it is then free (`CreditLedger.cs`) · kept 2026-12-27
