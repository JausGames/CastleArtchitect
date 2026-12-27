# Story 062: Settings screen

> **Epic**: game-modes
> **Status**: Complete
> **Layer**: Presentation
> **Type**: UI
> **Estimate**: S
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-27

## Context

**Spec**: `design/ux/front-end-screens.md`, Settings wireframe, "States & Variants" (Settings), "Interaction Map" (Settings), "Strings"
(Settings), spec ACs 6 and 12
**Builds on**: story 058 (`Stepper`, `Toggle`, `FocusList`, `Scrim`), 059 (`SettingsStore`, apply), 060 (opened from Pause, Esc order)
**Engine**: Unity 6000.3.10f1 | **Risk**: LOW

**Goal:** the player changes UI scale, ambient occlusion, camera speeds, reduce motion and hints from one modal, and sees each change at
once.

## Scope

**In:**
- Modal 640 over the scrim, from Pause (S) and from Title once 061 exists. Groups:
  - **Display**: UI scale 100/125/150 % (`Stepper`); Ambient occlusion Full/Soft/Off (`Stepper` with text values), help line "Soft
    shadows in corners. Lower is flatter and faster."; under Constrained quality it reads "Off (set by quality)" and is locked.
  - **Camera**: Orbit speed and Zoom speed 50–200 % (`Stepper` with fill track).
  - **Comfort**: Reduce motion (`Toggle`); First-run hints (`Toggle`) and **Show again** (clears seen flags). The colourblind row's
    slot stays reserved, not drawn.
  - **Restore defaults**, **Back** (Esc).
- Every change applies live through 059; the modal re-lays itself out when UI scale changes so it stays on screen.
- Keyboard: Up/Down/Tab move, Left/Right change, Enter toggles (spec Interaction Map); mouse on every control.
- Registers its Esc step with 060's order; closing returns to the opener.
- `--front-end settings` opens it directly for captures.

**Out:** the store and apply logic (059); colourblind mode; audio; key rebinding.

## Acceptance Criteria

- [ ] AC-1 Spec AC 6: each row applies live and survives a restart; Restore defaults returns the data-file values; AO defaults to Full.
- [ ] AC-2 Changing UI scale to 150 % keeps the whole modal on a 1920×1080 screen with no text under 16 px.
- [ ] AC-3 Under Constrained quality the AO row shows "Off (set by quality)" and cannot change.
- [ ] AC-4 Spec AC 12: every control works by keyboard alone with the focus ring; Esc closes back to the opener.
- [ ] AC-5 Screenshots at 100 %, 125 % and 150 %, and the locked AO row.
- [ ] AC-6 The modal appears on the frame after S or the click, and no frame while it opens or closes exceeds 16.6 ms
  (spec AC 19; profiler capture).

## Dependencies

- Depends on: 058, 059, 060. Title entry needs 061 (the button appears when both exist).

## Files

- Assets/Scripts/UI/FrontEnd/SettingsScreen.cs (new)
- Assets/Scripts/UI/FrontEnd/SettingsRows.cs (new)
- Assets/Scripts/UI/FrontEnd/SettingsLayout.cs (new)
- Assets/Scripts/UI/FrontEnd/SettingsStrings.cs (new)
- Assets/Scripts/UI/FrontEnd/SettingsCheckStage.cs (new, captures)
- Assets/Scripts/UI/Settings/SettingsBoot.cs (`--settings-folder`)
- Assets/Tests/EditMode/UI/Editor/SettingsScreenTests.cs (new, 21 tests)

## Test Evidence

**Story Type**: UI
**Required evidence**: screenshots at each UI scale and of the locked AO row, in `production/qa/evidence/story-062-settings-screen/`;
a restart log showing values kept

**Status**: [x] Created: `story-062-evidence.md`, `check-log.txt`, `restart-settings.json`, 5 screenshots (100 %, 125 %, 150 %,
locked AO row, after restart)

## Completion Notes
**Completed**: 2026-12-27
**Criteria**: 6/6 passing (AC-1 and AC-4 confirmed by the owner; AC-6 accepted by the owner as tech debt TD-012)
**Deviations**: ADVISORY (logged as TD-012): AC-6 not met as written. The opening frame took 32.1 ms against 16.6 ms (median
7 ms; the screen's own first draw 3.6 ms, cause not found, no profiler capture: the preview player is not a development build).
The evidence stamp shows 7 files changed after capture by later stories.
**Test Evidence**: `production/qa/evidence/story-062-settings-screen/` (screenshots required; tests waived at qa.level minimal,
written anyway: 21 in `SettingsScreenTests`, EditMode 580/580 at capture, 972/972 on main bbd9353, 2026-12-27)
**Reviewed by**: self, no independent review (QL-TEST-COVERAGE and LP-CODE-REVIEW skipped, solo mode)

## Calls beyond the design
- Orbit and zoom speed move 10 % per press, 50 % with Shift, from 50 to 200 % (`SettingsRows.SpeedStep`,
  `SettingsDefaults.json`) · kept 2026-12-27
- Restore defaults resets every row at once with no confirm (`SettingsScreen.cs`) · kept 2026-12-27
- Show again clears the seen hints and also turns First-run hints back on (`SettingsRows.cs`) · kept 2026-12-27
- Under Constrained quality, keyboard focus skips the locked AO row (`SettingsRows.cs`) · kept 2026-12-27
