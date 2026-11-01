# Game Brief: Castle Architect

**One-sentence pitch:** Paint a castle onto an organic, irregular grid, watch it assemble itself into walls, towers and gates, then press *Test* and see whether it survives the siege.

## Core loop
- **Build:** paint and raise blocks; the tile solver turns them into the right wall, corner, tower or gate piece
- **Test:** a wave spawns at the map edge, paths toward the keep, attacks whatever blocks the way; towers fire automatically
- **Review:** damaged blocks show where it broke; reshape and run the next wave

## Player goal & fail state — what "working" looks like
- Goal: the keep survives every wave in the preset (3–5 escalating waves)
- Fail: the keep's health reaches 0 → lose screen → back to Build with the castle intact
- A session feels complete when a wave breaks through and the player can point to the part of the castle that let it

## MVP — what must exist to be the game
1. Deterministic irregular quad grid (hex → triangles → quads → subdivide → relax) with ground mesh
2. Click to add/remove blocks (wall, tower, gate, keep) with height, undo/redo, orbit camera
3. Tile solver: corner-occupancy lookup → side matching → cheapest valid placeholder piece, incremental
4. Enemy pathfinding on the quad graph; walls block and gates are breakable weak points
5. Build → Test → Review phases with a wave spawner (one walker enemy type)
6. Block and keep health, breaches, and win/lose
7. Towers shoot automatically, with range that grows with height

## Out of scope — not building this
- Climber and ram enemies; gates that open for the player
- Resources, repair costs, economy (building is free in the MVP)
- Player control during a siege (watch only)
- More than one map, a campaign, save/load
- Final art and audio, decor pass, the "sticky" anti-flicker module selection
- Any decompiled Townscaper code or assets (we build our own implementations of the general techniques)

## Build order
1. Grid generation and relaxation, which settles the look first (this is where a `/prototype` fits)
2. Block placement and the graph (corners / quads / cells)
3. The tile solver and placeholder piece set. This is the riskiest step: does painting actually produce a castle?
4. Pathfinding with walls as obstacles
5. Phases, wave spawner, health and breaches
6. Towers

---
**Who it's for / what they feel:** Townscaper and Tiny Glade players who want stakes. It should feel calm and toylike while building and tense while watching the siege.

**Art & audio direction:** Clean low-poly stone placeholders now. An original style comes later through `/art-bible`, deliberately not Townscaper's.

**Reference game:** Townscaper. The MVP keeps the irregular grid and the self-assembling pieces, and drops colours, water and decor. The siege layer is our own addition.
