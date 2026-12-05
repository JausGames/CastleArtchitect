# Story 038 — playtest note (2026-12-05)

Build: `Builds/BlockPlacementPreview/BlockPlacementPreview.exe`, rebuilt with the story 038 code, driven by Claude
through synthetic mouse and keyboard input. EditMode suite: 73/73 passed, 28 of them `VertexBuildToolsTests`
(`editmode-results.xml`).

**Keyboard note:** this machine uses a French AZERTY layout. The Input System reads keys by physical position, so
undo (physical Ctrl+Z) is the key labelled Ctrl+W here, and mirror (physical M) is the key labelled ",". This is
not specific to this story, but on AZERTY the HUD's "Ctrl+Z" and "M" hints point at the wrong labels.

## Worked
- **Line (AC-1):** L, then a drag, places one run. `01-line.jpg`. The route is L-shaped, not a straight line,
  because the tie-break takes the lowest vertex index.
- **Box (AC-2):** B, then a drag, places the outline of a board-aligned rectangle. It shows as a parallelogram
  from this camera. `02-box-outline.jpg`.
- **Fill (AC-2):** F, then a click inside the outline, fills the interior and stops at the outline.
  `03-fill.jpg`.
- **Mirror (AC-3):** the mirror key set "LeftRight through the keep". A brush stroke left of the keep placed its
  mirror image on the far side. `04-mirror.jpg`.
- **Undo (AC-5):** one undo removed the whole line, one removed the mirrored stroke on both sides
  (`05-undo-mirror-one-step.jpg`), and one removed the fill while leaving the outline
  (`06-undo-fill-one-step.jpg`).

## Not checked by hand
- **Eyedropper and copy/paste (AC-4):** synthetic Alt+click and Ctrl+drag never reached Unity's input. An
  Alt+click placed a block instead of picking. These are covered by EditMode tests only.
- **Mirror on a generated grid, two blocks never on one vertex (AC-3):** EditMode only.

## Looks wrong, to review
- **One-point-wide walls look broken on screen.** A line, a box outline and a plain brush stroke all draw as
  separate grey pieces with flat orange tiles in between, sometimes as two parallel strips. In story 034's
  `02-shapes.png` a wall run drew as one continuous strip. The brush stroke does it too, so this is not the new
  tools. It is the vertex wall rendering, or other uncommitted changes in the working tree. It needs a human look.
