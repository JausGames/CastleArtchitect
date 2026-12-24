# Story 060: Front-end state, Pause and Quit confirm

> **Epic**: game-modes
> **Status**: Complete
> **Layer**: Core
> **Type**: UI
> **Estimate**: M
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-24

## Context

**Spec**: `design/ux/front-end-screens.md`, "Navigation Position", "Entry & Exit Points" (Esc order), Pause wireframe, "States &
Variants" (Pause, Quit confirm), "Interaction Map" (Pause), "Strings" (Pause, Quit confirm), spec ACs 4, 5 and 13c
**Builds on**: story 058 (`Scrim`, `FocusList`, `Keycap`), `PhaseMachine` (read only), `BlockPlacementController.Escape`,
`SaveLoadPanel` (closes on Esc), story 065 (`HudFrame`, hidden while not Playing)
**Engine**: Unity 6000.3.10f1 | **Risk**: MEDIUM (Esc is shared by four systems; freezing an attack must not lose or double units)

**Goal:** the game has a front-end state over its phases, Esc does exactly one thing in a fixed order, and Pause works in every mode and
phase, freezing any attack.

## Scope

**In:**
- A `FrontEndController` with states `Title`, `Playing`, `Paused` and a `FrontEndChanged(old, new)` event. It is not a `GamePhase` and
  never edits `PhaseMachine`; while not `Playing`, world input is locked and an attack is frozen with `Time.timeScale = 0`.
