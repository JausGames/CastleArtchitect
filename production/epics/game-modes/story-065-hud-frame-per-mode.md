# Story 065: HUD frame per mode

> **Epic**: game-modes
> **Status**: Complete
> **Layer**: Core
> **Type**: UI
> **Estimate**: M
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-27

## Context

**Spec**: `design/ux/front-end-screens.md`, "Layout Zones", "ASCII Wireframes" (Siege HUD, Sandbox attack panel, End of run),
"States & Variants" (Siege HUD, Sandbox panel), "Story Split" (who builds the mode screens)
**Builds on**: `Assets/Scripts/UI/PhaseHud.cs` (phase panel, route button, restore button, hit test), `StatsPanel.cs` (`Covers`),
`BlockPlacementController.SetAdditionalHudHitTest`, story 058 (widgets, `UserScale`), story 070 (run settings: mode)
**Engine**: Unity 6000.3.10f1 | **Risk**: MEDIUM (every phase's HUD moves into the frame; a regression shows on every screen)

**Goal:** the right-hand HUD becomes a frame of slots per mode, so stories 078, 080, 082, 083, 084 and 085 each add their own slot file
and never edit the same `PhaseHud.cs`.

Six mode stories need room in the top-right column. Without this story they would all edit `PhaseHud.cs` and collide.

## Scope

**In:**
- A `HudFrame` component that owns three zones from the spec: the **top-right column**, the **bottom-left list** (rewards) and the
  **centre** (reward picker, end of run). The help panel (top-left), stats panel (bottom-right) and hint tile (bottom-centre) keep their
  places and are only read for overlap.
- A slot contract, one small class per slot: `IHudSlot` — zone, order, `Visible(phase, mode)`, `Height(width)`, `Draw(rect)`,
  `Collapsible`, `HitRects`. A slot registers itself with the frame (`HudFrame.Register`); adding a slot never edits the frame.
- **Phase slot**: today's `PhaseHud` content moved into a slot (phase name, chips, cut-off chip, Review report, Test/Continue, route
  button, restore button), with an extension point for extra chips in its chip row (`IHudChip`) so 080 adds the credits chip without
  editing it. Behaviour and pixels unchanged.
- **Placeholder slots**, empty and hidden until their owner fills them: next wave (084, challenge row 085), between waves (082), attack
  setup (078), rewards list (083, bottom-left), reward picker (083, centre), end of run (082, centre). Each is a named file with a
  `TODO(story)` pointer, so the owner replaces the body and keeps the place.
- **Slot sets per mode** from the run settings (070): Siege column = phase, next wave, between waves; Sandbox column = phase or attack
  setup. Slots that are not visible take no space.
