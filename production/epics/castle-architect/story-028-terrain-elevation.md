# Story 028: Terrain: elevation and rocks

> **Epic**: castle-architect
> **Status**: Complete
> **Layer**: Foundation
> **Type**: Integration
> **Estimate**: XL
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-05

## Re-plan decision (story 039, 2026-12-05)

**Decision**: Kept. Kept as built. Terrain vertex rules come from story 032.

## Context

**GDD**: `design/game-brief.md`
**Requirement**: Brief building-tool expansion item 26, from the building-tool review with the owner, 2026-12-02


**ADR Governing Implementation**: N/A (minimal — no ADRs)
**ADR Decision Summary**: N/A (minimal — no ADRs)
**ADR Version**: N/A (minimal — no ADRs)

**Engine**: Unity 6000.3.10f1 | **Risk**: HIGH
**Engine Notes**: none (no ADR engine-compatibility analysis at minimal)

**Control Manifest Rules (this layer)**: N/A (minimal — no control manifest)

---

## Acceptance Criteria

- [ ] The grid generator adds a deterministic height per quad from the seed (a gentle hill, data-driven: `hill_count`, `max_terrain_levels`), in whole levels so stacking still uses one level height
- [ ] A raised quad counts as solid ground for placement: level 0 of a block there sits on top of the terrain, and the support rule treats terrain as solid
- [ ] A few rock outcrops (data, `rock_count`) are unbuildable, impassable quads; placement refuses them with the reason *rock* (story 016)
- [ ] Walkers climb one terrain level per step and cannot climb two; the pathfinder cost of uphill steps is data (`uphill_cost`), so high ground is a real defensive position
- [ ] Tower range counts terrain height (`RangeFor(terrainLevel + height)`)
- [ ] The ground mesh shows the terrain steps as bevelled clay terraces in the Tabletop colour (art bible §3.4, §6)
- [ ] Existing preview scenes keep a flat map (terrain off by default in their settings), so earlier stories' validation still passes
- [ ] Retained screenshots: the hill map in Build, a castle on the hilltop, and walkers taking the slope

---

## Implementation Notes

- This touches the grid, placement, pathfinding and towers; land it behind a `GridSettings` flag
- Story 013's columns drop to the terrain top, not to height 0

---

## Out of Scope

- Smooth slopes or sculpting by the player
- Water (story 029)

---

## Files

- Assets/Scripts/Grid/GridGenerator.cs
- Assets/Scripts/Grid/GridData.cs
- Assets/Scripts/Grid/GridSettings.cs
- Assets/Scripts/Grid/GridRenderer.cs
- Assets/Scripts/Building/CastleState.cs
- Assets/Scripts/Building/SupportSolver.cs
- Assets/Scripts/Pathfinding/EnemyPathfinder.cs
- Assets/Scripts/Siege/TowerFireController.cs (comment only: range already counts terrain, see Calls beyond the design)

Also changed (outside the list, each a small hunk needed so "ground level" follows the terrain):

- Assets/Scripts/Building/CellClassifier.cs (`QuadTopology.GroundLevel` / `IsRock`; gates stand on the terrain top)
- Assets/Scripts/Building/BlockPlacementController.cs (ground pick only: one hunk in `TryPickCell`)
- Assets/Scripts/Building/Editor/PlacementReasonsValidation.cs, Assets/Data/Building/PlacementReasons.json (*rock* refusal)
- Assets/Scripts/Pathfinding/PathfindingSettings.cs (`uphill_cost`)
- Assets/Scripts/Siege/Walker.cs (walkers stand on the terrain top)
- Assets/Scripts/Siege/HealthModel.cs, FlankingRule.cs, TowerRangeView.cs (ground cell = terrain top)
- Assets/Scripts/TileSolver/TileSolverModel.cs (gate re-solve on the terrain top)
- Assets/Tests/EditMode/Pathfinding/Editor/PathfindingTests.cs (story 028 tests)

## Implementation summary

- **Heights are absolute levels.** A quad's terrain level is its *ground level*: the `HeightStep` of a block standing on it
  (`CastleState.GroundLevel(quad)`, 0 on a flat map). A block on a two-level terrace is at `HeightStep` 2, so the tile
  solver, the hover preview and the placeholder cubes already draw it on the terrace top with no change to
  `TileSolverView`. Cells below a quad's ground are inside the terrain and refused as *Outside the board*.
