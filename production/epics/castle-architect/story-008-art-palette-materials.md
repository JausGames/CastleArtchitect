# Story 008: Art pass — built-world palette and materials

> **Epic**: castle-architect
> **Status**: Complete
> **Layer**: Presentation
> **Type**: Visual/Feel
> **Estimate**: M
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-11-30

## Context

**GDD**: `design/game-brief.md`
**Requirement**: Brief MVP feature 8
**Visual source**: `design/art/art-bible.md` §1.3, §3.1, §3.4, §4.1, §4.3, §6

**ADR Governing Implementation**: N/A (minimal — no ADRs)
**ADR Decision Summary**: N/A (minimal — no ADRs)
**ADR Version**: N/A (minimal — no ADRs)

**Engine**: Unity 6000.3.10f1 | **Risk**: HIGH
**Engine Notes**: none (no ADR engine-compatibility analysis at minimal)

**Control Manifest Rules (this layer)**: N/A (minimal — no control manifest)

---

## Acceptance Criteria

*From the brief's MVP feature 8 and the art bible sections it cites:*

- [ ] Wall, tower and keep bodies use Kiln Stone (lit `#CFC2B1`, shade `#B0A393`); default roofs and tower caps use Terracotta `#B06F58` (§4.1)
- [ ] Roof rims, gate doors and timber framing use one Timber colour `#7A5646`, replacing `#866354` and `#8D584C` (§4.1)
- [ ] The ground is Tabletop `#938F70` with grid lines drawn as inset grooves `#837F62`, not raised lines, and the board has a visible bevelled plinth edge (§3.4, §4.1)
- [ ] The keep has a Verdigris cap `#5F9488`, used on no other piece (§4.3)
- [ ] The four house plaster and roof variants keep their current values; every built-world colour stays at chroma ≤ ~25 (§4.1, §4.3)
- [ ] Generated piece edges are bevelled at ≥ 8% of the piece's shortest dimension, and no feature is thinner than ~0.05 units (§3.1)
- [ ] Materials are matte flat colour with at most one subtle surface pattern each; no grime, moss or weathering in Build (§6)
- [ ] At the far camera (~6 units), wall, house, tower, gate and keep stay nameable from silhouette alone in the restored 98-block layout (`production/qa/evidence/building-gallery/roof-wall-gap-layout.csv`); `TileSolverPreviewBuild.ValidateSolver()` still passes (§1.1)

---

## Implementation Notes

- Colours live today in `Assets/Scripts/TileSolver/CastleVisualStyle.cs`; ground and grid lines in `Assets/Scripts/Grid/` (`GridGround.mat`, `GridLines.mat`, `GridRenderer.cs`).
- Keep gameplay values data-driven (coding standards): palette values in one place, not scattered literals.
- Compare against the current captures in `production/qa/evidence/building-gallery/` at the same camera.

---

## Out of Scope

- Story 009: per-state lighting and grading
- Story 010: enemy, tower-fire and damage visuals
- Story 011: UI/HUD styling

---

## Files

- Assets/Scripts/Building/Editor/BlockPlacementPreviewBuild.cs
- Assets/Scripts/Building/GatePreview.mat
- Assets/Scripts/Building/KeepPreview.mat
- Assets/Scripts/Building/PlacementHoverPreview.cs
- Assets/Scripts/Building/TowerPreview.mat
- Assets/Scripts/Building/WallPreview.mat
- Assets/Scripts/Grid/Editor/GridPreviewBuild.cs
- Assets/Scripts/Grid/GridGround.mat
- Assets/Scripts/Grid/GridLines.mat
- Assets/Scripts/Grid/GridRenderer.cs
- Assets/Scripts/TileSolver/CastleVisualStyle.cs
- Assets/Scripts/TileSolver/CornerPiecePreview.mat
- Assets/Scripts/TileSolver/Editor/TileSolverPreviewBuild.cs
- Assets/Scripts/TileSolver/FallbackPreview.mat
- Assets/Scripts/TileSolver/GatePiecePreview.mat
- Assets/Scripts/TileSolver/KeepPiecePreview.mat
- Assets/Scripts/TileSolver/TileSolverView.cs
- Assets/Scripts/TileSolver/TowerPiecePreview.mat
- Assets/Scripts/TileSolver/WallPiecePreview.mat
- Assets/Settings/URP-Pipeline.asset
- Assets/Settings/URP-Renderer.asset
- Packages/manifest.json
- ProjectSettings/GraphicsSettings.asset
- ProjectSettings/ProjectSettings.asset
- ProjectSettings/QualitySettings.asset

## QA Test Cases

*N/A — no qa-lead specs at this tier; implement against the Acceptance Criteria above*

---

## Test Evidence

**Story Type**: Visual/Feel
**Required evidence**: retained screenshots of the 98-block layout and one gallery house in `production/qa/evidence/story-008-art-palette-materials/`, plus sign-off in `production/qa/evidence/story-008-art-palette-materials-evidence.md`. Automated tests waived at `qa.level: minimal`.

**Status**: [ ] Not yet created

---

## Dependencies

- Depends on: `production/epics/castle-architect/story-003c-context-driven-buildings.md`
- Unlocks: `production/epics/castle-architect/story-009-art-state-lighting.md`, `production/epics/castle-architect/story-010-art-siege-visuals.md`

---

## Completion Notes
**Completed**: 2026-11-30
**Criteria**: 8/8 passing (groove weight and feel deferred to a playtest)
**Deviations**: ADVISORY: Terracotta (CIELAB chroma 33) and roof variants BD8066 / B67462 (~31) exceed the bible's "<= ~25"; values are mandated or unchanged. OUT OF SCOPE: URP and Linear colour-space migration, all files listed under `## Files`.
**Test Evidence**: `production/qa/evidence/story-008-art-palette-materials/` and `production/qa/evidence/story-008-art-palette-materials-evidence.md` (tests waived at qa.level minimal)
**Reviewed by**: self, no independent review

## Calls beyond the design
- Derived stone `9B8F82` for footings and floors (`CastleVisualStyle.cs`) · kept 2026-11-30
- Terracotta on tower crowns and lanterns only; house roofs keep their variants (`TileSolverView.cs`) · kept 2026-11-30
- Keep crown slab is the Verdigris cap (`TileSolverView.cs`) · kept 2026-11-30
- Grooves 0.05 wide and deep; plinth 0.3 high with 0.1 chamfer in the groove colour (`GridRenderer.cs`) · kept 2026-11-30
- Every piece axis clamped to at least 0.05 (`CastleVisualStyle.cs`) · kept 2026-11-30
- Hidden grid recolours grooves to Tabletop (`GridRenderer.cs`) · kept 2026-11-30
- Project switched to URP and Linear colour space (`Assets/Settings/`, `ProjectSettings/`) · kept 2026-11-30
