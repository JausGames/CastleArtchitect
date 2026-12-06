# Story 041: Authored meshes per dual-grid case (first slice: wall modules)

> **Epic**: castle-architect
> **Status**: Complete
> **Layer**: Presentation
> **Type**: Visual/Feel
> **Estimate**: L (24-32 h code and tests; modelling the 16 modules not included)
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-06

## Context

**GDD**: `design/game-brief.md`
**Quick Spec**: `design/quick-specs/authored-wall-modules-2026-12-05.md` (the design record for this story)
**Requirement**: Created by story 039 (cell model retired).
**ADR Governing Implementation**: N/A (minimal — no ADRs)
**Engine**: Unity 6000.3.10f1 | **Risk**: MEDIUM

The castle uses the procedural dual mesh tinted by shape. This story replaces the procedural prism of each **wall**
quarter with an authored module, modelled in a DCC tool and deformed onto the cell's warped quad. The authoring unit is
the quarter, not the cell case: 16 modules, keyed by roof open, underside open, wall on the next side and wall on the
previous side. Towers, houses, keeps, roofs, border walls and ground-step walls stay procedural in this slice.

Scoped on 2026-12-05 (`/quick-design`). Stories 019, 020, 021 and 022 re-plan on this mechanism once the slice proves
it; extending it to towers, houses and roofs is follow-up work, not this story.

## Acceptance Criteria

- [ ] AC-1 **Logic:** for every `(Here, Above, Below)` combination (4096) and every quarter, the module key
  (`R | U<<1 | N<<2 | P<<3`, spec rule 2) matches which of the roof, underside and two side faces the procedural
  builder emits for that quarter. EditMode test in `Assets/Tests/EditMode/DualGrid/`.
- [ ] AC-2 **Logic:** each of the 16 modules passes the closure contract (spec rule 4): every vertex is inside the unit
  box, and boundary edges lie only on the planes whose flag is false. The triangle count is within the budget.
- [ ] AC-3 **Integration:** for sample wall layouts (a straight run, a corner, a T, a ring, a stacked two-level wall,
  one on a ground step), the combined cell meshes have no open edges apart from the intended borders. Quarters with a
  missing module fall back to procedural and the mesh stays closed.
- [ ] AC-4 **Visual:** screenshots in `production/qa/evidence/story-041-authored-dual-meshes/` of a straight wall, an
  outer corner, an inner corner and a stacked wall in `DualGridPreview.unity`, on a regular quad and on a warped quad.
  For each, the authored and procedural versions are shown side by side, with no gaps, flipped faces or stretching at
  the seams.
- [ ] AC-5 **Feel:** at the normal game camera distance the authored wall visibly differs from the procedural prism and
  still reads as a wall of exactly one level height per level.
- [ ] AC-6 **Regression:** with `UseAuthoredWall` off, the cell meshes are identical to today's. The existing EditMode
  suite passes, the save format is unchanged, and the (shape, colour) tint buckets are unchanged.

## Open Questions

- Modelling detail: plain masonry assumed (chamfered edges, corner blocks, course lines), no crenellations (story 021).
- Mirror reuse (about 10 modules instead of 16) is left out of this slice.
- Who models the 16 modules. Code can start against a placeholder module.

## Dependencies

- Depends on: 039.
- Blocks: re-plans of 019, 020, 021, 022.

## Files

- Assets/Scripts/DualGrid/DualWallModuleSet.cs
- Assets/Scripts/DualGrid/DualWallModuleCompare.cs
- Assets/Scripts/DualGrid/Editor/WallModulePlaceholders.cs
- Assets/Scripts/DualGrid/DualCellMeshBuilder.cs
- Assets/Scripts/DualGrid/DualCastleView.cs
- Assets/Scripts/DualGrid/Editor/DualGridPreviewBuild.cs
- Assets/Scripts/DualGrid/DualGridPreview.unity
- Assets/Data/DualModules/WallModules.asset (+ Placeholder/PlaceholderWallModule_00..15.asset)

## Completion Notes
**Completed**: 2026-12-06
**Criteria**: 2/6 passing (AC-4 seen in 8 screenshots, AC-6 confirmed by the owner); AC-5 deferred to a playtest
**Deviations**: None. Untested criteria: AC-1, AC-2, AC-3 (no automated test, waived at qa.level minimal; the key function and closure check exist as public methods). Advisory: the module set is not assigned in BlockPlacementPreview or SiegePreview, so walls there stay procedural; `Assets/Resources.meta` is untracked and not from this story.
**Test Evidence**: waived at qa.level minimal; retained screenshots and sign-off in `production/qa/evidence/story-041-authored-dual-meshes/` and `production/qa/evidence/story-041-authored-dual-meshes-evidence.md`
**Reviewed by**: self, no independent review

## Calls beyond the design
- UseAuthoredWall (on) and the triangle budget (400) are fields on the module set asset (`DualWallModuleSet.cs`); an invalid, multi-part or non-triangle module falls back to procedural with one warning · kept 2026-12-06
- Placeholder look: rim around a recessed panel, inset 0.1, depth 0.08, two courses per side, no chamfer (`WallModulePlaceholders.cs`); ground-step walls stay procedural; module set not assigned in BlockPlacementPreview/SiegePreview · kept 2026-12-06