- **Flag:** `GridSettings.TerrainEnabled`, off by default; every existing scene and validation keeps a flat map and
  identical grid checksums (terrain enters `GridData.ComputeChecksum` only when present). For screenshots a player or
  editor play run can force it on with the `--terrain` launch argument (`GridRenderer.TerrainArgument`).
- **Generator** (`GridGenerator`): `hill_count` cone hills cut into `max_terrain_levels` equal rings (stepped
  terraces), placed from the seed within the inner 45% of the board; border quads stay at 0 and neighbours never differ
  by more than one level. `rock_count` single-quad rocks from interior quads, never on or beside the keep's start quad
  and never within two steps of each other.
- **Support** (`SupportSolver`, `CastleState.IsHeld`): terrain is solid. A block on its quad's ground is held and acts as
  a reach source for air blocks beside it; columns drop to the terrain top (story 013).
- **Pathfinding:** the ground cell of each quad is read on its terrain; a step up one level adds `UphillCost`
  (`uphill_cost`, default 3); a step of two or more levels, up or down, and a rock cost `EnemyPathfinder.ImpassableCost`
  (`PathfindingSettings.MaximumCost`), so they are taken only when nothing else reaches the keep.
- **Towers:** `HeightInBlocks` is the absolute top plus one, so `RangeFor(HeightInBlocks)` is
  `RangeFor(terrainLevel + height)` and the muzzle is on the real top.
- **Ground mesh** (`GridRenderer`): each quad's top on its terrain level; an edge down to a lower neighbour gets a
  45-degree Tabletop chamfer and a riser (groove tone, like the plinth side) down to the foot of the lower quad's groove;
  rocks are two or three smooth, lumpy, squashed-sphere boulders in the groove tone on their own material (submesh 4).
- **Placement pick:** `GridRenderer.TryRaycastGround` hits each quad's terrain top; `BlockPlacementController` uses it for
  the ground pick (the only change in that file).

## Calls beyond the design

1. **Absolute heights, not heights relative to the terrain.** The AC says "level 0 of a block there sits on top of the
   terrain"; it is met by the block on the terrain having `HeightStep` = terrain level. Chosen because the tile solver
   positions pieces at `HeightStep * BlockHeight` with no height hook, and because walls on a slope then join their
   neighbours at the same world height. The AC's `RangeFor(terrainLevel + height)` falls out unchanged.
2. **The level cap stays absolute** (`BuildSettings.HeightStepCount`, 6): a two-level hill leaves four levels to build.
   Every loop over `MaximumHeightSteps` (view, range rings, health, siege) keeps working unchanged. `max_terrain_levels`
   is capped at 3.
3. **Tuning lives in `GridSettings` / `PathfindingSettings` serialized fields**, like the other grid and pathfinding
   tuning, not a new JSON file: a JSON file would need a TextAsset wired into every scene builder. Names in the docs
   match the story's keys (`hill_count`, `max_terrain_levels`, `rock_count`, `uphill_cost`). Extra knobs: hill radius
   (3.2 hex spacings) and the terrain level height (0.36).
4. **Terrain level height is its own setting** (`GridSettings.TerrainLevelHeight`, 0.36) and must equal
   `BuildSettings.BlockHeight` (0.36); nothing enforces it.
5. **Climb limit applies both ways:** walkers cannot drop two levels either (a cliff is a cliff). Generated maps never
   have such a step, so this only matters for hand-made terrain.
6. **Impassable is a huge cost, not a hard block**, matching story 004's "a path is always found". A walker only crosses
   a rock or cliff when the keep is unreachable any other way, which generated maps rule out.
7. **Rocks keep a terrain level** (a rock on a hill sits on the terrace) and are never a gate.
8. **Touched files outside the story list** (listed under Files) so every "ground level = 0" rule follows the terrain;
   with terrain off each is byte-for-byte the same behaviour.
9. **Demo stages left flat:** `SiegeDirector` / `BuildUiDemoStage` / `OverhangDemoStage` screenshot stages still assume
   level 0; they run on flat scenes.

## Testing still needed

Nothing here has been compiled, run or looked at (the owner asked for code only).

- Compile in Unity 6000.3.10f1; run EditMode tests (`PathfindingTests`: 8 new, 5 existing must still pass;
  `FlankingRuleTests` and the rest unchanged).
- Re-run `PlacementReasonsValidation.Validate` (adds the *rock* scenario and two raised-ground scenarios), and the
  earlier stories' validations on their flat scenes, to confirm nothing changed with terrain off.
