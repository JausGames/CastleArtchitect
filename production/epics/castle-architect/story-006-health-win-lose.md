# Story 006: Health, breaches, win/lose

> **Epic**: castle-architect
> **Status**: Ready
> **Layer**: Feature
> **Type**: Logic
> **Estimate**: M
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: [set by /dev-story when implementation begins]

## Context

**GDD**: `design/game-brief.md`
**Requirement**: Brief MVP feature 6

**ADR Governing Implementation**: N/A (minimal — no ADRs)
**ADR Decision Summary**: N/A (minimal — no ADRs)
**ADR Version**: N/A (minimal — no ADRs)

**Engine**: Unity 6000.3.10f1 | **Risk**: HIGH
**Engine Notes**: none (no ADR engine-compatibility analysis at minimal)

**Control Manifest Rules (this layer)**: N/A (minimal — no control manifest)

---

## Acceptance Criteria

- [ ] Every block and the keep has health, with values from data
- [ ] Enemies attack the block that blocks their path; a block at 0 health is destroyed and the graph updates (a breach), so Story 004's path can reroute
- [ ] Damaged blocks look damaged, so the player can trace a breach to a part of the castle in Review
- [ ] Keep health reaching 0 ends the wave as a loss: lose screen, then back to Build with the castle intact
- [ ] Surviving all waves shows a win screen with a restart
- [ ] A test covers damage, destruction, and the win/lose conditions
- [ ] Retained screenshots of the damaged-block look and of the win and lose screens

---

## Implementation Notes

- Destroyed blocks are removed through the same path as player edits, so the tile solver re-resolves the surrounding pieces
- After a wave, Review restores nothing automatically; the player repairs by rebuilding (free in the MVP)

---

## Out of Scope

- Repair costs, resources, economy
- Story 007: tower damage to enemies

---

## Files

- Assets/Scripts/Siege/Health*.cs
- Assets/Scripts/UI/EndScreens.cs
- Assets/Tests/EditMode/Siege/HealthAndOutcomeTests.cs

---

## QA Test Cases

*N/A — no qa-lead specs at this tier; implement against the Acceptance Criteria above*

---

## Test Evidence

*Governed by `qa.level`: at `qa.level: minimal` tests are waived (advisory), but UI screenshots are not.*

**Story Type**: Logic
**Required evidence**: `Assets/Tests/EditMode/Siege/HealthAndOutcomeTests.cs`; retained screenshots in `production/qa/evidence/`

**Status**: [ ] Not yet created

---

## Dependencies

- Depends on: `production/epics/castle-architect/story-003-tile-solver.md`, `production/epics/castle-architect/story-005-phases-wave-spawner.md`
- Unlocks: None
