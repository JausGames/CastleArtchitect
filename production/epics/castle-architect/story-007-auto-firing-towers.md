# Story 007: Auto-firing towers

> **Epic**: castle-architect
> **Status**: Ready
> **Layer**: Feature
> **Type**: Visual/Feel
> **Estimate**: M
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: [set by /dev-story when implementation begins]

## Context

**GDD**: `design/game-brief.md`
**Requirement**: Brief MVP feature 7

**ADR Governing Implementation**: N/A (minimal — no ADRs)
**ADR Decision Summary**: N/A (minimal — no ADRs)
**ADR Version**: N/A (minimal — no ADRs)

**Engine**: Unity 6000.3.10f1 | **Risk**: HIGH
**Engine Notes**: none (no ADR engine-compatibility analysis at minimal)

**Control Manifest Rules (this layer)**: N/A (minimal — no control manifest)

---

## Acceptance Criteria

- [ ] Tower blocks fire automatically at the nearest enemy in range during the Test phase
- [ ] A tower's range grows with its height; range, rate and damage come from data
- [ ] A shot is visible (projectile or line) and damages the enemy it hits
- [ ] Towers do nothing outside the Test phase
- [ ] A destroyed tower stops firing
- [ ] A retained screenshot shows a tower firing, with sign-off in `production/qa/evidence/`

---

## Implementation Notes

- Targeting uses distance on the grid or world positions; no player control (watch only)
- Enemy health and death come from the enemy defined in Story 005

---

## Out of Scope

- Repairs, upgrades, resources
- Player-controlled archers; ranged enemy types

---

## Files

- Assets/Scripts/Siege/TowerFire*.cs
- Assets/Data/Towers/*

---

## QA Test Cases

*N/A — no qa-lead specs at this tier; implement against the Acceptance Criteria above*

---

## Test Evidence

*Governed by `qa.level`: at `qa.level: minimal` tests are waived (advisory), but the retained screenshot is not.*

**Story Type**: Visual/Feel
**Required evidence**: retained screenshot in `production/qa/evidence/` + sign-off in `production/qa/evidence/auto-firing-towers-evidence.md`

**Status**: [ ] Not yet created

---

## Dependencies

- Depends on: `production/epics/castle-architect/story-003-tile-solver.md`, `production/epics/castle-architect/story-005-phases-wave-spawner.md`
- Unlocks: None
