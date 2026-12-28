# Story 086: Run autosave

> **Epic**: game-modes
> **Status**: Complete
> **Layer**: Feature
> **Type**: Integration
> **Estimate**: M
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-28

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

**Status**: [x] Created: `RunAutosaveTests` (52), `README.md`, `run-log.txt`, `sample-review-save.json`, screenshots 01–12
(quit and Continue) and 14–19 (broken save)

## Completion Notes
**Completed**: 2026-12-28
**Criteria**: 6/6 passing (AC-1 to AC-4 and AC-6 confirmed by the owner; AC-5 by `RunAutosaveTests`; AC-6 also by screenshots 14–19,
where each set-aside file is byte for byte its broken save)
**Deviations**: ADVISORY: if the rename fails after Continue refuses a save on load, the next autosave can still write over it (logged,
noted in the evidence README). ADVISORY: pressing Start on the New Siege run confirm has not been run live. Story 085 has to add its
challenge state to the save. The evidence stamp shows `SiegeDirector.cs` changed after capture.
**Test Evidence**: `production/qa/evidence/story-086-run-autosave/` (integration test waived at qa.level minimal; EditMode 894/894 at
capture, 982/982 on main b829359, 2026-12-27)
**Reviewed by**: self, no independent review (QL-TEST-COVERAGE and LP-CODE-REVIEW skipped, solo mode)

## Calls beyond the design
- The last wave's Review report is not saved, so a run resumed in Review shows "No breach · 0 pieces lost" (`RunAutosave.cs`) · kept 2026-12-27
- A resumed run starts with no undo history (`VertexCastleState.ClearHistory`) · kept 2026-12-27
- A fallen drawbridge saved in Review comes back raised (`SiegeDirector.cs`) · kept 2026-12-27
- An older-format save is left untouched on disk, neither loaded nor overwritten (`RunAutosave.cs`) · kept 2026-12-27
- A broken save is renamed `siege-run.unreadable-yyyyMMdd-HHmmss.json` beside the save, with `-2` on a clash
  (`RunAutosave.SetAsideFileName`) · kept 2026-12-28
- The title's "Your saved run could not be read." shows once and is gone the next time the title opens
  (`FrontEndRoot.Title.cs`) · kept 2026-12-28
- A save that looks whole but fails on Continue is set aside and a fresh run starts, the reason only in the log
  (`SiegeDirector.SetAsideRefusedSave`) · kept 2026-12-28
- When the rename fails, the run's autosave is skipped instead of overwriting the file, only logged (`SiegeDirector.cs`) · kept 2026-12-28
