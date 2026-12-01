# Story 011: Art pass — clay-tile UI/HUD

> **Epic**: castle-architect
> **Status**: Complete
> **Layer**: Presentation
> **Type**: UI
> **Estimate**: M
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-01

## Context

**GDD**: `design/game-brief.md`
**Requirement**: Brief MVP feature 11
**Visual source**: `design/art/art-bible.md` §3.5, §4.5, §7.1–§7.3

**ADR Governing Implementation**: N/A (minimal — no ADRs)
**ADR Decision Summary**: N/A (minimal — no ADRs)
**ADR Version**: N/A (minimal — no ADRs)

**Engine**: Unity 6000.3.10f1 | **Risk**: HIGH
**Engine Notes**: none (no ADR engine-compatibility analysis at minimal)

**Control Manifest Rules (this layer)**: N/A (minimal — no control manifest)

---

## Acceptance Criteria

*From the brief's MVP feature 11 and its Build → Test → Review loop:*

- [ ] HUD panels and buttons are opaque rounded "clay tiles" in the UI palette (Glaze Cream `#F2E8D8`, Kiln Ink `#2E2622`, Fired Terracotta `#96523D` primary, Panel Shade `#D9CBB6`, Chalk `#FFF6E5` focus), anchored to screen corners (§3.5, §4.5, §7.1)
- [ ] One rounded humanist sans with sizes 32 / 24 / 18 / 16 px at 1080p; no text below 16 px, and text scales with resolution (§7.1, §7.2)
- [ ] Icons are stamp-style with a single heavy outline, drawn from the piece silhouettes; shape meanings follow §3.5 (circle info, rounded square action, wedge threat, arch frame selected)
- [ ] Panels press in (~120 ms squash) and slide on (~200 ms overshoot); nothing loops at idle except the Build hover pulse; nothing flashes faster than 3 Hz (§7.1, §7.2)
- [ ] Keep health is diegetic only: the keep pennant lowers as health falls and the keep cracks in tiers (§7.3 decision)
- [ ] Every status pairs colour with an icon and a number; text meets WCAG AA (4.5:1); every Build action keeps a keyboard shortcut; nothing critical is hover-only (§7.2)
- [ ] Review states what failed in text (e.g. "Breach at gate · 3 pieces lost") (§7.2)

---

## Implementation Notes

- The Build HUD (help panel, hover prediction, gallery panel) exists today; restyle it rather than rebuilding behaviour.
- If playtests show players losing track of the keep during Test, the §7.3 fallback (a screen-space keep health bar) is a new story, not scope creep here.

---

## Out of Scope

- Story 009: lighting and grading
- Story 010: damage visuals on pieces (this story only shows the text report)
- Colour-blind mode (art bible §4.6) — separate follow-up

---

## Files

- Assets/Scripts/UI/ClayUi.cs
- Assets/Scripts/UI/PhaseHud.cs
- Assets/Scripts/UI/EndScreens.cs
- Assets/Scripts/Building/BlockPlacementController.cs
- Assets/Scripts/Building/PlacementHoverPreview.cs
- Assets/Scripts/TileSolver/BuildingGalleryPreview.cs
- Assets/Scripts/Siege/SiegeDirector.cs
- Assets/Scripts/Siege/HealthDamageView.cs

---

## QA Test Cases

*N/A — no qa-lead specs at this tier; implement against the Acceptance Criteria above*

---

## Test Evidence

**Story Type**: UI
**Required evidence**: a retained screenshot of each screen touched (Build HUD, Test HUD, Review report, Win, Lose, gallery panel) in `production/qa/evidence/story-011-art-clay-tile-ui/`. Automated tests waived at `qa.level: minimal`.

**Status**: [ ] Not yet created

---

## Dependencies

- Depends on: `production/epics/castle-architect/story-005-phases-wave-spawner.md`, `production/epics/castle-architect/story-006-health-win-lose.md`
- Unlocks: None

---

## Completion Notes
**Completed**: 2026-12-01
**Criteria**: 7/7 passing (motion, pennant lowering and shortcuts confirmed by the person; no still can show the motion)
**Deviations**: Closed with a BLOCKING evidence gap accepted by the person: no retained screenshot of the gallery panel (the BuildingGallery scene has no build method). Advisory: invalid-placement ghost still red (art bible §4.3); help panel title reads "Build" during Review; per-frame OnGUI allocations; URP Unlit loaded by `Shader.Find`; player-facing strings hard-coded. `SiegeDirector.cs` and `HealthDamageView.cs` changed beyond the original file list (pieces-lost tracking, keep pennant).
**Test Evidence**: waived at qa.level minimal; screenshots in `production/qa/evidence/story-011-art-clay-tile-ui/` (01–06)
**Reviewed by**: self, no independent review

## Calls beyond the design
- Phase tile top-right, help tile top-left, gallery tile bottom-right (`PhaseHud.cs`, `BlockPlacementController.cs`, `BuildingGalleryPreview.cs`) · kept 2026-12-01
- Test vignette and Win/Lose full-screen tint removed (`PhaseHud.cs`, `EndScreens.cs`) · kept 2026-12-01
- Fonts Nunito then Segoe UI fallback, none bundled (`ClayUi.cs`) · kept 2026-12-01
- Slide 200 ms ease-out-back, squash 6% over 120 ms (`ClayUi.cs`) · kept 2026-12-01
- Hover ghost pulses 1 Hz, ±15% alpha (`PlacementHoverPreview.cs`) · kept 2026-12-01
- Report wording "Breach at X · N pieces lost" / "No breach · 0 pieces lost"; a piece is a destroyed block plus blocks stacked on it (`ClayUi.cs`, `SiegeDirector.cs`) · kept 2026-12-01
- Green keep pennant lowering linearly with health (`HealthDamageView.cs`) · kept 2026-12-01
- Wave/enemy icons in Siege Indigo; Chalk focus ring on an ink keyline (`ClayUi.cs`) · kept 2026-12-01
