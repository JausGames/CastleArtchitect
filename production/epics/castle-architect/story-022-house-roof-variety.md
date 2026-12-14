# Story 022: House and roof variety

> **Epic**: castle-architect
> **Status**: Complete
> **Layer**: Presentation
> **Type**: Visual/Feel
> **Estimate**: L
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-14

## Re-plan decision (story 039, 2026-12-05)

**Decision**: Re-plan. Houses and roofs come from the dual grid, not tile pieces. The cell version is superseded. Rewrite acceptance criteria before building.

**Resolved (2026-12-13)**: The owner approved roof rules for classified house points, procedural roof surfaces fitted to irregular cells, deterministic chimneys, and a separate follow-on story for house styles. The point-grid rules supersede the cell-based roof wording in the art bible.

## Context

**GDD**: `design/game-brief.md`
**Art**: `design/art/art-bible.md` §1, §3, §4.3, §6 and §8
**Requirement**: Brief building-tool expansion item 20, from the building-tool review with the owner, 2026-12-02

**ADR Governing Implementation**: N/A (minimal — no ADRs)
**ADR Decision Summary**: N/A (minimal — no ADRs)
**ADR Version**: N/A (minimal — no ADRs)

**Engine**: Unity 6000.3.10f1 | **Risk**: MEDIUM
**Engine Notes**: none (no ADR engine-compatibility analysis at minimal)

**Control Manifest Rules (this layer)**: N/A (minimal — no control manifest)

Blocks sit on grid points. A cell mesh is assembled from its four corner points, one quarter per corner. Cells are irregular; a point can have three, four or five neighbours, and border points can have fewer. `VertexClassifier` remains the authority for whether a block is a House. A one-point-wide painted row on the ground is a Wall, not a House. A ground House is surrounded by occupied neighbours; blocks stacked above a House remain Houses. This story adds roofs to exposed House tops without changing classification or siege rules.

Story 042 completed Blender-made bevelled pieces for single-level walls. House meshes remain procedural. Roof surfaces in this story are generated to fit the point-grid footprint; reusable Blender-made details may be used where they fit, with a procedural fallback.

---

## Acceptance Criteria

- [x] **AC-1 Eligibility and footprint:** Only an exposed top of a block classified as House contributes to a roof. Adjacent exposed House tops at the same level form one roof footprint. A height change separates footprints. A block covered by another block does not show a roof. One-point-wide ground rows remain Walls; this story does not change `VertexClassifier`.
- [x] **AC-2 Roof forms:** A one-point footprint has a small hipped or pyramid roof. A narrow, straight House footprint is gabled. A compact, wider footprint of at least `roof_hip_min_points` House points is hipped. L and T footprints have a valley where their arms meet. Narrow arms end in gables; wide arms end in hips. Form selection uses point connectivity and footprint geometry, without assuming square cells or right angles.
- [x] **AC-3 Mesh joins:** Roof faces, ridges, valleys, rims and gable ends join without visible holes, flipped faces, floating trim or intersections on regular and warped cells. Roofs terminate cleanly at their own footprint boundary, including beside lower or taller House roofs, Walls and Towers. Where a taller Wall or Tower meets a roof, the join is closed without pushing roof geometry through the masonry.
- [x] **AC-4 Chimneys:** A single-point roof has no chimney. For a roof of two or more exposed House points, the target count is `max(1, floor(point_count / chimney_points))`. With the starting value of four, footprints of 2, 4 and 7 points have one chimney; 8 points have two. Chimneys sit securely on suitable high roof areas, clear of valleys and edges, without floating, sinking or intersecting one another. Their count and placement are deterministic for the same footprint and remain unchanged after unrelated edits.
- [x] **AC-5 Materials and colour:** Roofs use Terracotta or the existing house-variant roof colour associated with the player's façade colour. Valleys use a darker shade of that same roof colour; rims and other joinery use Timber. Shift-click recolouring can change the applicable façade and roof colours but does not choose a roof form or move chimneys.
- [x] **AC-6 Live updates:** Painting, removing, stacking, undo, redo and loading a castle recalculate affected roof footprints, forms, joins and chimneys from the resulting blocks. A change to one point also updates any connected footprint it changes. Unrelated roofs do not change.
- [x] **AC-7 Siege and cutaway:** Siege damage and block destruction update affected roofs immediately. Damage remains readable on a roofed House, and a breached roof has a visibly broken plane rather than an intact cover over a missing block. Roofs do not change health, enemy paths, gates or wall access. Cutaway hides roofs supported above the selected level and leaves exposed cut surfaces open; it does not create temporary roofs.
- [x] **AC-8 Performance:** On the same scene, hardware and measurement procedure, the solve and redraw time for a 100-point painted stroke is no more than 10% above the pre-022 baseline. Record the baseline, revised time and calculation with the evidence.
- [x] **AC-9 Retained evidence:** Keep screenshots in `production/qa/evidence/story-022-house-roof-variety/` showing a gabled narrow House run, a hipped compact footprint, a single-point hip, L and T valleys, hipped ends on a wide arm, a roof meeting a taller Wall or Tower and a different-height House roof, and the same affected roof before and after siege damage. Retain a cutaway screenshot and owner sign-off. Capture irregular-grid cases at near and far camera distances so silhouette and seams can both be judged.

