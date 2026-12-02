# Story 003: Tile solver and placeholder pieces

> **Epic**: castle-architect
> **Status**: Complete
> **Layer**: Core
> **Type**: Logic
> **Estimate**: L
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-11-01

## Context

**GDD**: `design/game-brief.md`
**Requirement**: Brief MVP feature 3

**ADR Governing Implementation**: N/A (minimal — no ADRs)
**ADR Decision Summary**: N/A (minimal — no ADRs)
**ADR Version**: N/A (minimal — no ADRs)

**Engine**: Unity 6000.3.10f1 | **Risk**: HIGH
**Engine Notes**: none (no ADR engine-compatibility analysis at minimal)

**Control Manifest Rules (this layer)**: N/A (minimal — no control manifest)

---

## Acceptance Criteria

- [ ] A placeholder piece set exists (wall, corner, tower, gate, keep) built from simple shapes, each with a cost and per-side profile IDs
- [ ] Each cell's candidate pieces come from a lookup on its 8 corner occupancies
- [ ] Candidates are filtered by side matching against neighbours (matching side IDs); the cheapest valid piece is built
- [ ] A deterministic per-position cost jitter breaks ties
- [ ] Every possible corner configuration has at least one valid piece (a test enumerates all of them)
- [ ] Updates are incremental: edits queue cells and are processed within a per-frame time budget, not in one frame
- [ ] Painting a shape produces a visibly coherent wall/corner/tower/gate arrangement

---

## Implementation Notes

- Only propagate to neighbours across sides where the remaining candidates disagree
- No backtracking: the piece set must be authored so every configuration resolves
- Implement from the general method; no decompiled code or assets (see `docs/PLAN.md`)
- This is the riskiest story in the brief's build order: validate with a screenshot early

---

## Out of Scope

- Story 002: the placement graph itself
- Final art; stickiness that avoids visual swaps between similar pieces

---

## Files

- Assets/Scripts/TileSolver/TilePieceCatalog.cs
- Assets/Scripts/TileSolver/TileSolverSettings.cs
- Assets/Scripts/TileSolver/TileSolverModel.cs
- Assets/Scripts/TileSolver/TileSolverView.cs
- Assets/Scripts/TileSolver/Editor/TileSolverPreviewBuild.cs
- Assets/Scripts/TileSolver/PreviewTilePieceCatalog.asset
- Assets/Scripts/TileSolver/FallbackPreview.mat
- Assets/Scripts/TileSolver/WallPiecePreview.mat
- Assets/Scripts/TileSolver/CornerPiecePreview.mat
- Assets/Scripts/TileSolver/TowerPiecePreview.mat
- Assets/Scripts/TileSolver/GatePiecePreview.mat
- Assets/Scripts/TileSolver/KeepPiecePreview.mat
- Assets/Scripts/TileSolver/TileSolverPreview.unity

---

## QA Test Cases

*N/A — no qa-lead specs at this tier; implement against the Acceptance Criteria above*

---

## Test Evidence

*Governed by `qa.level`: at `qa.level: minimal` tests are waived (advisory).*

**Story Type**: Logic
**Required evidence**: `Assets/Tests/EditMode/TileSolver/TileSolverTests.cs`

**Status**: [ ] Not yet created

---

## Dependencies

- Depends on: `production/epics/castle-architect/story-002-block-placement-camera.md`
- Unlocks: `production/epics/castle-architect/story-006-health-win-lose.md`, `production/epics/castle-architect/story-007-auto-firing-towers.md`

---

## Completion Notes

**Completed**: 2026-11-01
**Criteria**: 7/7 passing. A first run found AC-3 failing (gate misaligned, not a real gate); it was fixed and re-verified.
**Deviations**: ADVISORY: placeholder piece proportions hardcoded in `TileSolverView.cs` (TD-001); validation is an editor menu command, not an automated test (TD-002).
**Test Evidence**: tests waived at qa.level minimal; validation log `production/qa/evidence/story-003-tile-solver/03-validate-solver-unity.txt`; screenshots 01–03 in the same folder.
**Reviewed by**: self, no independent review (solo mode)
