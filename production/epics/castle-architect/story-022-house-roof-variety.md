# Story 022: House and roof variety

> **Epic**: castle-architect
> **Status**: Draft (re-plan needed, story 039)
> **Layer**: Presentation
> **Type**: Visual/Feel
> **Estimate**: L
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-02

## Re-plan decision (story 039, 2026-12-05)

**Decision**: Re-plan. Re-plan: houses and roofs come from dual roof faces, not tile pieces. The cell version is superseded. Rewrite acceptance criteria before building.

## Context

**GDD**: `design/game-brief.md`
**Requirement**: Brief building-tool expansion item 20, from the building-tool review with the owner, 2026-12-02


**ADR Governing Implementation**: N/A (minimal — no ADRs)
**ADR Decision Summary**: N/A (minimal — no ADRs)
**ADR Version**: N/A (minimal — no ADRs)

**Engine**: Unity 6000.3.10f1 | **Risk**: MEDIUM
**Engine Notes**: none (no ADR engine-compatibility analysis at minimal)

**Control Manifest Rules (this layer)**: N/A (minimal — no control manifest)

---

## Acceptance Criteria

- [ ] Roof form is chosen from the house footprint: a one-cell-wide chain stays gabled, a compact block of 4+ cells becomes hipped, an L or T footprint gets a valley where two ridges meet
- [ ] Houses get chimneys by rule: one per `chimney_cells` cells of roof (data), on the ridge, placed deterministically from the quad index
- [ ] Two to three house styles (for example timber-framed upper storey, plain plaster, stone ground floor) are chosen by rule from the context (a house against a wall is stone-based, a house on a terrace is timber-framed) and blend with the four façade colours the player already picks
- [ ] The player never picks a style; Shift-click still only recolours
- [x] Art bible §6 describes the roof forms and house styles (amended and approved by the owner 2026-12-02); the build matches it
- [ ] Solve time of a 100-cell stroke does not rise more than 10%
- [ ] Retained screenshots: a gabled chain, a hipped block, an L house with a valley, and each house style

---

## Implementation Notes

- The existing `HouseRoofPlan` / `BuildRoofSpines` already handles chains; extend it rather than replace it

---

## Out of Scope

- Player-chosen styles
- Furnished interiors

---

## Files

- Assets/Scripts/TileSolver/TileSolverView.cs
- Assets/Scripts/TileSolver/CastleVisualStyle.cs
- Assets/Scripts/TileSolver/TilePieceCatalog.cs

## QA Test Cases

*N/A — no qa-lead specs at this tier; implement against the Acceptance Criteria above*

---

## Test Evidence

*Governed by `qa.level`: at `qa.level: minimal` tests are waived (advisory), but the screenshots are not.*

**Story Type**: Visual/Feel
**Required evidence**: Retained screenshots and owner sign-off in `production/qa/evidence/story-022-house-roof-variety/`

**Status**: [ ] Not yet created

---

## Implementation summary (2026-12-02, code only)

- `TileSolverView.BuildRoofPlan` now classifies each roof footprint (`HouseRoofForm`): no interior grid vertex → one
  cell wide → **Gabled** (`Valleyed` if it bends or branches); at least two cells wide and compact
  (`hip_min_cells`, `hip_compact_fill`) → **Hipped**; otherwise an L/T → **Valleyed**.
- `BuildRoofSpines` takes `gableEnds`: for a one-cell-wide chain the ridge runs out to each end cell's far edge, which is
  marked as a gable run (plaster gable triangle, rake trim and gable window come from the existing gable code).
- Valleys: footprint boundary vertices whose corner angles sum past 225° are inside corners. The cell whose two sides
  at that corner both continue the roof draws a Timber valley strip from the corner to its peak (or along a forced
  diagonal on wide roofs).
- Chimneys: `AssignChimneys` places `chimney_cells`-based counts on the highest points of the roof (ridge), in an order
  hashed from the quad index, at least 1.5 cells apart; drawn by the owning cell, aligned to the ridge axis.
- House styles (`HouseStyle`, per same-level connected footprint, cached in `_houseStyles`): touches a wall/tower →
  **StoneGround** (Kiln Stone ground storey: whole storey if a storey stands above, else a socle of
  `stone_socle_height` capped by a lit stone course); stands on a courtyard ring → **TimberFramed** (sill/head beams,
  two studs, two braces per façade, Timber); otherwise **Plaster**. Plaster surfaces keep the player's colour.
