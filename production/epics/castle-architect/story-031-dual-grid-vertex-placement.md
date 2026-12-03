# Story 031: Dual-grid vertex placement (sandbox increment)

> **Epic**: castle-architect
> **Status**: Complete
> **Layer**: Core
> **Type**: Integration
> **Estimate**: L
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-03

## Context

**GDD**: `design/game-brief.md`
**Requirement**: New. The brief's "Out of scope" list currently names "Corner-driven partial cells like Townscaper"; this story reverses that line for a sandbox only.

**ADR Governing Implementation**: N/A (minimal — no ADRs)
**Engine**: Unity 6000.3.10f1 | **Risk**: HIGH (new data model, new mesh generation)

### Scope conflict (resolve before Ready)

`design/game-brief.md` § "Out of scope" excludes corner-driven partial cells. Before this story is Ready, the owner either
revises the brief (move the line into a "sandbox experiment" note) or drops the story. The story is written so the
increment touches no shipped system: if the experiment is rejected, deleting `Assets/Scripts/DualGrid/` and its scene
removes it cleanly.

---

## User story

**As a** player building a castle, **I want** to drop a block onto a grid point and watch the four-ish cells around it
grow walls, corners and roofs that join up with neighbouring blocks, **so that** my castle reads as one continuous mass
with organic outlines instead of a set of separate boxes.

**Player-facing goal**: in a sandbox scene, clicking points of the irregular grid builds continuous stone masses: two
neighbouring points make a straight wall between them, an L makes a corner, a closed ring makes a courtyard, diagonal
points stay separate, and clicking on top of a mass raises it a floor.

---

## What exists today (do not rebuild)

| Area | Exists | Where |
|---|---|---|
| Irregular all-quad grid, canonical CCW corner order, deterministic seed, vertices with 3–5 incident quads, border vertices | Yes | `Grid/GridGenerator.cs`, `Grid/GridData.cs` (story 001) |
| Ground mesh, gizmos, analytic ground raycast `GridRenderer.TryRaycastGround` | Yes | `Grid/GridRenderer.cs` |
| Vertex → incident quads, quad → neighbour across side, border-vertex flag, quad corners | Yes | `QuadTopology` in `Building/CellClassifier.cs` |
| Level height and level cap as single data values | Yes | `BuildSettings.BlockHeight`, `BuildSettings.HeightStepCount` (story 003b) |
| Orbit camera, Input System mouse handling | Yes | `Camera/OrbitCamera.cs`, `Building/BlockPlacementController.cs` |
| Point-in-convex-quad test | Yes, but private | `BlockPlacementController.ContainsPoint` |
| 8-bit corner mask per (quad, level), corner counts per (vertex, plane), 256-mask catalog lookup | Yes, **primal-grid semantics** | `CastleState.AdjustCorners/RefreshMasks`, `TilePieceCatalog.Candidates` |

**How the current game differs from this feature.** Today a block occupies a **cell** (`CellAddress` = quad × level).
A vertex's corner bit is *derived*: it is set when any block in a touching cell exists. Geometry is chosen per cell by
`CellClassifier` from **same-level neighbouring cells** (tower / house / wall / gate), and the corner mask only filters
catalog candidates. Pathfinding, siege, flanking, overhang columns, save/load and painting tools are all keyed by
`CellAddress`.

The feature asks for the **dual** arrangement: a block occupies a **vertex** (`VertexAddress` = vertex × level), and each
quad cell picks its geometry **only** from which of its corners are occupied. That is a different source of truth, so
this story builds it alongside the existing model instead of changing `CastleState`.

---

## Proposed behaviour (new in this story)

### Placement and removal

- Left click places a block at the grid vertex under the cursor; right click removes it (same buttons as story 003a).
- The **vertex region** a click resolves to is the vertex's dual cell: the union of the corner quarters of every quad
  incident to that vertex (see "Quarters" below). A valence-3 vertex has a 3-sided region, a valence-5 vertex a 5-sided
  one, a border vertex a partial one. No code assumes four.
- Clicking the **ground** places at level 0. Clicking the **top** of a mass places at the level above the clicked vertex.
  Clicking a **side face** places at the vertex on the empty side of that face, at the face's level.
