# Story 039: Remove the cell model and re-plan cell-based stories

> **Epic**: castle-architect
> **Status**: Complete
> **Layer**: Core
> **Type**: Config/Data
> **Estimate**: M
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-05

## Context

**GDD**: `design/game-brief.md`
**Requirement**: Dual-grid migration, step 8 of 8.
**ADR Governing Implementation**: N/A (minimal — no ADRs)
**Engine**: Unity 6000.3.10f1 | **Risk**: MEDIUM

After 034–038 nothing in the main game should read `CastleState`, `CellAddress`, `TileSolverModel` or the tile
catalog. This story deletes them and re-plans every story whose output was built on cells or tile pieces, so none of
them is silently lost.

## User story

**As a** developer, **I want** one castle model in the codebase, **so that** new features are built once, on the dual
grid.

## Part A — removal

- Grep for remaining uses of `CastleState`, `CellAddress`, `TileSolverModel`, `TileSolverView`, `TilePieceCatalog`,
  `CellClassifier.Classify`, `BuildingCellContext`, `SupportSolver`. Each remaining use is migrated or deleted.
- Delete those types, `TileSolverPreview.unity`, `BuildingGallery.unity`, the tile-piece preview materials and the
  `Castle Architect/Tile Solver/Validate Solver` menu, with their editor builders. Keep `QuadTopology`.
- Demo stages (`BuildUiDemoStage`, `WaveDemoStage`, `OverhangDemoStage`, `LightingDemoCastle`) move to vertex layouts
  or are deleted.
- `DualGridPreview.unity` stays as the sandbox.

## Part B — re-planning (one decision per row, recorded in each story)

| Story | Status today | Built on | Re-plan |
|---|---|---|---|
| 013 Overhangs and automatic columns | Complete | cells, columns | New story: overhangs on points (a block with no support needs a neighbour at its level; columns under spans). |
| 014 Path preview | Ready | quad path | Retarget to vertex path (036). |
| 017 Gatehouses | Ready | cell gates | Retarget: gate vertex between two tower vertices. |
| 019 Battered bases | Ready | tile pieces | Re-plan for the dual mesh (wider ground-level quarters). |
| 020 Wall-walk access | Ready | tile pieces | Re-plan. |
| 021 Wall-top defences | In Review | tile pieces | Re-plan; close the cell version as superseded. |
| 022 House and roof variety | In Review | tile pieces | Re-plan; roofs from dual roof faces. |
| 023 Growing keep | Ready | keep cell | Retarget to keep vertex. |
| 024 Painting tools | In Review | cells | Superseded by 038. |
| 025 Cutaway by level | Ready | levels | Retarget (levels unchanged). |
| 026 Stats panel | Ready | cell counts | Retarget to vertex counts. |
| 027 Save/load | In Review | cell format | Superseded by 035. |
| 028 Terrain | In Review | per-quad levels | Kept; vertex rules from 032. |
| 029 Moat and drawbridge | Ready | cells | Re-plan. |
| 030 Automatic decor | Ready | tile pieces | Re-plan. |

The person decides each row; this story records the decision in the affected story file and EPIC.md. Authored meshes
per dual case are proposed as a new story here.

## Acceptance Criteria

- [ ] AC-1 No reference to the removed types remains; the project compiles and the EditMode suite passes.
- [ ] AC-2 Main build scene and the full Build → Test → Review loop still work (smoke run).
- [ ] AC-3 Every row of Part B has a recorded decision and its story file / EPIC.md row updated.
- [ ] AC-4 `design/game-brief.md` describes the dual grid as the build model; no line still calls it out of scope.

## Dependencies

- Depends on: 034, 035, 036, 037, 038.

## Files

