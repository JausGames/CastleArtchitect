# Story 013: Overhangs and automatic support columns

> **Epic**: castle-architect
> **Status**: Complete
> **Layer**: Core
> **Type**: Integration
> **Estimate**: L
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-02

## Re-plan decision (story 039, 2026-12-05)

**Decision**: Kept as built; follow-up. Cell overhangs and columns are complete history. Overhangs on points are re-planned as new story 040 (a block with no support needs a neighbour at its level; columns under spans).

## Context

**GDD**: `design/game-brief.md`
**Requirement**: Brief MVP features 2 and 3 (placement, context-driven shapes), from user request 2026-12-01: build sideways into the air like Townscaper, so wall bridges and raised houses are possible

**Visual target**: `design/art/references/pont-du-gard.png` (Pont du Gard: stacked arcades on stone piers)

**ADR Governing Implementation**: N/A (minimal — no ADRs)
**ADR Decision Summary**: N/A (minimal — no ADRs)
**ADR Version**: N/A (minimal — no ADRs)

**Engine**: Unity 6000.3.10f1 | **Risk**: HIGH
**Engine Notes**: none (no ADR engine-compatibility analysis at minimal)

**Control Manifest Rules (this layer)**: N/A (minimal — no control manifest)

**Decisions (owner, 2026-12-01)**: a column every N cells; a column blocks enemies while a span with no column lets them pass; when the siege destroys a column, the blocks it held up fall

---

## Acceptance Criteria

- [ ] A side-face click at a level above 0 places a block in the air next to the clicked block. You no longer need anything directly below it
- [ ] **Reach rule**: a block counts as supported when something solid is directly under it (a block, a gate or a column), or when it is at most **N** cells (`MaxOverhang`, data in `BuildSettings`, starting at 2) from a supported cell, counted through same-level blocks. A span of up to 2N cells between two supports gets no column
- [ ] **Auto-columns**: when a placement would go beyond N, a column drops from under that cell to the first solid thing below it, or to the ground. Columns come from occupancy alone and are never stored, so undo/redo puts them back without extra work, and the same layout always produces the same columns. A column is a stone pier, as wide as a wall cell and in the wall material, rising from the first solid thing below to the underside of the span
- [ ] The hover preview shows the columns a placement would create
- [ ] The player cannot select or remove columns directly. Removing blocks in Build re-runs the rule, so columns appear or disappear as needed. Placing a block into a column cell replaces that column segment
- [ ] Air cells are classified like any other level (wall, house, tower). Every air cell has a closed underside mesh, and no face is open from below. Every wall span between two supports has an arch on its underside running from support to support, like the existing one-cell bridge. Each arch springs from the tops of the two piers, and its rise adapts to the clear height below the deck. An overhang held by a single support has a corbelled underside, not a half-arch. In the bridge screenshot, the arch opening is visible and there is no see-through gap between the deck and the supports. A house in the air gets its roof
- [ ] **Pathing**: a ground cell that holds a column blocks enemies and can be broken like a wall. The ground under a span with no column stays open, so enemies walk under bridges
- [ ] **Tiers**: a span built above an existing deck drops its piers onto that deck, not to the ground. A 3-tier aqueduct between two towers (decks at three levels, each spanning between its own piers) builds with no floating block, and enemies walk under the lowest tier's arches
- [ ] **Siege**: a destroyed column stays broken for the rest of the Test phase, and no new column is generated while the Test phase runs. Every block that no longer meets the reach rule falls and is demolished with no undo history, like `TryDemolish`. This repeats until nothing else is unsupported. Restoring the snapshot at Review brings back the castle and its columns
- [ ] The Keep cannot be placed in the air
- [ ] The existing one-cell bridge (`CastleState.TryBridgeAxis` / `IsBridge`) becomes a case of this rule, and its validation (support removal, undo) still passes
- [ ] A connected 100-cell stroke, columns included, takes ≤14 ms to place and ≤7 ms to solve in the editor. That is story 003c's measured 8.9 ms and 4.4 ms plus 50%, which leaves room for the support search. Log both numbers in `validation.log`. `ValidateSolver()` covers: an overhang at N and at N+1, a 2N bridge, a 2N+1 bridge, a house in the air, a column destroyed in the siege causing a cascade fall, and undo/redo of each
- [ ] Retained screenshots: a wall bridge with enemies passing under it, a raised house on columns, a long overhang with its regular columns, the same castle before and after a column falls, and a 3-tier aqueduct between two towers, captured at an angle comparable to the reference image

---

## Implementation Notes

