# Story 018: Flanking towers cover the wall

> **Epic**: castle-architect
> **Status**: Complete
> **Layer**: Core
> **Type**: Logic
> **Estimate**: M
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-05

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
- Assets/Tests/EditMode/Siege/FlankingRuleTests.cs (new) — written at `Assets/Tests/EditMode/Siege/Editor/FlankingRuleTests.cs`, see Calls beyond the design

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

## Implementation Notes (as built, 2026-12-02)

- `Assets/Scripts/Siege/FlankingRule.cs` (new): pure static rule over `GridData`, `QuadTopology` and a wall predicate.
  `BorderDistances` (quad steps to the map edge, once per grid), `CollectGroundWalls`, `FindFlankedWalls`,
  `ProjectsBeyond`, `CollectApproach` (the quads next to the flanked wall) and `IsInAny` / `Contains` (point in quad).
- `TowerFireSettings.cs`: parses `flank_damage_bonus` and `flank_min_projection`; `DamageAgainst(bool flanked)`.
- `TowerFireController.cs`: re-derives each tower's flanked walls and approach quads with the towers (so a destroyed
  wall removes the bonus on the next frame); a shot that lands on a walker inside its tower's approach deals
  `DamageAgainst(true)`.
- `TowerRangeView.cs`: hovering a tower (or a placement, using `PreviewClassify`) outlines its flanked wall cells on the
  ground with the ring's Chalk rim and dark keyline; `FlankedWalls` exposes the set for validation logs.
- Data: `TowerData.json` gains `flank_damage_bonus: 0.5` and `flank_min_projection: 0.75` (documented in `TowerData.md`).

## Calls beyond the design

- **Outer face**: a side of a ground wall cell is outer when it is on the map border or its neighbour is fewer quad
  steps from the border than the wall cell (walkers spawn on every border quad). A wall in the middle of the map running
  toward the edge can have two outer sides · 2026-12-02
- **Touches** means shares an edge *or a corner* with a ground wall cell, so a corner tower set out diagonally beyond the
  corner (the real projecting corner tower on a quad grid) counts · 2026-12-02
- **Projects one cell**: measured per wall cell and per outer side, as the tower centre's distance beyond the wall
  cell's centre along the side's outward normal, in depths of that wall cell; threshold `flank_min_projection = 0.75`
  (below 1 so irregular quads still count; in line = 0, inner face = -1) · 2026-12-02
- **Which wall is flanked**: every ground wall cell edge-connected to a touched cell, within the tower's ground reach
  (the ring radius), whose own outer face the tower projects beyond. So a tower beside a wall's end flanks that wall but
  not the wall it stands in line with, and the highlight never runs past the ring · 2026-12-02
- **Next to the wall**: a walker is next to the flanked wall when it stands inside a quad sharing an edge with a flanked
  cell, judged when the shot lands (not when it is fired) · 2026-12-02
- **Bonus** is multiplicative on the shot: damage x (1 + `flank_damage_bonus`), 0.5 by default · 2026-12-02
- **Only ground walls** (level 0) are flanked, since walkers walk on the ground; upper wall levels and gates are not · 2026-12-02
- **Highlight look**: no new look keys; the flanked cells reuse the range ring's Chalk rim material and keyline
  (`SiegeLookData.json`, `range`: `ring_width`, `keyline_width`, `ring_alpha`, `ground_lift`), drawn as a band just inside
  each cell's edges on the ground, where a narrow wall leaves the ground visible. Shown on hover only, not with R · 2026-12-02
- **Tests location**: the file is `Assets/Tests/EditMode/Siege/Editor/FlankingRuleTests.cs`, not `.../Siege/`, because
  the project has no assembly definitions and only an `Editor` folder compiles against NUnit (as `PathfindingTests`) · 2026-12-02
- **Beyond the file list**: `TowerFireSettings.cs` (parses the two new keys); `.meta` files for the new script, test and
  folders were written by hand with fresh GUIDs · 2026-12-02

## Testing still needed

Nothing has been compiled or run (owner's rule for this wave: code only).

- [ ] Compile in Unity 6000.3.10f1 with no errors (the code was reviewed by hand only)
- [ ] Run `FlankingRuleTests` (EditMode): projecting corner tower flanks both walls; tower beside a wall end; tower on
      the outer face; in-line tower flanks none; inner-face tower flanks none; destroyed wall removes the bonus; approach;
      reach limit; border distances; damage bonus
- [ ] Criterion 2 in the Siege preview: a flanking tower's shots hurt walkers at the foot of its wall more (e.g. log
      damage per hit) and a non-flanking tower's do not
- [ ] Criterion 4, retained screenshot in `production/qa/evidence/story-018-flanking-towers/`: a projecting tower hovered
      with its flanked wall cells outlined in Chalk; check the band is visible beside the wall pieces and not hidden
      under them, and that it reads as selection (Chalk), not fire
- [ ] Hover a placement that would make a projecting tower and check the outline previews correctly
- [ ] Frame time while walls are being destroyed in Test with many towers (flanks re-derive on every castle change)

## Questions for the owner

1. Should a tower set out diagonally beyond a corner (touching only at a corner) count as touching the wall? Built: yes.
2. Is 0.75 cell depths the right projection threshold, and 50% the right bonus?
3. Should holding R also show every tower's flanked walls, or only the hover? Built: hover only.
4. Should "next to the wall" include walkers inside the castle at the wall's inner foot? Built: yes (any side of a flanked cell).

## Completion Notes
**Completed**: 2026-12-05
**Criteria**: 6/6 passing (rule, bonus, in-line, ring highlight and unit tests by your yes; screenshot retained)
**Deviations**: Advisory: the "Testing still needed" frame-time check (many towers, walls being destroyed) was never done. The retained screenshot `01-flank-hover.png` (2026-12-02) was captured on the old quad code and predates story 037's vertex rewrite of the flanking rule; no evidence stamp exists.
**Test Evidence**: waived at qa.level minimal; screenshot `production/qa/evidence/story-018-flanking-towers/01-flank-hover.png`
**Reviewed by**: self, no independent review

## Calls beyond the design (as kept on close)
- Bonus is multiplicative on the shot, +50% (`flank_damage_bonus` 0.5, `Assets/Data/Towers/TowerData.json`) · kept 2026-12-05
- Projection threshold 0.75 (`flank_min_projection`, `TowerData.json`) · kept 2026-12-05
- Only ground-level walls are flanked; upper levels and gates are not (`FlankingRule.cs`) · kept 2026-12-05
- A walker counts as next to the wall when judged at the moment the shot lands (`TowerFireController.cs`) · kept 2026-12-05
- Flanked-wall highlight reuses the range ring's Chalk rim and keyline, on hover only, not with R held (`TowerRangeView.cs`) · kept 2026-12-05
- Tests live at `Assets/Tests/EditMode/Siege/Editor/FlankingRuleTests.cs` (only an Editor folder compiles against NUnit here) · kept 2026-12-05
- "Touches" and "outer face" follow story 037's vertex versions (`FlankingRule.cs`) · kept 2026-12-05