Assets/Data/Building/PlacementReasons.md
Assets/Data/Siege/SiegeLookData.md
Assets/Scripts/Building/BlockPlacementController.cs
Assets/Scripts/Building/BlockPlacementPreview.unity
Assets/Scripts/Building/BlockRecord.cs
Assets/Scripts/Building/BuildTools.cs
Assets/Scripts/Building/BuildingCellContext.cs
Assets/Scripts/Building/CastleSnapshot.cs
Assets/Scripts/Building/CastleState.cs
Assets/Scripts/Building/CellClassifier.cs
Assets/Scripts/Building/Editor/BlockPlacementPreviewBuild.cs
Assets/Scripts/Building/Editor/PlacementReasonsValidation.cs
Assets/Scripts/Building/PlacementRefusal.cs
Assets/Scripts/Building/QuadTopology.cs
Assets/Scripts/Building/SupportSolver.cs
Assets/Scripts/Building/VertexCastleState.cs
Assets/Scripts/Building/VertexEdit.cs
Assets/Scripts/Camera/OrbitCamera.cs
Assets/Scripts/DualGrid/DualCastleView.cs
Assets/Scripts/DualGrid/DualCellAddress.cs
Assets/Scripts/DualGrid/DualGridPreview.unity
Assets/Scripts/DualGrid/DualGridState.cs
Assets/Scripts/Grid/GridRenderer.cs
Assets/Scripts/Siege/Editor/SiegePreviewBuild.cs
Assets/Scripts/Siege/HealthDamageView.cs
Assets/Scripts/Siege/SiegePreview.unity
Assets/Scripts/Siege/TowerFireController.cs
Assets/Scripts/Siege/TowerMarkView.cs
Assets/Scripts/TileSolver/BuildingGallery.unity
Assets/Scripts/TileSolver/BuildingGalleryPreview.cs
Assets/Scripts/TileSolver/CastleVisualStyle.cs
Assets/Scripts/TileSolver/CornerPiecePreview.mat
Assets/Scripts/TileSolver/Editor/TileSolverPreviewBuild.cs
Assets/Scripts/TileSolver/FallbackPreview.mat
Assets/Scripts/TileSolver/GatePiecePreview.mat
Assets/Scripts/TileSolver/KeepPiecePreview.mat
Assets/Scripts/TileSolver/PreviewTilePieceCatalog.asset
Assets/Scripts/TileSolver/TilePieceCatalog.cs
Assets/Scripts/TileSolver/TileSolverModel.cs
Assets/Scripts/TileSolver/TileSolverPreview.unity
Assets/Scripts/TileSolver/TileSolverSettings.cs
Assets/Scripts/TileSolver/TileSolverView.cs
Assets/Scripts/TileSolver/TowerPiecePreview.mat
Assets/Scripts/TileSolver/WallPiecePreview.mat
Assets/Scripts/UI/SaveLoadPanel.cs
Assets/Scripts/View/CastleVisualStyle.cs
Assets/Scripts/View/Editor/StateLightingBuild.cs
Assets/Scripts/View/LightingDemoCastle.cs
Assets/Settings/URP-Renderer.asset
design/game-brief.md
production/epics/castle-architect/story-013-overhangs-auto-columns.md
production/epics/castle-architect/story-014-build-path-preview.md
production/epics/castle-architect/story-017-gatehouses.md
production/epics/castle-architect/story-019-battered-bases.md
production/epics/castle-architect/story-020-wall-walk-access.md
production/epics/castle-architect/story-021-wall-top-defences.md
production/epics/castle-architect/story-022-house-roof-variety.md
production/epics/castle-architect/story-023-growing-keep.md
production/epics/castle-architect/story-024-painting-tools.md
production/epics/castle-architect/story-025-cutaway-view.md
production/epics/castle-architect/story-026-stats-panel.md
production/epics/castle-architect/story-027-save-load-blueprints.md
production/epics/castle-architect/story-028-terrain-elevation.md
production/epics/castle-architect/story-029-moat-drawbridge.md
production/epics/castle-architect/story-030-automatic-decor.md
production/epics/castle-architect/story-039-retire-cell-model.md
production/epics/castle-architect/story-040-overhangs-on-points.md
production/epics/castle-architect/story-041-authored-dual-meshes.md

## Verification plan

Compile + EditMode suite; `/smoke-check`; one screenshot of the main scene after removal in
`production/qa/evidence/story-039-retire-cell-model/01-main-scene.png`.

## Test Evidence

**Story Type**: Config/Data
**Required evidence**: smoke check pass, suite passing, screenshot.
**Status**: [ ] Not yet created

## Completion Notes
**Completed**: 2026-12-05
**Criteria**: 4/4 passing (no deferred items)
**Deviations**: ADVISORY — AC-2's Build → Test → Review loop has no retained image (the screenshot shows the boot only; the owner confirmed the loop). OUT OF SCOPE — changes outside the file list: ProjectSettings/EditorBuildSettings.asset, ProjectSettings/URPProjectSettings.asset, and studio tooling files.
**Test Evidence**: smoke report waived at qa.level minimal; EditMode suite 73/73 passed and screenshot in `production/qa/evidence/story-039-retire-cell-model/`
**Reviewed by**: self, no independent review

## Calls beyond the design
- `CastleVisualStyle` moved to namespace `CastleArchitect.View` (`Assets/Scripts/View/CastleVisualStyle.cs`) · kept 2026-12-05
- `BuildToolGeometry` and `BuildClipboard.Copy` deleted; Validate Placement and Build Gallery Player menus removed · kept 2026-12-05
- `LightingDemoCastle` ported to vertex layouts, not run (`Assets/Scripts/View/LightingDemoCastle.cs`) · kept 2026-12-05
- Part B statuses: 019/020/022/029/030 Draft (re-plan), 021 Superseded, 040/041 created as stubs (story files, EPIC.md) · kept 2026-12-05
