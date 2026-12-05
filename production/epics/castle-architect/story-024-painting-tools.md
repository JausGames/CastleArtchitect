# Story 024: Painting tools: line, box, fill, mirror, eyedropper, copy/paste

> **Epic**: castle-architect
> **Status**: Superseded by story 038
> **Layer**: Feature
> **Type**: Integration
> **Estimate**: L
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-02

## Re-plan decision (story 039, 2026-12-05)

**Decision**: Superseded. Painting tools on grid points (038) replace this story.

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
- Assets/Scripts/UI/PhaseHud.cs (listed, not changed: the tool chip went in the Build help panel, see Calls beyond the design)
- Assets/Data/Building/BuildTools.json (new) and BuildTools.md (new, schema)
- Assets/Scripts/Building/Editor/BlockPlacementPreviewBuild.cs (wires BuildTools.json into the preview scenes)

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

---

## Implementation Notes (as built, 2026-12-02)

- `CastleState.ApplyEdits(IEnumerable<BlockEdit>)` applies a multi-cell action as one undo step: each edit goes through
  `TryPlace` / `TryRemove` in order (so the reach rule, refusals and columns apply, and later air cells may lean on earlier
  ones; refused cells are skipped), and `CellsChanged` / `StateChanged` are raised once at the end instead of per cell.
  `BlockEdit` (new struct in `CastleState.cs`) is a placement (type + colour) or a removal.
- `BuildTools.cs` (new): `BuildTool`, `MirrorAxis`, `BuildToolSettings` (parsed from `Assets/Data/Building/BuildTools.json`:
  `fill_max_cells`, `box_max_cells`, `clipboard_max_cells`, `snap_distance`), `BuildToolGeometry` (quad centres, nearest
  quad, shortest straight-reading line, box, enclosed flood) and `BuildClipboard`.
- `BlockPlacementController`: tool keys, drags, fill, mirror, eyedropper, selection, copy/paste; exposes `CurrentTool`,
  `Mirror`, `Selection` (for story 027), `ToolSettings`, `ToolGeometry`. Brush strokes and Shift repaints are mirrored too.
- `PlacementHoverPreview`: two ghost layers beside the hover: tool ghosts (line/box/fill/mirror/paste cells, valid teal or
  hatched grey; removals amber) and the selection marks (thin amber slabs).
- Help panel: a "Tool:" chip (arch stamp icon) and five new hint lines.

## Calls beyond the design

1. **Mirror axis**: M cycles Off, left/right (reflect across the board-Z line through the keep's quad centre), front/back
   (board-X line), Off, rather than a single on/off toggle, so both symmetric layouts are reachable. The pivot follows the
   keep if it moves. The keep itself is never mirrored, nor are the eyedropper and the selection.
2. **Tool keys toggle**: pressing L, B or F again returns to the brush; Esc backs out one step (paste, then drag, then
   selection, then the tool back to brush). The tool keys are ignored while Ctrl is held.
3. **C key conflict**: C still cycles the colour; with Ctrl held it is copy instead.
4. **Alt in the Box tool**: Alt is both "fill the box" and the eyedropper. In Box, Alt+drag paints a filled box and an Alt
   click that never leaves its cell is the eyedropper; in every other tool Alt+click is the eyedropper at once. Alt is read
   live during the drag, so it can be pressed or released mid-drag.
5. **Box selection**: Ctrl+left-drag in any tool selects a filled box on the start cell's level (current level only, per
   Out of Scope). The selection persists (amber marks) until Esc or a new selection; Ctrl+C copies its non-keep blocks.
6. **Box shape on an irregular grid**: the box is every quad whose centre lies in the board-axis-aligned rectangle spanned
   by the two corner centres (not screen-aligned, since the camera orbits). The outline is the box cells with a side on a
   cell outside the box or on the board edge.
7. **Line**: the shortest path in side-adjacent cells (breadth-first), choosing among equally short paths the cell nearest
   the straight segment between the two centres, so it reads straight.
8. **Right-drag with Line and Box** erases a line or box (only cells holding a removable block). With Fill, right-drag is
   the ordinary erase stroke.
