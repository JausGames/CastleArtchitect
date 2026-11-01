# Castle Architect: project plan

**Engine:** Unity 6000.3.10f1 · **Project:** `C:\Unity\CastleArchitect`

## Pitch

Build a castle piece by piece on an organic, irregular grid, then test it against waves of enemies. The building is the toy; the siege is the test. Walls, towers, gates and keeps assemble themselves from the shape you paint, and every shape you build changes how the defence plays.

## Core loop

1. **Build phase:** paint and raise castle blocks on the grid. The tile solver turns each block into the right wall, corner, tower or gate piece.
2. **Siege phase:** press *Test*. A wave spawns at the map edge, paths towards the keep, and attacks whatever blocks the way. Towers and walls defend automatically.
3. **Review:** see where the wave broke through. Damaged blocks show it. Repair, reshape, and try the next wave.

## Pillars

- **Shape is strategy.** Height, thickness and layout come from what you paint, not from menus. A tall wall blocks climbers; a narrow gate funnels enemies.
- **Readable siege.** Every breach can be traced back to one part of the castle.
- **Calm build, tense test.** The two phases are clearly separated.

## Techniques we'll use (general, not copied from any game)

- **Irregular quad grid:** hex → triangles → merge pairs into quads → subdivide → relax towards squares. Deterministic seed per position.
- **Constraint-based tile selection:** each 3D cell picks its piece from corner occupancy (marching-cubes style), then side matching with neighbours; the cheapest valid piece wins. Updates are incremental and spread over several frames.
- **Pathfinding over the same grid:** enemies walk the quad graph; walls are obstacles, gates can be opened or broken.

These are the methods researched in `C:\Unity\REA_cityBuilder\rea-evidence\townscaper-wfc-and-grid.md`. We implement our own versions; no decompiled code or assets are used.

## Milestones

Each milestone starts with a **GGCS step**. GGCS here is [Claude Code Game Studios](https://github.com/Donchitos/Claude-Code-Game-Studios) (release 1.2.0, MIT license, copy in `.claude/CCGS-LICENSE`), installed at the project root. Its commands only work in a Claude Code session **started in `C:\Unity\CastleArchitect`**.

The build loop for every milestone is the same: `/create-stories` → `/dev-story` ↔ `/story-done` → `/milestone-review`.

### M0: Setup
- [x] Create the Unity 6000.3.10f1 project
- [x] Add GGCS to the project (`.claude/`, `CLAUDE.md`, `project.yaml`, `design/`, `docs/`, `production/`)
- [ ] **GGCS `/start`:** choose the rigor level (`minimal` is fine to start; raise it later with `/settings modes.rigor=standard`)
- [ ] **GGCS `/setup-engine unity 6000.3.10`:** point the studio at Unity, so its rules and the `unity-specialist` agents apply
- [ ] **GGCS `/brainstorm`:** the game's identity (theme, tone, enemy factions, the open questions below) → one-page brief
- [ ] **GGCS `/map-systems`:** split the brief into systems (grid, building, tile solver, pathfinding, waves, towers)
- [ ] **GGCS `/create-architecture`:** folders, assembly definitions, how systems talk to each other
- [ ] **GGCS `/test-setup`:** Unity Test Framework (edit mode + play mode)

### M1: Grid
- [ ] **GGCS `/design-system grid`:** grid size, density, map edge, seeds
- [ ] **GGCS `/prototype`:** a throwaway grid prototype to check the look before committing to it
- [ ] Hex → triangle → quad generation with a deterministic seed
- [ ] Quad relaxation
- [ ] Ground mesh plus debug gizmos
- [ ] Unit tests: generation is deterministic, every polygon is a quad

### M2: Building
- [ ] **GGCS `/design-system building`** and **`/ux-design`:** block types (wall, tower, gate, keep), controls, undo
- [ ] Graph: corners / quads / cells / blocks
- [ ] Click to add or remove a block, with undo/redo
- [ ] Orbit camera

### M3: Castle pieces and the tile solver
- [ ] **GGCS `/design-system tile-solver`** and **`/architecture-decision`:** the piece set, side-matching rules, how costs are chosen
- [ ] **GGCS `/asset-spec`:** the placeholder piece list with side profiles
- [ ] Placeholder piece set made from simple shapes
- [ ] Corner-occupancy lookup, then side matching, then cheapest valid piece
- [ ] Incremental updates spread over frames
- [ ] Tests: every corner configuration has at least one valid piece

### M4: Siege
- [ ] **GGCS `/design-system siege`** with **`/team-combat`:** enemy types, wave pacing, win/lose conditions
- [ ] Pathfinding on the quad graph, treating walls as blocking
- [ ] Enemy types: walker, climber (needs low walls), ram (attacks gates)
- [ ] Wave spawner and Build → Test → Review phases
- [ ] Block health and breaches
- [ ] **GGCS `/vertical-slice`:** first fully playable build → test → siege loop
- [ ] **GGCS `/playtest-report`**

### M5: Defence
- [ ] **GGCS `/design-system defence`:** tower roles, gates, repairs, resources
- [ ] Tower pieces shoot automatically; height gives range
- [ ] Gates that open for you and close against enemies
- [ ] Repair costs and resources
- [ ] **GGCS `/balance-check`:** wave difficulty against what the player can build

### M6: Feel and polish
- [ ] **GGCS `/art-bible`:** an original visual style, palette, piece and enemy look
- [ ] **GGCS `/team-audio`** and **`/team-polish`:** sound, building pops, impacts, a breach camera
- [ ] Save/load castles, wave presets
- [ ] **GGCS `/perf-profile`** and **`/smoke-check`**
- [ ] **GGCS `/gate-check`:** ready to share a build?

## Open questions

- Single map or a campaign of maps?
- Resources: limited stone, or free building with a score?
- Does the player control anything during a siege (archers, repairs), or only watch?
