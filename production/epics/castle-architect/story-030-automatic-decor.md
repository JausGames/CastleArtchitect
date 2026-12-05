# Story 030: Automatic decor: banners, torches, trees

> **Epic**: castle-architect
> **Status**: Draft (re-plan needed, story 039)
> **Layer**: Presentation
> **Type**: Visual/Feel
> **Estimate**: M
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-02

## Re-plan decision (story 039, 2026-12-05)

**Decision**: Re-plan. Re-plan automatic decor for the dual mesh. Rewrite acceptance criteria before building.

## Context

**GDD**: `design/game-brief.md`
**Requirement**: Brief building-tool expansion item 28, from the building-tool review with the owner, 2026-12-02

**Decision (owner, 2026-12-02)**: decor is automatic and never decided by the player

**ADR Governing Implementation**: N/A (minimal — no ADRs)
**ADR Decision Summary**: N/A (minimal — no ADRs)
**ADR Version**: N/A (minimal — no ADRs)

**Engine**: Unity 6000.3.10f1 | **Risk**: MEDIUM
**Engine Notes**: none (no ADR engine-compatibility analysis at minimal)

**Control Manifest Rules (this layer)**: N/A (minimal — no control manifest)

---

## Acceptance Criteria

- [ ] Decor is placed by rule from the castle's shape, deterministically from the quad index, with no player control and no decor tool: the same castle always gets the same decor
- [ ] **Banners**: towers at or above `banner_min_height` (data) fly a pennant on the cap; gatehouses (story 017) hang a banner over the passage; the keep keeps its own pennant
- [ ] **Torches**: a pair of torches beside every gate and gatehouse door, and one on every `torch_every_cells` cells of walkway. Torches are unlit in Build and Review and lit (small flicker, Ember Gold emissive) only in Test, and banners hang still in Build and sway only in Test, so Build stays calm (art bible §2.1, §4.4, §6)
- [ ] **Trees**: small clay trees grow on empty ground cells that are at least `tree_clearance` cells from any block and inside courtyards, in clumps; a tree disappears when the player builds on or next to its cell and returns when the cell is cleared
- [ ] Decor never blocks placement, clicks, enemies or tower fire; trees do not affect pathing
- [ ] Decor reacts to the siege: a banner on a destroyed tower falls with it, and torches go out on a breached gate
- [x] Art bible §1.3, §3.4 and §6 allow automatic decor caused by the player's shape and the siege (amended and approved by the owner 2026-12-02); the build matches it
- [ ] Decor adds at most 10% to solve time and a draw-call budget set in data; both logged in `validation.log`
- [ ] Retained screenshots: one castle with decor in Build, in Test with torches lit, and in Review after a breach

---

## Implementation Notes

- Decor is derived state like columns; it is never stored or saved
- Use GPU instancing for trees and torches
- Colours from the art bible palette; banners use the house-variant roofs, never Siege Indigo

---

## Out of Scope

- Player-placed decor or a decor toggle per object
- Animals, people or NPCs (art bible §5: any moving figure is a threat)

---

## Files

- Assets/Scripts/TileSolver/DecorRule.cs (new)
- Assets/Scripts/TileSolver/DecorView.cs (new)
- Assets/Scripts/TileSolver/TileSolverView.cs
- Assets/Scripts/Siege/SiegePhaseLighting.cs
- Assets/Scripts/Siege/HealthDamageView.cs
- Assets/Data/Siege/SiegeLookData.json

## QA Test Cases

*N/A — no qa-lead specs at this tier; implement against the Acceptance Criteria above*

---

## Test Evidence

*Governed by `qa.level`: at `qa.level: minimal` tests are waived (advisory), but the screenshots are not.*

**Story Type**: Visual/Feel
**Required evidence**: Retained screenshots and `validation.log` in `production/qa/evidence/story-030-automatic-decor/`

**Status**: [ ] Not yet created

---

## Dependencies

- Depends on: `production/epics/castle-architect/story-003c-context-driven-buildings.md`, `production/epics/castle-architect/story-010-art-siege-visuals.md`, `production/epics/castle-architect/story-017-gatehouses.md`
- Unlocks: none