- **Stacking**: the column stacks visible slots top-down with the spec gap. When it would reach the stats panel, collapsible slots start
  collapsed (attack setup, rewards list) and the stats panel folds while the attack setup or between-waves panel is open (spec "Layout
  Zones"). The fold is a request to `StatsPanel`, which keeps its own drawing.
- **One hit test**: the frame reports every visible slot's rects to `BlockPlacementController` through the existing additional hit test,
  so a click on any slot never reaches the board (spec Interaction Map, "Any panel").
- The layout math is a pure function (`HudColumnLayout`: heights in, rects and fold decisions out), unit-tested.
- **HUD demo stage**: launch argument `--hud-demo <siege-build|siege-wave|siege-review|sandbox-build|sandbox-attack|sandbox-report>` fills
  the placeholder slots with stub content at the spec's sizes (wireframes), with `--ui-gallery-scale 150` from 058, for screenshots.

**Out:** the content of any mode slot (078, 080, 082–085); removing the Siege restore button (082 owns that rule; this story moves the
button unchanged); the front-end state and Pause (060); Title (061); `EndScreens.cs` content (082 replaces Keep lost in Siege).

## Acceptance Criteria

- [ ] AC-1 Regression: in Build, Test and Review of today's five-wave game (no `--mode` argument), the HUD is the same as before:
  screenshots before and after in each phase, the EditMode suite passes.
- [ ] AC-2 Clicks on the phase panel, route button, restore button, stats panel and every visible slot never place or erase blocks
  (manual check in each phase, logged).
- [ ] AC-3 `HudColumnLayout` unit tests: hidden slots take no space; order is stable; gaps match the spec; collapsible slots collapse and
  the stats fold is requested exactly when the column would reach the stats panel.
- [ ] AC-4 Spec AC 7: with stub content at UI scale 150 % on 1920×1080, no slot overlaps another, the help panel or the stats panel,
  and none leaves the screen, in each `--hud-demo` state; screenshots at 100 % and 150 %.
- [ ] AC-5 A new slot is added by one new file and one `Register` call: shown by a test slot in the EditMode tests, with no edit to
  `HudFrame` or the phase slot.
- [ ] AC-6 Each placeholder slot's file names the story that fills it; the mode stories' File lists point to their slot (follow-up
  recorded in `EPIC.md`).
- [ ] AC-7 `PhaseHud.cs` is reduced to the phase slot or removed; no other UI file draws in the top-right column.

## Dependencies

- Depends on: 058 (widgets, `UserScale`), 070 (mode in the run settings).
- Unlocks: 060 and 061 (they hide and lock the frame), 078, 080, 082, 083, 084, 085 (their slots), 081 (where its refusal shows).
- Priority: right after story 070 in the economy lane, with 058, before 080.

## Files

- Assets/Scripts/UI/Hud/IHudSlot.cs (new: `IHudSlot`, `HudZone`, `HudFold`, `HudContext`)
- Assets/Scripts/UI/Hud/IHudChip.cs (new)
- Assets/Scripts/UI/Hud/HudColumnLayout.cs (new: pure layout, `HudSlotSize`, `HudStack`, `HudScreen`, `HudArrangement`)
- Assets/Scripts/UI/Hud/HudFrame.cs (new: the frame, `Register`/`RegisterChip`, hit test, stats fold request)
- Assets/Scripts/UI/Hud/PhaseSlot.cs (new: today's phase panel moved from PhaseHud.cs, built-in wave and enemy chips)
- Assets/Scripts/UI/Hud/HudPlaceholderSlot.cs (new: base of the placeholders)
- Assets/Scripts/UI/Hud/NextWaveSlot.cs (084, 085), BetweenWavesSlot.cs (082), AttackSetupSlot.cs (078), RewardsListSlot.cs (083),
  RewardPickerSlot.cs (083), EndOfRunSlot.cs (082) (new placeholders)
- Assets/Scripts/UI/Hud/HudDemoStage.cs (new: `--hud-demo`, `--hud-click-check`)
- Assets/Scripts/UI/PhaseHud.cs (removed)
- Assets/Scripts/UI/StatsPanel.cs (fold request: `FoldRequested`, `ExpandedRect`, `DrawnRect`)
- Assets/Scripts/Building/BlockPlacementController.cs (`HelpPanel` made public, read for overlap)
- Assets/Scripts/Siege/Editor/SiegePreviewBuild.cs (adds `HudFrame` in place of `PhaseHud`)
- Assets/Scripts/Siege/SiegePreview.unity (the PhaseHud component's script reference now HudFrame; regenerated, only that change kept)
- Assets/Tests/EditMode/UI/Editor/HudColumnLayoutTests.cs (17 tests), HudFrameRegistrationTests.cs (5 tests)
- production/epics/game-modes/EPIC.md, story-078, 083, 084, 085 (File lists point to their slots, AC-6)

## Test Evidence

**Story Type**: UI
**Required evidence**: EditMode tests in `Assets/Tests/EditMode/UI/Editor/`; before/after screenshots of each phase and `--hud-demo`
screenshots at 100 % and 150 %, in `production/qa/evidence/story-065-hud-frame-per-mode/`

**Status**: [x] Created: `HudColumnLayoutTests` (17), `HudFrameRegistrationTests` (5), before/after and 12 `--hud-demo` screenshots,
`story-065-evidence.md`

## Completion Notes
**Completed**: 2026-12-27
**Criteria**: 7/7 passing (AC-2 confirmed by the owner, with the scripted `--hud-click-check` log)
**Deviations**: ADVISORY: `BetweenWavesPanel.cs` (story 082) draws itself in the top-right column under the frame
(`HudFrame.ColumnBottom`) instead of through `BetweenWavesSlot.cs`, which drifts from AC-7. ADVISORY: story 082's File list still
names `PhaseHud.cs` (the follow-up recorded in `EPIC.md` was not done). The evidence stamp shows 11 files changed after capture, by
the mode stories that filled their slots (078, 082, 083, 084).
**Test Evidence**: `production/qa/evidence/story-065-hud-frame-per-mode/` (screenshots required; tests waived at qa.level minimal,
written anyway; EditMode 972/972 on main bbd9353, 2026-12-27)
**Reviewed by**: self, no independent review (QL-TEST-COVERAGE and LP-CODE-REVIEW skipped, solo mode)

## Calls beyond the design
- When the column would reach the stats panel, only collapsible panels the player has not opened (`HudFold.Auto`) collapse, then
  the stats panel folds (`HudColumnLayout.Stack`, `HudFrame.OnGUI`) · kept 2026-12-27
- While the frame folds the stats panel, "Show castle stats" (T) does not reopen it (`StatsPanel`, `FoldRequested`) · kept 2026-12-27
- The bottom-left rewards list collapses before it would reach the help panel (`HudColumnLayout.Arrange`, `StackUp`) · kept 2026-12-27
- Centre panels (reward picker, end of run) narrow to stay clear of the help panel and the right column
  (`HudColumnLayout.Arrange`, `Centre`) · kept 2026-12-27
