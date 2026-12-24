# Story 058: Clay UI widgets

> **Epic**: game-modes
> **Status**: In Progress
> **Layer**: Foundation
> **Type**: UI
> **Estimate**: L
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-24

## Context

**Spec**: `design/ux/front-end-screens.md`, "Component Inventory", "Credits colour and icon", "Accessibility", "Transitions & Animations"
**Art bible**: §3.5 (shape grammar), §4.5 (UI palette), §7.1–7.2 (text sizes, 16 px floor), §8.1 (icon sizes)
**Builds on**: `Assets/Scripts/UI/ClayUi.cs` (`Tile`, `FocusRing`, `Icon`, `Label`, `Chip`, `Button`, `SlideIn`, press squash,
`ReduceMotion`, `S()`, `FontPx`)
**Engine**: Unity 6000.3.10f1 | **Risk**: LOW (additions only; existing calls keep their signatures)

**Goal:** every widget the new screens need exists once, in the clay style, testable and shown in a gallery, so the other UI stories and
the mode stories (078, 080, 082, 083, 085) only lay out panels and never touch `ClayUi.cs`.

This is the only story that edits `ClayUi.cs`. Other stories call it.

## Scope

**In** (IMGUI, drawn through `ClayUi`, sizes in 1080p pixels through `S()`):

| Widget | Behaviour |
|---|---|
| `Stepper` | ◀ value ▶ in a Panel Shade tile, optional fill track. Left/Right ±step, Shift ±5 steps; min, max, step and the value's text come from the caller. Returns the new value; ◀ or ▶ grey out at the limits |
| `Counter` | An integer `Stepper` with an icon and a name on the left, one row (Sandbox attack setup, 078). Clicking the icon raises an `IconClicked` result so the caller can open the unit legend |
| `Toggle` | A switch whose label says On or Off (never state by colour alone) |
| `ChoiceChip` | A selectable chip: arch frame when on, label always written (Sandbox sides, 078) |
| `TextField` | A clay text field with a character filter (digits for the seed), max length, Chalk caret; invalid characters never enter |
| `Card` | Tall tile: icon, title, wrapped body (never truncated), footer tag, one button (reward picker, 083) |
| `CostLabel` | Coin icon and amount. Variants: price, `+N refund`, `free`, `no refund (faced a wave)`, unaffordable (Refused X, Invalid Grey, amount still written). Inline (hover note) and button-suffix forms |
| `PipScale` | Three filled or outline circles, a value 0–3 (unit legend, 066) |
| `Keycap`, `KeyRow` | The keycap `Button` draws today, made public; a row of keycaps and a description (controls, hints) |
| `Scrim` | Full-screen Kiln Ink at a given alpha (Pause uses 40 %) |
| `Callout` | A hint tile with an optional wedge pointing at a target rect, clamped on screen |
| `FocusList` | Keyboard focus order for one panel: Up/Down and Tab/Shift+Tab move, Enter activates, Left/Right go to the focused `Stepper`/`Counter`/`Toggle`; mouse hover moves focus; focus ring on the focused item |
| `DisplayNumber` | One large number, 64 px at 1080p (end of run; art direction to confirm, spec Open Question 3) |
| Icons | New `ClayIcon` stamps `Coin` (circle, Panel Shade fill, Kiln Ink rim), `Boss` (heavy wedge), `Challenge` (star); `Icon(Rect, Texture)` for authored PNG icons; `LetterStamp(Rect, char, Color tint)` — a circle in the tint with the letter in Kiln Ink or Chalk, whichever passes AA on that tint |
| `ClayUi.UserScale` | The player's multiplier on `ClayUi.Scale`, 1.0–1.5, default 1.0. `FontPx` keeps its 16 px floor at every scale |

- Every animated widget respects `ClayUi.ReduceMotion` (snap, no count-up).
- **Widget gallery stage**: launch argument `--ui-gallery` opens an empty board with every widget in each state (normal, focused,
  pressed, disabled, at limit, unaffordable, free, refund) in a grid; `--ui-gallery-scale 150` sets `UserScale` and `--reduce-motion` sets `ReduceMotion` for the capture (059 later sets both from the settings file).
  Pattern: `DualGridDemoStage` (`--dual-demo`). Captured with `--screenshot <path> --after 60` (`ScreenshotOnArg.cs`).
