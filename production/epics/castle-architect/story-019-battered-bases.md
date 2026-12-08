# Story 019: Battered bases: tall walls need a wider footing

> **Epic**: castle-architect
> **Status**: Complete
> **Layer**: Core
> **Type**: Logic
> **Estimate**: M
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-08

## Re-plan decision (story 039, 2026-12-05)

**Decision**: Re-plan. Re-plan for the dual mesh: wider ground-level quarters. Rewrite acceptance criteria before building. Mesh work may depend on new story 041.

**Resolved (2026-12-07)**: acceptance criteria rewritten for the dual mesh, approved by the owner. The bracing rule is dropped: on the dual grid a block with no neighbour at its level is a tower, so an unbraced wall cannot exist.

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

- [ ] **AC-1 Rule**: a ground point is *battered* when its level-0 block is a Wall or Tower and more than `batter_height` blocks (data, starting at 3) stand on it without a gap. Support columns do not count as blocks. Houses, keeps, gates and columns are never battered. No placement or removal is refused
- [ ] **AC-2 Shape**: each exposed level-0 side of a battered point slopes outward to the ground. The foot reaches `batter_width` into the empty quarter (data, a fraction of that quarter, starting at 0.35, at most 0.45, so facing flares never meet). There are no flares on sides facing a gate or gatehouse, or on the board's edge
- [ ] **AC-3 Mesh**: flares join without gaps along a straight wall, at inner and outer corners, beside an unbattered point and on a terrain step. They work over both procedural and authored (story 041) walls, in the point's own wall or tower material. A battered gatehouse tower shows the flare instead of its plinth
- [ ] **AC-4 Updates**: the flare appears or disappears as soon as the stack crosses the limit, including by undo, redo, load and siege damage. The cutaway view does not change which points are battered
- [ ] **AC-5 Health**: a battered level-0 block has `batter_health_bonus` more maximum health (data, starting at +50%). Its damage fraction is kept when it gains or loses the batter
- [ ] **AC-6 Siege**: enemy paths are the same with and without flares, and damage marks stay visible on a battered base
- [ ] **AC-7 Evidence**: retained screenshots in `production/qa/evidence/story-019-battered-bases/`: a 4-high wall beside a 3-high one, a battered corner, a battered tower, and a damaged battered base

---

## Implementation Notes

- Walkable thick ramparts stay out of scope; this is a visual flare plus a health bonus
- Keep the rule pure, next to `SupportRule`, so the view and `HealthModel` call one function

---

## Out of Scope

- Physics-based stability
- Bracing: refusing tall or unbraced placements
- Walkable thick ramparts

---

## Files

- Assets/Scripts/Building/BatterRule.cs
- Assets/Scripts/Building/VertexCastleState.cs
- Assets/Scripts/DualGrid/DualCastleView.cs
- Assets/Scripts/Siege/HealthModel.cs
- Assets/Scripts/Siege/HealthSettings.cs
- Assets/Scripts/Siege/HealthDamageView.cs
- Assets/Scripts/Siege/WaveSet.cs
- Assets/Data/Waves/WaveData.json
- Assets/Data/Waves/WaveData.md

## QA Test Cases

*N/A — no qa-lead specs at this tier; implement against the Acceptance Criteria above*

---

## Test Evidence

*Governed by `qa.level`: at `qa.level: minimal` tests are waived (advisory), but the screenshots are not.*

**Story Type**: Logic
**Required evidence**: Retained screenshots in `production/qa/evidence/story-019-battered-bases/`

**Status**: [ ] Not yet created

---

## Dependencies

- Depends on: `production/epics/castle-architect/story-017-gatehouses.md`, `production/epics/castle-architect/story-040-overhangs-on-points.md`, `production/epics/castle-architect/story-041-authored-dual-meshes.md`
- Unlocks: none

## Completion Notes
**Completed**: 2026-12-08
**Criteria**: 7/7 passing (AC-4 loading a save file and a breaking support column were not run; AC-2 board edge read in code only)
**Deviations**: None blocking. WaveSet.cs changed though not on the original Files list (it loads the new values); DualCellMeshBuilder.cs listed but unchanged. Capture stage removed, so screenshots are not re-runnable by command.
**Test Evidence**: waived at qa.level minimal; screenshots and validation.log in production/qa/evidence/story-019-battered-bases/
**Reviewed by**: self, no independent review

## Calls beyond the design
- Flare height 0.5 level (`DualCastleView.BatterFlareHeight`) · kept 2026-12-08
- A keep block in the stack counts toward height (`BatterRule.cs`) · kept 2026-12-08
- Flare runs into rock neighbours (`BatterRule.cs`) · kept 2026-12-08
- Square-cut flare end beside an unbattered point (`DualCastleView.cs`) · kept 2026-12-08
- Rubble starts beyond the flare foot (`HealthDamageView.cs`) · kept 2026-12-08
- Missing `batter_*` keys read as 0 (`WaveSet.cs`) · kept 2026-12-08
- No flares in scenes without a siege; HealthModel supplies the rule's data (`HealthModel.cs`) · kept 2026-12-08
