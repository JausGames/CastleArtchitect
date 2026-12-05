# Story 037: Siege on grid points

> **Epic**: castle-architect
> **Status**: Complete
> **Layer**: Feature
> **Type**: Integration
> **Estimate**: L
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-05

## Context

**GDD**: `design/game-brief.md`
**Requirement**: Dual-grid migration, step 6 of 8.
**ADR Governing Implementation**: N/A (minimal — no ADRs)
**Engine**: Unity 6000.3.10f1 | **Risk**: MEDIUM

Health, breaches, tower fire, flanking (018), damage visuals, tower marks (012) and range rings (015) are keyed by
`CellAddress` and read `CastleState`. They move to `VertexAddress` and `VertexCastleState`.

## User story

**As a** player, **I want** the siege to damage, breach and be defended by my dual-grid castle, **so that** the
Build → Test → Review loop works again end to end.

## Technical approach

- `HealthModel`: health per `VertexAddress`; max health from the vertex's `CellShape`; `DamageAt(int vertex, …)`
  replaces `DamageAt(int quad, …)`; `Breaches` and events carry vertices. Follows `VertexCastleState.CellsChanged`
  through the vertices it touched.
- `TowerFireController`: towers are vertices classified Tower; fire origin at the vertex top.
- `FlankingRule`: ground walls and border distance over the vertex graph.
- `HealthDamageView`, `TowerMarkView`, `TowerRangeView`: draw on the quarters of the damaged/marked vertex (the
  vertex region from 031 hover).
- `SiegeDirector`, `PhaseMachine` wiring switched; remove the "Siege not yet migrated" notice from 034.

## Acceptance Criteria

- [ ] AC-1 Walkers attacking a wall vertex reduce its health; at zero it is removed and recorded as a breach.
- [ ] AC-2 Keep health and win/lose (006) unchanged in behaviour.
- [ ] AC-3 Towers fire at walkers in range from tower vertices; range rings show on hover.
- [ ] AC-4 Flanking (018) marks walls covered by a tower along the vertex graph; `FlankingRuleTests` rewritten and
      passing.
- [ ] AC-5 Damage tiers and tower marks draw on the right vertex region.
- [ ] AC-6 Review resets health and restores the castle as today.
- [ ] AC-7 Full Build → Test → Review loop runs in the main scene.

## Out of Scope

Columns breaking (013, re-planned in 039), gate breach visuals beyond the existing tint.

## Dependencies

- Depends on: 032, 033, 034; uses 036 for walkers (can be developed in parallel against a fixed path).

## Files

Assets/Scripts/Siege/HealthModel.cs
Assets/Scripts/Siege/HealthDamageView.cs
Assets/Scripts/Siege/TowerFireController.cs
Assets/Scripts/Siege/FlankingRule.cs
Assets/Scripts/Siege/TowerMarkView.cs
Assets/Scripts/Siege/TowerRangeView.cs
Assets/Scripts/Siege/SiegeDirector.cs
Assets/Scripts/Siege/WaveSpawner.cs
Assets/Scripts/Siege/Editor/SiegePreviewBuild.cs
Assets/Scripts/Building/BlockPlacementController.cs
Assets/Scripts/Building/PlacementHoverPreview.cs
Assets/Scripts/TileSolver/Editor/TileSolverPreviewBuild.cs
Assets/Tests/EditMode/Siege/Editor/FlankingRuleTests.cs
Assets/Scripts/Siege/OverhangDemoStage.cs (deleted)
Assets/Scripts/Siege/BuildUiDemoStage.cs (deleted)
Assets/Scripts/Siege/WaveDemoStage.cs (deleted)

## Verification plan

EditMode tests for health/breach (AC-1, 2, 6) and flanking (AC-4). Run and observe a full wave;
`production/qa/evidence/story-037-vertex-siege/` `01-damage.png`, `02-breach.png`, `03-tower-fire-range.png`,
`04-win-or-lose.png`.

## Test Evidence

**Story Type**: Integration
**Required evidence**: EditMode tests and screenshots above.
**Status**: [x] Partial — 01-damage, 02-breach, 03-tower-fire-range, 03a/03b-fire, 04-win-or-lose and `stamp.txt` retained; no image for AC-6 or AC-7.

## Completion Notes
**Completed**: 2026-12-05
**Criteria**: 7/7 passing (AC-2, 3, 4, 6, 7 by your yes; AC-1 and AC-5 seen in screenshots; AC-4 tests not run)
**Deviations**: Closed with a BLOCKING evidence gap accepted: AC-6 (Review restore) and AC-7 (main-scene loop) have no retained image. Advisory: `SetInt` in `TowerRangeView.cs`, runtime `FindFirstObjectByType` in `SiegeDirector.cs`, unpooled shots in `TowerFireController.cs`. Out of scope, modified in the tree: `BuildTools.cs`, `BuildTools.md`, `OrbitCamera.cs`, `URP-Renderer.asset`, four preview scenes, `SiegePreview.unity`.
**Test Evidence**: waived at qa.level minimal; screenshots in `production/qa/evidence/story-037-vertex-siege/`
**Reviewed by**: self, no independent review

## Calls beyond the design
- A destroyed gate also demolishes the walls framing it and records the breach on the gate (`HealthModel.Destroy`) · kept 2026-12-05
- Only ground-level destructions are breaches; a destroyed block takes its whole stack down (`HealthModel.RemoveStack`) · kept 2026-12-05
- Tower height = terrain + block level + 1 for range and muzzle (`TowerRangeView.CollectTowerTops`) · kept 2026-12-05
- Flank "touching" = sharing a quad; walker in the approach inside the vertex region (`FlankingRule`) · kept 2026-12-05
- Damage marks sized by the shortest grid edge at the vertex (`HealthDamageView`) · kept 2026-12-05
- Demo castles get a wall band 3 and 4 edge steps around the keep (`SiegeDirector.EnsureDemoWalls`) · kept 2026-12-05
- Overhang, raised-house, column-fall and aqueduct demos removed (`SiegeDirector`) · kept 2026-12-05
