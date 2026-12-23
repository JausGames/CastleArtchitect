# Story 086: Run autosave

> **Epic**: game-modes
> **Status**: Ready
> **Layer**: Feature
> **Type**: Integration
> **Estimate**: M
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-23

## Context

**Brief**: `design/game-brief.md` item 42; decisions log in `EPIC.md` ("Siege")
**Builds on**: story 035 (save format), 070 (run seed), 080, 082, 083
**Engine**: Unity 6000.3.10f1 | **Risk**: MEDIUM

**Goal:** a Siege run can be left and picked up later, and reloading can never undo a bad wave.

## The rule

- One autosave slot per run, overwritten automatically at the start of each Build phase.
- It holds: the board seed, castle, damage and rubble, credits, refund state per block (faced a wave or not), active rewards and their
  remaining waves, the wave number, the generator's and the rewards' random state, and the best score.
- The title screen (UX spec) offers Continue when a save exists. A run that ends deletes its save.
- No manual save or load of a Siege run; the castle save panel still exports the castle alone.

## Acceptance Criteria

- [ ] AC-1 Quit during Build and Continue: the run is identical (credits, rewards, damage, next wave preview, next reward offer).
- [ ] AC-2 Quit during a wave and Continue: the run resumes at the Build before that wave, with the same wave coming.
- [ ] AC-3 A run lost deletes its save; the best score remains.
- [ ] AC-4 A save from an older run format is refused with a reason, never half-loaded.
- [ ] AC-5 Round-trip unit tests for every field.

## Dependencies

- Depends on: 080, 082, 083 (and 084, 085 fields once they exist). Unlocks: 087.

## Files

- Assets/Scripts/Building/CastleSaveFile.cs (or a new run save beside it), Assets/Scripts/Siege/SiegeDirector.cs
- Assets/Tests/EditMode/Building/

Launch the game and Unity only through `tools/run-hidden.ps1` (`CLAUDE.md`, "Never interrupt the user's screen").

## Test Evidence

**Story Type**: Integration
**Required evidence**: EditMode round-trip tests; a log of quit-and-continue checks, in `production/qa/evidence/story-086-run-autosave/`

**Status**: [ ] Not yet created
