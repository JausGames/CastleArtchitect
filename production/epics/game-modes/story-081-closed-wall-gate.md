# Story 081: A closed wall needs a gate

> **Epic**: game-modes
> **Status**: Ready
> **Layer**: Core
> **Type**: Logic
> **Estimate**: S
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-23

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

- Assets/Scripts/Building/ (new rule beside `MoatRule.cs`), Assets/Scripts/Siege/SiegeDirector.cs, Assets/Scripts/UI/: its section of the HUD from UX story 065 (which splits `PhaseHud.cs` per screen)
- Assets/Data/Building/PlacementReasons.json and .md
- Assets/Tests/EditMode/Building/Editor/

Launch the game and Unity only through `tools/run-hidden.ps1` (`CLAUDE.md`, "Never interrupt the user's screen").

## Test Evidence

**Story Type**: Logic
**Required evidence**: EditMode tests; a screenshot of the refusal in `production/qa/evidence/story-081-closed-wall-gate/`

**Status**: [ ] Not yet created
