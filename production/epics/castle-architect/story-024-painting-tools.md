# Story 024: Painting tools: line, box, fill, mirror, eyedropper, copy/paste

> **Epic**: castle-architect
> **Status**: Ready
> **Layer**: Feature
> **Type**: Integration
> **Estimate**: L
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-02

## Context

**GDD**: `design/game-brief.md`
**Requirement**: Brief building-tool expansion item 22, from the building-tool review with the owner, 2026-12-02


**ADR Governing Implementation**: N/A (minimal — no ADRs)
**ADR Decision Summary**: N/A (minimal — no ADRs)
**ADR Version**: N/A (minimal — no ADRs)

**Engine**: Unity 6000.3.10f1 | **Risk**: MEDIUM
**Engine Notes**: none (no ADR engine-compatibility analysis at minimal)

**Control Manifest Rules (this layer)**: N/A (minimal — no control manifest)

---

## Acceptance Criteria

- [ ] **Line** (key L): drag from one cell to another paints the shortest cell path between them at the current level
- [ ] **Box** (key B): drag paints the outline of the region between two cells; holding Alt fills it
- [ ] **Fill** (key F): click fills the enclosed empty region at the current level, capped at `fill_max_cells` (data) so a click outside the walls does not flood the map
- [ ] **Mirror** (key M): toggles a mirror axis through the keep; every edit is also applied to the mirrored cell found by reflecting the cell centre and picking the nearest quad (the grid is irregular, so the mirror is approximate and the hover shows the mirrored ghost)
- [ ] **Eyedropper** (Alt-click): picks the façade colour of the clicked block
- [ ] **Copy/paste** (Ctrl+C / Ctrl+V): copies the blocks of a box selection and pastes them at the hovered cell, mapped by nearest quad, and previews the paste as a ghost before the click
- [ ] Every tool produces one undo step per action, and all placements go through `CastleState.TryPlace`, so the reach rule, refusals and columns still apply
- [ ] The help panel lists the new keys
- [ ] Retained screenshots: a box outline, a mirrored castle, and a paste ghost

---

## Implementation Notes

- Group a multi-cell action into one `Command` in `CastleState` so undo is one step
- Current tool shown on the HUD with a clay-tile stamp icon

---

## Out of Scope

- Rotation of pasted selections
- Multi-level box selections (current level only)

---

## Files

- Assets/Scripts/Building/BlockPlacementController.cs
- Assets/Scripts/Building/BuildTools.cs (new)
- Assets/Scripts/Building/CastleState.cs
- Assets/Scripts/Building/PlacementHoverPreview.cs
- Assets/Scripts/UI/PhaseHud.cs

## QA Test Cases

*N/A — no qa-lead specs at this tier; implement against the Acceptance Criteria above*

---

## Test Evidence

*Governed by `qa.level`: at `qa.level: minimal` tests are waived (advisory), but the screenshots are not.*

**Story Type**: Integration
**Required evidence**: Retained screenshots and playtest note in `production/qa/evidence/story-024-painting-tools/`

**Status**: [ ] Not yet created

---

## Dependencies

- Depends on: `production/epics/castle-architect/story-002-block-placement-camera.md`, `production/epics/castle-architect/story-013-overhangs-auto-columns.md`
- Unlocks: `production/epics/castle-architect/story-027-save-load-blueprints.md`