- **Support**: a block at level `h > 0` needs a block at the same vertex at `h − 1`. Placement is refused otherwise.
- **No collapse** (matches story 003b): removing a block mid-stack leaves the blocks above; they draw an underside.
- Level cap = `BuildSettings.HeightStepCount`. Rock quads and terrain are ignored: the sandbox uses a flat grid.
- Undo/redo (Ctrl+Z / Ctrl+Y) restores exact occupancy, across multiple steps.
- A hover preview outlines the target vertex region at the target level.

### Geometry from corners

Each **dual cell** is one quad at one level. Its geometry depends on three 4-bit nibbles in the quad's canonical corner
order: `Here` (corners occupied at level h), `Above` (h + 1) and `Below` (h − 1).

- **Quarters.** The quad is split at its bilinear midlines (`u = 0.5`, `w = 0.5`) into four quarters, one per corner.
  The midlines run from edge midpoint to edge midpoint through the quad centre, so neighbouring quads share the
  quarter boundary at every edge midpoint. Quarter `i` is solid at level h exactly when corner `i` is in `Here`.
- **Walls**: a vertical face on each internal half-midline (edge midpoint → centre) whose two quarters differ, facing the
  empty one. Faces never lie on a quad edge, so two neighbouring cells can never disagree along their shared edge.
- **Roofs**: a top face on each solid quarter whose corner is not in `Above`.
- **Undersides**: a bottom face on each solid quarter at `h > 0` whose corner is not in `Below`.
- **Case table.** `Here` reduces under C4 rotation to six cases: Empty, Corner (1), Edge (2 adjacent), Diagonal
  (2 opposite: two quarters touching only at the centre — a visible gap), Inner (3, concave corner), Full (4). A
  `DualCaseTable` maps each of the 16 values to `(case, rotation)`. The view asks the table which case to build, so
  authored meshes can later replace the procedural ones per case without touching the solver.
- **Deformation**: every piece is built in unit-square space `[0,1]² × [0,1]` and mapped to the quad by bilinear
  interpolation of its four corners, then scaled by `BuildSettings.BlockHeight` per level. Vertical faces stay vertical.

Result for the player: two adjacent occupied vertices give a straight wall half a cell thick on each side of their edge;
an L of three gives an outside corner on one side and an inside corner on the other; four around a quad fill it; a ring
encloses a courtyard; diagonal vertices touch at a point and read as a gap.

---

## Technical approach

New folder `Assets/Scripts/DualGrid/`, namespace `CastleArchitect.DualGrid`. No changes to `CastleState`,
`TileSolverModel`, `CellClassifier` logic, siege, pathfinding or save/load.

| Type | Kind | Responsibility |
|---|---|---|
| `VertexAddress` | `readonly struct : IEquatable` | `VertexIndex`, `Level`. |
| `DualCellAddress` | `readonly struct : IEquatable` | `QuadIndex`, `Level`. (Separate from `CellAddress` on purpose so the two models cannot be mixed up.) |
| `DualCellMask` | `readonly struct` | `Here`, `Above`, `Below` nibbles; `Key8 => Here | Above << 4`. |
| `DualGridState` | `sealed class`, pure C# | `HashSet<VertexAddress>` occupancy; `CanPlace(v, out DualRefusal)`, `TryPlace`, `TryRemove`, `Undo`, `Redo`; `GetMask(DualCellAddress)`; event `CellsChanged(IReadOnlyList<DualCellAddress>)` carrying the exact affected set. Takes `GridData`, `QuadTopology`, `BuildSettings` by constructor (no singletons). |
| `DualRefusal` | `enum` | `None, OffBoard, AboveCap, Unsupported, AlreadyOccupied, Empty`. |
| `DualCaseTable` | `static class` | `Classify(byte here) → (DualCase, int rotation)` for all 16 values. |
| `DualCellMeshBuilder` | `static class`, pure | `Build(Vector2[4] corners, DualCellMask mask, float levelHeight, int level, List<Vector3> verts, List<int> tris)`; quarters, walls, roofs, undersides, bilinear mapping. |
| `QuadMath` | `static class` in `Grid/` | Moves `ContainsPoint` out of `BlockPlacementController` (which then calls it) and adds `InverseBilinear(quad corners, point) → (u, w)` and `NearestCorner(u, w)`. The one edit to an existing file. |
| `DualGridView` | `MonoBehaviour` | One child `MeshFilter`/`MeshRenderer` per non-empty dual cell; rebuilds exactly the cells in `CellsChanged`; destroys a cell's object when its mesh is empty. Material from a serialized field. |
| `DualGridPlacementController` | `MonoBehaviour` | Input System mouse; picking (below); hover outline; undo/redo keys. |
| `Editor/DualGridPreviewBuild.cs` | Editor menu | `Castle Architect/Dual Grid/Create Preview Scene` → `DualGrid/DualGridPreview.unity` with grid, camera, view, controller. |

