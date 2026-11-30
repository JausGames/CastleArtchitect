# Story 003c playtest: context-driven building shapes

**Date:** 2026-11-01. **Engine:** Unity 6000.3.10f1. **Where:** an isolated copy at `.scratch/unity-verify-003c`, because the open editor holds the project lock.

## What I ran
- `BlockPlacementPreviewBuild.BuildPreviewPlayer` in batch mode passed and built the player. It covers:
  - placement, corner masks, undo/redo, support, maximum height and no collapse;
  - the gate's support rule: no block floats over an empty non-gate cell, a gate supports a block above it, removing a flank removes the gate but leaves the block above standing, and undo brings the gate back.
- `TileSolverPreviewBuild.BuildPreviewPlayer` in batch mode passed and built the player. It covers:
  - all 256 corner masks with 64 fallback profiles each;
  - the existing profile, stack and budget checks;
  - layouts on the real grid: a straight line, an L corner at a valence-4 vertex, an L of three cells around a valence-3 vertex (wall, by the 2026-11-01 decision), a T junction, a 2x2 block, a six-cell house, a lone block, diagonal-only contact (two towers), a block beside the keep (wall), a block on one cell of a house, and a one-cell gap in a wall (gate, supports a block above, disappears when a flank is removed, returns on undo);
  - after every layout, the whole incremental solver agrees with a from-scratch classification of every cell at every level, including its side joins and top finish;
  - completing a 2x2 from an L spreads the work over frames under the 0.01 ms budget and turns three walls into four houses; undo and redo restore the identical piece IDs.
- The layout quad indices are in `validation.log`.

## Screenshots
- **How they were taken:**
  - I launched the built windowed player (1280x720) straight into `TileSolverPreview`, with the `ScreenshotOnArg` capture helper.
  - A scratch-only driver, `EvidenceLayoutOnArg.cs`, does the rest. It exists only in the scratch copy and is not delivered.
  - The driver clears the preview seeds and moves the keep to quad 0.
  - It then places each layout through `CastleState.TryPlace`, the same call the left click makes. **No blocks were placed with real mouse clicks in this story's evidence.**
  - It focuses the orbit camera on the layout.
  - Each player log records the classification of every placed cell (see `validation.log`).
- `01-wall-line-with-gate.png`
  - Six blocks in a straight line with a one-cell gap: every block is classified Wall, and the gap cell 784 is classified Gate.
  - Seen: thin wall pieces with white walkway slabs on top, and a red-brown gate piece filling the gap, joined to both walls.
  - At this distance the door slab, posts and lintel blend into one block. The image doesn't show the door shape in detail.
- `02-house-six-cells-roof.png`
  - Six blocks around two adjacent valence-4 vertices, all classified House.
  - Seen: one merged building with no inner walls, under one faceted hip roof.
  - There is a small step in the outline where cell edges meet at different angles.
- `03-tower-on-house.png`
  - A 2x2 house with one block at level 1 on cell 264. The level-0 cells are House and the level-1 block is Tower.
  - Seen: three roof sections, a flat top under the tower, and a blue tower with a cone cap on top.
- `04-lone-tower.png`
  - One block, classified Tower. Seen: a blue cylinder with a cone cap.
- The yellow keep (relocated to quad 0) is visible in the background of each shot.

## What I could not verify
- Placing blocks with real mouse clicks in this story. The click path is unchanged from 003b; the screenshots use `TryPlace` directly.
- The project's own open editor. Everything ran in the scratch copy.
- How the house colour reads under final lighting. The sand material renders almost white under the preview sun.
