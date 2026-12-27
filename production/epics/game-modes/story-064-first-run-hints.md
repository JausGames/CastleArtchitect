# Story 064: First-run hints

> **Epic**: game-modes
> **Status**: Complete
> **Layer**: Presentation
> **Type**: UI
> **Estimate**: M
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-27

## Context

**Spec**: `design/ux/front-end-screens.md`, Hint tile wireframe, "Strings" → Hints (the ten mode hints and seven unit hints, triggers,
targets), "Events Fired" (`HintShown`, `HintDismissed`), spec AC 13
**Builds on**: story 058 (`Callout`, `Keycap`), 059 (seen-hint flags, "First-run hints" setting), 065 (slot rects the hints point at)
**Engine**: Unity 6000.3.10f1 | **Risk**: LOW

**Goal:** a new player is told, once and in order, what they cannot guess in each mode, and meets each unit type the first time it
appears.

## Scope

**In:**
- A hint table, `Assets/Data/UI/Hints.json`: id, mode (both, Siege, Sandbox), trigger, text, target. The ten mode hints (`paint`,
  `erase-view`, `credits`, `test`, `watch`, `reward`, `mend`, `boss`, `setup`, `after`) and the seven unit hints (`unit-walker` …
  `unit-archer`), with the spec's draft text (wording is the writer's to change; triggers and order are the design).
- Triggers are small named conditions read from the game (first Build frame, blocks placed, first price shown, first attack, first reward
  picker, first Build with damage, first boss in the preview, first Sandbox Build after `erase-view`, first Sandbox report). A trigger whose
  system does not exist yet never fires.
- **Unit hints**: in Siege when a type first shows in the next-wave preview (084); in Sandbox when its counter first goes above 0 (078).
  One line from `UnitLegend.json` (066) plus the unit's icon; clicking the icon opens the legend on that unit. Walker's fires with the
  first preview.
- One tile at a time, bottom-centre (max width 520, 96 px above the bottom edge), optional wedge toward its target; unit hints queue
  behind mode hints; never over a modal or the reward picker; a hint whose trigger stops being true leaves.
- Buttons: Got it (Enter), Hide all hints. Seen flags and the setting live in 059's store; Settings' "Show again" resets them.
- `--hint <id>` shows one hint directly for captures.

**Out:** hint wording (writer); the systems that make triggers true (070–086); the unit legend itself (066).

## Acceptance Criteria

- [ ] AC-1 Spec AC 13: each hint shows once, in its mode, in table order, never over a modal or the picker; Hide all and Show again work.
- [ ] AC-2 Each unit hint fires once, the first time its type appears in the preview (Siege) or its counter goes above 0 (Sandbox); the
  icon opens the legend on that unit once 066 exists.
- [ ] AC-3 The queue logic (order, one at a time, mode filter, seen flags, trigger no longer true) is a plain class with EditMode tests.
- [ ] AC-4 Hints with a target point their wedge at the target's rect at 100 % and 150 % and stay fully on screen.
- [ ] AC-5 With hints off in Settings none shows; Reduce motion snaps the tile.
- [ ] AC-6 Screenshots of each hint that can fire at the time of the story (`--hint <id>`), at 100 % and 150 %.

## Dependencies

- Depends on: 058, 059. Targets use 065's slots. Mode and unit hints fire once their systems exist: 071, 078, 080, 082, 083, 084, 085;
  unit text from 066.

## Files

- Assets/Scripts/UI/Hints/HintQueue.cs (new: the queue, plain C#)
- Assets/Scripts/UI/Hints/HintTable.cs (new: Hints.json parser)
- Assets/Scripts/UI/Hints/HintTriggers.cs (new: trigger conditions)
- Assets/Scripts/UI/Hints/HintLaunch.cs (new: --hint, --hints, staged launches)
- Assets/Scripts/UI/Hints/HintDirector.cs (new: reads the game, Enter, draws)
- Assets/Scripts/UI/Hints/HintTile.cs (new: tile layout and drawing)
- Assets/Scripts/UI/Hints/HintStage.cs (new: EVIDENCE line for --hint)
- Assets/Scripts/UI/Hints/HintStrings.cs (new: button words)
- Assets/Data/UI/Resources/Hints.json and Assets/Data/UI/Hints.md (new)
- Assets/Scripts/UI/Hud/HudFrame.cs (tile in the HUD hit test)
- Assets/Scripts/UI/Hud/PhaseSlot.cs (skips an Enter a hint took; button rects)
- Assets/Scripts/UI/BetweenWavesPanel.cs (DrawnRect)
- Assets/Data/UI/Resources/Controls.json (Enter row: Dismiss a hint)
- Assets/Tests/EditMode/UI/Editor/HintQueueTests.cs (new, 36 tests)

## Test Evidence

**Story Type**: UI
**Required evidence**: EditMode queue tests; screenshots of each hint that can fire, in `production/qa/evidence/story-064-first-run-hints/`

**Status**: [x] Created: `HintQueueTests` (36), `story-064-evidence.md`, `check-log.txt`, 18 screenshots (9 hints at 100 % and
150 %)

## Completion Notes
**Completed**: 2026-12-27
**Criteria**: 6/6 passing (AC-1, AC-2 and AC-5 confirmed by the owner; screenshots and `HintQueueTests` cover the rest)
**Deviations**: ADVISORY: the `boss` and `setup` hints were not captured because 084 and 078 had not landed; both have since.
ADVISORY: this story's commit `9acad1c` also set story 059 to Complete without a `/story-done`, and 059's EPIC row still reads
Ready. The evidence stamp shows 15 files changed after capture by later stories.
**Test Evidence**: `production/qa/evidence/story-064-first-run-hints/` (screenshots required; tests waived at qa.level minimal,
written anyway; EditMode 763/763 at capture, 972/972 on main bbd9353, 2026-12-27)
**Reviewed by**: self, no independent review (QL-TEST-COVERAGE and LP-CODE-REVIEW skipped, solo mode)

## Calls beyond the design
- Mode hints show an empty round stamp; unit hints show the unit's letter from `UnitLegend.json` (Ram is "M") (`HintTile.cs`) · kept 2026-12-27
- Got it is the primary button on the right, Hide all hints beside it (`HintTile.cs`, `HintStrings.cs`) · kept 2026-12-27
- At 150 % the reward hint sits lower (bottom at 1026 px) so it stays under the reward cards (`HintTile.cs`) · kept 2026-12-27
- The `after` hint says "Reset puts the castle back as it was" while the Review button reads "Restore pre-wave castle" (`Hints.json`) · kept 2026-12-27
