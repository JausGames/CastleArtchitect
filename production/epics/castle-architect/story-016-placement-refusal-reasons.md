# Story 016: Reasons shown for a refused placement

> **Epic**: castle-architect
> **Status**: Complete
> **Layer**: Presentation
> **Type**: UI
> **Estimate**: S
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-02

## Context

**GDD**: `design/game-brief.md`
**Requirement**: Brief building-tool expansion item 14, from the building-tool review with the owner, 2026-12-02


**ADR Governing Implementation**: N/A (minimal — no ADRs)
**ADR Decision Summary**: N/A (minimal — no ADRs)
**ADR Version**: N/A (minimal — no ADRs)

**Engine**: Unity 6000.3.10f1 | **Risk**: LOW
**Engine Notes**: none (no ADR engine-compatibility analysis at minimal)

**Control Manifest Rules (this layer)**: N/A (minimal — no control manifest)

---

## Acceptance Criteria

- [x] `CastleState.CanPlace` returns a reason, not just false: at least *above the height limit*, *nothing to hold it up* (air block with no same-level neighbour), *keep needs solid ground*, *keep cannot be removed*, *cell is a column*, and any reason later stories add (battered base, terrain)
- [x] When the hovered placement is refused, the invalid ghost (desaturated with diagonal hatch, art bible §4.3, never red) shows a one-line reason next to the cursor in the clay-tile tooltip style
- [x] A refused click in a paint stroke does not spam: the reason shows for the hovered cell only
- [x] Every refusal path in `CanPlace` has a reason; an editor validation enumerates them and fails on a missing one
- [x] Retained screenshots: three different refusal reasons

---

## Implementation Notes

- Reasons are strings in a data table so later localisation is not blocked; keep them short (≤ 40 characters)

---

## Out of Scope

- Suggesting a fix for the refusal

---

## Files

- Assets/Scripts/Building/CastleState.cs
- Assets/Scripts/Building/PlacementHoverPreview.cs
- Assets/Scripts/UI/ClayUi.cs
- Assets/Data/Building/PlacementReasons.json (new)

## QA Test Cases

*N/A — no qa-lead specs at this tier; implement against the Acceptance Criteria above*

---

## Test Evidence

*Governed by `qa.level`: at `qa.level: minimal` tests are waived (advisory), but the screenshots are not.*

**Story Type**: UI
**Required evidence**: Retained screenshots and editor validation in `validation.log` in `production/qa/evidence/story-016-placement-refusal-reasons/`

**Status**: [x] Created: `validation.log` (editor validation PASS, 12 refusals) and four retained screenshots

---

## Dependencies

- Depends on: `production/epics/castle-architect/story-013-overhangs-auto-columns.md`, `production/epics/castle-architect/story-011-art-clay-tile-ui.md`
- Unlocks: `production/epics/castle-architect/story-019-battered-bases.md`, `production/epics/castle-architect/story-028-terrain-elevation.md`

## Completion Notes
**Completed**: 2026-12-02
**Criteria**: 5/5 closed (the stroke no-spam criterion is verified by code path and the run, not by an image: a still cannot show a held stroke)
**Deviations**: OUT OF SCOPE — beyond the file list: `BlockPlacementController.cs` (loads the reasons file; X stamp in the hover note; no refusal note during a build stroke), `Building/Editor/BlockPlacementPreviewBuild.cs` (wires `PlacementReasons.json` into the scene), new `PlacementReasons.cs` (parser), `PlacementReasons.md` (schema), new `Building/Editor/PlacementReasonsValidation.cs`, `BuildUiDemoStage.cs` (four `refuse-*` demos), and three regenerated preview scenes (`BlockPlacementPreview`, `SiegePreview`, `TileSolverPreview`: they now reference the reasons file; the rest of their diff is Unity renumbering file IDs). ADVISORY — `BuildingGallery.unity` was not regenerated, so its controller has no reasons file and would show value names (it is a non-interactive gallery). ADVISORY — the hover screenshots pin the hover with `PinHover`, as in story 015.
**Test Evidence**: waived at qa.level minimal; `validation.log` (editor validation and run notes) and four retained screenshots in `production/qa/evidence/story-016-placement-refusal-reasons/`: above the height limit, nothing to hold it up, the keep needs solid ground, this cell is a support column
**Note**: `validation.log` is on disk in the evidence folder but not committed: the repo's `.gitignore` ignores `*.log` (story 013's log is the same)
**Reviewed by**: self, no independent review

## Calls beyond the design
- Refusals are a `PlacementRefusal` enum returned through `CanPlace(cell, type, colour, out reason)`; the old bool `CanPlace` stays as a wrapper (`CastleState.cs`) · kept 2026-12-02
- "Cell is a column" exists because the keep may no longer replace a support column (a block still may, as story 013 says); it is also the reason a column cannot be repainted (`CastleState.cs`) · kept 2026-12-02
- Reasons beyond the story's list, so every path has one: outside the board, no block type, the keep is already here, already built here, no block to repaint, the keep cannot be repainted, already this colour (`PlacementReasons.json`) · kept 2026-12-02
- A Shift repaint to the colour the block already has is now refused in the hover (it already did nothing on click) (`PlacementHoverPreview.cs`) · kept 2026-12-02
- The hover note for a refusal is the reason alone, e.g. "Nothing to hold it up", with a new X stamp icon (`ClayIcon.Refused`) instead of the circle (`ClayUi.cs`, `BlockPlacementController.cs`) · kept 2026-12-02
- Invalid ghost: InvalidGrey at alpha 0.5 with 3 diagonal stripes per face, gaps at 0.25 of that alpha; replaces the red ghost (`ClayUi.Tuning`, `PlacementHoverPreview.cs`) · kept 2026-12-02
- A refused cell in a build stroke posts no note at all (the old "Stroke paused" line is gone for builds; the erase stroke keeps its note) (`BlockPlacementController.cs`) · kept 2026-12-02
- UI tuning (ghost alpha, hatch, X icon size) lives in `ClayUi.Tuning` like the rest of the clay UI; the reason lines are the only new data file · kept 2026-12-02