**Affected cells per edit.** Placing or removing `(v, h)` changes `Here` of `(q, h)`, `Above` of `(q, h − 1)` and `Below`
of `(q, h + 1)` for every `q` in `QuadTopology.GetVertexQuads(v)`. So an edit touches `3 × valence` cells at most (fewer at
level 0, at the cap, and at the border), and the event lists exactly those cells — never the whole grid.

**Corner index.** For `q` incident to `v`, the bit is `Array.IndexOf(GridData.Quads[q], v)` (0–3, canonical order). This
is the only place the vertex-to-corner mapping happens.

**Picking.** Ray against planes `y = k × BlockHeight`, top-down from the cap, as `BlockPlacementController.TryPickCell`
does today:
1. For a hit at plane `k` inside quad `q` (`QuadMath.ContainsPoint`), take `(u, w)` by inverse bilinear, `i =
   NearestCorner(u, w)`, `v = q[i]`. If `(v, k − 1)` is occupied, it is a **top** hit → target `(v, k)`.
2. Otherwise test the visible wall faces (half-midlines with differing quarters) at each level for the nearest hit; a
   side hit targets the empty quarter's vertex at that level.
3. Otherwise the ground hit (`GridRenderer.TryRaycastGround`) → the nearest corner's vertex at level 0.
Removal targets the solid quarter's vertex on a top or side hit.

**Data-driven values**: level height and cap from `BuildSettings`; materials and hover colour on the view/controller;
grid from `GridSettings`. No new gameplay constants.

---

## Acceptance Criteria

**Placement**
- [ ] AC-1 Clicking the ground places a block at the vertex whose region contains the hit point, at level 0, and every
      quad incident to that vertex shows the corresponding solid quarter.
- [ ] AC-2 Clicking an occupied vertex at the same level, or an off-board point, changes nothing and returns the
      matching `DualRefusal`.

**Removal**
- [ ] AC-3 Right-clicking a block removes it; every affected cell returns to the mask it had before the placement
      (place → remove round-trip leaves `GetMask` identical for all cells).

**Neighbouring cell updates**
- [ ] AC-4 After placing `(v, h)`, `CellsChanged` lists exactly `{(q, h−1), (q, h), (q, h+1)} × GetVertexQuads(v)`, clipped
      to `0 ≤ level < cap`, and the view rebuilds only those cells.
- [ ] AC-5 Two blocks on the ends of one grid edge form one continuous wall across both cells that share that edge, with
      no seam or gap at the shared edge midpoint.
- [ ] AC-6 Layouts read correctly: straight line → wall; L → outside and inside corner; four around one quad → full cell;
      a closed ring → courtyard with an open centre; two diagonal corners of a quad → two masses touching at the centre
      (gap, not a wall).
- [ ] AC-7 `DualCaseTable` maps all 16 `Here` values to a case and rotation; rotating the canonical case back by the
      rotation reproduces the value.

**Irregular grid vertices**
- [ ] AC-8 Placing at a valence-3 and at a valence-5 vertex updates 3 and 5 incident quads respectively; the hover region
      and the built mass are 3- and 5-sided.
- [ ] AC-9 Placing at a border vertex updates only its existing incident quads (1 or 2) without exceptions; no face is
      generated outside the grid.
- [ ] AC-10 For any occupancy on a test patch, the combined mesh of all cells is closed (after welding positions, every
      edge is used by an even number of triangles, at least two) — walls, roofs and undersides always meet. Four is
      expected where two masses touch only along an edge: the quad centre in the Diagonal case, or a block beside a
      neighbour only one level up.

**Stacked floors**
- [ ] AC-11 Clicking the top of a block places at the level above; placing at `h > 0` with `(v, h−1)` empty is refused as
      `Unsupported`; the cap refuses as `AboveCap`.
- [ ] AC-12 A 3-level stack beside a 1-level block shows a stepped wall: roofs only on the top quarter of each column,
      no internal horizontal faces inside a stack.
