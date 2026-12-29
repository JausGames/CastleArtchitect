# SiegeLookData.json schema

Read at runtime by `CastleArchitect.Siege.SiegeLookSettings.Parse` (Story 010, Brief MVP feature 10). Keys are snake_case.
Colours are not here: they are the art-bible palette in `CastleVisualStyle.Palette`. Walker height is `2 * walker.body_scale`
in `WaveData.json` (0.081 gives 0.162 units, 0.45 of a one-block wall of 0.36 units; art bible 3.3 asks 0.35 to 0.5).
"Cell edge" sizes are fractions of the cell's shortest edge; "blocks" are one block height (0.36 units).

## walker

| Key | Unit | Meaning |
|---|---|---|
| `lean_degrees` | degrees | Forward lean (art bible: 10 to 15). |
| `spike_height_fraction` | fraction of walker height | Height of the spike helmet. |
| `body_width_ratio` | fraction of walker height | Body width. |
| `spike_base_ratio` | fraction of body width | Helmet base diameter. |
| `waddle_roll_degrees` | degrees | Peak roll while walking (art bible: about 8). |
| `waddle_steps_per_second` | 1 / second | The roll swings to the other side every step. |
| `hit_duration` | seconds | Squash-and-recoil when hit. |
| `hit_squash` | fraction | Peak height lost when hit. |
| `hit_recoil` | world units | Peak backward shove when hit. |
| `fall_duration` | seconds | Time to tip over when defeated. |
| `fallen_clear_delay` | seconds | How long a defeated walker stays after Review begins. 0 clears it as Review begins. |
| `body_length_ratio` | multiple of body width | Story 072: body length along the way it faces; 1 is a round pebble. Zero or missing reads as 1. |
| `raid_cue.size` | world units | Story 074: height of the raid cue, an ember-gold diamond shown above a unit's head the moment it turns aside to raid a building or goes back to its route (walker height 0.18). Required, above 0. Every type uses the walker's cue. |
| `raid_cue.seconds` | seconds | How long the cue shows, then it hides. Required, above 0. |
| `raid_cue.height_above_head` | world units | Gap between the top of the head and the diamond's lower point. Below 0 reads as 0. |
| `raid_cue.spin_degrees_per_second` | degrees / second | The diamond turns about the vertical so it reads from any camera angle. |
| `raid_cue.colour` | `#RRGGBB` | Ember gold `#FFB43C`, unlit so it reads in every phase light; the one colour here outside `CastleVisualStyle.Palette` (the art bible's Ember accent as asked by story 074). |
| `model_height` | world units | Story 076: game height of one walker height in the unit models (`Assets/Art/Units/`, the walker is 1 tall), the same for every type: the sizes between types are in the meshes. 0.18, two walker body scales, is the scale of the approved Blender look gate. Pulled into 0.05 to 1. |
| `model_lean_degrees` | degrees | Story 076: forward lean of every model, in place of `lean_degrees` (the models are upright; the runner's extra lean is modelled). 12, the walker's lean. |

Story 076: a type with a model in `Assets/Data/Siege/UnitModels.asset` draws it, tinted, in place of the pebble and helmet;
`spike_height_fraction`, `body_width_ratio`, `body_length_ratio` and `spike_base_ratio` then go unused. The lean, waddle, hit and fall
apply to the model, with `model_lean_degrees` in place of `lean_degrees`.

## unit_looks

Story 072: a list, one entry per enemy type that does not look like the walker. A type without an entry looks like the walker, in
Siege Indigo. These are placeholders until the models of story 076; they follow art bible 3.3 (one trait per archetype) and tell the
types apart in greyscale by shape and size as well as tint. A type's height is `2 * body_scale` in `WaveData.json`.

| Key | Unit | Meaning |
|---|---|---|
| `type` | unit type | A name in the `units` table of `WaveData.json`. |
| `tint` | `#RRGGBB` | Body colour: a variation of Siege Indigo. Refused when it is not a colour. |
| `lean_degrees`, `spike_height_fraction`, `body_width_ratio`, `body_length_ratio`, `spike_base_ratio` | as in `walker` | Replace the walker's value for this type. `spike_height_fraction` 0 gives no helmet. |
| `shot_tint` | `#RRGGBB` | Story 073, optional: colour of this type's shots (the archer's), the tower shot with its size, speed, glow and trail recoloured. Refused when it is not a colour. |

Story 073 traits: the climber hunches deepest (40 degrees), a long narrow body tipped forward under a short spike, the archer stands upright,
thin, under a tall narrow hood (spike 0.6), so both read apart from the walker and runner at the far camera in grey.

Story 076: with the models every type leans `walker.model_lean_degrees`, since each trait (and the runner's extra lean) is in its mesh. The
keys above stay the placeholders' and draw a type whose model is missing, or every type with the launch argument `--unit-placeholders`.

## shot

| Key | Unit | Meaning |
|---|---|---|
| `trail_time` | seconds | Length of the motion trail. |
| `trail_width_ratio` | multiple of shot diameter | Trail width at the shot; it tapers to nothing. |

## damage

| Key | Unit | Meaning |
|---|---|---|
| `patch_centre`, `patch_depth`, `patch_width` | cell edge | Placement and size of a Kiln Core patch on a face. Since story 050 slice 2, `patch_centre` no longer places wall and house patches (they stand on their faces), only those of other blocks drawn on the axes. |
| `patch_stand_out` | shortest edge | Story 050: how far the front of a patch stands past the face it marks (range 0.02 to 0.03, clears timber beams that stand out 0.02). Wall and house patches stand on their faces by it from story 050 slice 2; outside the range it is pulled back in. |
| `face_search_budget_ms` | milliseconds | Story 050 (AC-9): the most main-thread time a frame the face searches of wall and house marks may take (range 1 to 16; in the game the searches themselves run on worker threads, so this covers gathering what they read and drawing what they find). A mark over it keeps its old drawing and is drawn in a following frame. |
| `chip_patch_height`, `chip_patch_lift` | blocks | Chip patch height and centre height. |
| `crack_patch_height`, `crack_patch_lift` | blocks | Crack patch height and centre height. |
| `scar_size` | cell edge | Breach scar on the ground. |
| `scar_thickness` | blocks | Breach scar thickness. |
| `rim_border` | cell edge | Width of the Test-only `#E8622C` rim around each crack patch. |
| `rim_depth_fraction` | fraction of patch depth | Keep below 1 so the patch stays in front of its rim. |
| `rim_emission_intensity` | HDR multiplier | Rim glow. Kept low so bloom does not wash `#E8622C` toward Ember Gold. |
| `chip_chunk_count`, `crack_chunk_count` | chunks | Kiln Core chunks spilled at the foot of the attacked face. |
| `chunk_size` | cell edge | Spilled chunk size. |
| `chunk_reach` | cell edge | How far spilled chunks reach past the face. |
| `crack_shard_count` | shards | Shards that break the top outline of a crack. |
| `shard_tilt_degrees` | degrees | Outward tilt of a shard. |
| `shard_height` | blocks | Shard height. |
| `shard_width`, `shard_spacing` | cell edge | Shard width and gap. |
| `inner_rubble_chunks` | chunks | Rubble heaped on a breach. |
| `apron_chunks` | chunks | Rubble in the apron on the side the attack came from. |
| `apron_length` | cell edge | Apron reach past the cell edge. |
| `apron_spread_degrees` | degrees | Half-angle of the apron fan. |
| `tower_patch_depth` | shaft apothem | Octagon towers: depth of a patch through its side, half of it outside. |
| `tower_patch_width` | shaft side | Octagon towers: width of a patch. |
| `tower_shard_distance` | cap apothem | Octagon towers: distance of the shards from the axis on a cone or a bare top. On a crown they stand in the ring of crenels. |

## fire

Story 077: a damaged house burns (brief item 35; EPIC decision "Fire": no mechanic, no spreading). Flames stand on the Kiln Core patches of a house
mark at Chip and Crack, on the faces story 050's face finder found for them (no search of their own), and smoke rises over the rubble of a broken
house. Walls, towers, gates and the keep get neither. Both show while the wave runs (Test) and in Lose, and are out in Build and in a won Review (art
bible 4.4: emissives off in Review). Drawn GPU-instanced in three draws (flame, core, smoke), on the grade-exempt layer so they keep their colour in Lose
(art bible 2.5). The group is optional: without it the defaults in `SiegeLookSettings.FireLook` (the values below) apply.

| Key | Unit | Meaning |
|---|---|---|
| `chip_flame_height`, `crack_flame_height` | blocks | Height of the main tongue at Chip (0.1 to 1.5) and at Crack (from the Chip height to 2). |
| `chip_flame_width`, `crack_flame_width` | shortest edge | Width of the main tongue at Chip (0.05 to 0.4) and at Crack (from the Chip width to 0.5). |
| `chip_tongues`, `crack_tongues` | tongues | Tongues of one flame (1 to 3): the main one in the middle of the patch, the others beside it. |
| `side_tongue_scale` | share of main tongue | Size of a side tongue (0.3 to 1). |
| `flame_foot_drop` | share of patch height | How far below the patch centre the flame's foot sits (0 to 0.5), so the dark patch frames the flame's base. |
| `flame_depth_ratio` | share of tongue width | Depth of a tongue through the face (0.3 to 1). Its back stands at the patch front, so no flame is inside the house. |
| `core_scale` | share of tongue | Size of the bright core inside each tongue (0.2 to 0.9). |
| `core_colour` | `#RRGGBB` | Colour of the core's glow. The outer flame uses the torch flame material (story 030). |
| `core_emission_intensity` | HDR multiplier | Core glow. |
| `flicker_hertz` | cycles a second | Height flicker of a tongue, at most 2.19: a second wave runs 1.37 times faster, and it must stay within 3 Hz (art bible 7.2). |
| `flicker_amount` | share of height | How much a tongue's height swings (0 to 0.3). |
| `smoke_puffs` | puffs | Puffs rising over one broken house (0 to 6). |
| `smoke_size` | shortest edge | Size of a puff as it leaves the rubble (0.05 to 0.6). |
| `smoke_grow` | multiple | Size of a puff at the top of its rise (1 to 3). |
| `smoke_rise` | blocks | How high a puff rises before it starts again (0.2 to 4). |
| `smoke_seconds` | seconds | Time a puff takes to rise (at least 0.5). |
| `smoke_colour` | `#RRGGBB` | Smoke colour: a light warm grey, so the puffs read against the walls and the dusk sky; static-free chroma, inside the built-world cap. |

## marks

Tower kill marks (story 012, art bible 4.3 and 6). "Shaft" is the tower column's diameter, measured from the drawn
tower. The notch and crown bands are Ember Gold `#FFB43C` (the shot material); soot is the Recess colour darkened.
Nothing is thinner than 0.05 world units (art bible 3.1), so a very small height is raised to that.

| Key | Unit | Meaning |
|---|---|---|
| `notch_cap` | notches | Notches a tower can show. The kill after this many replaces them with the crown band; later kills add nothing. |
| `notch_height` | blocks | Height of one notch band. |
| `notch_first_lift` | blocks | Height of the first notch's bottom above the ground. Keep above the footing (0.16). |
| `notch_spacing` | blocks | Distance from one notch's bottom to the next. Shrunk when needed so `notch_cap` notches fit under the tower top. |
| `notch_radius_over_shaft` | multiple of shaft radius | How far a notch stands out of the shaft. |
| `crown_height` | blocks | Height of the crown band, whose top is the top of the shaft (under the platform and crenels). |
| `crown_radius_over_shaft` | multiple of shaft radius | How far the crown band stands out of the shaft. Keep below the platform's 1.24. |
| `soot_merlon_count` | crenels | Crenels stained, centred on the one facing the first shot. Odd values stay centred. |
| `soot_ring_radius` | shaft | Distance of a crenel's centre from the tower axis. Matches the crenel ring of an exposed tower top (0.52). |
| `soot_radial_size`, `soot_tangent_size` | shaft | Crenel size outward and along the ring. Matches `DrawTower` (0.23, 0.16). |
| `soot_height` | blocks | Crenel height. Matches `DrawTower` (0.22). |
| `soot_lift` | blocks | Height of the crenel centres above the tower top. Matches `DrawTower` (0.20). |
| `soot_grow` | multiple | Size of the soot over a crenel; above 1 so it covers the stone. |
| `soot_darkness` | 0 to 1 | How far the soot colour is taken from Recess `#49404B` toward black. |

## range

Tower range rings (story 015, art bible 4.3 selection colours). The rim is Chalk `#FFF6E5` with a keyline `#6B5E52`
just inside it; the fill inside a full ring is the keyline colour, so where rings overlap the fills stack and shared
coverage reads darker. Never Ember Gold, which means fire. The radius is not data: it is the ground reach of
`TowerData.json`'s range, `TowerFireSettings.GroundReachFor`, measured from the top of the tower as the siege does.

| Key | Unit | Meaning |
|---|---|---|
| `ring_width` | world units | Width of the Chalk rim. Raised to 0.05 (art bible 3.1) if smaller. |
| `keyline_width` | world units | Width of the dark keyline just inside the rim. |
| `ring_alpha` | 0 to 1 | Opacity of a full ring: a tower's range, or the range a hovered placement would give it. |
| `before_alpha` | 0 to 1 | Opacity of the tower's current ring, drawn beside the ring a placement would give it. |
| `lost_alpha` | 0 to 1 | Opacity of the dashed ring a tower would lose (the placement turns it into a wall or house). |
| `fill_alpha` | 0 to 1 | Opacity of the fill inside each full ring. Overlaps stack. |
| `dash_count` | dashes | Dashes around a lost ring. |
| `dash_fill` | 0 to 1 | Drawn fraction of each dash period. |
| `ground_lift` | world units | Height of the rings above the ground, so they do not flicker against it. |
| `segments` | segments | Segments around a full circle (at least 12). |

## path_preview

Enemy path preview during Build (story 014, art bible 4.3 and 4.4): the route `EnemyPathfinder` returns, drawn on the
ground as a dotted line in Siege Indigo `#2E3A8F` (`ClayUi.Tuning.SiegeIndigo`) at reduced opacity. A breach stamp (a ring
with a wedge pointing the way the route arrives) marks the first block the route has to break: a gate, or the wall the line ends at.

| Key | Unit | Meaning |
|---|---|---|
| `line_width` | world units | Width of the dotted line. Raised to 0.05 (art bible 3.1) if smaller. |
| `dash_length` | world units | Length of one dash along the route. Raised to 0.05 if smaller. |
| `dash_gap` | world units | Gap between dashes. |
| `line_alpha` | 0 to 1 | Opacity of the line. |
| `stamp_radius` | world units | Outer radius of the breach stamp's ring. |
| `stamp_ring_width` | world units | Width of the stamp's ring. |
| `stamp_wedge_size` | fraction of ring inner radius | Length of the wedge inside the ring. |
| `stamp_alpha` | 0 to 1 | Opacity of the stamp. |
| `stamp_segments` | segments | Segments around the stamp's ring (at least 12). |
| `ground_lift` | world units | Height of the line and stamp above the ground, so they do not flicker against it. |
| `climber_line_colour` | `#RRGGBB` | Story 073: the climbers' route, a second dotted line at `line_alpha` that runs over the top of each wall they climb. Drawn only when the next wave has climbers and their route differs from the walkers'. Required; refused when it is not a colour. |

## keep

The growing keep (story 023, art bible 4.3): the keep's own block is drawn by the dual mesh; each added storey (see `keep_storey_blocks` in `WaveData.json`) is a prism of the keep point's own footprint (the dual polygon round it, in the keep's own material) scaled about the point, each smaller than the one below, with a Verdigris cap on the top storey and the pennant above it. The cap is left out where a block or column sits directly on the top storey. Heights are fractions of one block height.

Story 049: with authored walls on and the keep's pieces usable (`KeepPieces.asset`), the keep is drawn instead as a square bevelled keep: a stepped foot, a body of stone courses per storey with a corner turret at each corner, and crenels round the top storey. `step_inset`, `cap_height` and `cap_overhang` then only apply with authored walls off, where the keep is drawn as before. The keys below `pole_margin` size the square keep, in world units unless said otherwise; the bevels and grooves are settings of `tools/asset-pipeline/blender/keep_pieces.py`.

| Key | Unit | Meaning |
|---|---|---|
| `step_inset` | 0 to 0.5 | Each storey's footprint is the one below times (1 - this), the keep block being 1, so the keep steps in with an even ledge. Clamped to 0 to 0.5. |
| `storey_height` | fraction of a block height | Height of one added storey; 1 is one full level, so a 3-storey keep is as tall as a 3-block tower. Clamped to 0.05 to 1 so a storey never reaches into the level above the one it occupies. |
| `cap_height` | blocks | Height of the Verdigris cap on the top storey. |
| `cap_overhang` | fraction | The cap's footprint is the top storey's (the keep block on a one-storey keep) times (1 + this). |
| `pole_margin` | blocks | Height of the pennant pole above the highest of the keep top (cap included), any stack on the keep's point and the tallest tower top. |
| `authored_step_inset` | 0 to 0.3 | Each storey of the square keep is the one below times (1 - this), measured from the keep's point to its sides. Story 049 starting look: 0.08. |
| `size` | multiple of the cell area | Ground of the body: its area is this times the area of the keep point's own cell, as a tower's (1). Clamped to 0.5 to 1.5. |
| `smallest_apothem` | world units | The body's half width never gets smaller than this, on the smallest cells. Clamped to 0.05 to 0.5. |
| `foot_out` | world units | How far the foot's lower, outer ledge stands out from the body. |
| `foot_height` | world units | Height of the foot's lower ledge. |
| `foot_upper_out` | world units | How far the foot's upper, inner ledge stands out from the body; keep it below `foot_out` and above `turret_out`, so their faces do not meet. |
| `foot_upper_height` | world units | Height of the foot's upper ledge; keep it below the course groove at half the level height. |
| `turret_width` | world units | Width of the square turret at each corner of every storey. Clamped to 0.02 to 0.3. |
| `turret_out` | world units | How far a turret stands out past the body's faces. Clamped to 0 to `turret_width`. |
| `turret_rise` | world units | How far the top storey's turrets rise above its crenels. |
| `crenel_width` | world units | Width of a crenel round the top storey, along its side. |
| `crenel_gap` | world units | Gap between two crenels, and between the end crenels and the turrets. A side too short for one crenel gets none. |
| `crenel_depth` | world units | Thickness of a crenel, from the keep's face inward; at least 0.05 (art bible 3.1). |
| `crenel_height` | world units | Height of the crenels over the top storey. |
| `crenel_sink` | world units | How deep a crenel's foot sinks into the top storey, so no gap shows on its bevel: at least the storey's top bevel (0.05, `keep_pieces.py --bevel`). |
| `roof_height` | levels | Height of the square keep's Verdigris roof, from its foot on the top storey inside the crenels to its tip, where the flagpole stands. Clamped to 0.2 to 1.5. |
| `roof_gap` | world units | Gap between the crenels' inner faces and the roof's rim; 0 lets the rim touch the crenels. Clamped to 0 to 0.1. |
| `door_width` | world units | Width of the keep door's opening; narrower on a side too short for it. Clamped to 0.05 to 0.3. |
| `door_height` | world units | Height of the keep door's opening, from the top of the foot's upper ledge; lower when the ground storey has no room for it. Clamped to 0.05 to 0.3. |
| `door_frame` | world units | Width of the stone frame round the keep door, the tower door's frame (story 044). Clamped to 0.02 to 0.1. |
| `door_reach` | world units | How far the door frame stands out of the keep's face; the timber door stands half as far. Clamped to 0.005 to 0.08. |
| `window_width` | world units | Width of the narrow dark window slot in the middle of each side of an upper storey. Clamped to 0.03 to 0.2. |
| `window_height` | world units | Height of a window slot, centred on the storey's course groove. Clamped to 0.05 to 0.3. |
| `window_out` | world units | How far a window slot stands out of the face, so it never flickers against the stone. Clamped to 0.001 to 0.03. |

## decor

Automatic decor (story 030, art bible 1.3, 2.1, 4.4, 6): pennants on tall towers, one banner per gatehouse, torches at gates and along reachable walkways, and clumps of toy trees. It is derived from the castle, never saved. Values outside the limits are pulled back in on load. Heights are in level heights (one block); distances are grid steps.

| Key | Unit | Limits | Meaning |
|---|---|---|---|
| `banner_min_height` | blocks | 2 to 6 | Shortest tower that flies a pennant. |
| `pennant_height` | level heights | 0.3 to 0.9 | Pole height of a tower pennant; keep it below the keep's `pole_margin` so the keep's pennant stays highest. |
| `torch_every_points` | grid steps | 2 to 8 | Minimum spacing of torches along a reachable walkway run. |
| `tree_clearance` | grid steps | 1 to 4 | Distance a tree's cell corners keep from any block, column, stair, gate or gatehouse outside courtyards. |
| `tree_courtyard_clearance` | grid steps | 1 to 3 | The same distance inside a courtyard (ground cut off from the map edge by the castle). |
| `tree_clump_chance` | 0 to 0.5 | 0 to 0.5 | Share of qualifying cells that start a clump of trees. |
| `tree_max_height` | level heights | 0.4 to 1.5 | Tallest tree. |
| `decor_max_draw_calls` | draw calls | 8 to 40 | Draw-call budget for all decor (checked by the story 030 validation). |

## moat

The player-dug moat (story 029, art bible 3.4): a flat, still, glazed sheet of water sunk into the board.

| Key | Unit | Limits | Meaning |
|---|---|---|---|
| `water_depth` | world units | 0.1 to 0.28 | How far the water lies below the ground round it. Deeper than a grid groove (0.05) and above the board's base (the plinth is 0.3 deep); a terrain level is 0.36. A value outside the limits is pulled back in on load. |
| `water_colour` | hex colour | | Colour of the water: a desaturated blue-green (chroma 25 or less). Keep it clearly different from Verdigris `#5F9488` (the keep's cap) and from Siege Indigo. A value that is not a colour stops the load with an error. |
