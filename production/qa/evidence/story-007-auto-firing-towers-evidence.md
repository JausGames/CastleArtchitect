# Evidence: Story 007 — Auto-firing towers

**Date**: 2026-11-30 · **Build**: SiegePreview player, `--siege-demo fire` · **Resolution**: 1280x720

## Retained captures (`production/qa/evidence/story-007-auto-firing-towers/`)

| Image | Shows |
|---|---|
| `01-shot-leaving-tower.png` | A 3-high tower with a shot leaving its top; four walkers approaching, HUD Enemies: 4 |
| `02-shot-hitting-walker.png` | A shot at the tower's top edge beside a walker; HUD Enemies: 2, keep 150/150 |
| `03-shot-hitting-walker-zoom.png` | Zoomed crop of 02: the shot against the walker next to the tower |
| `04-shot-in-flight.png` | A shot in flight in an earlier frame of the same run |

`stamp.txt` hashes the changed files at capture time (all unchanged at close).

Across the run the HUD enemy count falls 4 → 3 → 2 with the keep at 150/150 and the round reaches Review with no shots left in the air: the towers killed the wave.

## Sign-off

- [x] Approved — Art direction (the shot reads as a shot: orange glowing sphere from the tower top onto a walker) — lead, 2026-11-30
- [x] Approved — Technical (fires only in Test at the nearest walker in range, damage kills, wave clears, data-driven values) — lead, 2026-11-30

## Deferred

- Shots are small (about 5 to 12 px) and brief at play zoom: the feel of the fire rate and shot size needs a playtest.
- Destroyed-tower stops firing and nothing fires outside Test: accepted from the code; not captured.
