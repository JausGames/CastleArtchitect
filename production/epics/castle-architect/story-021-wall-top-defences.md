# Story 021: Wall-top defences: arrow slits, hoardings, machicolations

> **Epic**: castle-architect
> **Status**: Superseded by a dual-mesh re-plan (story 039)
> **Layer**: Presentation
> **Type**: Visual/Feel
> **Estimate**: M
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-02

## Re-plan decision (story 039, 2026-12-05)

**Decision**: Superseded; re-plan. The cell/tile-piece version is closed as superseded. Wall-top defences are re-planned for the dual mesh as a new story once 041 settles the mesh approach.

## Context

**GDD**: `design/game-brief.md`
**Requirement**: Brief building-tool expansion item 19, from the building-tool review with the owner, 2026-12-02


**ADR Governing Implementation**: N/A (minimal — no ADRs)
**ADR Decision Summary**: N/A (minimal — no ADRs)
**ADR Version**: N/A (minimal — no ADRs)

**Engine**: Unity 6000.3.10f1 | **Risk**: LOW
**Engine Notes**: none (no ADR engine-compatibility analysis at minimal)

**Control Manifest Rules (this layer)**: N/A (minimal — no control manifest)

---

## Acceptance Criteria

- [ ] Wall and tower faces facing the nearest spawn edge get arrow slits; the count per face follows height (data, `slits_per_level`). Inner faces get none
- [ ] A wall at `hoarding_height` levels or more (data) gets a timber hoarding (covered wooden gallery) overhanging its outer face
- [ ] A tower at `machicolation_height` levels or more gets stone machicolations (corbelled parapet) under its cap
- [ ] All three are chosen by rule from shape and height, never by the player, and follow art bible §6 (fired-clay stone, Timber joinery)
- [ ] Hoardings take damage tiers and burn away first when the wall is damaged (reusing story 010's tiers)
- [ ] Solve time of a 100-cell stroke does not rise more than 10% (logged in `validation.log`)
- [ ] Retained screenshots: a low wall, a mid wall with hoardings, and a tall tower with machicolations, at the gallery angle

---

## Implementation Notes

- Thresholds in `TilePieceCatalog` proportions or a new data block; no literals
- Pure detail: no change to health or fire unless story 018 later chooses to read it

---

## Out of Scope

- Gameplay effect of slits or hoardings

---

## Files

- Assets/Scripts/TileSolver/TileSolverView.cs
- Assets/Scripts/TileSolver/TilePieceCatalog.cs
- Assets/Scripts/TileSolver/CastleVisualStyle.cs
- Assets/Scripts/Siege/HealthDamageView.cs

## Implementation Summary

- `TilePieceCatalog.cs` (`PieceProportions`): new data `SlitsPerLevel` (`slits_per_level`, 1), `HoardingHeight`
  (`hoarding_height`, 3 levels), `MachicolationHeight` (`machicolation_height`, 4 levels), plus shape knobs
  `HoardingDepth`, `HoardingRise`, `MachicolationSpread`, `MachicolationCorbels`. Existing catalog assets pick up the
  field defaults.
- `TileSolverView.cs`:
  - A border-distance field (breadth-first steps from every quad to the nearest map-edge quad, built once). A face
    "looks toward the nearest spawn edge" when it is exposed (not joined), the quad across it is nearer the border
    (or it is the border), and nothing solid stands against it at that level. Everything else is an inner face.
  - Walls/corners (`AddWallDefences`): `slits_per_level` rounded dark slots (Recess, bevelled) on each outer face of
    every level, so a face's count grows with its height. A wall top at `hoarding_height` levels or more gets a Timber
    hoarding on each outer face: joists through the wall, a gallery box overhanging the face, two dark shooting
    openings and a pent roof sloping down and out. Galleries run to joined edges so neighbours meet, and wrap the core
    at a free end.
  - Towers (`DrawTower`): the four fixed all-round slits are replaced by `slits_per_level` slits per outer face only. A
    tower top at `machicolation_height` levels or more gets `AddMachicolations`: a wider Kiln Stone parapet ring under
    the platform, carried on a ring of stepped corbels (under the merlons), with dark drop openings between them. The
    merlon ring is unchanged, so story 012's soot covers still line up.
  - `SetHoardingWear(quad, HoardingWear)` and the `HoardingWear` enum (Intact, Scorched, Burnt, Gone); a change
    redraws that column's wall cells. `ExpandChangedRegions` now also redraws walls/towers on the same level as a
    change (a neighbour can cover or uncover a slit face).
- `HealthDamageView.cs`: on every health change, takes the worst damage tier in that quad's column and sets the
  hoarding wear one step ahead of the stone: Chip → Scorched (roof gone, gallery burnt lower, charred edge), Crack →
  Burnt (only charred joist stubs), Breach → Gone. Rebuilding or restoring the castle fires a health change, so the
  hoarding returns. The view finds the `TileSolverView` in the scene when its new serialized field is empty.
- `CastleVisualStyle.cs`: unchanged; existing Stone/LightStone/Wood/RoofEdge/Recess materials cover §6.

## Calls beyond the design

1. **"Nearest spawn edge" = nearest map border.** Walkers spawn from any map-edge quad (`EnemyPathfinder`), so every
   border is a spawn edge and a face is outer when it steps toward the nearest border (grid distance, not straight-line).
   A wall running straight out toward the border has only lateral faces and so gets no slits.
2. **Height = the cell's level from the ground** (`HeightStep + 1` of the top cell), not the count of stacked blocks, so
   a wall bridged in the air still counts its full height.
3. **Slits on every level**, ground level included, `slits_per_level` per outer face per level.
4. **Slits snap to the axis-aligned wall core** (as the crenels and masonry already do); a face shared with a
   joined arm gets nothing. **Hoardings do not**: they run along each joined wall arm, on the side whose outward
   direction is within `OuterFaceMinCosine` (−0.25) of the direction to the nearest border, plus a short end run on a
   free end. The first build snapped hoardings to the core faces too, so bend/diagonal cells got no gallery.
5. **"Burn away first" = one tier ahead** of the stone: a chipped wall already shows a scorched hoarding; at crack the
   gallery is gone while the stone only cracks. The worst tier anywhere in the column drives it. Charred timber uses
   the Recess colour (no new palette entry).
6. **Hoarding roof** is Timber (`RoofEdge`), not Terracotta, to keep the whole hoarding in the Timber role (§6).
7. **Tower slits** are now bevelled like the wall slits ("rounded-slot voids"), and inner tower faces lose the slits
   they had before this story.
8. **Defaults**: hoarding from 3 levels, machicolations from 4 (of 6), one slit per level.

## Testing still needed

Nothing has been compiled or run (owner rule for this wave: code only). Each item needs a Unity run:

Tested 2026-12-02 (see `production/qa/evidence/wave-1-2/test-report.md`).

- [x] Compiles in Unity 6000.3.10f1 with no new warnings.
- [ ] Criterion 1: slits appear only on faces toward the nearest map edge; courtyard faces plain; count grows with
      height and with `slits_per_level`. Screenshot.
- [x] Criterion 2 (after the arm fix, shots 05–07): a wall at 3+ levels gets a hoarding overhanging its outer face; galleries of neighbouring wall
      cells meet; corners look closed. Screenshot.
- [x] Criterion 3 (shot 04): a tower at 4+ levels gets machicolations under its cap; soot covers (story 012) still sit on the
      merlons. Screenshot.
- [ ] Criterion 4: art bible §6 look check (Kiln Stone corbels, Timber gallery, dark rounded slots, chunky ≥ 0.05).
- [ ] Criterion 5: damage a hoarded wall through chip → crack → breach in Test; hoarding goes scorched → charred
      joists → gone ahead of the stone; rebuild/restore brings it back. Screenshot per tier.
- [ ] Criterion 6: solve/redraw time of a 100-cell stroke vs main, ≤ 10% rise, logged in `validation.log`.
      Open: the solve is ~2.5x story 013, but the timing covers the model only, so 021 is not the cause; unexplained,
      logged under TD-009. Redraw time is not measured yet.
- [ ] Criterion 7: retained screenshots at the gallery angle (low wall, mid wall with hoardings, tall tower with
      machicolations) in `production/qa/evidence/story-021-wall-top-defences/`.

## Questions for the owner

1. Is "nearest spawn edge" meant as the nearest map border (every border spawns walkers today)? If spawn edges become
   specific sides later, the border-distance field is the one place to change.
2. Should hoardings burn one tier ahead of the stone (scorched at chip, gone at crack), or follow the stone's tier
   exactly?
3. Are the defaults right: hoardings from 3 levels, machicolations from 4, one slit per level?

## QA Test Cases

*N/A — no qa-lead specs at this tier; implement against the Acceptance Criteria above*

---

## Test Evidence

*Governed by `qa.level`: at `qa.level: minimal` tests are waived (advisory), but the screenshots are not.*

**Story Type**: Visual/Feel
**Required evidence**: Retained screenshots and `validation.log` in `production/qa/evidence/story-021-wall-top-defences/`

**Status**: [x] Screenshots 01–07 retained

---

## Dependencies

- Depends on: `production/epics/castle-architect/story-003c-context-driven-buildings.md`, `production/epics/castle-architect/story-010-art-siege-visuals.md`
- Unlocks: none
