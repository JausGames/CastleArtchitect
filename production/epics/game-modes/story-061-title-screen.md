# Story 061: Title screen

> **Epic**: game-modes
> **Status**: Complete
> **Layer**: Presentation
> **Type**: UI
> **Estimate**: L
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-27

## Context

**Spec**: `design/ux/front-end-screens.md`, Title wireframe, "Navigation Position" (mode switch rule), "Entry & Exit Points" (Title,
new-board confirm), "States & Variants" (Title), "Interaction Map" (Title), "Strings" (Title, new-board confirm), Open Questions 2 and 5,
spec ACs 1, 2, 3
**Art bible**: §2.6 (Menu mood: "curatorial pride", diorama on its plinth)
**Builds on**: story 058 (`TextField`, `FocusList`, `Scrim`), 060 (`FrontEndController`, `Title` state), 065 (`HudFrame` hides), 070 (run
settings: mode, seed, typed or random), `StateLightingController` (the unused `menu` profile, `ForceState` lock), `OrbitCamera`,
`SaveLoadPanel` (castle list)
**Engine**: Unity 6000.3.10f1 | **Risk**: MEDIUM (lighting lock and camera hand-off at the moment play starts)

**Goal:** the game opens on a calm Title over the diorama, where the player picks Siege or Sandbox and a board, or continues a run.

## Scope

**In:**
- Title is an overlay in the play scene (owner, 2026-12-23): Menu lighting, a slow turntable around the board, no grid lines, HUD hidden.
  One column bottom-left, as the wireframe.
- Buttons by variant: **Resume** (Esc, primary, only when opened from Pause); **Continue run · wave {n}** (Enter, only if a Siege autosave
  exists — hidden until story 086 provides the save query); **New Siege run** (N, primary when nothing above shows) with its line;
  **Sandbox** (B) with its line; **Board** seed field (Random or typed digits; dice button or Ctrl+Backspace returns to Random); **Load
  castle** (Ctrl+O; opens the castle list, loads into Sandbox — Open Question 2, owner 2026-12-23); **Settings** (S), **Controls** (H),
  **Units** (U), **Quit** (Q). Settings, Controls and Units appear once 062, 063 and 066 exist.
