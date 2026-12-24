# Story 076 — Unit models: slice 1 (Blender look gate) and slice 2 (in game)

Updated: 2026-12-24. Evidence folder: `production/qa/evidence/story-076-unit-models/`. Slice 1 is the Blender part; slice 2, below the
slice 1 sections, is the Unity import, the in-game screenshots, the colour-blind check and the draw calls.

## Sign-off

| Role | Subject | Status | Date |
|---|---|---|---|
| Owner | AC-5 (Blender part): the seven silhouettes in the grey renders | [x] Approved | 2026-12-24 |
| Owner | AC-5 (in game): the line-up at the far and default camera, colour and grey (shots 20 to 22) | [x] Approved | 2026-12-24 |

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

## Slice 2: in game (2026-12-24)

Worktree `story-076-slice2-import-472da3`, cut from `main` 995fb54. Player: `SiegePreviewBuild.BuildPreviewPlayer`, shots at 1280x720
through `tools/run-hidden.ps1`. Grey (Rec. 709 luminance) and colour-blind images (Machado 2009, severity 1, linear RGB) are made from the
captures afterwards.

**Pipeline (AC-3, Unity part).** `-executeMethod CastleArchitect.Siege.Editor.UnitModelImporter.Import` gives the seven FBX files the
building pieces' import settings and fills `Assets/Data/Siege/UnitModels.asset`: 7 of 7, 0 problems, largest 626 triangles (ram), budget
700 (`unity-import.txt`). Its checks: one mesh and one sub-mesh, normals, the budget, feet on y = 0, 0.5 to 1.6 walker heights tall (catches
a wrong import scale). With the Blender command, one run each regenerates and re-imports every unit.

**In game.** Each type draws its model, tinted from `unit_looks`, scaled by `walker.model_height` 0.18 (the look gate's scale), with the
game's lean (`walker.model_lean_degrees` 12, for every model), waddle, hit squash and fall. A type without a model, or every type with
`--unit-placeholders`, keeps the placeholder and its own lean. EditMode suite: 357 of 357 pass (`editmode.xml`).

| File | What |
|---|---|
| `20-lineup-default-camera.png`, `-grey` | The seven in a row, side on, at the game's default distance and pitch (20, 62), `--unit-demo lineup-default` |
| `20b-lineup-default-camera-x6.png`, `20c-…-x6-grey.png` | The row's pixels of 20, enlarged six times |
| `21-lineup-far.png`, `-grey` | The far camera of art bible 3.3 (distance 6, pitch 38), `--unit-demo lineup` |
| `22-lineup-near.png`, `-grey` | Close (distance 2.2); the framing of 072 crops the walker and the archer |
| `23-crowd-60-models.png`, `24-crowd-60-placeholders.png` | Sixty units at the default view, `--unit-demo crowd` (with `--unit-placeholders` for 24) |
| `25-lineup-far-protan.png`, `-deutan`, `-tritan` | Shot 21 through the three colour-blind simulations |
| `26-mixed-wave-at-walls.png`, `-grey`; `27-mixed-wave-at-walls-protan.png`, `-deutan`, `-tritan` | A mixed wave at the castle walls (`--unit-demo mixed`, 700 frames), and its simulations |

**AC-1 (grey, default camera).** At the far camera all seven read apart in grey: dot, slanted blade, big double blob, bar on two carriers,
blob and ladder, blob and keg, upright bow. At the default distance (20) a unit is 6 to 8 px tall: brute, ram and climber still read
(blob, bar, stick); walker, runner, sapper and archer shrink to dots and short strokes, the walker and the archer closest. That size was
known at the look gate (slice 1 findings) and is the same for the placeholders. The owner judges it (AC-5).

**AC-2 (colour-blind, art bible 4).** In the protan, deutan and tritan images the units stay darker than the ground and the tree crowns
and keep their shapes; tritan turns Siege Indigo teal, still well below the ground's value. No unit merges with the ground, a tree or the
shadows beside it (deutan and protan: blue units on khaki ground, grey trees). Against walls: `26-mixed-wave-at-walls.png` (story 072's
mixed wave, 700 frames in, units at the gate breach and a ram team beside the round tower) and `27-…-protan|deutan|tritan`: the
units stay dark against the plaster walls, the rubble and the shadowed courtyard. The units are small there (distance 6), as in play.

**AC-4 (draw calls).** Sixty units at the default view, the whole frame counted with the units shown and hidden in turn (`draw-calls.txt`):
placeholders add 331 draw calls (112 renderers, the sphere and helmet), models add 179 (60 renderers). The models cost 152 fewer, well
inside "no more than 5 over placeholders".
