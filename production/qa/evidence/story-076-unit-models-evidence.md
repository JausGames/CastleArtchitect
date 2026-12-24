# Story 076 — Unit models: slice 1 (Blender look gate)

Updated: 2026-12-24. Evidence folder: `production/qa/evidence/story-076-unit-models/`. Slice 2 (Unity import, in-game screenshots,
colour-blind check, draw calls) waits for story 071.

## Sign-off

| Role | Subject | Status | Date |
|---|---|---|---|
| Owner | AC-5 (Blender part): the seven silhouettes in the grey renders | [x] Approved | 2026-12-24 |
| Owner | AC-5 (in game) | [ ] Slice 2 | |

## Pipeline (AC-3, Blender part)

`tools/asset-pipeline/blender/unit_models.py` ran in Blender 3.0 (the only Blender on this PC; earlier pieces used 4.5.3 on the other
machine, and the script supports both). One run wrote all 7 units to `Assets/Art/Units/`, 0 invalid: `export.log`.

| Unit | Triangles | Size, walker heights (wide × long × tall) | Trait |
|---|---|---|---|
| Walker | 268 | 0.58 × 0.58 × 1.00 | Story 010's pebble and spike helmet, unchanged |
| Runner | 254 | 0.35 × 0.73 × 1.00 | Narrow, sprinter lean (30° modelled, 42° with the game's lean) |
| Brute | 424 | 0.93 × 1.05 × 0.90 | Wide, round shield with spiked boss |
| Ram | 626 | 0.48 × 1.80 × 0.80 | Two carriers, log on their heads, iron nose |
| Climber | 518 | 0.53 × 1.09 × 1.33 | Ladder on its back, leaning back |
| Sapper | 580 | 0.74 × 0.82 × 1.05 | Powder keg across its back, fuse up |
| Archer | 534 | 0.70 × 0.72 × 1.36 | Bow at its left side, raised arm |

The renders re-import the FBX files: every unit came back facing -y in Blender (+z in the game), feet on the ground.

## Renders (AC-1, grey, Blender)

`tools/asset-pipeline/blender/unit_renders.py`: game camera (yaw 28, pitch 62, distance 20, the clamped default; vertical FOV 42), game
sun, walker height 0.18, lean 12°. Left to right: walker, runner, brute, ram, climber, sapper, archer. The back row walks across the screen;
the front row faces three quarters toward the camera.

- `01-lineup-default-camera.png`: default view, 1280x720.
- `02-lineup-default-camera-x4.png`: the units' pixels of 01, enlarged four times.
- `03-silhouette-default-camera-x4.png`: the same, flat black on white (art bible 3.1). All seven differ: dot, dash, big blob, long bar,
  ladder, block, hook. Walker and archer are the closest pair.
- `04-lineup-nearest-zoom.png`, `05-lineup-nearest-zoom-x2.png`: nearest zoom (distance 4).
- `10-walker.png` to `16-archer.png`: close-ups.

## Findings

- At the default camera a walker is about 8 px tall at 1280x720 (13 px at 1080p); art bible 3.3 aims at ~24 px. Today's walker is the
  same size: not a regression, but AC-1 is judged at that size.
- The 62° camera halves what stands upright and hides it inside the body's outline; the walker's spike nearly vanishes, today as here.
  The six new traits reach forward, back or sideways instead. Tilting the walker's spike forward would help; not done, story 010's look
  is approved.
- The ram is a carrying team, not a covered ram: a covered ram needs a pitched roof, which art bible 3.3 keeps for the player.

## For slice 2

Meshes are in walker heights (walker = 1 tall), feet at y = 0, origin at the footprint centre, facing +z, upright: the game keeps adding
its lean and waddle. Sizes between types are in the meshes, so every type can keep the walker's body scale. The FBX files have no .meta
yet; Unity makes them on import.
