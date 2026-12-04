# Story 034 — playtest note (2026-12-04)

Build: `Builds/BlockPlacementPreview/BlockPlacementPreview.exe`, windowed, driven by Claude through
synthetic mouse and keyboard input on an AZERTY machine. No exceptions in the player log.

## Worked
- **Picking (AC-1)**: ground click places at level 1; hovering a block top targets level 2 and stacks;
  hovering a block side targets the point beside it at that face's level. `01-picking.png`.
- **Remove / undo / strokes (AC-2)**: right click removes; Ctrl+Z restores the removed block; a left drag
  places a run of blocks in one stroke. Redo not separately confirmed (nothing to redo at the time tried).
- **Colour (AC-6)**: C cycles `color 1/4` → `2/4` → `3/4`; blocks placed after each step take a slightly
  different tint (first pass, before the tint fix; the wash is now weaker on towers and walls). `06-colours.png`.
- **Hover**: teal outline and "Place block • level N" follow the cursor.
- **"Siege not yet migrated"** shows under the help panel.

## Tint fix (same day, re-run)
First pass: tower, wall and house all read as the same pale stone (tints too close, and the colour-index wash
of 0.6 toward plaster pulled every shape to cream). Fixed in `DualCastleView` defaults:
- Tower: Terracotta `B06F58`, colour wash 0.3.
- Wall: Kiln Stone Deep `9B8F82`, colour wash 0.15.
- House: plaster of the colour index (unchanged). Keep: palette keep material (unchanged).

Re-run after the fix:
- **AC-3**: lone points read terracotta (tower), runs grey-taupe (wall), the filled patch's interior cream
  (house) inside its wall edge, the keep yellow. `02-shapes.png`.
- **AC-4**: two terracotta towers one point apart, then a block between them: both re-tint to wall grey.
  `03-retint-before.png`, `03-retint-after.png`.

## Not checked
- **Refusal hover (AC-5)**: the Keep could not be selected. The 1/2 chips only draw (not clickable), and the
  digit keys did not reach the game from synthetic input on AZERTY. Needs a manual check: press 2, hover.
- **Gate marker (AC-3)**, **raised terrain (AC-7)**: the preview map is flat and no gate layout was built.
- **AC-4 "rebuilds no other cells"**: not observable in a picture.

## Harness notes (not game bugs)
- On AZERTY, Ctrl+Z must be sent as the physical key (Ctrl+W VK); the game reads physical keys.
- Scroll-wheel zoom did not respond to synthetic wheel events.
- A click sent right after teleporting the cursor uses the previous frame's hover target.
