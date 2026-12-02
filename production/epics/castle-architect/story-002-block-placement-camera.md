# Story 002: Block placement, undo/redo, orbit camera

> **Epic**: castle-architect
> **Status**: Complete
> **Layer**: Core
> **Type**: Integration
> **Estimate**: L
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-11-01

## Context

**GDD**: `design/game-brief.md`
**Requirement**: Brief MVP feature 2

**ADR Governing Implementation**: N/A (minimal — no ADRs)
**ADR Decision Summary**: N/A (minimal — no ADRs)
**ADR Version**: N/A (minimal — no ADRs)

**Engine**: Unity 6000.3.10f1 | **Risk**: HIGH
**Engine Notes**: none (no ADR engine-compatibility analysis at minimal)

**Control Manifest Rules (this layer)**: N/A (minimal — no control manifest)

---

## Acceptance Criteria

- [ ] The grid is organised as corners / quads / cells / blocks, where a cell is one quad at one height step
- [ ] Clicking adds a block of the selected type (wall, tower, gate, keep) at a chosen height; clicking again removes it
- [ ] Adding or removing a block updates the corner occupancy of the affected cells
- [ ] Undo and redo restore the exact previous castle state, across multiple steps
- [ ] An orbit camera lets the player view the castle from all sides
- [ ] Block types and heights are data-driven
- [ ] Input is Keyboard/Mouse only

---

## Implementation Notes

- Corner occupancy is the interface to the tile solver (Story 003): the solver reads which of a cell's 8 corners are filled
- Use the Input System package, not the legacy Input Manager (see `docs/engine-reference/unity/`)
- There must be exactly one keep

---

## Out of Scope

- Story 003: choosing what mesh a cell shows (a plain placeholder cube is enough here)
- Resource limits or costs (building is free in the MVP)

---

## Files

- Assets/Scripts/Building/CastleState.cs
- Assets/Scripts/Building/BuildSettings.cs
- Assets/Scripts/Building/BlockPalette.cs
- Assets/Scripts/Building/BlockPlacementController.cs
- Assets/Scripts/Building/Editor/BlockPlacementPreviewBuild.cs
- Assets/Scripts/Building/PreviewBlockPalette.asset
- Assets/Scripts/Building/WallPreview.mat
- Assets/Scripts/Building/TowerPreview.mat
- Assets/Scripts/Building/GatePreview.mat
- Assets/Scripts/Building/KeepPreview.mat
- Assets/Scripts/Building/BlockPlacementPreview.unity
- Assets/Scripts/Camera/OrbitCamera.cs
- Packages/manifest.json
- Packages/packages-lock.json
- ProjectSettings/ProjectSettings.asset

---

## QA Test Cases

*N/A — no qa-lead specs at this tier; implement against the Acceptance Criteria above*

---

## Test Evidence

*Governed by `qa.level`: at `qa.level: minimal` tests are waived (advisory).*

**Story Type**: Integration
**Required evidence**: `Assets/Tests/PlayMode/Building/` test OR a documented playtest

**Status**: [ ] Not yet created

---

## Dependencies

- Depends on: `production/epics/castle-architect/story-001-irregular-quad-grid.md`
- Unlocks: `production/epics/castle-architect/story-003-tile-solver.md`, `production/epics/castle-architect/story-004-enemy-pathfinding.md`

---

## Completion Notes

**Completed**: 2026-11-01
**Criteria**: 7/7 passing; AC-4 (undo/redo) and AC-5 (orbit to all sides) rest on the user's confirmation with no retained image. The verdict was BLOCKED on that gap and the user closed anyway.
**Deviations**: ADVISORY: `BlockPlacementController.cs:148-158` seeds the preview scene with hardcoded block positions (demo seeding, not gameplay values).
**Test Evidence**: tests waived at qa.level minimal; retained screenshots `production/qa/evidence/story-002-block-placement-camera/01-blocks-and-orbit-view.png` and `02-live-placement.jpg`. Untracked: an undo/redo image and an opposite-side orbit image.
**Reviewed by**: self, no independent review (solo mode)
