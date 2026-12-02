# Story 003a playtest

- Unity 6000.3.10f1 built both preview players successfully. Placement validation passed, including explicit build, replacement, removal, keep protection, and undo/redo. Solver validation still passed all 256 masks.
- In the windowed placement player, a left click on an empty grid cell added a wall block. A right click on that cell removed it.
- The retained screenshot `01-mouse-controls-hud.png` shows the current left, right, middle drag, scroll, and undo/redo bindings at 1280×720 with no clipped text.
- Both saved preview scenes contain serialized zoom sensitivity 0.05. The previous value was 0.012.
- The middle drag binding and the absence of middle release actions were checked in code. Undo/redo for builds and removals passed the built in state validation. Live middle drag and keyboard automation were interrupted by concurrent user input in the player window.