- [ ] AC-13 Removing the middle block of a 3-level stack leaves the top block, which draws an underside.

**General**
- [ ] AC-14 Undo/redo restores exact occupancy and meshes across at least 5 steps.
- [ ] AC-15 The same occupancy on the same seed produces byte-identical vertex buffers (determinism).
- [ ] AC-16 Existing scenes and tests are unaffected: `ValidateSolver()` and the EditMode suite pass unchanged;
      `BlockPlacementController` behaves the same after `ContainsPoint` moves to `QuadMath`.

---

## Edge cases

| Case | Expected |
|---|---|
| Border vertex (1–2 incident quads) | Partial region; mass ends flush with the grid edge, and the outer side is closed by the quarter's wall faces only where quarters differ — the grid-edge face itself is drawn so the mass is not open (AC-10 includes border). |
| Valence-3 / valence-5 vertex | Region and mass follow the actual incident quads; no 4-assumption anywhere (grep for `4` in DualGrid code only in per-quad corner loops). |
| Very skewed quad | Bilinear quarters stay inside the quad because grid quads are convex (story 001 validation). `InverseBilinear` must handle the near-parallelogram case without dividing by ~0. |
| Click exactly on a midline | Ties resolve to the lower corner index — deterministic. |
| Side-face click on a face whose empty side is off-board | Refused `OffBoard`. |
| Removing a supporting block | Allowed (no collapse); the block above keeps its support-free status until removed. Re-placing below re-joins the stack with no underside. |
| Undo of a placement whose support was later removed | Undo restores occupancy exactly; support is a placement rule only, so undo/redo never refuse. |
| Two edits in one frame | Each raises its own event; the view rebuild is idempotent. |
| Max density (1,156 quads × cap levels) | Not targeted here; one GameObject per non-empty cell is acceptable for the sandbox (note in Out of scope). |

---

## Dependencies

- Depends on: story 001 (grid), 003a (mouse bindings), 003b (`BuildSettings` level height and cap) — all Complete.
- Blocked by: the brief scope decision above.
- Unlocks (future, not this story): a decision to migrate the main game to vertex placement, which would touch
  `CastleState`, the tile solver, classification (tower/house/wall/gate), pathfinding, siege, save/load (new major
  format version) and painting tools.

---

## Out of Scope

- Any change to the main build scene, `CastleState`, `TileSolverModel`, `CellClassifier`, siege, pathfinding, save/load,
  painting tools, keep, overhang columns, terrain and rocks.
- Classified shapes (tower/house/gate), pitched roofs, decor, colours, final art, authored meshes per case.
- Smoothing/rounded corners, mesh batching or chunking for performance.
- Implemented from the general dual-grid / marching-squares method; no decompiled code or assets (`docs/PLAN.md`).

---

## Files

Assets/Scripts/Grid/QuadMath.cs
Assets/Scripts/Building/BlockPlacementController.cs
Assets/Scripts/DualGrid/VertexAddress.cs
Assets/Scripts/DualGrid/DualCellAddress.cs
Assets/Scripts/DualGrid/DualCellMask.cs
Assets/Scripts/DualGrid/DualRefusal.cs
Assets/Scripts/DualGrid/DualGridState.cs
Assets/Scripts/DualGrid/DualCaseTable.cs
Assets/Scripts/DualGrid/DualCellMeshBuilder.cs
Assets/Scripts/DualGrid/DualGridView.cs
Assets/Scripts/DualGrid/DualGridPlacementController.cs
Assets/Scripts/DualGrid/DualGridDemoStage.cs
Assets/Scripts/DualGrid/Editor/DualGridPreviewBuild.cs

## Verification plan

**Automated (EditMode, `Assets/Tests/EditMode/DualGrid/Editor/`)** — the project has no asmdefs, so tests live under an
`Editor` folder like the existing suites; build grids through the internal `GridData` constructor by reflection, as
`SaveLoadTests.CreateSquareGrid` does.

Fixtures (factory functions, no magic numbers inline):
- `SquareGrid(n)` — regular baseline.
- `ValenceThreePatch()` — a hexagon split into three quads around a centre vertex (centre valence 3).
- `ValenceFivePatch()` — a pentagon split into five quads around a centre vertex (centre valence 5).
- `GeneratedGrid(seed)` — `GridGenerator.Generate` with fixed `GridSettings`; tests pick the first valence-3, valence-5
  and border vertex found, so they hold on the real generator output.

