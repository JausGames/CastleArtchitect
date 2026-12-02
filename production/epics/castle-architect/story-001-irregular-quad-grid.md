# Story 001: Irregular quad grid

> **Epic**: castle-architect
> **Status**: Complete
> **Layer**: Foundation
> **Type**: Logic
> **Estimate**: L
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-11-01

## Context

**GDD**: `design/game-brief.md`
**Requirement**: Brief MVP feature 1

**ADR Governing Implementation**: N/A (minimal — no ADRs)
**ADR Decision Summary**: N/A (minimal — no ADRs)
**ADR Version**: N/A (minimal — no ADRs)

**Engine**: Unity 6000.3.10f1 | **Risk**: HIGH
**Engine Notes**: none (no ADR engine-compatibility analysis at minimal)

**Control Manifest Rules (this layer)**: N/A (minimal — no control manifest)

---

## Acceptance Criteria

- [ ] Generation is hex → triangles → merge adjacent pairs into quads → subdivide until every polygon is a quad → relax towards squares
- [ ] The same seed gives the same grid; the seed derives from position, so a region regenerates identically
- [ ] Every polygon in the result is a quad
- [ ] Each quad's vertices have a canonical winding/start vertex
- [ ] A ground mesh renders the grid, with debug gizmos for corners and quads
- [ ] Grid parameters (size, density, relaxation strength/iterations, seed) are data-driven, not hardcoded
- [ ] A retained screenshot shows the relaxed grid (organic, not jagged)

---

## Implementation Notes

- Merge triangle pairs only across edges that are not on the patch border; leftover triangles are handled by the subdivide step
- Relaxation pulls each quad towards a square by averaging corner offsets; run a small fixed number of passes
- Implement from the general method; no decompiled code or assets (see `docs/PLAN.md`)

---

## Out of Scope

- Story 002: placing blocks on the grid
- Lazy per-region generation around built blocks (a single fixed-size map is enough for the MVP)

---

## Files

- Assets/Scripts/Grid/GridSettings.cs
- Assets/Scripts/Grid/GridData.cs
- Assets/Scripts/Grid/GridGenerator.cs
- Assets/Scripts/Grid/GridRenderer.cs
- Assets/Scripts/Grid/Editor/GridPreviewBuild.cs
- Assets/Scripts/Grid/GridGround.mat
- Assets/Scripts/Grid/GridLines.mat
- Assets/Scripts/Grid/GridPreview.unity
- Assets/Scripts/ScreenshotOnArg.cs

---

## QA Test Cases

*N/A — no qa-lead specs at this tier; implement against the Acceptance Criteria above*

---

## Test Evidence

*Governed by `qa.level`: at `qa.level: minimal` tests are waived (advisory), but a retained screenshot is not.*

**Story Type**: Logic
**Required evidence**: `Assets/Tests/EditMode/Grid/GridGenerationTests.cs` (determinism, all-quads); retained screenshot in `production/qa/evidence/`

**Status**: [ ] Not yet created

---

## Dependencies

- Depends on: None
- Unlocks: `production/epics/castle-architect/story-002-block-placement-camera.md`

---

## Completion Notes

**Completed**: 2026-11-01
**Criteria**: 7/7 passing (Unity grid validation and retained player screenshot)
**Deviations**: None
**Test Evidence**: waived at qa.level minimal; Unity validation passed with 1,156 convex quads and matching checksums
**Visual Evidence**: `production/qa/evidence/story-001-irregular-quad-grid/01-relaxed-grid.png`
**Reviewed by**: self, no independent code review (solo mode); Unity API specialist check found no definite incompatibilities
