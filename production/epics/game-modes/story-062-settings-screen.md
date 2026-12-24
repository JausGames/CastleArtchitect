# Story 062: Settings screen

> **Epic**: game-modes
> **Status**: In Progress
> **Layer**: Presentation
> **Type**: UI
> **Estimate**: S
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-24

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

**Status**: [ ] Not yet created