- Launch with `--terrain` and capture the retained screenshots in
  `production/qa/evidence/story-028-terrain-elevation/`: the hill map in Build, a castle on the hilltop, walkers taking
  the slope.
- Look for: cracks at terrace corners (the chamfer/groove filler triangles), riser and boulder winding (faces visible
  from outside), boulder size and colour against art bible §3.4, hover picking on terrace tops and on rocks (hover
  should show "Rock: nothing can be built here").
- Check the range rings and flank highlights on a hill: they are drawn at board height and may sit under terraces.
- Check walkers: they move in a straight line between quad centres, so they glide up a riser rather than step.
- Check pieces whose look depends on `HeightStep == 0` in `TileSolverView` (see Questions).

## Questions for the owner

1. `TileSolverView` (not touched; story 022 is editing it) treats `HeightStep == 0` as "on the ground" for the wall
   footing, house doors / entrances and its gate checks (around its lines 329, 1134-1153, 2457, 2596-2698). On a terrace
   those pieces read as upper levels (no footing, no door). The fix is to compare with `state.GroundLevel(quad)` /
   `state.IsGroundLevel(cell)` instead of 0. Do it after 022 merges?
2. Should the build level cap count from the terrain top (a hill does not cost build height) instead of staying absolute?
3. Is `uphill_cost` = 3 (three open steps per climb) the right default for "high ground is a real defensive position"?
4. Should the terrain level height be tied to `BuildSettings.BlockHeight` in code rather than kept equal by hand?
5. Range rings and the fill tool are drawn/applied on one absolute level; should they follow the terrain?

## QA Test Cases

*N/A — no qa-lead specs at this tier; implement against the Acceptance Criteria above*

---

## Test Evidence

*Governed by `qa.level`: at `qa.level: minimal` tests are waived (advisory), but the screenshots are not.*

**Story Type**: Integration
**Required evidence**: `validation.log`, pathfinding tests and retained screenshots in `production/qa/evidence/story-028-terrain-elevation/`

**Status**: [ ] Not yet created

---

## Dependencies

- Depends on: `production/epics/castle-architect/story-001-irregular-quad-grid.md`, `production/epics/castle-architect/story-004-enemy-pathfinding.md`, `production/epics/castle-architect/story-013-overhangs-auto-columns.md`, `production/epics/castle-architect/story-016-placement-refusal-reasons.md`
- Unlocks: `production/epics/castle-architect/story-029-moat-drawbridge.md`

## Completion Notes
**Completed**: 2026-12-05
**Criteria**: 8/8 closed (AC-1 to AC-3 and AC-5 to AC-6 on the owner's yes on the dual-grid build; AC-4 by four passing pathfinding tests and the owner's yes; AC-7 by `_terrainEnabled: 0` in the preview scenes)
**Deviations**: ADVISORY — AC-8 screenshots (`production/qa/evidence/story-028-terrain-elevation/`) were captured 2026-12-02 on the removed tile-piece castle, have no stamp, and were accepted by the owner as they are. ADVISORY — AC-5 (tower range on terrain) and walkers on the slope have no test or retained image in the dual-grid build. The five open questions above stay as notes.
**Test Evidence**: waived at qa.level minimal; EditMode suite 73/73 passed (2026-12-05, from story 039's results) including the terrain pathfinding tests; screenshots as above
**Reviewed by**: self, no independent review

## Calls beyond the design
- Heights are absolute levels: a block on a terrace sits at that level (`VertexCastleState.GroundLevel`, `DualCastleView`) · kept 2026-12-05
- The build level cap stays absolute (`BuildSettings.HeightStepCount`, 6); `max_terrain_levels` capped at 3 · kept 2026-12-05
- Terrain tuning lives in `GridSettings` / `PathfindingSettings` fields, not a JSON file; hill radius 3.2, terrain level height 0.36 · kept 2026-12-05
- Terrain level height must equal `BuildSettings.BlockHeight` by hand; nothing enforces it · kept 2026-12-05
- Walkers cannot drop two levels either (`EnemyPathfinder.StepCost`) · kept 2026-12-05
- Rocks and cliffs cost a huge amount rather than being a hard block (`EnemyPathfinder.ImpassableCost`) · kept 2026-12-05
- Rocks keep a terrain level and are never a gate · kept 2026-12-05
- Demo stages stay on flat maps · kept 2026-12-05
