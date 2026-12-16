# Evidence: Story 045 — Bevelled towers with crowns and cones

**Render**: URP, SiegePreview player · **Resolution**: 1280x720

Captures, logs, reference dumps and performance figures are in `production/qa/evidence/story-045-bevelled-towers/`.
The rejected first shape (following the grid) is in its `grid-shape/` subfolder.

## Sign-off

- [x] Decided: shaft shape after the first look gate (AC-9): regular octagon instead of the grid's shape. Project owner, 2026-12-15
- [x] Decided: the battered tower foot follows the octagon, not the grid. Project owner, 2026-12-15
- [x] Approved: octagon shaft with its eight-sided foot (AC-9, second look gate, shots 01 to 15). Accepted with it, as put to the
  owner: towers hang slightly over the map edge, and the strip where a wall narrows into a tower has no stone courses. Project owner, 2026-12-15
- [x] Approved: crown and cone caps, with Terracotta shafts and crowns (AC-9, cap gate, shots 20 to 29). Project owner, 2026-12-15

## Checks on the final code (2026-12-15, 18:30)

| Check | Result |
|---|---|
| `WallSeamValidation` (includes caps, fit, kill marks and damage marks) | 2231 PASS, 0 FAIL: `validation.log` |
| `AccessValidation` | 83 PASS, 0 FAIL: `access-validation.log` |
| `DecorValidation` | 33 PASS, 0 FAIL, four runs at 19:05 on a quiet machine: 12.659, 12.667, 12.889 and 12.514 ms (-0.2% to +2.8%, limit +10%): `decor-validation.log` |
| Performance | `performance.md` |

## Pipeline check (AC-6, 2026-12-16)

`tower_pieces.py` ran three times in Blender 4.5.3, writing outside the project. Each run wrote all 9 pieces, 0 invalid.

| Settings | Pieces that changed |
|---|---|
| Defaults | Baseline; crown 396 triangles complete, cone 220 (limit 400) |
| `--cap-overhang 0.08` | Crown and cone, the only pieces with an overhang |
| Every bevel setting raised | All 9 |

## Open points

- **Decor timing, solved.** Story 045 was 4.6% slower than commit c4f2b1b until the ground steps were worked out only once
  (`performance.md`). Runs while a game used the processor failed, as did c4f2b1b itself (`decor-validation-while-gaming.log`).
- `DecorValidation` always writes to story 030's `validation.log`. These runs replaced it; its text was put back from that story's
  `compile.log`.
- **A six-block coned tower beside the keep** (shot 27): the cone tip ends 0.07 below the top of the keep's pole, the pennant 0.14
  above it. Accepted by the project owner, 2026-12-16.
- **No planted-fault proof** for the checks of doors, plinths, notches, crown band, soot and firing point: they have only been seen to
  pass, or failed for the reasons in `fault-demonstration-fit.log`.
- **Walls and houses, not part of this story:** from reading the code, their damage patches are probably buried and their chunks float on
  upper levels in the same way. Not measured.
- **Cones of towers on neighbouring points run into each other** (shot 36).
- **On the cut level of the cutaway, towers show no damage or kill marks** (shot 37b); they return when the cut moves.
