# Story 063 evidence: Controls overlay (2026-12-24)

All runs: Builds/SiegePreview (`WallSeamValidation.BuildSiegePlayer`, the saved scene, not regenerated), 1920x1080 windowed,
hidden desktop through tools/run-hidden.ps1, board `--seed 173`. The checks drive a virtual Input System keyboard (never the
real desktop). Log lines: `check-log.txt`. EditMode suite: `editmode.xml`, 576 of 576 passed (17 new in `ControlsTableTests`).
Stamp: `stamp.txt`.

## AC-1 Every binding has a row (spec AC 14)
`ControlsTableTests.CodeReads_EveryReadInTheGame_HasARowOrANotBindingEntry` scans every `.cs` under `Assets/Scripts` outside
`Editor` folders for Input System key, mouse-button and scroll reads, IMGUI `KeyCode`s and `keyboard[SomeType.ConstKey]`, and
compares them with `Controls.json` (rows' `reads` plus `not_bindings`). Seen failing on a real gap before passing: its first
run reported `StatsPanel:t` (T folds the castle stats panel), which the hand-made table had missed; the row was added.
`TableReads_EveryReadNamed_IsStillInTheCode` fails on a stale row; `Check_ANewBindingWithNoRow_IsReportedMissing` and
`Scan_EachReadForm_GivesItsToken` pin the scanner; `Rows_PendingRowsNameNoReads_ShownRowsNameSome` forces a landing story to
un-pend its row.

## AC-2 Mode group first; unbuilt features hidden
`Shown_Siege_…` / `Shown_Sandbox_…`: Siege · Build · View · Files · Game and Sandbox · Build · View · Files · Game. In the
game: controls-siege-build-100.png shows Siege first (Enter, K, Shift+K), controls-sandbox-build-100.png shows Sandbox first
(Enter, Ctrl+R). Four pending rows stay hidden in both (logged "pending rows hidden 4"): 1/2/3 Pick a reward and R Reroll
(083), S Stop the attack (078), U Unit legend (066).

## AC-3 Open and close
`--front-end-check controls --siege-phase test`, Siege and Sandbox, result PASS both:
H during an attack opens it from Play (state Paused, time scale 0, Pause not drawn under it); 120 frames later no unit moved
and nothing changed; H closes it and resumes (time scale 1) and the units move on; F1 opens it; Esc closes it to play (Esc
order: "Step Controls (Modal)"); Esc then H opens it over Pause; H returns to Pause; Esc resumes.
Back is a `ClayUi.Button` answered from IMGUI events, which a virtual device does not send (as for Pause's buttons in 060);
it calls the same `Close` Esc does. **Title (061) is not tested:** 061 is not on this branch. It opens the overlay with
`ControlsOverlay.Open()`; closing then returns to Title.

## AC-4 Help panel line
help-panel-line.png: the Build help panel's last line reads "H: all controls" (the panel grew by one line).

## AC-5 Fit at 150 % on 1920×1080, 16 px minimum
controls-siege-build-150.png and controls-sandbox-build-150.png: the 1140 px modal stays on screen (24 px margin), groups
in two columns, the rest scrolls (scroll bar right). controls-siege-build-150-scrolled.png (`--front-end-focus 40`, as Down
would): the end of the list, End of run row included. Log: content 1179 px, viewport 822 px (Siege). At 100 % everything
shows without scrolling (content 786 px). Text: Small 16 px, Body 18 px, Heading 32 px, scaled up at 150 %.
`Overlay_At100PercentOn1080_…` and `Overlay_At150PercentOn1080_…` check the same sizes.

## AC-6 Screenshots
Siege 100 % (Build and during an attack), Siege 150 % (top and scrolled), Sandbox 100 %, Sandbox 150 % (Build and during an
attack): the eight PNGs in this folder.

## AC-7 Frame of opening and frame time (spec AC 19)
Each opening is drawn in the frame the key is read (H, F1, both modes). The overlay's own CPU on the first opening during an
attack: open 4.7–6.1 ms (this includes pausing the game underneath), first draw 1.3 ms. Before the render-texture warm-up,
the first draw took 8.8–14.3 ms. `ControlsOverlay.WarmUpText` now draws the overlay once into a throwaway render texture on
the first frame. Later openings: open 0.2–0.5 ms, draw 1.3–2.6 ms. Longest frame in the 11 frames from the key: 13.9 ms on
closing and on F1; on the first H during an attack, 20.8–20.9 ms six frames after the key, in both modes (the same pattern as
060's unexplained frame four frames after Pause opens). Baseline frames on this shared machine reach 13.9–27.8 ms with nothing
opening. **Not met as written:** there is no profiler capture (the preview player is not a development build), and the 20.8 ms
frame after the key is unexplained.