- Pure logic sits in plain static methods or plain classes so EditMode tests reach it without IMGUI: stepper value math, the focus order,
  the text filter, the `CostLabel` text per variant, the scale and font floor, letter-stamp ink choice.

**Out:** any screen or panel layout (059–066 and the mode stories); `PhaseHud.cs` (065); the settings file that sets `UserScale` (059);
authored unit and reward PNGs (076, art); colourblind mode (awaits accessibility-specialist); gamepad (spec: recorded, not built).

## Acceptance Criteria

- [ ] AC-1 Every widget and icon in the table exists with a doc comment, and the gallery shows each in every listed state at 100 % and
  150 % on 1920×1080 with no text under 16 px and no clipped text.
- [ ] AC-2 Existing screens look the same as before (phase panel, end screens, save/load, stats, help panel): screenshots before and
  after, no visible change.
- [ ] AC-3 `Stepper`: unit tests for clamp at min and max, step, Shift ×5, and non-integer steps (UI scale 100/125/150).
- [ ] AC-4 `FocusList`: unit tests for Up/Down/Tab/Shift+Tab wrap-around, skipping disabled items, Enter on the focused item, and Left/Right
  reaching only steppers, counters and toggles.
- [ ] AC-5 `TextField` digit filter: unit tests — letters, spaces, signs and pasted text with letters never enter; max length holds.
- [ ] AC-6 `CostLabel` text for each variant is unit-tested; the unaffordable variant still writes the amount and carries the Refused X
  (never colour alone, spec Accessibility).
- [ ] AC-7 `UserScale` 1.5 scales every widget; `FontPx(16)` never returns less than 16 at any scale and resolution (unit tests).
- [ ] AC-8 `LetterStamp` picks the ink that reaches AA contrast on each of the seven placeholder unit tints (unit test on the tints).
- [ ] AC-9 With `ReduceMotion` on, `SlideIn`, press squash and any count-up snap (gallery capture with `--reduce-motion`).
- [ ] AC-10 No user-facing strings are hardcoded inside widgets: callers pass every label (no localization system yet; spec "Localization
  Considerations").

## Dependencies

- Depends on: nothing. Unlocks: 059, 060, 061, 062, 063, 064, 065, 066, and the UI work of 078, 080, 082, 083, 085.
- Priority: right after story 070 in the economy lane, before 080.

## Files

- Assets/Scripts/UI/ClayUi.cs (modified: `partial`, `UserScale`, `ClayText.Display`, stamps `Coin`/`Boss`/`Challenge`, disabled and priced `Button` overloads, tuning)
- Assets/Scripts/UI/ClayUi.Widgets.cs (new: Stepper, Counter, Toggle, ChoiceChip, TextField, Card, CostLabel, PipScale, Keycap, KeyRow, Scrim, Callout, DisplayNumber, Counted)
- Assets/Scripts/UI/ClayUi.Icons.cs (new: `ClayGlyph`, `Icon(Rect, Texture)`, `LetterStamp`, new stamp shapes, wedges)
- Assets/Scripts/UI/ClayUi.Logic.cs (new: pure logic: scale and font floor, stepper maths, text filter, cost text, contrast, count, callout clamp)
- Assets/Scripts/UI/FocusList.cs (new)
- Assets/Scripts/UI/UiGalleryStage.cs (new, `--ui-gallery`, `--ui-gallery-scale`, `--ui-gallery-page`, `--reduce-motion`)
- Assets/Scripts/UI/UiOpenPanelStage.cs (new, `--ui-open saveload`, AC-2 captures)
- Assets/Tests/EditMode/UI/Editor/StepperTests.cs, FocusListTests.cs, TextFilterTests.cs, CostLabelTests.cs, UiScaleTests.cs, LetterStampTests.cs (new)

Launch the game and Unity only through `tools/run-hidden.ps1` (`CLAUDE.md`, "Never interrupt the user's screen"). Reach every state with
launch arguments; never drive the real desktop.

## Test Evidence

**Story Type**: UI
**Required evidence**: EditMode tests in `Assets/Tests/EditMode/UI/Editor/`; gallery screenshots at 100 % and 150 %, a reduce-motion
capture, and before/after screenshots of the existing screens, in `production/qa/evidence/story-058-clay-ui-widgets/`

**Status**: [ ] Not yet created
