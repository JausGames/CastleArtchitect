# Story 086: Run autosave

> **Epic**: game-modes
> **Status**: In Progress
> **Layer**: Feature
> **Type**: Integration
> **Estimate**: M
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-24

## Context

**Brief**: `design/game-brief.md` item 42; decisions log in `EPIC.md` ("Siege")
**Builds on**: story 035 (save format), 070 (run seed), 080, 082, 083
**Engine**: Unity 6000.3.10f1 | **Risk**: MEDIUM

**Goal:** a Siege run can be left and picked up later, and reloading can never undo a bad wave.

## The rule

- One autosave slot per run, overwritten automatically right after each wave ends (before Review and the reward pick), again after the reward is picked, and at the start of each wave. Quitting after a bad wave can therefore never bring that wave back (owner, 2026-12-23).
- It holds: the board seed, castle, damage and rubble, credits, refund state per block (faced a wave or not), active rewards and their
  remaining waves, the wave number, the generator's and the rewards' random state, and the best score.
- The title screen (UX spec) offers Continue when a save exists. A run that ends deletes its save.
- An autosave that cannot be read is set aside (renamed with a date, never deleted) and reported to the title screen, which then shows "Your saved run could not be read." with New Siege run as the main button (UX spec rev 4, story 061).
- No manual save or load of a Siege run; the castle save panel still exports the castle alone.

## Acceptance Criteria

- [ ] AC-1 Quit during Review (before or after picking the reward) or during Build, and Continue: the run is exactly where it was, with the wave just played counted and its damage kept (credits, rewards, damage, next wave preview, the same reward offer if not yet picked). The wave is never played again.
- [ ] AC-2 Quit during a wave and Continue: the wave restarts from its start, with the castle, credits and wave as they were when it began (open: the owner may decide to count a wave quit midway as played; until then it restarts).
- [ ] AC-3 A run lost deletes its save; the best score remains.
- [ ] AC-4 A save from an older run format is refused with a reason, never half-loaded.
- [ ] AC-5 Round-trip unit tests for every field.
- [ ] AC-6 A corrupted or truncated autosave is set aside, never deleted; the title screen is told and shows its error state; a new run then starts cleanly.

## Dependencies

- Depends on: 080, 082, 083 (and 084, 085 fields once they exist). Unlocks: 087.

## Files

- Assets/Scripts/Siege/RunAutosave.cs (new: run save format, stores, read/check/apply; AC-6 set-aside of a broken save)
- Assets/Scripts/Siege/RunAutosaveDemoStage.cs (new: --autosave-demo evidence stage)
- Assets/Scripts/Siege/SiegeDirector.cs (save points, Continue, --continue, --run-save-file, delete on run over; MeetSavedRun sets a broken save aside on every path)
- Assets/Scripts/Siege/HealthModel.cs (DamageEntries, RubbleEntries, KeepFraction, RestoreState)
- Assets/Scripts/Siege/RunRewards.cs (Restore keeps waves left)
- Assets/Scripts/Siege/SiegeRun.cs (RestoreWavesSurvived)
- Assets/Scripts/Siege/PhaseMachine.cs (ResumeInReview)
- Assets/Scripts/Building/CreditLedger.cs (faced marks exposed, Restore)
- Assets/Scripts/Building/VertexCastleState.cs (ClearHistory)
- Assets/Scripts/UI/FrontEnd/FrontEndRoot.cs (RunAutosaved from the director; save on leaving for the title)
- Assets/Scripts/UI/FrontEnd/FrontEndRoot.Title.cs (Title reads the run save for Continue; Continue queues the saved run; a confirmed New Siege run deletes it; TitleSave maps the peek)
- Assets/Tests/EditMode/Siege/Editor/RunAutosaveTests.cs (52 cases)

Launch the game and Unity only through `tools/run-hidden.ps1` (`CLAUDE.md`, "Never interrupt the user's screen").

## Test Evidence

**Story Type**: Integration
**Required evidence**: EditMode round-trip tests; a log of quit-and-continue checks, in `production/qa/evidence/story-086-run-autosave/`

**Status**: [ ] Not yet created
