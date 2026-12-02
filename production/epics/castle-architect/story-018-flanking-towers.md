# Story 018: Flanking towers cover the wall

> **Epic**: castle-architect
> **Status**: Ready
> **Layer**: Core
> **Type**: Logic
> **Estimate**: M
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-02

## Context

**GDD**: `design/game-brief.md`
**Requirement**: Brief building-tool expansion item 16, from the building-tool review with the owner, 2026-12-02


**ADR Governing Implementation**: N/A (minimal — no ADRs)
**ADR Decision Summary**: N/A (minimal — no ADRs)
**ADR Version**: N/A (minimal — no ADRs)

**Engine**: Unity 6000.3.10f1 | **Risk**: MEDIUM
**Engine Notes**: none (no ADR engine-compatibility analysis at minimal)

**Control Manifest Rules (this layer)**: N/A (minimal — no control manifest)

---

## Acceptance Criteria

- [ ] **Rule**: a tower *flanks* a wall when it touches the wall's end or side and projects at least one cell beyond the wall's outer face (the side facing the nearest spawn edge). Inferred from shape
- [ ] A flanking tower gets bonus damage (`flank_damage_bonus`, data) against walkers that stand next to the wall it flanks: the real reason towers project from curtain walls
- [ ] A tower that is merely in line with the wall gets no bonus
- [ ] The range ring (story 015) shows the flanked wall cells highlighted in Chalk when hovering a flanking tower
- [ ] Unit tests: a projecting corner tower flanks both walls, an in-line tower flanks none, a tower on the inner face flanks none, and a destroyed wall removes the bonus
- [ ] Retained screenshot: a projecting tower with its flanked wall highlighted

---

## Implementation Notes

- The outer face is defined from the spawn edges, so the rule needs only occupancy and the map; keep it a pure function next to `CellClassifier`

---

## Out of Scope

- Arrow-slit angles or line-of-sight
- Visual change to the tower itself (story 021 owns wall-top detail)

---

## Files

- Assets/Scripts/Siege/FlankingRule.cs (new)
- Assets/Scripts/Siege/TowerFireController.cs
- Assets/Scripts/Siege/TowerRangeView.cs
- Assets/Data/Towers/TowerData.json
- Assets/Data/Towers/TowerData.md
- Assets/Tests/EditMode/Siege/FlankingRuleTests.cs (new)

## QA Test Cases

*N/A — no qa-lead specs at this tier; implement against the Acceptance Criteria above*

---

## Test Evidence

*Governed by `qa.level`: at `qa.level: minimal` tests are waived (advisory), but the screenshots are not.*

**Story Type**: Logic
**Required evidence**: Unit tests and a retained screenshot in `production/qa/evidence/story-018-flanking-towers/`

**Status**: [ ] Not yet created

---

## Dependencies

- Depends on: `production/epics/castle-architect/story-007-auto-firing-towers.md`, `production/epics/castle-architect/story-015-tower-range-rings.md`
- Unlocks: none
