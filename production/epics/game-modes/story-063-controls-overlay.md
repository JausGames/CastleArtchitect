# Story 063: Controls overlay

> **Epic**: game-modes
> **Status**: Complete
> **Layer**: Presentation
> **Type**: UI
> **Estimate**: S
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-27

## Context

**Spec**: `design/ux/front-end-screens.md`, Controls wireframe, "Interaction Map" (and its key notes), "Input Method Completeness
Checklist", spec AC 14
**Builds on**: story 058 (`KeyRow`, `Keycap`, `Scrim`, `FocusList`), 060 (opened from Pause, Esc order), the Build help panel in
`BlockPlacementController` (about lines 888–970)
**Engine**: Unity 6000.3.10f1 | **Risk**: LOW

**Goal:** one overlay lists every control the game reads, the current mode's group first, so a stuck player finds any key.

## Scope

**In:**
- Modal 760 over the scrim, opened by H or F1 in play, from Pause (H) and from Title (H) once 061 exists.
- Key rows from a data table, `Assets/Data/UI/Controls.json`: groups Build · View · Files · Game, plus a mode group shown first:
  - Siege: Enter Test / Continue · K Mend tool · Shift+K Repair all · 1/2/3 Pick reward · R Reroll (picker open);
  - Sandbox: Enter Attack / Continue · S Stop · Ctrl+R Reset;
  - Game gains U Unit legend.
  Rows for controls whose story has not landed are marked in the data with that story and hidden until its feature flag or type exists.
- The help panel gains one line: "H: all controls".
- During an attack H opens it and freezes the attack like Pause (060's freeze).
- Registers its Esc step; Esc, H or Back close it.
- `--front-end controls` opens it directly for captures.
- An EditMode check compares the table with the keys the input code reads (a list kept beside the table), so a new binding without a row
  fails.

**Out:** key rebinding (out of scope in the brief); gamepad rows (spec: recorded, not built).

## Acceptance Criteria

- [ ] AC-1 Spec AC 14: every binding the game reads has a row; the EditMode check fails when one is missing.
- [ ] AC-2 The current mode's group shows first in each mode; mode rows for unbuilt features stay hidden.
- [ ] AC-3 H, F1, Pause and Title open it; Esc, H and Back close it to the opener; during an attack it freezes the attack.
- [ ] AC-4 The help panel shows "H: all controls".
- [ ] AC-5 At 150 % on 1920×1080 the modal fits (groups wrap to two columns or scroll by keyboard) with no text under 16 px.
- [ ] AC-6 Screenshots in Siege and Sandbox at 100 % and 150 %.
- [ ] AC-7 The overlay appears on the frame after H, F1 or the click, and no frame while it opens or closes exceeds 16.6 ms
  (spec AC 19; profiler capture).

## Dependencies

- Depends on: 058, 060. Title entry needs 061.

## Files

- Assets/Scripts/UI/FrontEnd/ControlsOverlay.cs (new)
- Assets/Scripts/UI/FrontEnd/ControlsTable.cs (new)
- Assets/Scripts/UI/FrontEnd/ControlsStrings.cs (new)
- Assets/Data/UI/Resources/Controls.json (new; under Resources/ so it loads without a scene reference)
- Assets/Data/UI/Controls.md (new; schema and the completeness check's tokens)
- Assets/Scripts/Building/BlockPlacementController.cs (help panel: "H: all controls", 9 lines)
- Assets/Scripts/UI/FrontEnd/FrontEndCheckStage.cs (`--front-end controls`, `--front-end-check controls`)
- Assets/Tests/EditMode/UI/Editor/ControlsTableTests.cs (new; 17 tests)

## Test Evidence

**Story Type**: UI
**Required evidence**: the EditMode completeness check; screenshots per mode at 100 % and 150 %, in
`production/qa/evidence/story-063-controls-overlay/`

**Status**: [x] Created: `ControlsTableTests` (17), `story-063-evidence.md`, `check-log.txt`, 8 screenshots (Siege and Sandbox,
100 % and 150 %, during an attack, scrolled, help panel line)

## Completion Notes
**Completed**: 2026-12-27
**Criteria**: 7/7 passing (AC-3 confirmed by the owner; AC-7 accepted by the owner as tech debt TD-013)
**Deviations**: ADVISORY (logged as TD-013): AC-7 not met as written. On the first H during an attack a 20.8 ms frame
follows six frames after the key, in both modes (the same pattern as Pause in 060); no profiler capture. ADVISORY: the
screenshots were taken while four rows were still pending (1/2/3 and R from 083, S from 078, U from 066); those rows now show
(061's `title-opens-controls-100.png`), but 150 % has not been re-captured with them. The evidence stamp shows 8 files changed
after capture by later stories.
**Test Evidence**: `production/qa/evidence/story-063-controls-overlay/` (screenshots required; the completeness check is the
EditMode test `CodeReads_EveryReadInTheGame_HasARowOrANotBindingEntry`; EditMode 576/576 at capture, 972/972 on main bbd9353,
2026-12-27)
**Reviewed by**: self, no independent review (QL-TEST-COVERAGE and LP-CODE-REVIEW skipped, solo mode)

## Calls beyond the design
- Every row's wording ("Build: the shape decides", "Back out, else Pause", "Fold castle stats"…) (`Controls.json`) · kept 2026-12-27
- At 150 % the groups sit in two columns and the rest scrolls with a scroll bar instead of shrinking (`ControlsOverlay.cs`) · kept 2026-12-27
- Opened during an attack, the overlay shows alone, without the Pause panel under it (`ControlsOverlay.cs`) · kept 2026-12-27
- The overlay is drawn once into a throwaway render texture at launch so the first H is not slow (`ControlsOverlay.WarmUpText`) · kept 2026-12-27
