# Story 062 evidence: Settings screen (2026-12-24)

All runs: Builds/SiegePreview (SiegePreviewBuild.BuildPreviewPlayer), 1920x1080 windowed, hidden desktop through
tools/run-hidden.ps1, board `--seed 173`, each with its own empty `--settings-folder` in the scratchpad (the player's own
settings file was never read or written). Log lines: `check-log.txt`. EditMode suite: `editmode.xml`, 580 of 580 passed
(21 new in `SettingsScreenTests`).

## AC-1 Live apply, restart, Restore defaults, AO default (spec AC 6)
- Live: `--settings-check keys` changes every row by keyboard; each change is applied the same frame (the applier's
  `Settings: applied …` line follows each `[settings]` line; AO is read back from the lighting controller: Soft, Off, Full).
- Restart: `--settings-check set` sets UI scale 125 %, AO Soft, orbit 150 %, reduce motion on; the next launch on the same
  folder logs `Settings: read …settings.json`, applies those four values, and shows them (`settings-after-restart.png`,
  the file itself: `restart-settings.json`). EditMode `Values_SurviveARestart`.
- Restore defaults by Enter: UI scale 100 %, AO Full, orbit 100 %, zoom 100 %, reduce motion off, hints on (the data file's
  values). EditMode `RestoreDefaults_ReturnsTheDataFileValues_AoFull`, `AmbientOcclusion_DefaultsToFull_…`.

## AC-2 150 % on 1920x1080
`settings-150.png`: panel 960x990 at y 44.7, inside the screen, rows 66 px, no shrinking needed (fit 1), smallest text
24 px. The keys check also stepped to 150 % live and logged the modal inside the screen. EditMode
`Layout_1080p_FitsTheWholeModalAtFullSize_TextAtLeast16px` (100/125/150) and
`Layout_SmallScreenAt150_ShrinksRowsToFit_NeverBelowTheBodyText` (1280x720).

## AC-3 Constrained quality
`settings-ao-locked.png` (`--lighting-quality constrained`): the AO row reads "Off (set by quality)" with no arrows.
`--settings-check locked`: Down from UI scale skips to Orbit speed; stepping the row leaves the stored value. PASS.

## AC-4 Keyboard alone (spec AC 12)
`--settings-check keys`, result PASS: S on Pause opens it; Down/Right/Left/Shift+Right/Enter through every row (UI scale,
AO, orbit, zoom, reduce motion, hints, Show again, Restore defaults, Back); Back returns to Pause; S, Shift+Tab wraps to
Back; Esc closes (`Step Settings (Modal)`) and Pause stays; Esc again resumes. In-panel keys are sent with
`SettingsScreen.SendKey`, which feeds a key event into the same `FocusList.Begin` a real key reaches (a virtual Input System
keyboard cannot send IMGUI events); S and Esc go through a virtual Input System keyboard. The focus ring: `settings-125.png`
and `settings-150.png` (UI scale ringed). Mouse clicks are not exercised in a run (IMGUI mouse events cannot be sent either).

## AC-5 Screenshots
`settings-100.png`, `settings-125.png`, `settings-150.png` (125 and 150 reached live by Right on the UI scale row),
`settings-ao-locked.png`, `settings-after-restart.png`.

## AC-6 Frame of opening, frame time (spec AC 19)
Opens and closes in the frame the key is read (S: key frame 64, drawn frame 64; Esc: frame 145, closed frame 145). The
screen's own CPU on its first draw: 2.6–3.6 ms; on close 0.7–1.9 ms. **Not met as written:** the opening frame was 32.1 ms
(34.7 ms two frames later in the first run) against a 6.9–7.0 ms median baseline; closing frames stayed at 13.9–19.9 ms
with a baseline reaching 20.8–27.8 ms on this shared machine (other Unity lanes running). No profiler capture: the preview
player is not a development build. The 30 ms opening frame is not explained by the screen's own draw time.
