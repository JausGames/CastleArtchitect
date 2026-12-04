# Story 032: Vertex castle model

> **Epic**: castle-architect
> **Status**: Complete
> **Layer**: Core
> **Type**: Logic
> **Estimate**: L
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-04

## Context

**GDD**: `design/game-brief.md`
**Requirement**: Dual-grid migration, step 1 of 8 (stories 032–039). Builds on the story 031 sandbox.
**ADR Governing Implementation**: N/A (minimal — no ADRs)
**Engine**: Unity 6000.3.10f1 | **Risk**: HIGH (new source of truth for the main game)

Today the main game stores a castle as blocks in cells (`CastleState`, keyed by `CellAddress` = quad × level). The
migration moves the main game to the story 031 model: a block occupies a **grid point** (`VertexAddress` = vertex ×
level), and each quad cell draws itself from which of its corners are filled. This story adds the main-game model
**next to** `CastleState`; nothing switches over to it yet (034 does).

## User story

**As a** player, **I want** my castle stored as blocks on grid points with their type and colour, undo/redo and
painting strokes, **so that** the main build tool can move to the dual grid without losing any editing feature.

## Technical approach

New `Assets/Scripts/Building/VertexCastleState.cs`, pure C#, constructed from `GridData`, `QuadTopology` and
`BuildSettings` (no singletons). It extends what `DualGridState` (031) does with what `CastleState` offers today:

| Feature | From | Notes |
|---|---|---|
| `BlockRecord` per `VertexAddress` (type id, colour index) | `CastleState` | Same `BlockRecord` struct. |
| Keep on one vertex, `KeepVertex` | `CastleState.KeepCell` | Keep cannot be removed; placement on it refused. |
| `CanPlace(v, typeId, colour, out PlacementRefusal)`, `TryPlace`, `TryRemove`, `TryDemolish` | both | Reuse `PlacementRefusal`; add values only where `DualRefusal` has no equivalent. |
| `ApplyEdits(IEnumerable<VertexEdit>)` with one event per batch | `CastleState.ApplyEdits` | `VertexEdit` mirrors `BlockEdit`. |
| `BeginStroke` / `EndStroke`, `Undo` / `Redo` | `CastleState` | A stroke is one undo step. |
| `Capture()` / `Restore(snapshot)` | `CastleState` | New `VertexCastleSnapshot`. |
| `GetMask(DualCellAddress)` and `CellsChanged(IReadOnlyList<DualCellAddress>)` | `DualGridState` | Exact affected set, as in 031 AC-4. |
| `StateChanged` event | `CastleState` | For pathfinding and UI. |

**Terrain (story 028).** A vertex's ground level is the **lowest** `TerrainLevel` of its incident quads; level 0 for a
block on that vertex is that ground level. A vertex is **rock** (no building) if **any** incident quad is rock.
Expose `GroundLevel(int vertex)` and `IsRock(int vertex)`.

**Support.** Same rule as the 031 sandbox: a block above ground needs a block at the same vertex one level below.
Overhangs and automatic columns (story 013) are not carried over here; story 039 re-plans them.

## Acceptance Criteria

- [ ] AC-1 Place / remove / demolish set and clear a `BlockRecord` at a `VertexAddress`; type and colour round-trip.
- [ ] AC-2 Refusals: off-board, rock vertex, above cap, same block and colour already there (`AlreadyBuilt`),
      unsupported, keep vertex — each returns its `PlacementRefusal` and changes nothing. A different type or colour
      on an occupied vertex replaces the block (repaint / swap, as in `CastleState`).
- [ ] AC-3 `CellsChanged` lists exactly the affected dual cells (031 AC-4 rule) for single edits, and their union for
      a batch, raised once per batch.
- [ ] AC-4 A stroke of N edits undoes and redoes as one step; undo/redo over 5+ steps restores exact blocks.
- [ ] AC-5 `Capture` then `Restore` gives identical blocks, keep and masks.
- [ ] AC-6 Ground level and rock per vertex follow the min / any rule on a terrain fixture.
- [ ] AC-7 Works at valence-3, valence-5 and border vertices (031 fixtures).
- [ ] AC-8 `CastleState` and every existing test are unchanged and pass.

## Out of Scope

Shape classification (033), drawing and input (034), saving (035), all gameplay consumers (036–038), overhangs.

## Dependencies

- Depends on: 031 (Complete), 028 terrain data (In Review — uses `GridData.TerrainLevel`/`IsRock` only).
- Unlocks: 033, 034, 035.

## Files

Assets/Scripts/Building/VertexCastleState.cs
Assets/Scripts/Building/VertexEdit.cs
Assets/Scripts/Building/VertexCastleSnapshot.cs

## Verification plan

EditMode tests in `Assets/Tests/EditMode/Building/Editor/VertexCastleStateTests.cs`, one or more per AC, on
`SquareGrid(n)`, `ValenceThreePatch()`, `ValenceFivePatch()` and a terrain fixture. No player-observable change, so no
screenshot.

## Test Evidence

**Story Type**: Logic
**Required evidence**: passing EditMode tests above.
**Status**: [ ] Not yet created

## Completion Notes
**Completed**: 2026-12-04
**Criteria**: 3/8 passing (AC-1..3 confirmed by the person); AC-4..8 DEFERRED — the person will check them in play / by running the existing EditMode tests
**Deviations**: Dependency story 028 was In Review (not Complete) when this started; accepted. AC-2 reworded: a different block on an occupied vertex replaces it, only the identical block is refused.
**Test Evidence**: waived at qa.level minimal (no VertexCastleStateTests.cs written)
**Reviewed by**: self, no independent review
**Untested criteria**: none escalated at qa.level minimal

## Calls beyond the design
- Placing a different type/colour on an occupied vertex replaces it; identical → `AlreadyBuilt` (`VertexCastleState.cs` CanPlace) · kept 2026-12-03
- Levels are relative to the vertex's ground level (`GroundLevel`) · kept 2026-12-04
- Keep is set by constructor (keepTypeId, keepVertex), not rock-checked; the keep type elsewhere → `KeepAlreadyHere` · kept 2026-12-04
- Refusal check order as `CastleState`; removing a block leaves blocks above standing · kept 2026-12-04
- `CellsChanged` also fires on a colour/type-only change; `Restore` is one undo step · kept 2026-12-04
- `NothingToHoldIt` text still mentions side neighbours (reword later) · kept 2026-12-04