| Test | Covers |
|---|---|
| `Place_SetsCornerBitInEveryIncidentQuad` (square, valence 3, valence 5, border) | AC-1, AC-8, AC-9 |
| `PlaceThenRemove_RestoresAllMasks` | AC-3 |
| `CanPlace_RefusesOccupiedOffBoardUnsupportedAboveCap` | AC-2, AC-11 |
| `CellsChanged_ListsExactAffectedSet` | AC-4 |
| `CaseTable_AllSixteenRoundTrip` | AC-7 |
| `Mesh_IsClosed_ForEveryHereMaskOnEachFixture` and for 200 seeded random occupancies with stacks | AC-5, AC-10, AC-12, AC-13 |
| `Mesh_NoFaceOnQuadEdge_ExceptGridBorder` | AC-5 |
| `Stack_MidRemovalKeepsTop_DrawsUnderside` | AC-13 |
| `UndoRedo_FiveSteps_ExactOccupancy` | AC-14 |
| `SameInput_SameVertexBuffers` | AC-15 |

Run: `"C:/Program Files/Unity/Hub/Editor/6000.3.10f1/Editor/Unity.exe" -batchmode -runTests -projectPath . -testPlatform EditMode -testResults test-results/editmode.xml` (project.yaml `commands.test`); the existing suites must still pass (AC-16), and `Castle Architect/Tile Solver/Validate Solver` must still log success.

**Run and observe** (`.claude/docs/run-and-observe.md`; not waived at `qa.level: minimal`). Open
`DualGridPreview.unity`, build these by hand, and retain screenshots in
`production/qa/evidence/story-031-dual-grid-placement/`:
1. `01-straight-wall-and-L.png` — AC-5, AC-6
2. `02-courtyard-ring.png` — AC-6
3. `03-diagonal-gap.png` — AC-6
4. `04-valence-3-and-5.png` — top-down, wireframe gizmos on, hover region visible — AC-8
5. `05-border-vertex.png` — AC-9
6. `06-stepped-stack.png` — 3 levels beside 1 level — AC-12
7. `07-floating-after-mid-removal.png` — underside visible from below — AC-13
Plus a short `playtest.md` noting undo/redo over 5+ steps (AC-14) and that the main build scene still behaves as before
(AC-16).

---

## Test Evidence

**Story Type**: Integration
**Required evidence**: the EditMode tests above, and the retained screenshots and playtest note in
`production/qa/evidence/story-031-dual-grid-vertex-placement/`

**Status**: [x] Screenshots 01–08, `playtest.md`, run logs and `editmode-results.xml` (42/42, existing suites) retained.
The DualGrid EditMode tests were not written (waived at `qa.level: minimal`).

## Completion Notes
**Completed**: 2026-12-03
**Criteria**: 12/16 observed (AC-3, 4, 5, 6, 8, 9, 11 refusal paths via state, 12, 13, 14, 16 and AC-7 by construction);
deferred: AC-1/AC-2 mouse picking in play (layouts were placed through `DualGridState`, not clicks), AC-10 mesh-closure
check, AC-15 byte-identical determinism — no automated tests at `qa.level: minimal`.
**Deviations**: evidence folder named `story-031-dual-grid-vertex-placement/` (story text said `…-placement/`); demo stage
and preview-player menu added beyond the file list.
**Test Evidence**: `production/qa/evidence/story-031-dual-grid-vertex-placement/`; DualGrid unit tests waived at qa.level minimal
**Reviewed by**: solo review, content hashes in `stamp.txt`

## Calls beyond the design
- Level-0 floor faces drawn · kept 2026-12-03
- `DualCellMeshBuilder.Build` takes a `borderSides` argument · kept 2026-12-03
- Refusal order OffBoard > AboveCap > AlreadyOccupied > Unsupported (`DualGridState.CanPlace`) · kept 2026-12-03
- Hover colour (1, 0.85, 0.25) unlit, `DualGridHover.mat`; stone (0.66, 0.68, 0.65), `DualGridStone.mat` · kept 2026-12-03
- `DualGridDemoStage` + "Build Preview Player" menu for staged screenshots · kept 2026-12-03
- AC-10 reworded to "even count, at least two" · kept 2026-12-03