- Put the support rule in one pure function, `SupportSolver`, that `CastleState`, the hover preview, the siege and the view all call. It runs a BFS from cells that are supported from below. A column goes at the first cell whose distance would reach N+1, and the lower quad index wins ties so the result is deterministic
- Columns are derived state, like implied gates. Destroyed columns are tracked in a set the same way `_breachedGates` is, and that set is cleared by `Restore`
- The support check in `CastleState.CanPlace` (story 003b's "enforce in `CastleState`") becomes the reach rule; the bridge-pier cleanup in `BuildRemoveCommand` is superseded by re-running the rule
- If you remove a block from the middle of a stack, a one-level column segment fills the gap. This matches Townscaper and is accepted
- `MaxOverhang` is the same on every tier. Arch height comes from clearance, so tighter upper arches are made by placing piers by hand
- Column health goes in the siege health settings as data. Falling blocks reuse the destruction visuals from story 010

---

## Out of Scope

- Physics or animated collapse (blocks are simply demolished)
- Player-placed or player-removable columns
- Styles of arch or column, and the decor pass

---

## Files

- Assets/Scripts/Building/SupportSolver.cs
- Assets/Scripts/Building/CastleState.cs
- Assets/Scripts/Building/BuildSettings.cs
- Assets/Scripts/Building/BlockPlacementController.cs
- Assets/Scripts/Building/PlacementHoverPreview.cs
- Assets/Scripts/TileSolver/TileSolverView.cs
- Assets/Scripts/Pathfinding/EnemyPathfinder.cs
- Assets/Scripts/Siege/HealthModel.cs
- Assets/Scripts/Siege/HealthSettings.cs
- Assets/Scripts/Siege/WaveSet.cs
- Assets/Scripts/Siege/SiegeDirector.cs
- Assets/Scripts/Siege/OverhangDemoStage.cs
- Assets/Data/Waves/WaveData.json
- Assets/Data/Waves/WaveData.md
- Assets/Scripts/Building/Editor/BlockPlacementPreviewBuild.cs
- Assets/Scripts/TileSolver/Editor/TileSolverPreviewBuild.cs
- Assets/Scripts/Building/BlockPlacementPreview.unity
- Assets/Scripts/Siege/SiegePreview.unity
- Assets/Scripts/TileSolver/BuildingGallery.unity
- Assets/Scripts/TileSolver/TileSolverPreview.unity

## QA Test Cases

*N/A — no qa-lead specs at this tier; implement against the Acceptance Criteria above*

---

## Test Evidence

*Governed by `qa.level`: at `qa.level: minimal` tests are waived (advisory), but the screenshots are not.*

**Story Type**: Integration
**Required evidence**: playtest note or test; `validation.log` and retained screenshots in `production/qa/evidence/story-013-overhangs-auto-columns/`

**Status**: [ ] Not yet created

---

## Dependencies

- Depends on: `production/epics/castle-architect/story-003b-vertical-stacking.md`, `production/epics/castle-architect/story-003c-context-driven-buildings.md`, `production/epics/castle-architect/story-004-enemy-pathfinding.md`, `production/epics/castle-architect/story-006-health-win-lose.md`
- Unlocks: none

## Completion Notes
**Completed**: 2026-12-02
**Criteria**: 12/12 closed (timing accepted as pre-existing; hover-preview and mouse side-click confirmed by the owner without a retained image of the hover)
**Deviations**: ADVISORY — 100-cell stroke solves in 18.1 ms vs the 7 ms budget; the ground-level baseline in the same run solves in 17.7 ms, so it predates this story (logged as TD-009). ADVISORY — hover-preview criterion has the owner's "yes" but no retained screenshot. OUT OF SCOPE (approved) — `OverhangDemoStage.cs`, the two Editor validation scripts, `WaveSet.cs`, `WaveData.json/.md` and four preview scenes were changed beyond the story's original file list.
**Test Evidence**: waived at qa.level minimal; `validation.log` and six retained screenshots in `production/qa/evidence/story-013-overhangs-auto-columns/`
**Reviewed by**: self, no independent review

## Calls beyond the design
- Level cap raised from 4 to 6 so a 3-tier aqueduct fits (`BuildSettings`, four preview scenes) · kept 2026-12-02
- An air block needs a same-level neighbouring block (`CastleState.CanPlace`) · kept 2026-12-02
- Column health 70 (`Assets/Data/Waves/WaveData.json`) · kept 2026-12-02
- Arch crown 0.15 level, spring 0.94 of the clearance, rise at most 0.9 of half the span (`TileSolverView`) · kept 2026-12-02
- Three-course corbel under a one-sided overhang; floor slab 0.10 level with a corbel under an air house or tower (`TileSolverView`) · kept 2026-12-02
- Piers are wall-core width with a footing and a capital (`TileSolverView`) · kept 2026-12-02
- Columns come back when the Test phase ends (`SiegeDirector`) · kept 2026-12-02
- A broken column is reported as a wall in the breach report (`SiegeDirector`) · kept 2026-12-02
- Outside a wave, a destroyed block still takes its whole stack down (`HealthModel`) · kept 2026-12-02
- The keep needs a block or gate directly under it (`CastleState.CanPlace`) · kept 2026-12-02
- Hover text says "adds a column" (`PlacementHoverPreview`) · kept 2026-12-02
