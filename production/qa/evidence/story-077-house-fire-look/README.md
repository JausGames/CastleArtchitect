# Story 077 evidence: house fire look

Captured 2026-12-29 in the siege preview player (`Builds/SiegePreview/SiegePreview.exe`, built by
`WallSeamValidation.BuildSiegePlayer` from this branch), every run on the hidden desktop through `tools/run-hidden.ps1`.
Run unattended while the owner was away; the owner approved the look (AC-6) afterwards, on 2026-12-29
(`../story-077-house-fire-look-evidence.md`).

Every picture was opened and looked at before this file was written.

## How each picture was made

```
SiegePreview.exe -screen-width 1280 -screen-height 720 -screen-fullscreen 0 --hide-hud --mode sandbox
  --run-save-file <scratch> --best-score-file <scratch>
  --house-roof-demo walls-<form> [--house-roof-focus <vertex>] --house-roof-camera <yaw,pitch,distance>
  --screenshot <picture> --after <frames>  [--house-fire-off]
```

The staging (`HouseRoofDemoStage.StageFire`) starts a wave, strikes story 050's damage pattern (0.5 of a block's health
for Chip, 0.8 for Crack) on houses of all three styles and on two walls, and breaks one house at ground level (v849).

| Picture | Form | Shows |
|---|---|---|
| `crack-overview.png` | `ac11-damage-fire-crack` | Test, Crack: 3 tongues per face patch on every house; walls unmarked by fire |
| `crack-plaster.png`, `crack-stone.png`, `crack-framed.png` | `ac11-damage-fire-crack` | Crack close-ups, one per house style |
| `chip-overview.png` | `ac11-damage-fire-chip` | Test, Chip: 1 small tongue per patch |
| `chip-plaster.png`, `chip-stone.png`, `chip-framed.png` | `ac11-damage-fire-chip` | Chip close-ups, one per house style |
| `broken-smoke.png`, `broken-smoke-b.png`, `broken-smoke-far.png` | `ac11-damage-fire-crack` | Smoke puffs rising over the broken house's rubble (v849) in Test |
| `lose-overview.png`, `lose-plaster.png`, `lose-stone.png`, `lose-framed.png` | `ac11-damage-fire-lose` | Lose (keep killed, WaveLost): flames keep full colour on the −40 % grade (art bible §2.5) |
| `lose-chip-overview.png` | `ac11-damage-fire-chip-lose` | Lose at Chip |
| `lose-smoke.png` | `ac11-damage-fire-lose` | Lose over v849: no smoke, because the rubble itself is gone (see below) |
| `review-overview.png` | `ac11-damage-fire-review` | Won wave, Review: fire out (art bible §4.4, emissives off in Review) |
| `check.png` | `ac11-damage-fire-check` | The scene after the lifecycle check below |
| `perf-on-1..5.png`, `perf-off-1..5.png` | `ac11-damage-fire-perf` | The performance scene, fire on and `--house-fire-off` |
| `sheet-test.png`, `sheet-smoke-lose.png` | — | Contact sheets of the pictures above |
| `colour-check/*-cvd.png` | — | Normal, greyscale, protanopia, deuteranopia, tritanopia simulations |

## AC-1, AC-2: flames on the faces, all styles, both tiers

`checks/capture-reports.txt` holds the report lines of the main captures. Every House mark has its flames on each face
patch story 050's face finder returned (3 tongues per patch at Crack, 1 at Chip) and every Wall mark has none:

```
[house-fire] burning v162@1 tier=Crack style=Plaster      [house-fire-mark] v162@1 Crack shape=House patches=2 tongues=6 ok
[house-fire] burning v119@1 tier=Crack style=Stone        [house-fire-mark] v119@1 Crack shape=House patches=1 tongues=3 ok
[house-fire] burning v935@3 tier=Crack style=Framed       [house-fire-mark] v935@3 Crack shape=House patches=2 tongues=6 ok
[house-fire-mark] v118@1 Crack shape=Wall patches=2 tongues=0 ok
[house-fire] tongues=39 puffs=3 burning=True phase=Test end=None wall v118@1 tier=Crack burns=False
[house-fire] tongues=7 puffs=3 burning=True phase=Test end=None wall v118@1 tier=Chip burns=False
```

Each tongue's foot is on the face point, pushed outward by the face's stand-out plus half the flame's depth, so the foot
is clear of the face. The tips of tall tongues under a roof do pass through the eaves and show above them
(`crack-plaster.png`); the owner accepted this. The fire reads only the mark tier, so damage from any enemy type lights
it; the staging dealt the damage directly, with no enemy unit striking a house.

`v157@3` is a house storey that 050 reclassifies as a Wall once the stack beside it falls; it does not burn.

## AC-3: clears, and matches a full redraw, load and undo

`checks/lifecycle-check.txt` (form `ac11-damage-fire-check`):

```
[house-fire-check] PASS wall does not burn
[house-fire-check] PASS smoke over the broken house
[house-fire-check] PASS full redraw gives the same fire
[house-fire-check] PASS load gives the same fire
[house-fire-check] PASS undo gives the same fire
[house-fire-check] PASS repair clears the fire
[house-fire-check] PASS reset clears the fire
[house-fire-check] 7 passed, 0 failed
```

## AC-4: readable in Test and Lose, colour-blind check

- Lose: `tongues=39 puffs=0 burning=True phase=Review end=WaveLost`. The fire draws on the grade-exempt layer, so it keeps
  full colour while the rest goes grey (`lose-*.png`).
- Won Review: `burning=False`, flames out (`review-overview.png`).
- Lose smoke: none in these pictures. At the wave's end the empty point v849, between two walls, becomes a gate gap (an
  existing castle rule), which clears its rubble; the smoke follows the rubble mark, so it goes too. A broken house
  whose rubble stays keeps its smoke in Lose (the smoke draws whenever the fire burns).
- `colour-check/`: the flames are the brightest element in greyscale and stay distinct from the plaster, stone and
  framed house colours under protanopia, deuteranopia and tritanopia. Under tritanopia the flames turn pink, like the
  window panes; their shape and flicker tell them apart.
- Flicker is 2.1 Hz, under art bible §7.2's 3 Hz limit (the loader clamps it to 3).

## AC-5: performance

Same build, five alternating pairs, 900 frames sampled per run after the marks settle; 24 burning house blocks, 55
tongues (40 house blocks struck, alternating Chip and Crack). `checks/perf-frames.txt`:

| Pair | Off worst | On worst | On / off |
|---|---|---|---|
| 1 | 62.96 ms | 71.23 ms | 1.13 |
| 2 | 69.97 ms | 59.22 ms | 0.85 |
| 3 | 71.25 ms | 58.18 ms | 0.82 |
| 4 | 57.16 ms | 72.58 ms | 1.27 |
| 5 | 57.43 ms | 69.49 ms | 1.21 |

Worst of all five runs: off 71.25 ms, on 72.58 ms, **1.02 times**. Median worst: off 62.96, on 69.49 ms, 1.10 times.
p99 about 56.3 ms in both, mean about 27.7 ms in both. The single-pair ratios swing both ways (0.82 to 1.27) because the
worst frame is a one-off spike, often in the first frames; the steady figures do not move. Measured on this PC
(see the machine-timing note: older evidence came from a faster PC). No baseline worktree: the build before this story
does not draw marks staged before the view binds, so fire on and off in one build is the fair comparison.

The fire adds no face searches: it reuses the faces story 050's worker searches already return, and draws in three
instanced calls.

## Not in this folder

`logs/` (raw player logs) is left out of the commit; the lines above and in `checks/` are extracted from it.
