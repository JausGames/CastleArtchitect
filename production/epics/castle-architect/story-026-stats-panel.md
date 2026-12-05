# Story 026: Castle stats panel

> **Epic**: castle-architect
> **Status**: Ready
> **Layer**: Presentation
> **Type**: UI
> **Estimate**: S
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-02

## Re-plan decision (story 039, 2026-12-05)

**Decision**: Retarget. Retarget: the stats panel counts vertices (blocks on points) instead of cells.

## Context

**GDD**: `design/game-brief.md`
**Requirement**: Brief building-tool expansion item 24, from the building-tool review with the owner, 2026-12-02


**ADR Governing Implementation**: N/A (minimal — no ADRs)
**ADR Decision Summary**: N/A (minimal — no ADRs)
**ADR Version**: N/A (minimal — no ADRs)

**Engine**: Unity 6000.3.10f1 | **Risk**: LOW
**Engine Notes**: none (no ADR engine-compatibility analysis at minimal)

**Control Manifest Rules (this layer)**: N/A (minimal — no control manifest)

---

## Acceptance Criteria

- [ ] A collapsible clay-tile panel in Build shows: towers, walls, houses, gates/gatehouses, columns, total blocks, highest level, enclosed ground area, and the shortest enemy route length to the keep
- [ ] Numbers update after every edit, from the same state the solver and pathfinder use
- [ ] After a wave, the panel also shows the last wave's result: walkers killed, blocks lost, and where the keep was hit from
- [ ] Text meets WCAG AA (art bible §4.5); Siege Indigo and Ember Gold appear only next to enemy and tower numbers
- [ ] Retained screenshots: the panel in Build and after a wave in Review

---

## Implementation Notes

- Counting must not rescan the castle per frame; listen to `CellsChanged`

---

## Out of Scope

- Graphs or history over several waves

---

## Files

- Assets/Scripts/UI/StatsPanel.cs (new)
- Assets/Scripts/UI/ClayUi.cs
- Assets/Scripts/Siege/SiegeDirector.cs

## QA Test Cases

*N/A — no qa-lead specs at this tier; implement against the Acceptance Criteria above*

---

## Test Evidence

*Governed by `qa.level`: at `qa.level: minimal` tests are waived (advisory), but the screenshots are not.*

**Story Type**: UI
**Required evidence**: Retained screenshots in `production/qa/evidence/story-026-stats-panel/`

**Status**: [ ] Not yet created

---

## Dependencies

- Depends on: `production/epics/castle-architect/story-014-build-path-preview.md`, `production/epics/castle-architect/story-011-art-clay-tile-ui.md`
- Unlocks: none
