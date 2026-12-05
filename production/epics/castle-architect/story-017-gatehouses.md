# Story 017: Gatehouses: a gate between two towers

> **Epic**: castle-architect
> **Status**: Ready
> **Layer**: Core
> **Type**: Integration
> **Estimate**: M
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-02

## Re-plan decision (story 039, 2026-12-05)

**Decision**: Retarget. Retarget: a gate is a vertex between two tower vertices (the rule decided 2026-12-03: an empty ground point with exactly two non-adjacent wall neighbours).

## Context

**GDD**: `design/game-brief.md`
**Requirement**: Brief building-tool expansion item 15, from the building-tool review with the owner, 2026-12-02


**ADR Governing Implementation**: N/A (minimal — no ADRs)
**ADR Decision Summary**: N/A (minimal — no ADRs)
**ADR Version**: N/A (minimal — no ADRs)

**Engine**: Unity 6000.3.10f1 | **Risk**: MEDIUM
**Engine Notes**: none (no ADR engine-compatibility analysis at minimal)

**Control Manifest Rules (this layer)**: N/A (minimal — no control manifest)

---

## Acceptance Criteria

- [ ] **Rule**: a gate whose two wall sides each end in a tower within one cell (the tower is the wall cell itself or that cell's neighbour along the wall) becomes a **gatehouse**. Like every shape, it is inferred, never a block type
- [ ] A gatehouse draws as a deeper arched passage with a portcullis (iron grid, `#4A4744`) in front of the timber door, and its two towers draw wider at the base. Cells above the gatehouse join it as one gate block (a walkway over the passage)
- [ ] A gatehouse has more health than a plain gate (data in `WaveData.json`, `gatehouse_health`); breaching it uses the existing breach path
- [ ] The two flanking towers fire at walkers attacking the gatehouse with a bonus (data, `gatehouse_fire_bonus`), so building a gatehouse is a real choice, not decoration
- [ ] Removing either tower turns the gatehouse back into a gate, with its damage fraction kept, as `HealthModel` already does for shape changes
- [ ] Hover preview names the result ("makes a gatehouse")
- [ ] `ValidateSolver()` covers: a gatehouse, a gate with one tower, a gate with towers two cells away (not a gatehouse), and undo/redo
- [ ] Retained screenshots: a gatehouse in Build, and the same gatehouse breached in Review

---

## Implementation Notes

- Add a `Gatehouse` value to `CellShape` (append, so saved values keep their meaning, as `TilePieceKind` already does)
- Health and fire bonus go in data; no literals

---

## Out of Scope

- Gates that open for the player (brief out of scope)
- A barbican or outer gate

---

## Files

- Assets/Scripts/Building/CellClassifier.cs
- Assets/Scripts/Building/CastleState.cs
- Assets/Scripts/TileSolver/TilePieceCatalog.cs
- Assets/Scripts/TileSolver/TileSolverView.cs
- Assets/Scripts/Siege/HealthModel.cs
- Assets/Scripts/Siege/TowerFireController.cs
- Assets/Data/Waves/WaveData.json
- Assets/Data/Waves/WaveData.md

## QA Test Cases

*N/A — no qa-lead specs at this tier; implement against the Acceptance Criteria above*

---

## Test Evidence

*Governed by `qa.level`: at `qa.level: minimal` tests are waived (advisory), but the screenshots are not.*

**Story Type**: Integration
**Required evidence**: `validation.log` and retained screenshots in `production/qa/evidence/story-017-gatehouses/`

**Status**: [ ] Not yet created

---

## Dependencies

- Depends on: `production/epics/castle-architect/story-003c-context-driven-buildings.md`, `production/epics/castle-architect/story-006-health-win-lose.md`, `production/epics/castle-architect/story-007-auto-firing-towers.md`
- Unlocks: `production/epics/castle-architect/story-029-moat-drawbridge.md`