9. **Fill**: floods empty cells (no block and no implied gate, so a gate closes a courtyard) side-connected on the clicked
   cell's level. A region over `fill_max_cells` (200) is refused entirely with "Not enclosed", not partly filled. The Fill
   tool previews the region as ghosts on hover.
10. **Paste**: Ctrl+V enters paste mode; the ghost follows the hovered cell (the copy's centre lands on the hovered cell's
    centre, each block mapped to the nearest quad, levels relative to the hovered level). Left click pastes once and leaves
    paste mode; right click or Esc cancels. Cells that land off the board (farther than `snap_distance` mean edge lengths
    from any quad centre) or above the height limit are dropped; two blocks mapping to one quad keep the first.
11. **Ghost validity is per cell**: a ghost is checked alone, except that an air cell beside or above another ghost counts
    as held (it will lean on it when applied in order). The applied result can still differ slightly; refused cells are
    skipped, never forced.
12. **Tool on the HUD**: the current tool is a chip in the Build help panel (top left, with the arch "selected" stamp),
    not in `PhaseHud`, because the help panel exists in every scene with building and already owns the build keys. No new
    stamp icon per tool was added (it would change `ClayUi.cs`); the chip names the tool.
13. **Data wiring**: `BuildTools.json` is a `TextAsset` on the controller, wired by `BlockPlacementPreviewBuild` (and so the
    Siege preview). A scene saved before this story has no file and uses the same defaults, with a log warning, until the
    preview scenes are rebuilt (`Castle Architect/Building/Create Preview Scene`, `Castle Architect/Siege/Create Preview
    Scene`). File naming follows the repo's existing PascalCase data files (`PlacementReasons.json`), not the
    `[system]_[name].json` rule in `.claude/rules/data-files.md`.

## Testing still needed

Nothing was compiled or run (owner's rule for this wave: code only). All of these need a Unity compile and a run:

- [ ] Compiles in Unity 6000.3.10f1 with no errors or new warnings
- [ ] Rebuild the preview scenes so `BuildTools.json` is wired (no "has no BuildTools.json" warning)
- [ ] **Line** (L): drag paints the shortest straight-reading cell path at the start level; right-drag erases a line
- [ ] **Box** (B): drag paints the outline; Alt+drag paints it filled; a box over `box_max_cells` is refused with a note
- [ ] **Fill** (F): click inside a closed ring of walls fills it; a click outside the walls is refused ("Not enclosed") and
      does not flood the map; a gate in the ring keeps it closed
- [ ] **Mirror** (M): each mode mirrors brush strokes, lines, boxes, fills, repaints and pastes through the keep; the hover
      shows the mirrored ghost
- [ ] **Eyedropper**: Alt+click on a block sets the colour (help panel shows it); in Box, Alt+click without moving picks
- [ ] **Copy/paste**: Ctrl+drag selects (amber marks), Ctrl+C copies, Ctrl+V shows the paste ghost under the pointer,
      click places it, Esc / right click cancels
- [ ] Each line, box, fill, mirrored edit and paste is one Ctrl+Z step; Ctrl+Y redoes it
- [ ] Reach rule, refusal reasons and support columns still apply to tool placements (e.g. a line in the air adds columns)
- [ ] Help panel lists the new keys and the Tool chip; text fits the 340 px panel at 1080p; the panel hit-test still blocks
      painting under it
- [ ] Frame time stays acceptable while dragging a large box or hovering with Fill (flood and ghosts rebuild only on change)
- [ ] Retained screenshots in `production/qa/evidence/story-024-painting-tools/`: a box outline, a mirrored castle, a
      paste ghost (plus a playtest note)

## Questions for the owner

1. Mirror: is cycling M through off / left-right / front-back right, or do you want a single toggle (and which axis)?
2. Alt does both "filled box" and the eyedropper in the Box tool (Alt+click without moving = eyedropper). OK?
3. Should the current tool also show in the Phase HUD (top right), or is the chip in the Build help panel enough? And do
   you want a distinct stamp icon per tool (needs new icons in `ClayUi`)?
4. Fill over `fill_max_cells` is refused entirely rather than partly filled. OK, and is 200 cells the right cap?
5. Paste leaves paste mode after one click. Would you rather stamp repeatedly until Esc?
6. Box selection is Ctrl+drag in any tool rather than its own tool key. OK for story 027 (blueprints) to build on?
