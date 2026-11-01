# Story 005: Build/Test/Review phases and wave spawner

> **Epic**: castle-architect
> **Status**: Ready
> **Layer**: Feature
> **Type**: Integration
> **Estimate**: M
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: [set by /dev-story when implementation begins]

## Context

**GDD**: `design/game-brief.md`
**Requirement**: Brief MVP feature 5

**ADR Governing Implementation**: N/A (minimal — no ADRs)
**ADR Decision Summary**: N/A (minimal — no ADRs)
**ADR Version**: N/A (minimal — no ADRs)

**Engine**: Unity 6000.3.10f1 | **Risk**: HIGH
**Engine Notes**: none (no ADR engine-compatibility analysis at minimal)

**Control Manifest Rules (this layer)**: N/A (minimal — no control manifest)

---

## Acceptance Criteria

- [ ] The game has Build, Test and Review phases; building is possible only in Build and Review
- [ ] A *Test* button starts a wave: walker enemies spawn at the map edge and follow Story 004's path towards the keep
- [ ] Waves are data-driven (enemy count, spawn rate) and escalate across 3–5 waves
- [ ] When the wave ends (all enemies dead or the keep is destroyed) the game moves to Review, then back to Build
- [ ] The two phases read clearly apart (calm build, tense test) in the UI
- [ ] A retained screenshot of the Build phase and one of the Test phase

---

## Implementation Notes

- One enemy type (walker) only; its stats come from data
- Phase changes go through a single state machine so other systems react to one source

---

## Out of Scope

- Story 006: damage, breaches, win/lose
- Story 007: towers shooting back
- Additional enemy types

---

## Files

- Assets/Scripts/Siege/*.cs
- Assets/Scripts/UI/PhaseHud.cs
- Assets/Data/Waves/*

---

## QA Test Cases

*N/A — no qa-lead specs at this tier; implement against the Acceptance Criteria above*

---

## Test Evidence

*Governed by `qa.level`: at `qa.level: minimal` tests are waived (advisory), but UI screenshots are not.*

**Story Type**: Integration
**Required evidence**: playtest note, plus retained screenshots in `production/qa/evidence/`

**Status**: [ ] Not yet created

---

## Dependencies

- Depends on: `production/epics/castle-architect/story-004-enemy-pathfinding.md`
- Unlocks: `production/epics/castle-architect/story-006-health-win-lose.md`, `production/epics/castle-architect/story-007-auto-firing-towers.md`
