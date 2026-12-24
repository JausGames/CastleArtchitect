# Story 060 evidence: front-end state, Pause and Quit confirm (2026-12-24)

All runs: Builds/SiegePreview (SiegePreviewBuild.BuildPreviewPlayer), 1920x1080 windowed, hidden desktop through
tools/run-hidden.ps1, board `--seed 173`. Every check drives a virtual Input System keyboard and mouse (never the real
desktop). Full log lines: `check-log.txt` (EVIDENCE lines and the root's `[front-end]` transitions). EditMode suite:
`editmode.xml`, 390 of 390 passed (169 new: EscOrderTests 140, FrontEndControllerTests 13, PauseAndQuitTests 16).

## AC-1 Esc order
- EditMode `EscOrderTests.Resolve_EveryCombination_GivesTheOneActionOfTheOrder`: 128 combinations (16 sets of open layers ×
  launch Title, Title from play, Paused, Playing × end of run) each give exactly the spec's one action.
- In a run (`--front-end-check esc`), each step once: 1 Quit confirm closes (Pause stays) · 2 reward picker hides (a stub
  registered exactly as 083's picker will; 083 does not exist yet) · 3 Save/Load closes · 4 build tool backs out (Line ->
  Brush) · 5 Pause. Also: T on Pause opens Title (from play), Esc on it resumes; Q while playing does nothing, Q on Pause opens
  the Quit confirm. Result PASS.

## AC-2 Freeze (spec AC 5), Siege and Sandbox
`--front-end-check freeze --siege-phase test` (and `--mode sandbox`). Before, at Pause, 120 frozen frames later and in the
frame Esc resumes: the same units, places, health, unspawned count and keep:

```
siege   before / paused / +120 frames / resumed: units 2, unspawned 2, unit health total 60.0, keep 150.0
        frozen 120 frames: no unit moved, nothing changed: PASS · resume: Playing, same units and health: PASS
        the attack goes on: 2 moved: PASS
sandbox the same lines, PASS
```
Time scale is 0 while paused. Pause during an attack lists only Resume and Quit (no Title screen); T does nothing then.

## AC-3 Placement locked (Build and Review)
`--front-end-check lock` (Build) and `+ --siege-demo damage-review` (Review): a control click places blocks while playing;
while paused 86 clicks (left and right) outside the modal, a drag, L, 3, Ctrl+Z and Ctrl+Y change nothing (blocks, tool,
moat); after Resume the first Ctrl+Z undoes exactly the control stroke (so the paused Ctrl+Z never queued). PASS both.

## AC-4 Quit confirm (spec AC 13c)
quit-siege-build.png, quit-siege-wave.png, quit-sandbox-build.png. All three show "This castle is not saved automatically.
Ctrl+S saves it first.": the story's rule until 086 (no autosave exists, `FrontEndRoot.RunAutosaved` is false). The Siege
lines for Build/Review and mid-wave are unit-tested (`PauseAndQuitTests.LineFor_*`). No HUD shows behind the modal in either
mode, so no wave chips or credits in Sandbox.

## AC-5 Keyboard
S, H, U, T, Q act only while Pause is open (esc check: Q while playing did nothing). The focus ring: pause-focus-ring.png
(two Down presses -> Title screen ringed; `--front-end-focus 2` sends them through the panel's FocusList because a capture
cannot send IMGUI key events). Enter and the arrow keys arrive as IMGUI events, which the virtual devices cannot send:
not exercised in a run; FocusList itself is covered by story 058's FocusListTests.

## AC-7 Screenshots
pause-siege-build-100/150, pause-siege-attack-100/150, pause-sandbox-build-100/150, pause-sandbox-attack-100/150. Attack
captures pause 300 frames into `--siege-phase test` (3 units alive, 1 unspawned, logged).

## AC-8 Frame of opening and frame time
Pause and the Quit confirm are drawn in the same frame the key is read, in every run. The front end's own CPU on opening:
transition 0.08–1.9 ms, first draw 0.2–2.0 ms (before the text warm-up the first draw during an attack took 17.9–27.7 ms;
`FrontEndRoot.WarmUpText` now builds those glyphs on the first frame). Longest frame in the 11 frames from the key: 7.0–13.9 ms
in Build; 20.8 ms during an attack, in both modes, 4 frames after the key (the opening frame itself was under 16.6 ms).
Baseline frames on this shared machine reach 48.6 ms with nothing opening. **Not met as written:** no profiler capture (the
preview player is not a development build), and the 20.8 ms frame during an attack is unexplained.
