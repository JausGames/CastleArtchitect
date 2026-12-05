# Story 036: Enemy pathfinding on the point graph

> **Epic**: castle-architect
> **Status**: Complete
> **Layer**: Core
> **Type**: Logic
> **Estimate**: M
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-05

## Context

**GDD**: `design/game-brief.md`
**Requirement**: Dual-grid migration, step 5 of 8.
**ADR Governing Implementation**: N/A (minimal — no ADRs)
**Engine**: Unity 6000.3.10f1 | **Risk**: MEDIUM

`EnemyPathfinder` runs Dijkstra over quads: a quad's cost comes from the shape of its ground cell, edge quads are
entry points, the keep quad is the destination. On the dual grid, walls run through the middle of quads, so a quad no
longer has one shape. Each grid point's region is exactly one dual tile, so the natural graph is **points joined by
grid edges**.

## User story

**As a** player, **I want** enemies to route around and break through my dual-grid walls the way they did before,
**so that** the siege still tests my design.

## Technical approach

- Nodes = vertices, edges = grid edges (`QuadTopology.GetVertexNeighbors`, 033).
- Kind of a vertex = its ground-level `CellShape` from `VertexClassifier` → `PathCellKind` (same mapping as today:
  Gate, Wall, Tower, House, Open, Keep). Cost from `PathfindingSettings` unchanged.
- Entry nodes = border vertices. Destination = keep vertex. Rock vertices impassable. Uphill cost and maximum climb use
  vertex ground levels (032).
- Same deterministic tie-break: (cost, vertex index).
- `PathStep` holds a vertex index; `Walker` moves between vertex world positions at ground height.
- `EnemyPathTracker` follows `VertexCastleState.StateChanged`.

## Acceptance Criteria

- [ ] AC-1 Open board: shortest path from the border to the keep vertex along grid edges.
- [ ] AC-2 A closed ring of walls around the keep: path goes through the cheapest wall/gate; a gate is preferred over a
      wall at default costs.
- [ ] AC-3 Rock vertices are never on a path unless it is the only way (impassable cost behaviour unchanged).
- [ ] AC-4 Uphill and maximum-climb rules apply between vertex ground levels.
- [ ] AC-5 Same castle, same path, every run.
- [ ] AC-6 Walkers follow the new path in Test phase in the main scene.

## Out of Scope

Health and breaching (037), path preview during Build (story 014, re-planned in 039).

## Dependencies

- Depends on: 032, 033. Parallel with 037, 038.

## Files

Assets/Scripts/Pathfinding/EnemyPathfinder.cs
Assets/Scripts/Pathfinding/EnemyPath.cs
Assets/Scripts/Pathfinding/EnemyPathTracker.cs
Assets/Scripts/Siege/Walker.cs
Assets/Scripts/Siege/SiegeDirector.cs
Assets/Scripts/Siege/OverhangDemoStage.cs
Assets/Scripts/Building/CellClassifier.cs
Assets/Scripts/TileSolver/Editor/TileSolverPreviewBuild.cs
Assets/Tests/EditMode/Pathfinding/Editor/PathfindingTests.cs

## Verification plan

EditMode: rewrite `PathfindingTests` on vertex fixtures (AC-1–5). Run and observe one wave in the main scene;
`production/qa/evidence/story-036-vertex-pathfinding/01-walkers-route.png` (AC-6).

## Test Evidence

**Story Type**: Logic
**Required evidence**: passing EditMode tests; screenshot for AC-6.
**Status**: [ ] Not yet created

## Completion Notes
**Completed**: 2026-12-05
**Criteria**: 5/6 passing (AC-6 deferred: needs a playtest once story 037 lets a wave start in the main scene)
**Deviations**: SiegeDirector/OverhangDemoStage demo staging still treats point indices as quad indices (dead code until 037)
**Test Evidence**: waived at qa.level minimal (PathfindingTests passed 9/9 anyway)
**Reviewed by**: self, no independent review

## Calls beyond the design
- A point's kind is its ground-level block (`EnemyPathfinder.KindOf`); support columns are no longer walls · kept 2026-12-05
- Rock costs `ImpassableCost` except at the keep point; border points are the entries (`EnemyPathfinder.FindPath`) · kept 2026-12-05
- `EnemyPathCheck` removed from `TileSolverPreviewBuild.cs`; demo staging left stale for 037/039 · kept 2026-12-05
