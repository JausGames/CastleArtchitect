# Story 015: Tower range rings on hover

> **Epic**: castle-architect
> **Status**: Complete
> **Layer**: Presentation
> **Type**: UI
> **Estimate**: S
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-02

## Context

**GDD**: `design/game-brief.md`
**Requirement**: Brief building-tool expansion item 13, from the building-tool review with the owner, 2026-12-02


**ADR Governing Implementation**: N/A (minimal — no ADRs)
**ADR Decision Summary**: N/A (minimal — no ADRs)
**ADR Version**: N/A (minimal — no ADRs)

**Engine**: Unity 6000.3.10f1 | **Risk**: LOW
**Engine Notes**: none (no ADR engine-compatibility analysis at minimal)

**Control Manifest Rules (this layer)**: N/A (minimal — no control manifest)

---

## Acceptance Criteria

- [x] Hovering an existing tower during Build draws its firing range as a ring on the ground, radius from `TowerFireSettings.RangeFor(height)`, the same function the siege uses
- [x] Hovering an empty cell where the placement would create or raise a tower shows the range the tower would have after the placement, so the player sees what one more level buys
- [x] When the placement would turn a tower into a wall or house (it gains a neighbour), the hover shows the lost ring as a faded dashed ring
- [x] Holding **R** shows every tower's ring at once; overlapping coverage reads darker
- [x] Rings use the Chalk selection colour (art bible §4.3), never Ember Gold, which is reserved for fire
- [x] Rings are hidden during Test
- [x] Retained screenshots: one tower hovered, a placement that raises a tower (before/after ring), and all rings shown with R

---

## Implementation Notes

- Ring thickness and opacity go in `SiegeLookData.json`
- When story 018 lands, the ring also shows the flanking bonus arc

---

## Out of Scope

- Line-of-sight occlusion of the ring
- Damage numbers

---

## Files

- Assets/Scripts/Building/PlacementHoverPreview.cs
- Assets/Scripts/Siege/TowerRangeView.cs (new)
- Assets/Scripts/Siege/TowerFireSettings.cs
- Assets/Data/Siege/SiegeLookData.json
- Assets/Data/Siege/SiegeLookData.md

## QA Test Cases

*N/A — no qa-lead specs at this tier; implement against the Acceptance Criteria above*

---

## Test Evidence

*Governed by `qa.level`: at `qa.level: minimal` tests are waived (advisory), but the screenshots are not.*

**Story Type**: UI
**Required evidence**: Retained screenshots in `production/qa/evidence/story-015-tower-range-rings/`

**Status**: [x] Created: `validation.log` and six retained screenshots

---

## Dependencies

- Depends on: `production/epics/castle-architect/story-007-auto-firing-towers.md`
- Unlocks: `production/epics/castle-architect/story-018-flanking-towers.md`

## Completion Notes
**Completed**: 2026-12-02
**Criteria**: 7/7 closed, each observed in the Siege preview player (`--ui-demo range-*`, see `validation.log`)
**Deviations**: OUT OF SCOPE — beyond the file list: `TowerFireController.cs` (creates and ticks the ring view; derives its towers with the shared `TowerRangeView.CollectTowerTops`), `SiegeLookSettings.cs` (the `range` group), `BlockPlacementController.cs` (exposes the hover and the block under the pointer; `PinHover` screenshot aid; "Hold R" help line), `PhaseHud.cs` (Restore castle moved to Ctrl+R), new `BuildUiDemoStage.cs` (self-booting screenshot stage, so `SiegeDirector` is untouched). ADVISORY — the hover screenshots pin the hover through `PinHover` instead of a real mouse, because a screenshot run has no pointer over the window; the pinned path calls the same `PlacementHoverPreview.Show` the mouse path does.
**Test Evidence**: waived at qa.level minimal; `validation.log` and six retained screenshots in `production/qa/evidence/story-015-tower-range-rings/` (01 tower hovered, 02 raise hover with before/after rings, 03 the same tower after the click, 04 lost ring, 05 every ring with R, 06 Test with no rings)
**Reviewed by**: self, no independent review

## Calls beyond the design
- The ring radius is the ground reach of the siege's range, sqrt(RangeFor(h)^2 - (h x block height)^2), because the siege measures range in 3D from the top of the tower (`TowerFireSettings.GroundReachFor`) · kept 2026-12-02
- Ring look: Chalk rim 0.05 wide with a 0.02 `#6B5E52` keyline inside, alpha 0.95; a `#6B5E52` fill at alpha 0.2 inside full rings, which is what makes overlaps darker (`SiegeLookData.json`, `range`) · kept 2026-12-02
- A raise hover shows the new ring full and the current ring faded (alpha 0.45, solid); a lost ring is alpha 0.6, 24 dashes at 55% (`SiegeLookData.json`) · kept 2026-12-02
- "Hovering a tower" means the tower is the hovered quad, the block under the pointer, or a quad sharing a corner with the placement whose tower would change; unchanged neighbours get no ring (`TowerRangeView.AddHoverRings`) · kept 2026-12-02
- Rings show in Build and Review (wherever editing is allowed), hidden in Test and behind an end screen (`TowerFireController`) · kept 2026-12-02
- Restore pre-wave castle moved from R to Ctrl+R in the phase HUD, because R is now held for all ranges; the lose screen's R is unchanged, it owns the keyboard (`PhaseHud.cs`) · kept 2026-12-02
- Help panel gains "Hold R: all tower ranges" (`BlockPlacementController.cs`) · kept 2026-12-02
