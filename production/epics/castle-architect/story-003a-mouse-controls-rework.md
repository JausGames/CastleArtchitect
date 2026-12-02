# Story 003a: Mouse controls rework

> **Epic**: castle-architect
> **Status**: Complete
> **Layer**: Core
> **Type**: Integration
> **Estimate**: S
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-11-01

## Context

**GDD**: `design/game-brief.md`
**Requirement**: Brief MVP feature 2 (controls), from user feedback 2026-11-01

**ADR Governing Implementation**: N/A (minimal — no ADRs)
**ADR Decision Summary**: N/A (minimal — no ADRs)
**ADR Version**: N/A (minimal — no ADRs)

**Engine**: Unity 6000.3.10f1 | **Risk**: HIGH
**Engine Notes**: none (no ADR engine-compatibility analysis at minimal)

**Control Manifest Rules (this layer)**: N/A (minimal — no control manifest)

---

## Acceptance Criteria

- [ ] Left click builds the selected block type on the cell under the cursor
- [ ] Right click removes the block under the cursor (the keep cannot be removed)
- [ ] Middle-button (scroll click) drag orbits the camera; the right button no longer orbits
- [ ] Scroll zoom is noticeably faster than the current `_zoomSensitivity = 0.012`, with the value kept in data (serialized setting)
- [ ] Releasing a middle-drag never builds or removes a block
- [ ] Undo/redo still covers builds and removals
- [ ] The HUD controls text matches the new bindings; a retained screenshot shows it

---

## Implementation Notes

- Today `BlockPlacementController` toggles on left click (`TryToggle`) and `OrbitCamera` orbits on the right button; split the toggle into explicit place and remove commands
- Input System only, Keyboard/Mouse

---

## Out of Scope

- Story 003b: choosing the height from the clicked surface

---

## Files

- Assets/Scripts/Building/BlockPlacementController.cs
- Assets/Scripts/Building/CastleState.cs
- Assets/Scripts/Building/Editor/BlockPlacementPreviewBuild.cs
- Assets/Scripts/Building/BlockPlacementPreview.unity
- Assets/Scripts/Camera/OrbitCamera.cs
- Assets/Scripts/TileSolver/TileSolverPreview.unity

---

## QA Test Cases

*N/A — no qa-lead specs at this tier; implement against the Acceptance Criteria above*

---

## Test Evidence

*Governed by `qa.level`: at `qa.level: minimal` tests are waived (advisory), but the HUD screenshot is not.*

**Story Type**: Integration
**Required evidence**: playtest note or test; retained screenshot in `production/qa/evidence/story-003a-mouse-controls-rework/`

**Status**: [x] Playtest note and retained HUD screenshot in `production/qa/evidence/story-003a-mouse-controls-rework/`

---

## Dependencies

- Depends on: `production/epics/castle-architect/story-002-block-placement-camera.md`
- Unlocks: `production/epics/castle-architect/story-003b-vertical-stacking.md`

---

## Completion Notes

**Completed**: 2026-11-01
**Criteria**: 7/7 passing. AC-1, AC-2, AC-3 and AC-6 rest on the user's confirmation plus a text playtest note, with no retained image; the verdict was BLOCKED on that gap and the user closed anyway.
**Deviations**: ADVISORY: `CastleState.TryToggle` remains, used to seed the preview scene.
**Test Evidence**: tests waived at qa.level minimal; `production/qa/evidence/story-003a-mouse-controls-rework/01-mouse-controls-hud.png` and `playtest.md`. Untracked: images of a build and removal, an orbit view, and undo/redo.
**Reviewed by**: self, no independent review (solo mode)
