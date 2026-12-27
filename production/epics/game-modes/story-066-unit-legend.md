# Story 066: Unit legend

> **Epic**: game-modes
> **Status**: Complete
> **Layer**: Presentation
> **Type**: UI
> **Estimate**: S
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-27

## Context

**Spec**: `design/ux/front-end-screens.md`, Unit legend wireframe and notes, "Entry & Exit Points" (Unit legend), "Data Requirements"
(unit types, `UnitLegend.json`), Open Question 7c (owner, 2026-12-23), spec AC 13b
**Builds on**: story 058 (`PipScale`, `LetterStamp`, `Icon(Texture)`, `FocusList`, `Scrim`), 060 (Pause entry, Esc order, freeze),
071 (unit roster data: id, placeholder tint, speed, health, what it attacks)
**Engine**: Unity 6000.3.10f1 | **Risk**: LOW

**Goal:** the player can look up any of the seven unit types — what it looks like, what it does, what it attacks — from anywhere.

## Scope

**In:**
- Modal 760 over the scrim, one row per type in the order types are introduced in Siege: silhouette, name, two-line description, Speed
  and Health as three-pip scales, and "Attacks: {text}". All seven always listed, in both modes.
- `Assets/Data/UI/UnitLegend.json`, keyed by the roster's ids (071's file is not edited): name, description, attacks text, icon path.
- **Silhouette**: the authored icon once 076 provides it; until then `LetterStamp` filled with the unit's placeholder tint.
- **Pips**: speed and health rounded to thirds of the roster's range, so balancing (087) never needs a text change.
- Opens from U in play, Units on Pause (060) and on Title (061, once it exists), and from any unit icon (next-wave panel 084, attack setup
  078, unit hint 064) — scrolled to and focused on that unit. During an attack, U freezes it like Pause and closing resumes.
- Up/Down move between units; Esc, U or Back close to the opener. Registers its Esc step.
- `--front-end units [<id>]` opens it directly, on a unit if given, for captures.

**Out:** unit behaviour (071–074); authored icons (076, art); the icons in other panels (their stories call the legend's open method).

## Acceptance Criteria

- [ ] AC-1 Spec AC 13b: all seven types listed with silhouette or tinted letter stamp, name, description, speed and health pips and
  attacks text.
- [ ] AC-2 It opens from U, Pause and every unit icon that exists, on the right unit; Title entry works once 061 exists.
- [ ] AC-3 The pip rounding is a pure function with EditMode tests (lowest, highest, middle of the range, a single-unit roster).
- [ ] AC-4 A roster id with no row in `UnitLegend.json` shows its id and a letter stamp and logs a warning, never an error.
- [ ] AC-5 During an attack, U freezes it and closing resumes with no lost or doubled units (060's check).
- [ ] AC-6 Keyboard alone with the focus ring; at 150 % on 1920×1080 the list scrolls by keyboard and stays on screen.
- [ ] AC-7 Screenshots of the full legend and opened on one unit, at 100 % and 150 %.
- [ ] AC-8 The legend appears on the frame after U or the click, and no frame while it opens or closes exceeds 16.6 ms
  (spec AC 19; profiler capture).

## Dependencies

- Depends on: 058, 060, 071. Icons from 076 when they exist.

## Files

- Assets/Scripts/UI/FrontEnd/UnitLegend.cs (new: the modal, U key, Pause and Esc registration)
- Assets/Scripts/UI/FrontEnd/UnitLegendData.cs (new: parse, rows, pip rounding)
- Assets/Scripts/UI/FrontEnd/UnitLegendStrings.cs (new)
- Assets/Scripts/UI/FrontEnd/UnitLegendStage.cs (new: --front-end units [<id>], --unit-legend-check keys|freeze)
- Assets/Scripts/UI/FrontEnd/FrontEndCheckStage.cs (Snapshot made internal, reused for AC-5)
- Assets/Data/UI/Resources/UnitLegend.json and Assets/Data/UI/UnitLegend.md (new; in Resources/ so the game can load it)
- Assets/Tests/EditMode/UI/Editor/UnitLegendTests.cs (17 tests)

## Test Evidence

**Story Type**: UI
**Required evidence**: EditMode tests; screenshots of the legend in `production/qa/evidence/story-066-unit-legend/`

**Status**: [x] Created: `UnitLegendTests` (17), `story-066-evidence.md`, `check-log.txt`, 4 screenshots (full and on Archer, 100 %
and 150 %)

## Completion Notes
**Completed**: 2026-12-27
**Criteria**: 8/8 passing (AC-2 and AC-5 confirmed by the owner; AC-8 accepted by the owner as tech debt TD-014)
**Deviations**: ADVISORY (logged as TD-014): AC-8 not met as written. The legend's own first draw takes 5.4–6.6 ms (about 4 ms
unexplained); frames in the 11 from the key reached 34.7–62.5 ms on the shared machine; no profiler capture. ADVISORY: no
authored unit icons exist yet (076 added 3D models, not 2D icons), so every `icon` in `UnitLegend.json` is empty and the legend
shows tinted letter stamps. The evidence stamp shows 7 files changed after capture by later stories.
**Test Evidence**: `production/qa/evidence/story-066-unit-legend/` (screenshots required; tests waived at qa.level minimal,
written anyway; UI suite 303/303 at capture, EditMode 972/972 on main bbd9353, 2026-12-27)
**Reviewed by**: self, no independent review (QL-TEST-COVERAGE and LP-CODE-REVIEW skipped, solo mode)

## Calls beyond the design
- Each unit's description and attacks line beyond the spec's two drafts (Climber: "Towers and the keep are too tall.")
  (`UnitLegend.json`) · kept 2026-12-27
- Letter stamps use the board's unit tints (`SiegeLookData.json` `unit_looks`); Runner and Archer letters reach 4.59:1, just over
  4.5 (`UnitLegend.cs`) · kept 2026-12-27
- At 150 % the list scrolls instead of shrinking (`UnitLegend.cs`) · kept 2026-12-27
- Letter stamps stay until 2D unit icons are authored; the `icon` paths are empty (`UnitLegend.json`) · kept 2026-12-27
