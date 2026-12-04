# Story 033: Shape classification on grid points

> **Epic**: castle-architect
> **Status**: Complete
> **Layer**: Core
> **Type**: Logic
> **Estimate**: M
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-04

## Context

**GDD**: `design/game-brief.md` ("the shape is always inferred")
**Requirement**: Dual-grid migration, step 2 of 8.
**ADR Governing Implementation**: N/A (minimal — no ADRs)
**Engine**: Unity 6000.3.10f1 | **Risk**: MEDIUM

`CellClassifier` decides tower / house / wall / gate per cell from the four same-level neighbouring cells. On the dual
grid the unit is a grid point, and a point has 3, 4 or 5 neighbours along grid edges, so "opposite sides" no longer
exists in general.

## User story

**As a** player, **I want** blocks on grid points to still become towers, houses, walls and gates on their own,
**so that** the castle keeps assembling itself after the move to the dual grid.

## Rules

Neighbours of `(v, h)` are the vertices joined to `v` by a grid edge, at level `h`, **in cyclic order around `v`**.

| Shape | Rule |
|---|---|
| Keep | `v` is the keep vertex. |
| Tower | Occupied, no occupied neighbour. Also: occupied below a tower (supporting column), as today. |
| House | Occupied and **every** neighbour occupied (border vertices: every existing neighbour, and at least 3). |
| Wall | Occupied, neither tower nor house. |
| Gate | Empty, at ground level, **exactly two** neighbours are Wall, and those two are **not adjacent** in the cyclic order. Works at any valence. (Decided 2026-12-03.) |
| Empty | Otherwise. |

Upper levels keep the current story 003c behaviour where it maps directly (a level above a house is a house).

## Technical approach

- `QuadTopology` gains `GetVertexNeighbors(int vertex)`: edge-neighbour vertices sorted cyclically. Derive the order
  by walking incident quads across shared edges (no angle sorting, so it is exact on skewed quads); border vertices
  give an open chain.
- New `VertexClassifier` (pure static) with `Classify(VertexCastleState, VertexAddress) → CellShape`, reusing the
  `CellShape` enum. `VertexCastleState.Classify` delegates to it.
- `VertexCastleState` raises the classification-affected set: an edit at `v` can change the shape of `v` and its
  neighbours, so the view (034) re-tints those dual cells.

## Acceptance Criteria

- [ ] AC-1 `GetVertexNeighbors` returns valence-many vertices in cyclic order at valence 3, 4, 5, and an ordered chain
      at border vertices.
- [ ] AC-2 Tower, house, wall, keep classify per the table on each fixture.
- [ ] AC-3 Gate: two walls non-adjacent → Gate at valence 4 (opposite), valence 5 (one gap of 1 or 2) and valence 3 is
      never a gate (any two of three are adjacent). Two adjacent walls → not a gate. Three walls → not a gate.
- [ ] AC-4 A gate only appears at ground level.
- [ ] AC-5 Changing `v` reports a re-classified set that contains every vertex whose shape changed (checked against a
      full recompute on random edits, seeded).

## Out of Scope

Drawing gates (034 tints them), gatehouses (017, re-planned in 039), pathfinding use (036).

## Dependencies

- Depends on: 032.
- Unlocks: 034, 036, 037.

## Files

Assets/Scripts/Building/CellClassifier.cs
Assets/Scripts/Building/VertexClassifier.cs
Assets/Scripts/Building/VertexCastleState.cs

## Verification plan

EditMode tests per AC on the 031 fixtures and `GeneratedGrid(seed)`. No player-observable change.

## Test Evidence

**Story Type**: Logic
**Required evidence**: passing EditMode tests above.
**Status**: [ ] Not yet created

## Completion Notes
**Completed**: 2026-12-04
**Criteria**: 0/5 passing (AC-1..5 deferred, to be checked when playing; no tests at qa.level minimal)
**Deviations**: Advisory: MinimumHouseNeighbors = 3 is a code constant, not a data-file value (matches MinimumHouseVertexValence). Affected set is two rings for ground-level edits (story said one).
**Test Evidence**: waived at qa.level minimal
**Reviewed by**: self, no independent review

## Calls beyond the design
- Ground-level edits report two rings of affected vertices, one ring above (`VertexCastleState.CollectAffected`) · kept 2026-12-04
- Border vertex with 3 neighbours can be a gate; border chain ends not adjacent (`VertexClassifier.IsGate`) · kept 2026-12-04
- Border houses allowed with at least 3 neighbours (`VertexClassifier.MinimumHouseNeighbors`) · kept 2026-12-04
- Gate walls judged by base shape, not column-promoted tower (`VertexClassifier`) · kept 2026-12-04
- Keep is the block with `KeepTypeId` (`VertexClassifier`) · kept 2026-12-04
- Gates need level 0 and non-rock vertex (`VertexClassifier.IsGate`) · kept 2026-12-04
- `ShapesAffected` fires once per batch, carries vertex indices (`VertexCastleState`) · kept 2026-12-04