- `ExpandChangedRegions` → `DirtyHouseStyleFootprints` redraws whole house footprints (and storeys above) reached by a
  change, since a style can follow from a single cell's neighbour.
- New data in `PieceProportions` (catalog): `ChimneyCells` (4), `HipMinCells` (4), `HipCompactFill` (0.72),
  `ChimneyRidgeFraction` (0.8), `StoneSocleHeight` (0.27), `TimberBeam` (0.06), `TimberStudOffset` (0.32). The
  preview catalog `.asset` was not hand-edited; Unity fills the new fields from their defaults.
- `CastleVisualStyle.cs` needed no change (styles reuse Stone, LightStone, Wood, PlasterFor).

## Calls beyond the design

1. **"One-cell-wide" = no interior grid vertex** in the footprint (works on the irregular grid). A single-cell house
   keeps its small pyramid roof (no ridge direction to gable).
2. **One-cell-wide L/T: gabled ends plus valleys** at the bend/junction. **Wide L/T: hipped arm ends plus valleys**
   (no gables on wide arms).
3. **Compact block** reuses the existing fill test (0.72 of the ridge-axis bounding box) and now requires at least two
   cells of width; a compact block meeting a taller neighbour is hipped (previously it could get gables).
4. **Chimney count** = cells / `chimney_cells` rounded down, minimum one on any roof of 2+ cells (keeps the old one
   chimney per multi-cell house). A chimney only stands where the roof reaches 80% of its highest rise, so a small
   pyramid-like roof may get fewer than the count. Chimney shaft stays Light (lit) Kiln Stone, crown shade Kiln Stone.
5. **Style unit = same-level connected footprint**; priority Stone > Timber > Plaster. Stone applies only to ground
   storeys (cells not standing on a house); upper storeys of a stone-based house are plain plaster.
6. **"On a terrace"** = the cell is not part of a courtyard ring at its own level, but a house cell below it (through an
   unbroken house column) touches a courtyard. Storeys above a timber-framed storey are timber-framed too.
7. **One-storey stone house = stone socle** (0.27 of the level, below the window sills) so the player's colour still
   shows; the doorway side has no course cap.
8. **Valley strips are Timber** like ridges (the art bible does not name a valley colour).

## Testing still needed

Nothing has been compiled or run (owner rule for this wave: code only). Each item needs a Unity run:

- [ ] Compiles in Unity 6000.3.10f1 with no new warnings.
- [ ] Criterion 1: a straight one-cell chain shows gables at both ends (plaster triangle, rake trim, gable window); a
      2×2 / 2×3 block is hipped; an L (one- and two-cell-wide) shows a valley strip from the inside corner to the
      ridge meeting point; a T likewise. Check no gaps or dips at gable edges on irregular cells. Screenshots.
- [ ] Criterion 2: chimney count follows `chimney_cells` (try 2, 4, 8), chimneys sit on the ridge, do not float or
      sink, and stay put across unrelated edits and redraws.
- [ ] Criterion 3: house against a wall → stone base (socle on one storey, full ground storey under a second storey);
      house on a courtyard terrace → timber framing; other houses plain; all four façade colours on each style.
      Screenshot of each style.
- [ ] Criterion 4: Shift-click recolour changes only colour, never style; building or removing a wall next to one cell
      of a house restyles the whole footprint.
- [ ] Criterion 6: solve/redraw time of a 100-cell stroke within +10% of the pre-022 build (`LastRedrawMilliseconds`).
- [ ] Criterion 7: retained screenshots in `production/qa/evidence/story-022-house-roof-variety/` and owner sign-off.

## Questions for the owner

1. Should a single-cell house get a gable (ridge along its longer side) instead of the small pyramid?
2. Should the arm ends of a wide (2+ cell) L or T be gabled like chains, or stay hipped as now?
3. Chimney count rounds down with a minimum of one on 2+ cell roofs — OK, or round up?
4. Is the stone socle on a one-storey house against a wall the right read, or should the whole storey be stone?
5. Valley strips are Timber like ridges — keep, or a different material (e.g. darker roof tile)?

## Dependencies

- Depends on: `production/epics/castle-architect/story-003c-context-driven-buildings.md`, `production/epics/castle-architect/story-008-art-palette-materials.md`
- Unlocks: none