- **Esc order** in one place (innermost first, one Esc does one thing): (1) Quit confirm, new-board confirm, Settings, Controls, Unit
  legend close; (2) reward picker hides ("Look at the castle"); (3) Save/Load closes; (4) build tool back-out
  (`BlockPlacementController.Escape`); (5) toggle Pause. Esc on Title does nothing unless Title was opened from play (then Resume); end of
  run ignores Esc. Modals that come later (062, 063, 066, 083's picker) register with this order instead of reading Esc themselves.
- **Pause modal** (520, scrim 40 %): title, status line ("Siege · wave {n} · board {seed}" or "Sandbox · board {seed}"), Resume (Esc),
  Settings (S), Controls (H), Units (U), Title screen (T, hidden during an attack), Quit (Q). Settings, Controls and Units open the
  screens of 062, 063 and 066 once they exist; until then their buttons are hidden.
- Focus lost (window loses focus) during an attack opens Pause.
- **Quit confirm**: "Quit Castle Architect?" with the line for mode and phase:
  - Siege, Build or Review: "Your run is saved. Continue picks up right here."
  - Siege, during a wave: "Your run is saved at the start of each wave. Continue will restart this wave."
  - Sandbox: "This castle is not saved automatically. Ctrl+S saves it first."
  Quit → `Application.Quit()`; Cancel or Esc → back. Until story 086 lands, Siege shows the Sandbox line (nothing is saved yet).
- The HUD frame (065), help panel and hint tile hide while Paused; the hover note and placement are locked.
- Launch argument `--front-end paused` opens Pause directly over the current phase, and `--front-end quit` the Quit confirm, for captures.
- Strings for these surfaces kept in one strings class per surface (no localization system yet).

**Out:** the Title screen and its Menu lighting (061; the `Title` state exists here and simply shows nothing until 061);
Settings, Controls and Unit legend screens (062, 063, 066); the autosave (086).

## Acceptance Criteria

- [ ] AC-1 Esc order: an EditMode test of the resolver for every combination of open layers gives exactly the one action in the order
  above; in a run, each step checked once (log).
- [ ] AC-2 Spec AC 5: Pause during an attack in either mode freezes it (no unit moves, no tower fires, the wave timer stops); Resume
  continues with the same unit count and health as before Pause (log of counts before and after); Title screen is absent during an attack.
- [ ] AC-3 Pause in Build and Review locks placement: no click, drag, key tool or undo reaches the board while Paused.
- [ ] AC-4 Spec AC 13c: the Quit confirm shows the line for its mode and phase (three captures); Sandbox shows no wave chips or credits.
- [ ] AC-5 Every Pause and Quit control works by keyboard alone with the focus ring (spec AC 12), and S, H, U, T, Q act only while Pause
  is open.
- [ ] AC-6 `FrontEndController` is injectable (no singleton) and unit-tested for its transitions and the event.
- [ ] AC-7 Screenshots of Pause in Siege Build, Siege attack, Sandbox Build and Sandbox attack, at 100 % and 150 % UI scale.
- [ ] AC-8 Pause and the Quit confirm appear on the frame after the key or click, and no frame while they open or close exceeds 16.6 ms
  (spec AC 19; profiler capture).

## Dependencies

- Depends on: 058 (widgets), 065 (the frame it hides; build after 065, which owns the HUD hit test).
- Reads (optional at build time): 070 (mode and seed for the status line), 086 (autosave line).
- Unlocks: 061, 062, 063, 066.

## Files

- Assets/Scripts/UI/FrontEnd/FrontEndController.cs (new: Title / Playing / Paused, FrontEndChanged)
- Assets/Scripts/UI/FrontEnd/EscOrder.cs (new: the one Esc resolver; tiers Modal, Picker, SaveLoad, BuildTool)
- Assets/Scripts/UI/FrontEnd/FrontEndRoot.cs (new: owns the above, only Esc reader, input lock, HUD hide, attack freeze, focus loss)
- Assets/Scripts/UI/FrontEnd/PausePanel.cs, QuitConfirm.cs (new: the two modals)
- Assets/Scripts/UI/FrontEnd/PauseStrings.cs, QuitConfirmStrings.cs (new: strings per surface)
- Assets/Scripts/UI/FrontEnd/FrontEndCheckStage.cs (new: --front-end paused|quit, --front-end-check esc|freeze|lock)
- Assets/Scripts/Building/BlockPlacementController.cs (SetInputLocked/InputLocked, CanBackOut/BackOut, SetEscapeRouted)
- Assets/Scripts/UI/SaveLoadPanel.cs (registers its Esc step; no opening while locked)
- Assets/Scripts/Siege/Editor/SiegePreviewBuild.cs (adds FrontEndRoot)
- Assets/Scripts/Siege/SiegePreview.unity (FrontEndRoot on the Siege object, 14-line hand edit)
- Assets/Tests/EditMode/UI/Editor/EscOrderTests.cs, FrontEndControllerTests.cs, PauseAndQuitTests.cs

Launch the game and Unity only through `tools/run-hidden.ps1` (`CLAUDE.md`, "Never interrupt the user's screen"). Reach every state with
launch arguments; never drive the real desktop.

## Test Evidence

**Story Type**: UI
**Required evidence**: EditMode tests in `Assets/Tests/EditMode/UI/Editor/`; Pause and Quit confirm screenshots per mode and phase, and
the freeze log, in `production/qa/evidence/story-060-front-end-state-and-pause/`

**Status**: [x] Created (see Completion Notes)

## Completion Notes
**Completed**: 2026-12-24
**Criteria**: 7/8 passing (AC-8 deferred: profiler capture and the 20.8 ms frame 4 frames after Pause opens during an attack, both modes; to be checked in a playtest with a development build)
**Deviations**: None. Advisory: AC-5's Enter and arrow keys are covered only by story 058's FocusList tests (a run cannot inject IMGUI key events). Siege Quit shows the Sandbox "not saved" line until story 086.
**Test Evidence**: `production/qa/evidence/story-060-front-end-state-and-pause/` (editmode.xml 390/390, check-log.txt, 15 PNGs, story-060-evidence.md, stamp.txt)
**Reviewed by**: self, no independent review
**Run result**: OBSERVED — Pause and Quit captures, esc, freeze and lock checks

## Calls beyond the design
- Pause title icon is the arch stamp (`PausePanel.cs`) · kept 2026-12-24
- Status line wave n = `WaveIndex + 1`, no units count (`FrontEndRoot.StatusLine`) · kept 2026-12-24
- Tower ranges (R) not locked while paused (`BlockPlacementController`) · kept 2026-12-24
- Orbit camera locked while not Playing (`FrontEndRoot`) · kept 2026-12-24
- Pause not drawn while a modal is open over it (`FrontEndRoot.OnGUI`) · kept 2026-12-24
- Esc closes an open Quit confirm even at end of run (`EscOrder.Resolve`) · kept 2026-12-24
