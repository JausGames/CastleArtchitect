# Story 081: A closed wall needs a gate

> **Epic**: game-modes
> **Status**: Complete
> **Layer**: Core
> **Type**: Logic
> **Estimate**: S
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-27

## Context

**Brief**: `design/game-brief.md` item 37; decisions log in `EPIC.md` ("Siege")
**Builds on**: story 033 (shape classification, gates), 029 (Test refused while water cuts the enemy off: `CutOffByWater`)
**Engine**: Unity 6000.3.10f1 | **Risk**: LOW

**Goal:** a wall that closes around the keep must have a gate somewhere. Units can still break walls; this rule keeps castles honest.

## The rule

A **closed wall** is a ring of castle blocks that leaves no way from the board edge to the keep without breaking a block. Such a ring must
contain at least one gate (an implied door, story 033). If it does not, Test (Siege) and the attack (Sandbox) are refused, with the reason
shown as `CutOffByWater` shows its own.

## Scope

- **In:** the check, in both modes; the refusal and its reason in the HUD and in `PlacementReasons.json`; the path preview marks the ring.
- **Out:** placement is never refused for this (the player may close the ring and open a gate next).

## Acceptance Criteria

- [ ] AC-1 A keep fully enclosed with no gate: Test is refused with the reason; adding a gate allows it.
- [ ] AC-2 Two nested rings: each needs a gate.
- [ ] AC-3 A castle with no closed ring, and a ring that does not enclose the keep, are never refused.
- [ ] AC-4 The check is unit-tested on fixtures and runs in under 5 ms on the largest board.

## Dependencies

- Depends on: UX story 065 (HUD split) for where the refusal shows; the rule itself depends on nothing. Unlocks: nothing.

## Files

- Assets/Scripts/Building/GateRule.cs (new: the rule, ClosedWall result)
- Assets/Scripts/Pathfinding/EnemyPathfinder.cs (IsImpassableStep shared with IsCutOffByWater)
- Assets/Scripts/Pathfinding/EnemyPathTracker.cs (keeps ClosedWall with the path)
- Assets/Scripts/Siege/SiegeDirector.cs (ClosedWithoutGate, StartWave refusal, --closed-wall-demo)
- Assets/Scripts/Building/PlacementRefusal.cs (ClosedWallNeedsGate)
- Assets/Scripts/Building/PlacementHoverPreview.cs (Line accessor for the HUD)
- Assets/Scripts/UI/Hud/PhaseSlot.cs (refusal chip)
- Assets/Scripts/Pathfinding/PathPreviewView.cs (ring marks)
- Assets/Scripts/Siege/ClosedWallDemoStage.cs (new: evidence demo)
- Assets/Data/Building/PlacementReasons.json and .md
- Assets/Tests/EditMode/Building/Editor/GateRuleTests.cs (new: 12 tests)
- production/qa/evidence/story-081-closed-wall-gate/ (3 screenshots, stamp.txt)

## Test Evidence

**Story Type**: Logic
**Required evidence**: EditMode tests; a screenshot of the refusal in `production/qa/evidence/story-081-closed-wall-gate/`

**Status**: [x] Created: `GateRuleTests` (12), 3 screenshots (Siege refused, Siege gated and allowed, Sandbox nested refused)

## Completion Notes
**Completed**: 2026-12-27
**Criteria**: 4/4 passing (AC-1 to AC-3 confirmed by the owner and covered by `GateRuleTests` and the screenshots; AC-4 by
`ClosedWall_GameBoardWithClosedRing_RunsUnderBudget`)
**Deviations**: ADVISORY: a ring of tower stairs also triggers "A closed wall needs a gate"; an open design question for story 087,
not a fault in this rule. ADVISORY: `03-sandbox-nested-refused.png` predates story 078's attack panel and shows the old Test panel.
The evidence stamp shows 12 files changed after capture by later stories.
**Test Evidence**: `production/qa/evidence/story-081-closed-wall-gate/` (unit tests waived at qa.level minimal, written anyway;
EditMode 972/972 on main bbd9353, 2026-12-27)
**Reviewed by**: self, no independent review (QL-TEST-COVERAGE and LP-CODE-REVIEW skipped, solo mode)

## Calls beyond the design
- The refusal reads "A closed wall needs a gate" (`PlacementReasons.json`) · kept 2026-12-27
- The path preview marks every block of the ungated ring with a circle (`PathPreviewView.cs`) · kept 2026-12-27
- With nested rings and neither gated, the inner ring is marked (`GateRule.cs`) · kept 2026-12-27
- A keep cut off by water alone is left to the water refusal; a ring closed partly by water marks only its blocks (`GateRule.cs`) · kept 2026-12-27
