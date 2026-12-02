# Story 021: Wall-top defences: arrow slits, hoardings, machicolations

> **Epic**: castle-architect
> **Status**: Ready
> **Layer**: Presentation
> **Type**: Visual/Feel
> **Estimate**: M
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-02

## Context

**GDD**: `design/game-brief.md`
**Requirement**: Brief building-tool expansion item 19, from the building-tool review with the owner, 2026-12-02


**ADR Governing Implementation**: N/A (minimal — no ADRs)
**ADR Decision Summary**: N/A (minimal — no ADRs)
**ADR Version**: N/A (minimal — no ADRs)

**Engine**: Unity 6000.3.10f1 | **Risk**: LOW
**Engine Notes**: none (no ADR engine-compatibility analysis at minimal)

**Control Manifest Rules (this layer)**: N/A (minimal — no control manifest)

---

## Acceptance Criteria

- [ ] Wall and tower faces facing the nearest spawn edge get arrow slits; the count per face follows height (data, `slits_per_level`). Inner faces get none
- [ ] A wall at `hoarding_height` levels or more (data) gets a timber hoarding (covered wooden gallery) overhanging its outer face
- [ ] A tower at `machicolation_height` levels or more gets stone machicolations (corbelled parapet) under its cap
- [ ] All three are chosen by rule from shape and height, never by the player, and follow art bible §6 (fired-clay stone, Timber joinery)
- [ ] Hoardings take damage tiers and burn away first when the wall is damaged (reusing story 010's tiers)
- [ ] Solve time of a 100-cell stroke does not rise more than 10% (logged in `validation.log`)
- [ ] Retained screenshots: a low wall, a mid wall with hoardings, and a tall tower with machicolations, at the gallery angle

---

## Implementation Notes

- Thresholds in `TilePieceCatalog` proportions or a new data block; no literals
- Pure detail: no change to health or fire unless story 018 later chooses to read it

---

## Out of Scope

- Gameplay effect of slits or hoardings

---

## Files

- Assets/Scripts/TileSolver/TileSolverView.cs
- Assets/Scripts/TileSolver/TilePieceCatalog.cs
- Assets/Scripts/TileSolver/CastleVisualStyle.cs
- Assets/Scripts/Siege/HealthDamageView.cs

## QA Test Cases

*N/A — no qa-lead specs at this tier; implement against the Acceptance Criteria above*

---

## Test Evidence

*Governed by `qa.level`: at `qa.level: minimal` tests are waived (advisory), but the screenshots are not.*

**Story Type**: Visual/Feel
**Required evidence**: Retained screenshots and `validation.log` in `production/qa/evidence/story-021-wall-top-defences/`

**Status**: [ ] Not yet created

---

## Dependencies

- Depends on: `production/epics/castle-architect/story-003c-context-driven-buildings.md`, `production/epics/castle-architect/story-010-art-siege-visuals.md`
- Unlocks: none
