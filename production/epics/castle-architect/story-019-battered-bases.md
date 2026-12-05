# Story 019: Battered bases: tall walls need a wider footing

> **Epic**: castle-architect
> **Status**: Draft (re-plan needed, story 039)
> **Layer**: Core
> **Type**: Logic
> **Estimate**: M
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-02

## Re-plan decision (story 039, 2026-12-05)

**Decision**: Re-plan. Re-plan for the dual mesh: wider ground-level quarters. Rewrite acceptance criteria before building. Mesh work may depend on new story 041.

## Context

**GDD**: `design/game-brief.md`
**Requirement**: Brief building-tool expansion item 17, from the building-tool review with the owner, 2026-12-02


**ADR Governing Implementation**: N/A (minimal — no ADRs)
**ADR Decision Summary**: N/A (minimal — no ADRs)
**ADR Version**: N/A (minimal — no ADRs)

**Engine**: Unity 6000.3.10f1 | **Risk**: MEDIUM
**Engine Notes**: none (no ADR engine-compatibility analysis at minimal)

**Control Manifest Rules (this layer)**: N/A (minimal — no control manifest)

---

## Acceptance Criteria

- [ ] **Rule**: a wall or tower column taller than `batter_height` levels (data, starting at 3) gets a battered (flared) base drawn on its exposed outer faces at ground level: the talus of real curtain walls. No placement is refused for this
- [ ] A wall column taller than `max_unbraced_height` levels (data, starting at 5) must be braced: a same-level neighbour on either side, or a house or tower against it at ground level. An unbraced placement is refused with the reason *too tall to stand alone* (story 016)
- [ ] A battered base adds health to the ground cell (`batter_health_bonus`, data), so building tall also makes the foot stronger
- [ ] Battered bases do not change pathing; the flare stays inside the cell footprint
- [ ] Unit tests: a column at the batter height, one level above it, an unbraced column at the limit, a braced one, and removing the brace in Build (the higher blocks are refused, not deleted: removal of the brace is refused with the reason *holds up a tall wall*)
- [ ] Retained screenshots: a tall battered wall next to a low wall

---

## Implementation Notes

- Walkable thick ramparts stay out of scope; this is a visual flare plus a placement rule
- Keep the rule pure, next to `SupportSolver`, so the hover preview, `CanPlace` and the view all call one function

---

## Out of Scope

- Physics-based stability
- Walkable thick ramparts

---

## Files

- Assets/Scripts/Building/StabilityRule.cs (new)
- Assets/Scripts/Building/CastleState.cs
- Assets/Scripts/TileSolver/TileSolverView.cs
- Assets/Scripts/Siege/HealthModel.cs
- Assets/Data/Waves/WaveData.json
- Assets/Tests/EditMode/Building/StabilityRuleTests.cs (new)

## QA Test Cases

*N/A — no qa-lead specs at this tier; implement against the Acceptance Criteria above*

---

## Test Evidence

*Governed by `qa.level`: at `qa.level: minimal` tests are waived (advisory), but the screenshots are not.*

**Story Type**: Logic
**Required evidence**: Unit tests and retained screenshots in `production/qa/evidence/story-019-battered-bases/`

**Status**: [ ] Not yet created

---

## Dependencies

- Depends on: `production/epics/castle-architect/story-013-overhangs-auto-columns.md`, `production/epics/castle-architect/story-016-placement-refusal-reasons.md`
- Unlocks: none