- **New-board confirm** exactly when work would be lost: New Siege run while an autosave exists ("Start a new run? Your run at wave {n}
  will be lost."); Sandbox or Load castle from Title opened from play while a Sandbox castle is unsaved ("Start an empty board? This
  castle is not saved. Ctrl+S saves it first."). Start / Cancel.
- **Error and loading states** (spec rev 4): when the autosave cannot be read, Continue is replaced by "Your saved run could not be
  read." with the Refused X, and New Siege run is primary with no confirm (086 sets the file aside); a castle file that cannot be loaded
  shows the Save/Load panel's message and changes nothing; when a board takes longer than 0.3 s to build, the column's buttons lock and
  "Building the board…" shows under the pressed button until play starts.
- A mode button sends `RunRequested(mode, seed, continue)`; the run settings (070) start the board. The seed field applies to New Siege
  run and Sandbox, not to Continue.
- **Lighting**: a way to release a forced lighting state (`StateLightingController` today locks after `ForceState`): Title sets `menu`,
  play blends Menu → phase. A launch-argument lock (captures) still wins.
- **Transition** Title → play: the column slides off left, lighting blends, the camera eases from the turntable to the play view (~0.8 s,
  data). Reduce motion: everything cuts, the turntable stops.
- Launch opens on Title. `--front-end title` forces it for captures; `--skip-title` starts play directly (tests and other stories'
  captures keep working); `--board-delay <seconds>` holds the board build so the loading state can be captured.

**Out:** the save query and autosave (086); the rules of each mode (078, 080 onward); loading a castle into Siege (Open Question 2,
undecided); Retry this board on End of run (082; Open Question 5).

## Acceptance Criteria

- [ ] AC-1 Spec AC 1: launch opens on Title with Menu lighting, the turntable, no grid lines and no HUD.
- [ ] AC-2 Spec AC 2: Title shows exactly the buttons of its variant (first launch; autosave once 086 exists; opened from play); Resume
  loses nothing (castle, phase and camera as before).
- [ ] AC-3 New Siege run and Sandbox start the chosen mode on the seed shown; confirms appear exactly when work would be lost, and Cancel
  changes nothing.
- [ ] AC-4 Spec AC 3: the same typed seed gives the same board in either mode; Random gives a new seed each time.
- [ ] AC-5 The seed field takes digits only (058's filter); Ctrl+Backspace and the dice return to Random.
- [ ] AC-6 Every Title control works by keyboard alone with the focus ring, including N, B, Ctrl+O, S, H, U, Q.
- [ ] AC-7 Reduce motion: the column, lighting and camera cut; the turntable stops (capture with `--reduce-motion`).
- [ ] AC-8 Existing automated runs and captures that start play keep working with `--skip-title` (the EditMode suite and one existing
  capture re-run).
- [ ] AC-9 Screenshots of each Title variant and each confirm at 100 % and 150 %.
- [ ] AC-10 Spec ACs 17 and 18: the unreadable-save line, the load error and the "Building the board…" state each show as described
  (captures with a broken save file and a broken castle file in a temp save folder; the loading state forced with a delay argument).
- [ ] AC-11 Spec AC 19: Title appears on the frame after Esc → Title screen, and no frame while it opens or closes exceeds 16.6 ms
  (profiler capture).

## Dependencies

- Depends on: 058, 060, 065, 070. Continue reads 086 (hidden until it lands).
- Unlocks: nothing blocking; 086 fills Continue.

## Files

- Assets/Scripts/UI/FrontEnd/TitleScreen.cs (new: the column, two-pass layout, seed field and die)
- Assets/Scripts/UI/FrontEnd/TitleRules.cs (new: entries, primary, confirm rules, seed, loading threshold)
- Assets/Scripts/UI/FrontEnd/TitleStrings.cs (new: every Title string)
- Assets/Scripts/UI/FrontEnd/TitleTuning.cs, Assets/Data/UI/Resources/TitleTuning.json, Assets/Data/UI/TitleTuning.md (new: turntable, transition, loading threshold, column width)
- Assets/Scripts/UI/FrontEnd/TitleLaunch.cs (new: launch-on-Title rule, `--skip-title`, `--front-end title`, `--board-delay`, arrival hand-off)
- Assets/Scripts/UI/FrontEnd/NewBoardConfirm.cs (new: "Start a new run?" / "Start an empty board?" confirm)
- Assets/Scripts/UI/FrontEnd/FrontEndRoot.Title.cs (new partial: Title lifecycle, keys, board build through an async reload, warm-up)
- Assets/Scripts/UI/FrontEnd/FrontEndRoot.cs (partial; camera input locked instead of disabled; first-draw time counts the Layout pass)
- Assets/Scripts/UI/FrontEnd/FrontEndCheckStage.cs (Title captures, `--front-end-check title` and `title-load`)
- Assets/Scripts/View/StateLightingController.cs (Hold/Release a state under the phase; launch lock still wins)
- Assets/Scripts/Camera/OrbitCamera.cs (turntable, ease to the play view, input lock)
- Assets/Scripts/UI/SaveLoadPanel.cs (castle picker for Title, unsaved-castle tracking, cached castle count, `--save-root`)
- Assets/Scripts/Building/CastleSaveFile.cs (read a castle file's board seed; store with a chosen root) — outside the planned list, approved
- Assets/Scripts/Siege/SiegeDirector.cs (`QueueRun`) — outside the planned list, approved
- Assets/Scripts/Pathfinding/PathPreviewView.cs (hides its line when disabled, so Title shows no route)
- Assets/Data/UI/Resources/Controls.json (story 063's table: rows for Title's Enter and Ctrl+Backspace, added at the merge with main)
- Assets/Tests/EditMode/UI/Editor/TitleScreenTests.cs (variant, confirm, seed, lighting hold, camera ease, castle seed, tuning)

Not changed after all: GridRenderer.cs (the menu lighting profile already turns grid lines off) and SiegePreviewBuild.cs / the scene
(the Title adds itself through FrontEndRoot; no scene rebuild).

Launch the game and Unity only through `tools/run-hidden.ps1` (`CLAUDE.md`, "Never interrupt the user's screen"). Reach every state with
launch arguments; never drive the real desktop.

## Test Evidence

**Story Type**: UI
**Required evidence**: EditMode tests for the variant and confirm rules; screenshots of each Title variant, both confirms and a
reduce-motion capture, in `production/qa/evidence/story-061-title-screen/`

**Status**: [x] Created: `TitleScreenTests`, `check-log.txt`, 21 screenshots (each variant and confirm at 100 % and 150 %, reduce
motion, focus ring, load error, loading, unreadable save, skip-title)

## Completion Notes
**Completed**: 2026-12-27
**Criteria**: 11/11 passing (AC-2 to AC-7 and AC-11 confirmed by the owner; screenshots and the scripted Title checks cover the rest)
**Deviations**: ADVISORY: `check-log.txt` holds four failing checks that belong to other stories' front-end checks run at the merge
with main: `controls` and `legend-freeze` find no attack to freeze (phase Build), and `settings-locked` and `settings-set` fail.
ADVISORY: Title strings are fixed English in `TitleStrings.cs` (no localization system yet). The evidence stamp shows 7 files
changed after capture by later stories (064, 078, 079, 083, 084, 086).
**Test Evidence**: `production/qa/evidence/story-061-title-screen/` (screenshots required; tests waived at qa.level minimal, written
anyway; EditMode 766/766 at capture, 972/972 on main bbd9353, 2026-12-27)
**Reviewed by**: self, no independent review (QL-TEST-COVERAGE and LP-CODE-REVIEW skipped, solo mode)

## Calls beyond the design
- On the new-board confirms ("Start a new run?", "Start an empty board?"), Enter is Start and Esc is Cancel (`NewBoardConfirm.cs`,
  `TitleStrings.cs`) · kept 2026-12-27
- The turntable turns at 4° a second, one turn in 90 s (`TitleTuning.json` `turntable_degrees_per_second`) · kept 2026-12-27
- The Board seed field takes at most 9 digits (`TitleRules.SeedMaxDigits`) · kept 2026-12-27
- "No saved castles" shows under Load castle when there are none (`TitleStrings.NoSavedCastles`) · kept 2026-12-27
