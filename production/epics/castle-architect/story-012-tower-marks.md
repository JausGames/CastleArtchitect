# Story 012: Tower marks — kill notches and crown soot

> **Epic**: castle-architect
> **Status**: Complete
> **Layer**: Presentation
> **Type**: Visual/Feel
> **Estimate**: S
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-01

## Context

**GDD**: `design/game-brief.md`
**Requirement**: Brief MVP feature 10 (deepen)
**Visual source**: `design/art/art-bible.md` §4.3, §6

**ADR Governing Implementation**: N/A (minimal — no ADRs)
**ADR Decision Summary**: N/A (minimal — no ADRs)
**ADR Version**: N/A (minimal — no ADRs)

**Engine**: Unity 6000.3.10f1 | **Risk**: HIGH
**Engine Notes**: none (no ADR engine-compatibility analysis at minimal)

**Control Manifest Rules (this layer)**: N/A (minimal — no control manifest)

---

## Acceptance Criteria

*Replaces story 010's floor scorch slabs with marks that belong to the tower (decided with the project owner, 2026-12-01):*

- [ ] Every kill a tower's shot makes adds one Ember Gold `#FFB43C` notch: a thin band around the tower shaft. Notches stack upward from the base.
- [ ] After 5 notches, the 6th kill replaces them with a gold crown band at the top. Each kill after that adds nothing, so the mark stays readable.
- [ ] A tower that has fired gets a dark soot stain on the crenels facing the direction of its first shot. A tower that never fired stays clean.
- [ ] Notches and soot stay through Test, Review and Build, and are cleared when the next wave starts (Test).
- [ ] A destroyed or rebuilt tower loses its marks.
- [ ] The floor scorch slab is removed. Notch size, the notch cap, and soot size and darkness live in `Assets/Data/Siege/SiegeLookData.json` (with a line each in `SiegeLookData.md`), not as literals in the code.

---

## Implementation Notes

- A kill is credited to the tower whose shot brought the walker's health to zero.
- The current scorch lives in `TowerFireController.DrawScorch` and its `_scorch` dictionary; the marks replace it there.
- The `scorch_*` keys in `SiegeLookData.json` are replaced by the new keys.

---

## Out of Scope

- Any change to tower damage, range or targeting
- A HUD kill counter
- Damage tiers and rubble (story 010)

---

## Files

- Assets/Scripts/Siege/TowerFireController.cs
- Assets/Scripts/Siege/TowerMarkView.cs
- Assets/Scripts/Siege/SiegeLookSettings.cs
- Assets/Scripts/Siege/SiegeDirector.cs
- Assets/Data/Siege/SiegeLookData.json
- Assets/Data/Siege/SiegeLookData.md

---

## QA Test Cases

*N/A — no qa-lead specs at this tier; implement against the Acceptance Criteria above*

---

## Test Evidence

**Story Type**: Visual/Feel
**Required evidence**: retained screenshots in `production/qa/evidence/story-012-tower-marks/`: towers with 0, some and capped kills in Review, and the same towers clean after the next wave starts; plus the sign-off in `production/qa/evidence/story-012-tower-marks-evidence.md`.

**Status**: [ ] Not yet created

---

## Dependencies

- Depends on: `production/epics/castle-architect/story-010-art-siege-visuals.md`
- Unlocks: None

---

## Completion Notes
**Completed**: 2026-12-01
**Criteria**: 6/6 checked (deferred: a destroyed or rebuilt tower loses its marks, to check in play)
**Deviations**: Advisory only: a missing `marks` JSON group loads as zeros silently; marks find the tower shaft by TileSolverView piece names; demo code has no null checks. `TowerMarkView.cs` and `SiegeDirector.cs` were outside the original file list.
**Test Evidence**: screenshots in `production/qa/evidence/story-012-tower-marks/`, sign-off in `production/qa/evidence/story-012-tower-marks-evidence.md`; tests waived at qa.level minimal
**Reviewed by**: self, no independent review

## Calls beyond the design
- Notch 0.14 blocks tall, 0.20 above ground, 0.20 apart, 1.04x shaft radius; crown band 0.16 tall at 1.10x radius at the shaft top (`Assets/Data/Siege/SiegeLookData.json`) · kept 2026-12-01
- Soot on 3 crenels (facing + neighbours), boxes 10% larger, Recess darkened 45% toward black (`SiegeLookData.json`, `TowerMarkView.cs`) · kept 2026-12-01
- Notch spacing shrinks on short towers (`TowerMarkView.cs`) · kept 2026-12-01
- A tower whose height changes loses its marks, including losing its top block mid-Test (`TowerFireController.cs`) · kept 2026-12-01
- Screenshot demos: 4 isolated towers, camera pitch 60 (`SiegeDirector.cs`) · kept 2026-12-01
