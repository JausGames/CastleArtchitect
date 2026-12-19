# Game Brief: Castle Architect

**One-sentence pitch:** Paint one kind of building onto the points of an organic, irregular grid and watch it assemble itself into walls, houses, towers and gates from the shape you paint, then press *Test* and see whether it survives the siege.

## Core loop
- **Build:** paint and stack blocks of a single building type (plus the one keep); blocks sit on grid points, and the shape you paint decides what each part of the castle becomes
- **Test:** a wave spawns at the map edge, paths toward the keep, attacks whatever blocks the way; towers fire automatically
- **Review:** damaged blocks show where it broke; reshape and run the next wave

## Player goal & fail state — what "working" looks like
- Goal: the keep survives every wave in the preset (3–5 escalating waves)
- Fail: the keep's health reaches 0 → lose screen → back to Build with the castle intact
- A session feels complete when a wave breaks through and the player can point to the part of the castle that let it

## MVP — what must exist to be the game
1. Deterministic irregular quad grid (hex → triangles → quads → subdivide → relax) with ground mesh
2. Click to add/remove one building block (plus the single keep) on the ground or on top of other blocks, with undo/redo and an orbit camera
3. Shape classification on grid points (the dual grid): each cell's geometry comes from which of its corner points are occupied, and each point's role is read from its neighbours at its level:
   - **Tower:** a point with no neighbour at that level.
   - **Wall:** a thin line of points with no fully surrounded point.
   - **House:** a point that is fully surrounded.
   - **Gate:** an empty ground point with exactly two non-adjacent wall neighbours (a closed door; points above may be built over it).
   - **Roof/cap/walkway:** the top of a house gets a roof, a tower gets a cap, a wall top is a walkway.
   - Mechanics: corner-occupancy lookup per dual cell, procedural dual mesh tinted by shape, incremental.
4. Enemy pathfinding on the point graph; walls, houses and towers block, gates are breakable weak points
5. Build → Test → Review phases with a wave spawner (one walker enemy type)
6. Block and keep health, breaches, and win/lose
7. Towers (isolated at their level) shoot automatically, with range that grows with height
8. Art pass — built-world palette and materials per `design/art/art-bible.md` §3, §4, §6 (Kiln Stone, Terracotta, Timber, Tabletop ground, keep accent, chunky bevels)
9. Art pass — per-state lighting and grading for Build, Test, Review, Win, Lose and Menu (art bible §2, §8)
10. Art pass — siege visuals: walker silhouettes and motion, tower fire, damage tiers and rubble (art bible §3.3, §4.3, §5)
11. [x] Art pass — clay-tile UI/HUD: UI palette, typography, stamp icons, diegetic keep health (art bible §3.5, §4.5, §7)

## Building tool expansion — after the MVP (decided 2026-12-02)
Stories 014–030 in `production/epics/castle-architect/`. Each one ties the builder closer to the siege, makes the castle more like a real one, or fills a gap in the tool.

*Builder and siege*
12. Enemy path preview during Build (story 014)
13. Tower range rings on hover (story 015)
14. Reasons shown for a refused placement (story 016)

*Realistic structure (still inferred from shape, never a separate block type)*
15. Gatehouses: a gate between two towers (story 017)
16. Flanking towers: a tower projecting from the wall line covers it (story 018)
17. Battered bases: tall walls need a flared base or a thicker footprint (story 019)
18. Wall-walk access: stairs and tower doors reach every walkway (story 020)
19. Wall-top defences: arrow slits, hoardings, machicolations (story 021)
20. House and roof variety: hipped/gabled forms and chimneys from classified House footprints (story 022); context-driven house styles (follow-on story, ID to assign)
21. [x] A keep that grows with the castle (story 023)

*Tool completeness*
22. Line, box, fill, mirror, eyedropper, copy/paste (story 024)
23. [x] Cutaway view by level (story 025)
24. Castle stats panel (story 026)
25. Save/load and blueprints (story 027)
26. Terrain: elevation and rocks (story 028)
27. Moat and drawbridge (story 029)
28. [x] Automatic decor — banners, torches, trees — placed by rule, never by the player (story 030)

## Out of scope — not building this
- Separate tower, wall or gate block types: the shape is always inferred
- A roof/walkway toggle
- Walkable thick ramparts (a wall two points wide becomes a house); furnished interiors
- Climber and ram enemy types; gates that open for the player
- Resources, repair costs, economy (building is free in the MVP)
- Player control during a siege (watch only)
- More than one map, a campaign
- Final audio; player-placed decor (decor is automatic, see item 28); the "sticky" anti-flicker module selection
- Any decompiled Townscaper code or assets

**The dual grid is the build model (migration done, stories 032–039; decided 2026-12-03).** Blocks sit on grid points and each cell's geometry comes from its occupied corners. The earlier cell and tile-piece model has been removed. Decisions: old cell-based saves are not converted (new major save version); the castle uses the procedural dual mesh tinted by shape until authored meshes are built (story 041). Story 039 re-planned the tile-piece features (items 12–28) for the dual grid: retargeted (014, 017, 023, 025, 026), re-planned (019, 020, 022, 029, 030), superseded (021 cell version, 024 by 038, 027 by 035), kept (028), plus new stories 040 (overhangs and columns on points) and 041 (authored meshes per dual case).

## Build order
1. Grid generation and relaxation (done)
2. Block placement and stacking (done)
3. The context-driven shape classifier, the riskiest step: does painting produce a castle? (Built first on cells, now on grid points.)
4. Pathfinding with walls as obstacles
5. Phases, wave spawner, health and breaches
6. Towers
7. Art pass (MVP items 8–11): palette and materials first; lighting, siege visuals and UI after their systems exist

---
**Who it's for / what they feel:** Townscaper and Tiny Glade players who want stakes. It should feel calm and toylike while building and tense while watching the siege.

**Art & audio direction:** Clean low-poly stone placeholders now. An original style comes later through `/art-bible`, deliberately not Townscaper's.

**Reference game:** Townscaper. The MVP keeps the irregular grid and the self-assembling pieces, and drops colours, water and decor. The siege layer is our own addition.
