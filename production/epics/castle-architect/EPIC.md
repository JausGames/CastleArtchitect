# Epic: castle-architect

> **Brief**: `design/game-brief.md`
> **Tier**: minimal (no GDD, ADRs or control manifest)

## Goal

Paint a castle onto an organic, irregular grid, watch it assemble itself into walls, towers and gates, then press *Test* and see whether it survives the siege.

## Scope

The MVP items of the brief, in its build order (stories 001–013), then the brief's building-tool expansion, items 12–28 (stories 014–030, added 2026-12-02), then the dual-grid sandbox (031) and the main-game migration to it (stories 032–039, added 2026-12-03). Out of scope is whatever the brief's "Out of scope" list names.

## Stories

| # | Story | Type | Status | ADR |
|---|-------|------|--------|-----|
| 001 | Irregular quad grid | Logic | Ready | N/A |
| 002 | Block placement, undo/redo, orbit camera | Integration | Ready | N/A |
| 003 | Tile solver and placeholder pieces | Logic | Ready | N/A |
| 003a | Mouse controls rework | Integration | Ready | N/A |
| 003b | Vertical stacking and multi-height pieces | Integration | Ready | N/A |
| 003c | Context-driven building shapes | Integration | Complete | N/A |
| 004 | Enemy pathfinding on the quad graph | Logic | Complete | N/A |
| 005 | Build/Test/Review phases and wave spawner | Integration | Complete | N/A |
| 006 | Health, breaches, win/lose | Logic | Complete | N/A |
| 007 | Auto-firing towers | Visual/Feel | Complete | N/A |
| 008 | Art pass — built-world palette and materials | Visual/Feel | Complete | N/A |
| 009 | Art pass — per-state lighting and grading (Build, Test, Review, Menu) | Visual/Feel | Complete | N/A |
| 009a | Art pass — Win and Lose lighting and grading | Visual/Feel | Complete | N/A |
| 010 | Art pass — siege visuals | Visual/Feel | Complete | N/A |
| 011 | Art pass — clay-tile UI/HUD | UI | Complete | N/A |
| 012 | Tower marks — kill notches and crown soot | Visual/Feel | Complete | N/A |
| 013 | Overhangs and automatic support columns | Integration | Complete | N/A |
| 014 | Enemy path preview during Build | Integration | Complete | N/A |
| 015 | Tower range rings on hover | UI | Complete | N/A |
| 016 | Reasons shown for a refused placement | UI | Complete | N/A |
| 017 | Gatehouses: a gate between two towers | Integration | Complete | N/A |
| 018 | Flanking towers cover the wall | Logic | Complete | N/A |
| 019 | Battered bases: tall walls need a wider footing | Logic | Complete | N/A |
| 020 | Wall-walk access: stairs and tower doors | Integration | Complete | N/A |
| 021 | Wall-top defences: arrow slits, hoardings, machicolations | Visual/Feel | Superseded (re-plan) | N/A |
| 022 | House and roof variety | Visual/Feel | Complete | N/A |
| 023 | A keep that grows with the castle | Integration | Ready (retarget) | N/A |
| 024 | Painting tools: line, box, fill, mirror, eyedropper, copy/paste | Integration | Superseded by story 038 | N/A |
| 025 | Cutaway view by level | UI | Complete | N/A |
| 026 | Castle stats panel | UI | Complete | N/A |
| 027 | Save/load and blueprints | Integration | Superseded by story 035 | N/A |
| 028 | Terrain: elevation and rocks | Integration | Complete | N/A |
| 029 | Moat and drawbridge | Integration | Complete | N/A |
| 030 | Automatic decor: banners, torches, trees | Visual/Feel | Complete | N/A |
| 031 | Dual-grid vertex placement (sandbox) | Integration | Complete | N/A |
| 032 | Vertex castle model | Logic | Complete | N/A |
| 033 | Shape classification on grid points | Logic | Complete | N/A |
| 034 | Main build scene uses the dual grid | Integration | Complete | N/A |
| 035 | Save format for vertex castles | Integration | Complete | N/A |
| 036 | Enemy pathfinding on the point graph | Logic | Complete | N/A |
| 037 | Siege on grid points | Integration | Complete | N/A |
| 038 | Painting tools on grid points | Integration | Complete | N/A |
| 039 | Remove the cell model and re-plan cell-based stories | Config/Data | Complete | N/A |
| 040 | Overhangs and support columns on grid points | Integration | Complete | N/A |
| 041 | Authored meshes per dual-grid case (first slice: wall modules) | Visual/Feel | Complete | N/A |
| 042 | Bevelled wall proof (Blender-made wall modules) | Visual/Feel | Complete | N/A |
| 043 | Bevelled walls at every height: stacks, overhangs, piers | Visual/Feel | Complete | N/A |
| 044 | Bevelled wall details: crenels, stairs, tower doors, battered bases | Visual/Feel | Complete | N/A |
| 045 | Bevelled towers with crowns and cones | Visual/Feel | Complete | N/A |
| 046 | Bevelled gatehouse and gates | Visual/Feel | Complete | N/A |
| 047 | Bevelled houses | Visual/Feel | Complete | N/A |
| 048 | House styles: plaster, stone base, timber framing | Visual/Feel | Complete | N/A |
| 049 | Bevelled keep | Visual/Feel | Complete | N/A |
| 050 | Damage marks on the face | Visual/Feel | Complete | N/A |


## Later upgrades

Ideas the owner wants to keep, not planned as stories yet.

- **Overhanging house storeys** (2026-12-17, from story 048): timber-framed storeys step out about 0.04 units over the storey below, on beam ends. Needs roofs, corners and the joins beside walls and towers adjusted.
- **A keep of several grid points** (2026-12-17, from story 049): a truly large keep. Changes placement, enemy paths, growth and saves, so it needs a rules story first.

## Re-plan decisions (story 039, 2026-12-05)

Decided by the owner: every row of story 039 Part B accepted as written. Each decision is recorded in the affected story file under 'Re-plan decision'. New stories: 040 (overhangs and columns on points, replaces 013's cell logic) and 041 (authored meshes per dual case).