---

## Implementation Notes

- Derive roof footprints from exposed House points and their connected quarters. Use topology to identify arms and junctions; use geometric measurements only to distinguish a meaningful bend or compactness on the irregular grid. Apply form rules in this order: single point; L or T junction; narrow straight run; compact wider footprint; remaining wider footprint. The remaining wider case uses a hipped form, with its exposed ends closed cleanly.
- Roof surfaces are generated in code to fit the actual footprint. Reusable Blender-made details, such as chimneys or rims, may be bent or placed at runtime where they join correctly. Provide a procedural version when a suitable authored detail is unavailable.
- **Broken roofs (2026-12-13):** a House that loses a neighbour becomes a Wall (AC-1's eligibility), so a breach would strip the roof from every House around it. A roof that stood when the siege destroyed a block under or beside it therefore keeps its shape over the blocks that still stand, with a torn edge where a block under it is gone and no crenels under it. It ends when the gap is rebuilt, the castle is restored, or the player edits what carries it. This is drawing only: classification, health, paths and wall access follow the blocks as before.
- A valley runs from an inner corner of the footprint (a quad with exactly three of its points in it) to the point across from the missing one, and on toward the ridge while the roof climbs.
- Keep roof planning deterministic. Rebuild the affected connected footprint and its joins when occupancy, level, classification, colour or damage changes. Roofs and chimney positions are derived from castle state; they are not separately saved.
- Store tunable values in data, with these starting values and allowed limits:

  | Data name | Starting value | Allowed limits | Use |
  |---|---:|---:|---|
  | `roof_hip_min_points` | 4 points | 4–12 points | Minimum size for a compact wider roof to use the hipped rule |
  | `roof_hip_compact_fill` | 0.72 | 0.55–0.90 | Minimum footprint area divided by its convex-hull area for the compact wider rule; L and T detection takes precedence |
  | `roof_bend_angle_degrees` | 35° | 20°–60° | Minimum change in a narrow footprint's overall direction that counts as a bend rather than grid wobble |
  | `valley_min_depth` | 1.0 grid edge | 0.75–2.0 | How far an inner corner of a wide footprint must reach in from the hull to count as arms meeting |
  | `chimney_points` | 4 points | 2–12 points | Divisor in AC-4's chimney count |
  | `chimney_high_roof_fraction` | 0.80 | 0.65–0.95 | Preferred minimum fraction of the roof's rise for chimney placement; placement must still satisfy AC-4's count and clearance |
  | `roof_pitch` | 1.5 level heights per world unit (about 28°; was 0.55, about 11°) | 0.20–2.00 | Roof rise over horizontal distance |
  | `roof_max_rise` | 2.0 level heights | 0.50–4.00 | Highest rise above the eaves; a wider roof ends in a flat top |
  | `chimney_height` | 0.42 level heights | 0.15–0.70 | Chimney shaft height |
  | `chimney_width` | 0.15 level heights | 0.08–0.25 | Chimney half-width |
  | `valley_width` | 0.05 level heights (was 0.035) | 0.02–0.10 | Valley strip half-width |
  | `valley_shade` | 0.72 of roof colour | 0.50–0.90 | Darkening of the selected roof colour |
  | `rim_depth` | 0.14 level heights (0.05 units, the art bible's smallest feature; was 0.05) | 0.08–0.25 | Timber roof-rim height and overhang |
  | `broken_reach` | 0.40 | 0.10–0.60 | How far torn roof pieces reach over a breach, toward the lost point |

  These values are serialized on the dual castle view in the preview scenes through `DualHouseRoofTuning`.

- A chimney without a long ridge uses a secure high area of its roof. The placement rule must preserve the target count, including on small multi-point roofs.
- The separate follow-on story owns plaster, stone-based and timber-framed house styles. Its rules do not change roof eligibility or form.

---

## Out of Scope

- Changing House, Wall, Tower, Gate or Keep classification
- Player-selected roof forms, roof or walkway toggles, and player-selected house styles
- House façade styles and their screenshots; these move to the follow-on story
- Furnished interiors
- A complete authored roof-module set or replacement of story 042's wall pieces
- Changes to pathfinding, health, gates, wall access or the stats panel

---

## Files

- `Assets/Scripts/DualGrid/DualCastleView.cs`
- `Assets/Scripts/DualGrid/DualHouseRoofView.cs`
- `Assets/Scripts/DualGrid/DualHouseRoofView.cs.meta`
- `Assets/Scripts/DualGrid/Editor/HouseRoofPerformanceValidation.cs`
- `Assets/Scripts/DualGrid/Editor/HouseRoofPerformanceValidation.cs.meta`
- `Assets/Scripts/Siege/HouseRoofDemoStage.cs`
- `Assets/Scripts/Siege/HouseRoofDemoStage.cs.meta`
- `Assets/Scripts/Siege/SiegeDirector.cs`
- `Assets/Scripts/Siege/HealthDamageView.cs`
- `Assets/Scripts/Siege/HouseRoofCheckStage.cs`
- `Assets/Scripts/Siege/HouseRoofCheckStage.cs.meta`
- `Assets/Scripts/Building/Editor/AccessValidation.cs`
- `Assets/Scripts/Building/QuadTopology.cs`
- `Assets/Scripts/Building/VertexCastleState.cs`
- `Assets/Scripts/Building/BlockPlacementController.cs`
- `Assets/Tests/EditMode/Building/Editor/HouseRoofTests.cs`
- `Assets/Tests/EditMode/Building/Editor/HouseRoofTests.cs.meta`
- `Assets/Scripts/Siege/SiegePreview.unity`
- `Assets/Scripts/Building/BlockPlacementPreview.unity`
- `design/art/art-bible.md`
- `design/game-brief.md`
- `production/qa/evidence/story-022-house-roof-variety/`
- `production/qa/evidence/story-022-house-roof-variety-evidence.md`

The deleted `HouseRoofPlan`, `BuildRoofSpines`, `TileSolver` and `TilePieceCatalog` implementation is not a dependency. No Blender-made roof detail was needed in this implementation.

## QA Test Cases

*N/A — no qa-lead specs at this tier; verify against the acceptance criteria above.*

---

## Test Evidence

*Governed by `qa.level`: at `qa.level: minimal` tests are waived (advisory), but the retained screenshots and owner sign-off are required.*

**Story Type**: Visual/Feel
**Required evidence**: AC-9 screenshots, AC-8 timing comparison and owner sign-off in `production/qa/evidence/story-022-house-roof-variety/`

**Status**: [x] Evidence retained, AC-8 met, owner sign-off on the look 2026-12-13; wave, load, undo/redo and terrain checks passed 2026-12-13, known limits in `production/qa/evidence/story-022-house-roof-variety-evidence.md`

---

## Dependencies

- Depends on: story 003c (context-driven buildings), story 008 (art palette and materials), story 033 (point-based shape classification, complete), story 041 (authored dual-mesh infrastructure, complete), and story 042 (bevelled wall proof and seam approach, complete).
- Integrates with: story 025 (cutaway), save/load, undo/redo and siege-damage systems.
- Unlocks: follow-on house-styles story (ID to assign).

---

## Completion Notes
**Completed**: 2026-12-14
**Criteria**: 9/9 accepted by the owner at close, with the limits below
**Limits**: AC-3, the joins of rims and of roofs against taller neighbours are judged from captures, not by a test. AC-6, undo and redo used synthetic input, and the save panel itself was not clicked. AC-8 was measured before the last roof fix (a roof stays when the siege breaks a block beside it) and not rerun. Broken roofs are not saved with a castle.
**Deviations**: `AccessValidation.cs` (story 020) was amended: it now expects no crenels under a roof the siege left standing. `design/art/art-bible.md` and `design/game-brief.md` are also modified in the tree.
**Test Evidence**: production/qa/evidence/story-022-house-roof-variety/ and story-022-house-roof-variety-evidence.md (owner sign-off on the look 2026-12-13, before the last roof fix). EditMode 119 of 119; 29 player checks passed.
**Reviewed by**: self, no independent review
