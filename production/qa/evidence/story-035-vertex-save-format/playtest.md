# Story 035 — playtest note (2026-12-04)

Build: `Builds/BlockPlacementPreview/BlockPlacementPreview.exe` (rebuilt with the story 035 code), driven by Claude
through synthetic mouse and keyboard input. EditMode suite: 49/49 passed (`editmode-results.xml`).

## Worked
- **Save (AC-6)**: built a stacked wall run, four towers (two colours) and the keep; Ctrl+S, named "Vertex castle",
  Enter. Status "Saved "Vertex castle"". The file on disk is `format_major: 2` with `keep_vertex` and 22 blocks
  written as `vertex` / `level` / `type` / `colour`.
- **Load in the same session (AC-1, AC-6)**: undid three placements, Ctrl+O, opened "Vertex castle": the three
  blocks came back. `01a-loaded-same-session.png`.
- **Load after quitting (AC-1, AC-6)**: closed the player, relaunched (empty board + keep), Ctrl+O, opened
  "Vertex castle": the same castle as before the quit. Status "Loaded "Vertex castle" • Ctrl+Z undoes".
  `01-loaded.png`.
- **Old file refused (AC-3)**: a copy of the save with `format_major` set to 1 (and its name changed to
  "Old cell castle"), placed in the castles folder. It shows in the list; opening it shows
  "This castle was saved before the dual-grid update and can't be opened." `02-old-file-refused.png`.
  After closing the list the castle on screen is unchanged. `02b-scene-unchanged-after-refusal.png`.

## Not checked by hand
- AC-2 (same bytes), AC-4 (other board), AC-5 (newer minor): covered by EditMode tests only.
- Blueprints: no way to make or paste one in the main scene until story 038.

## Test files left on this machine
`%USERPROFILE%/AppData/LocalLow/DefaultCompany/CastleArchitect/castles/` holds `Vertex castle.json/.png` and
`Old cell castle.json`.
