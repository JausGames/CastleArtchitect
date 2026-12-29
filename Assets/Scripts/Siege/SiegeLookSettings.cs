using System;
using UnityEngine;

namespace CastleArchitect.Siege
{
    /// <summary>
    /// Tuning for the siege art pass (story 010, art bible 3.3, 4.3, 5, 6), parsed from
    /// <c>Assets/Data/Siege/SiegeLookData.json</c> at runtime (schema in <c>SiegeLookData.md</c>). Colours are not here:
    /// they are the art-bible palette in <c>CastleVisualStyle.Palette</c>. The groups use the JSON snake_case names as
    /// public field names because <see cref="JsonUtility"/> binds by exact name; treat them as read-only.
    /// </summary>
    public sealed class SiegeLookSettings
    {
        /// <summary>Walker body, motion and fall (art bible 3.3 and 5).</summary>
        [Serializable]
        public sealed class WalkerLook
        {
            /// <summary>Forward lean of the body in degrees (art bible: 10 to 15).</summary>
            public float lean_degrees;
            /// <summary>Height of the spike helmet as a fraction of the walker's total height.</summary>
            public float spike_height_fraction;
            /// <summary>Body width as a fraction of the walker's total height.</summary>
            public float body_width_ratio;
            /// <summary>Length of the body (along the way it faces) as a multiple of its width; 1 is a round pebble, a ram carries its log at about 2 (art bible 3.3). Zero or less reads as 1.</summary>
            public float body_length_ratio;
            /// <summary>Helmet base diameter as a fraction of the body width.</summary>
            public float spike_base_ratio;
            /// <summary>Peak roll of the waddle in degrees (art bible: about 8).</summary>
            public float waddle_roll_degrees;
            /// <summary>Waddle steps per second; the roll swings to the other side every step.</summary>
            public float waddle_steps_per_second;
            /// <summary>Seconds of the squash-and-recoil when hit.</summary>
            public float hit_duration;
            /// <summary>Peak squash when hit, as a fraction of height lost.</summary>
            public float hit_squash;
            /// <summary>Peak backward recoil when hit, in world units.</summary>
            public float hit_recoil;
            /// <summary>Seconds a defeated walker takes to tip over.</summary>
            public float fall_duration;
            /// <summary>Seconds a defeated walker stays down after Review begins; zero clears it as Review begins.</summary>
            public float fallen_clear_delay;
            /// <summary>Story 074: the mark shown above the unit's head the moment it changes course (a raid begins or ends). Required.</summary>
            public RaidCueLook raid_cue;
            /// <summary>
            /// Story 076: game height of one walker height in the unit models, the same for every type (the sizes between types are in
            /// the meshes). Two walker body scales, the scale of the approved Blender look gate.
            /// </summary>
            public float model_height;
            /// <summary>
            /// Story 076: forward lean of a model in degrees, used in place of <see cref="lean_degrees"/> when the type has a model. The
            /// same for every type: the models are upright and each trait (the runner's extra lean too) is in its mesh; the per-type
            /// <see cref="lean_degrees"/> stays the placeholder's.
            /// </summary>
            public float model_lean_degrees;
            /// <summary>Story 076: this type's model, or null to draw the placeholder pebble and helmet. Set by <see cref="AttachModels"/>.</summary>
            [NonSerialized] public Mesh Model;
        }

        /// <summary>
        /// Story 074: the raid cue, a small ember-gold diamond above a unit's head for a moment when it turns aside to raid a building or
        /// goes back to its route. Unlit, so it reads in every phase light. Sizes are world units.
        /// </summary>
        [Serializable]
        public sealed class RaidCueLook
        {
            /// <summary>Height of the diamond, point to point, in world units.</summary>
            public float size;
            /// <summary>Seconds the mark shows; then it hides.</summary>
            public float seconds;
            /// <summary>Gap between the top of the unit's head and the diamond's lower point, in world units.</summary>
            public float height_above_head;
            /// <summary>Turn of the diamond about the vertical, in degrees a second, so it reads from any camera angle.</summary>
            public float spin_degrees_per_second;
            /// <summary>Colour as <c>#RRGGBB</c> (ember gold, <c>#FFB43C</c>).</summary>
            public string colour;
            /// <summary>Parsed <see cref="colour"/>.</summary>
            [NonSerialized] public Color Colour;
        }

        /// <summary>Tower shot look (art bible 4.3).</summary>
        [Serializable]
        public sealed class ShotLook
        {
            /// <summary>Seconds the motion trail lasts behind a shot.</summary>
            public float trail_time;
            /// <summary>Trail width at the shot as a multiple of the shot diameter.</summary>
            public float trail_width_ratio;
        }

        /// <summary>Damage marks and rubble aprons (art bible 1.2, 3.2, 4.3, 6). Sizes are fractions of the cell's shortest edge or of one block height.</summary>
        [Serializable]
        public sealed class DamageLook
        {
            /// <summary>Distance of a patch from the cell centre, outward along its face, in shortest edges. The face of every drawn block stands at about half an edge on a regular board (plaster 0.50, stone and wall 0.45 to 0.50, timber 0.52), so 0.42 puts the patch front about 0.53 out and its back about 0.31 in: it just shows, near-flush (story 048 AC-5: at 0.21 the patches sat inside the wall; at 0.5 they stood about 0.11 proud and read as red bars). Since story 050 slice 2 wall and house patches stand on the faces the face finder finds (see patch_stand_out); this distance still places the patches of the other blocks that use the axis placement.</summary>
            public float patch_centre;
            /// <summary>How far the front of a patch stands past the face it marks, in shortest edges (story 050; range 0.02 to 0.03, so it clears timber beams that stand out 0.02). A crack rim front stands at half of it. Wall and house patches stand on their faces by it from story 050 slice 2; a value outside the range is pulled back in.</summary>
            public float patch_stand_out;
            /// <summary>Depth of a patch through the face.</summary>
            public float patch_depth;
            /// <summary>Story 050 (AC-9): the most time, in milliseconds a frame, the face searches of wall and house marks may take (range 1 to 16). A mark whose search would go over it keeps its old drawing and is drawn in a following frame, oldest first; at least one waiting mark is drawn each frame.</summary>
            public float face_search_budget_ms;
            /// <summary>Width of a patch along the face.</summary>
            public float patch_width;
            /// <summary>Height of a chip patch, in blocks.</summary>
            public float chip_patch_height;
            /// <summary>Height of a chip patch's centre, in blocks.</summary>
            public float chip_patch_lift;
            /// <summary>Height of a crack patch, in blocks.</summary>
            public float crack_patch_height;
            /// <summary>Height of a crack patch's centre, in blocks.</summary>
            public float crack_patch_lift;
            /// <summary>Size of the breach scar on the ground.</summary>
            public float scar_size;
            /// <summary>Thickness of the breach scar, in blocks.</summary>
            public float scar_thickness;
            /// <summary>Width of the Test-only crack rim around each crack patch.</summary>
            public float rim_border;
            /// <summary>Depth of the rim through the face as a fraction of the patch depth; below 1 keeps the patch in front of it.</summary>
            public float rim_depth_fraction;
            /// <summary>HDR multiplier of the rim's emission.</summary>
            public float rim_emission_intensity;
            /// <summary>Kiln Core chunks spilled at the foot of the attacked face by a chip.</summary>
            public int chip_chunk_count;
            /// <summary>Kiln Core chunks spilled at the foot of the attacked face by a crack.</summary>
            public int crack_chunk_count;
            /// <summary>Size of a spilled chunk.</summary>
            public float chunk_size;
            /// <summary>How far spilled chunks reach beyond the face.</summary>
            public float chunk_reach;
            /// <summary>Kiln Core shards that break the top outline of a crack.</summary>
            public int crack_shard_count;
            /// <summary>Outward tilt of a shard in degrees.</summary>
            public float shard_tilt_degrees;
            /// <summary>Height of a shard, in blocks.</summary>
            public float shard_height;
            /// <summary>Width of a shard.</summary>
            public float shard_width;
            /// <summary>Gap between neighbouring shards.</summary>
            public float shard_spacing;
            /// <summary>Rubble chunks heaped around a breach.</summary>
            public int inner_rubble_chunks;
            /// <summary>Rubble chunks in the apron spilled on the side the attack came from.</summary>
            public int apron_chunks;
            /// <summary>How far the apron reaches beyond the cell's edge.</summary>
            public float apron_length;
            /// <summary>Half-angle of the apron's fan, in degrees.</summary>
            public float apron_spread_degrees;
            /// <summary>Depth of a patch through a side of an octagon tower, half of it outside, as a share of the shaft's apothem (story 045).</summary>
            public float tower_patch_depth;
            /// <summary>Width of a patch on an octagon tower, as a share of its side (story 045).</summary>
            public float tower_patch_width;
            /// <summary>Distance of the shards from the axis on a cone or a bare top, as a share of its apothem (story 045).</summary>
            public float tower_shard_distance;
        }

        /// <summary>
        /// Story 077: a damaged house burns (brief item 35, EPIC "Fire": no mechanic). Flames stand on the house's Kiln Core patches, small at Chip and
        /// larger at Crack, and smoke rises over a broken house's rubble. They show while the wave runs and in Lose. Heights are in blocks, widths in
        /// shortest edges. A file without this group gets the defaults below, which are the shipped values.
        /// </summary>
        [Serializable]
        public sealed class FireLook
        {
            /// <summary>Height of a Chip flame's main tongue, in blocks.</summary>
            public float chip_flame_height = 0.7f;
            /// <summary>Height of a Crack flame's main tongue, in blocks.</summary>
            public float crack_flame_height = 1f;
            /// <summary>Width of a Chip flame's main tongue, in shortest edges.</summary>
            public float chip_flame_width = 0.13f;
            /// <summary>Width of a Crack flame's main tongue, in shortest edges.</summary>
            public float crack_flame_width = 0.17f;
            /// <summary>Tongues of one Chip flame (1 to 3): the main one in the middle, the others beside it.</summary>
            public int chip_tongues = 1;
            /// <summary>Tongues of one Crack flame (1 to 3).</summary>
            public int crack_tongues = 3;
            /// <summary>Size of a side tongue as a share of the main one (0.3 to 1).</summary>
            public float side_tongue_scale = 0.65f;
            /// <summary>How far below the patch centre a flame's foot sits, as a share of the patch height (0 to 0.5), so the dark patch frames the flame's base.</summary>
            public float flame_foot_drop = 0.25f;
            /// <summary>Depth of a tongue through the face as a share of its width (0.3 to 1); its back stands at the patch front, so the flame is never inside the house.</summary>
            public float flame_depth_ratio = 0.6f;
            /// <summary>Size of the bright core of a tongue as a share of the tongue (0.2 to 0.9).</summary>
            public float core_scale = 0.55f;
            /// <summary>Colour of the bright core, <c>#RRGGBB</c>. The outer flame is the torch flame's material (story 030).</summary>
            public string core_colour = "#FFD98A";
            /// <summary>HDR multiplier of the core's glow.</summary>
            public float core_emission_intensity = 1.2f;
            /// <summary>Speed of the flicker's second, faster wave, as a multiple of <see cref="flicker_hertz"/>; it keeps the tongues from beating together.</summary>
            public const float SecondWaveRatio = 1.37f;
            /// <summary>Highest <see cref="flicker_hertz"/> the loader allows: the second wave then runs at 3 Hz (art bible 7.2: nothing flashes faster than 3 Hz).</summary>
            public const float MaxFlickerHertz = 3f / SecondWaveRatio;
            /// <summary>Flicker of a tongue's height, cycles a second; at most <see cref="MaxFlickerHertz"/> (about 2.19), so its faster wave stays within 3 Hz.</summary>
            public float flicker_hertz = 2.1f;
            /// <summary>How much a tongue's height swings in a flicker, as a share of its height (0 to 0.3).</summary>
            public float flicker_amount = 0.14f;
            /// <summary>Smoke puffs over one broken house (0 to 6).</summary>
            public int smoke_puffs = 4;
            /// <summary>Size of a puff as it leaves the rubble, in shortest edges.</summary>
            public float smoke_size = 0.3f;
            /// <summary>How much a puff has grown at the top of its rise (1 to 3).</summary>
            public float smoke_grow = 2f;
            /// <summary>How high a puff rises above the rubble before it starts again, in blocks.</summary>
            public float smoke_rise = 3f;
            /// <summary>Seconds a puff takes to rise (at least 0.5).</summary>
            public float smoke_seconds = 4f;
            /// <summary>Colour of the smoke, <c>#RRGGBB</c>: a light warm grey, so the puffs read against the walls and the dusk sky.</summary>
            public string smoke_colour = "#8C847D";
            /// <summary>Parsed <see cref="core_colour"/>.</summary>
            [NonSerialized] public Color CoreColour;
            /// <summary>Parsed <see cref="smoke_colour"/>.</summary>
            [NonSerialized] public Color SmokeColour;
        }

        /// <summary>Tower kill notches, crown band and crenel soot (story 012, art bible 4.3 and 6). Heights are in blocks; "shaft" is the tower column's diameter.</summary>
        [Serializable]
        public sealed class MarkLook
        {
            /// <summary>Notches a tower can show before the crown band replaces them.</summary>
            public int notch_cap;
            /// <summary>Height of one notch band, in blocks.</summary>
            public float notch_height;
            /// <summary>Height of the first notch's bottom above the ground, in blocks.</summary>
            public float notch_first_lift;
            /// <summary>Distance from one notch's bottom to the next, in blocks.</summary>
            public float notch_spacing;
            /// <summary>Notch radius as a multiple of the shaft radius.</summary>
            public float notch_radius_over_shaft;
            /// <summary>Height of the crown band, in blocks.</summary>
            public float crown_height;
            /// <summary>Crown band radius as a multiple of the shaft radius.</summary>
            public float crown_radius_over_shaft;
            /// <summary>Crenels stained, centred on the one facing the first shot.</summary>
            public int soot_merlon_count;
            /// <summary>Distance of a crenel's centre from the tower axis, in shaft diameters.</summary>
            public float soot_ring_radius;
            /// <summary>Crenel size outward, in shaft diameters.</summary>
            public float soot_radial_size;
            /// <summary>Crenel size along the ring, in shaft diameters.</summary>
            public float soot_tangent_size;
            /// <summary>Crenel height, in blocks.</summary>
            public float soot_height;
            /// <summary>Height of the crenel centres above the tower top, in blocks.</summary>
            public float soot_lift;
            /// <summary>Size of the soot over a crenel, as a multiple.</summary>
            public float soot_grow;
            /// <summary>How far the soot on a cone's eave reaches in from its edge, in blocks (story 045).</summary>
            public float soot_eave_depth;
            /// <summary>How far the soot colour is taken from Recess toward black (0 to 1).</summary>
            public float soot_darkness;
        }

        /// <summary>
        /// Tower range rings (story 015, art bible 4.3 selection colours): a Chalk rim with a dark inner keyline on the
        /// ground, over a faint fill that darkens where rings overlap. Widths are world units; alphas are 0 to 1.
        /// </summary>
        [Serializable]
        public sealed class RangeLook
        {
            /// <summary>Width of the Chalk rim, in world units (at least 0.05, art bible 3.1).</summary>
            public float ring_width;
            /// <summary>Width of the dark inner keyline just inside the rim, in world units.</summary>
            public float keyline_width;
            /// <summary>Opacity of a full ring (rim and keyline).</summary>
            public float ring_alpha;
            /// <summary>Opacity of the ring a tower has now, drawn faded beside the ring a placement would give it.</summary>
            public float before_alpha;
            /// <summary>Opacity of the dashed ring a tower would lose (it would become a wall or house).</summary>
            public float lost_alpha;
            /// <summary>Opacity of the fill inside each ring; overlapping fills stack, so shared coverage reads darker.</summary>
            public float fill_alpha;
            /// <summary>Number of dashes around a lost ring.</summary>
            public int dash_count;
            /// <summary>Fraction of each dash period that is drawn (the rest is the gap).</summary>
            public float dash_fill;
            /// <summary>Height of the rings above the ground, in world units, so they do not flicker against it.</summary>
            public float ground_lift;
            /// <summary>Segments around a full circle.</summary>
            public int segments;
        }

        /// <summary>
        /// Enemy path preview (story 014, art bible 4.3 and 4.4): a thin dotted Siege Indigo line on the ground at reduced
        /// opacity, with a breach stamp where the route has to break something. Sizes are world units; alphas are 0 to 1.
        /// </summary>
        [Serializable]
        public sealed class PathPreviewLook
        {
            /// <summary>Width of the dotted line, in world units (at least 0.05, art bible 3.1).</summary>
            public float line_width;
            /// <summary>Length of one dash along the route.</summary>
            public float dash_length;
            /// <summary>Gap between two dashes along the route.</summary>
            public float dash_gap;
            /// <summary>Opacity of the line.</summary>
            public float line_alpha;
            /// <summary>Outer radius of the breach stamp's ring.</summary>
            public float stamp_radius;
            /// <summary>Width of the breach stamp's ring.</summary>
            public float stamp_ring_width;
            /// <summary>Length of the stamp's inner wedge (the downward-wedge threat backup of art bible 4.3), as a fraction of the ring's inner radius.</summary>
            public float stamp_wedge_size;
            /// <summary>Opacity of the breach stamp.</summary>
            public float stamp_alpha;
            /// <summary>Segments around the stamp's ring.</summary>
            public int stamp_segments;
            /// <summary>Height of the line and stamp above the ground, in world units, so they do not flicker against it.</summary>
            public float ground_lift;
            /// <summary>
            /// Story 073 AC-2: colour (<c>#RRGGBB</c>) of the second dotted line, the climbers' route over the walls, drawn at
            /// <see cref="line_alpha"/> when the next wave has climbers and their route differs from the walkers'.
            /// </summary>
            public string climber_line_colour;
            /// <summary>Parsed <see cref="climber_line_colour"/>.</summary>
            [NonSerialized] public Color ClimberLineColour;
        }

        /// <summary>
        /// The growing keep's stepped silhouette (story 023, art bible 4.3). Widths are fractions of the keep point's shortest grid
        /// edge; heights are fractions of one block height.
        /// </summary>
        [Serializable]
        public sealed class KeepLook
        {
            /// <summary>How much smaller each storey's footprint is than the one below, scaled about the keep point: each is the one below times (1 - this), the keep block being 1. 0 to 0.5.</summary>
            public float step_inset;
            /// <summary>Height of one added storey as a fraction of a block height, 1 being one full level. Clamped to 0.05 to 1 so a storey stays inside its level.</summary>
            public float storey_height;
            /// <summary>Height of the Verdigris cap slab on the top storey, in blocks.</summary>
            public float cap_height;
            /// <summary>How far the cap's footprint exceeds the top storey's (the keep block on a one-storey keep), as a fraction of that scale.</summary>
            public float cap_overhang;
            /// <summary>Height of the pennant pole above the highest of the keep top and the tallest tower top, in blocks.</summary>
            public float pole_margin;
            /// <summary>Story 049, authored keep: how much narrower each storey is than the one below (its half width times (1 - this)). 0 to 0.3.</summary>
            public float authored_step_inset;
            /// <summary>Story 049: ground area of the keep's body, as a multiple of the area of the keep point's own grid cell (1: as much as a tower). 0.5 to 1.5.</summary>
            public float size;
            /// <summary>Story 049: the body's half width on the smallest cells, in world units; it never gets narrower.</summary>
            public float smallest_apothem;
            /// <summary>Story 049: how far the foot's lower, outer ledge stands out from the body, in world units.</summary>
            public float foot_out;
            /// <summary>Story 049: height of the foot's lower ledge, in world units.</summary>
            public float foot_height;
            /// <summary>Story 049: how far the foot's upper, inner ledge stands out from the body, in world units.</summary>
            public float foot_upper_out;
            /// <summary>Story 049: height of the foot's upper ledge, in world units.</summary>
            public float foot_upper_height;
            /// <summary>Story 049: width of a corner turret, in world units.</summary>
            public float turret_width;
            /// <summary>Story 049: how far a corner turret stands out past the body's faces, in world units.</summary>
            public float turret_out;
            /// <summary>Story 049: how far the corner turrets of the top storey rise above its crenels, in world units.</summary>
            public float turret_rise;
            /// <summary>Story 049: width of a crenel round the top storey, along its side, in world units.</summary>
            public float crenel_width;
            /// <summary>Story 049: gap between two crenels, and between a crenel and a turret, in world units.</summary>
            public float crenel_gap;
            /// <summary>Story 049: thickness of a crenel, from the keep's face inward, in world units (at least 0.05, art bible 3.1).</summary>
            public float crenel_depth;
            /// <summary>Story 049: height of the crenels over the top storey, in world units.</summary>
            public float crenel_height;
            /// <summary>Story 049: how deep a crenel's foot sinks into the top storey, in world units.</summary>
            public float crenel_sink;
            /// <summary>Story 049: height of the roof from its foot on the top storey to its tip, in level heights (the starting look: about 0.8).</summary>
            public float roof_height;
            /// <summary>Story 049: gap between the crenels' inner faces and the roof's rim, in world units.</summary>
            public float roof_gap;
            /// <summary>Story 049: width of the keep door's opening, in world units.</summary>
            public float door_width;
            /// <summary>Story 049: height of the keep door's opening, in world units.</summary>
            public float door_height;
            /// <summary>Story 049: width of the stone frame round the keep door, in world units (at least 0.05, art bible 3.1).</summary>
            public float door_frame;
            /// <summary>Story 049: how far the keep door's frame stands out of the face, in world units; the door half as far.</summary>
            public float door_reach;
            /// <summary>Story 049: width of a window slot of the keep's upper storeys, in world units.</summary>
            public float window_width;
            /// <summary>Story 049: height of a window slot of the keep's upper storeys, in world units.</summary>
            public float window_height;
            /// <summary>Story 049: how far a window slot stands out of the face, in world units.</summary>
            public float window_out;
        }

        /// <summary>
        /// Automatic decor (story 030, art bible 1.3, 2.1, 4.4, 6): tower pennants, gatehouse banners, torches and toy trees.
        /// Heights are in level heights (one block); distances are grid steps. Clamped to the limits in <c>SiegeLookData.md</c>.
        /// </summary>
        [Serializable]
        public sealed class DecorLook
        {
            /// <summary>Shortest tower, in blocks, that flies a pennant.</summary>
            public int banner_min_height;
            /// <summary>Height of a tower pennant's pole, in level heights; stays below the keep's <c>pole_margin</c>.</summary>
            public float pennant_height;
            /// <summary>Minimum spacing of torches along a walkway run, in grid steps.</summary>
            public int torch_every_points;
            /// <summary>Grid steps a tree's cell corners keep from the castle outside courtyards.</summary>
            public int tree_clearance;
            /// <summary>Grid steps a tree's cell corners keep from the castle inside courtyards.</summary>
            public int tree_courtyard_clearance;
            /// <summary>Share of qualifying cells that start a clump of trees.</summary>
            public float tree_clump_chance;
            /// <summary>Tallest tree, in level heights.</summary>
            public float tree_max_height;
            /// <summary>Draw-call budget for all decor (AC-10).</summary>
            public int decor_max_draw_calls;
        }

        /// <summary>The moat's water (story 029, art bible 3.4).</summary>
        [Serializable]
        public sealed class MoatLook
        {
            /// <summary>How far the water lies below the ground round it, in world units.</summary>
            public float water_depth;
            /// <summary>Colour of the water, as <c>#RRGGBB</c>.</summary>
            public string water_colour;
            /// <summary><see cref="water_colour"/> as a colour.</summary>
            public Color WaterColour { get; internal set; }
        }

        /// <summary>
        /// The look of one enemy type beyond the basic walker (story 072, art bible 3.3: one trait per archetype): a tint and the
        /// walker keys of the same names, replacing the walker's for that type. A placeholder until the models of story 076.
        /// </summary>
        [Serializable]
        public sealed class UnitLook
        {
            /// <summary>The unit type this is the look of: a name in <c>WaveData.json</c>'s units table.</summary>
            public string type;
            /// <summary>Body colour as <c>#RRGGBB</c>; a variation of Siege Indigo.</summary>
            public string tint;
            /// <summary>As <see cref="WalkerLook.lean_degrees"/>.</summary>
            public float lean_degrees;
            /// <summary>As <see cref="WalkerLook.spike_height_fraction"/>; 0 gives no helmet.</summary>
            public float spike_height_fraction;
            /// <summary>As <see cref="WalkerLook.body_width_ratio"/>.</summary>
            public float body_width_ratio;
            /// <summary>As <see cref="WalkerLook.body_length_ratio"/>.</summary>
            public float body_length_ratio;
            /// <summary>As <see cref="WalkerLook.spike_base_ratio"/>.</summary>
            public float spike_base_ratio;
            /// <summary>Story 073: colour (<c>#RRGGBB</c>) of this type's shots, the tower shot recoloured; optional, for a ranged type.</summary>
            public string shot_tint;
        }

        [Serializable] private sealed class FileDto { public MoatLook moat; public DecorLook decor; public WalkerLook walker; public ShotLook shot; public DamageLook damage; public FireLook fire; public MarkLook marks; public RangeLook range; public PathPreviewLook path_preview; public KeepLook keep; public UnitLook[] unit_looks; }

        /// <summary>The moat's water (story 029).</summary>
        public MoatLook Moat { get; }

        /// <summary>Automatic decor settings (story 030).</summary>
        public DecorLook Decor { get; }

        /// <summary>The growing keep's silhouette settings (story 023).</summary>
        public KeepLook Keep { get; }

        /// <summary>Walker look settings.</summary>
        public WalkerLook Walker { get; }

        /// <summary>Tower shot look settings.</summary>
        public ShotLook Shot { get; }

        /// <summary>Damage and rubble look settings.</summary>
        public DamageLook Damage { get; }

        /// <summary>Story 077: flames on damaged houses and smoke over broken ones.</summary>
        public FireLook Fire { get; }

        /// <summary>Tower kill-mark look settings.</summary>
        public MarkLook Marks { get; }

        /// <summary>Tower range ring look settings (story 015).</summary>
        public RangeLook Range { get; }

        /// <summary>Enemy path preview look settings (story 014).</summary>
        public PathPreviewLook PathPreview { get; }

        private readonly System.Collections.Generic.Dictionary<string, (WalkerLook Look, Color Tint)> _unitLooks =
            new System.Collections.Generic.Dictionary<string, (WalkerLook, Color)>();

        /// <summary>
        /// The walker look of enemy type <paramref name="type"/> (story 072): the walker's with the type's shape keys from
        /// <c>unit_looks</c> applied, or the walker's own for a type without an entry.
        /// </summary>
        public WalkerLook WalkerLookOf(string type) => _unitLooks.TryGetValue(type, out var entry) ? entry.Look : Walker;

        /// <summary>The body tint of enemy type <paramref name="type"/> from <c>unit_looks</c>; false for a type without an entry (it keeps the walker's colour).</summary>
        public bool TryGetTint(string type, out Color tint)
        {
            bool found = _unitLooks.TryGetValue(type, out var entry);
            tint = found ? entry.Tint : default;
            return found;
        }

        private readonly System.Collections.Generic.Dictionary<string, Color> _shotTints = new System.Collections.Generic.Dictionary<string, Color>();

        /// <summary>The shot colour of enemy type <paramref name="type"/> (<c>unit_looks</c> <c>shot_tint</c>, story 073); false when it has none.</summary>
        public bool TryGetShotTint(string type, out Color tint) => _shotTints.TryGetValue(type, out tint);

        /// <summary>
        /// Story 076: give the walker and every type of <c>unit_looks</c> its model from <paramref name="models"/>; a type without one,
        /// or a null set, keeps the placeholder look.
        /// </summary>
        public void AttachModels(UnitModelSet models)
        {
            if (models == null) return;
            Walker.Model = models.MeshOf("walker");
            foreach (var entry in _unitLooks) entry.Value.Look.Model = models.MeshOf(entry.Key);
        }

        private SiegeLookSettings(FileDto file)
        {
            PathPreview = file.path_preview;
            Decor = file.decor;
            Moat = file.moat;
            Keep = file.keep;
            Walker = file.walker;
            Shot = file.shot;
            Damage = file.damage;
            Fire = file.fire;
            Marks = file.marks;
            Range = file.range;
            foreach (UnitLook unit in file.unit_looks ?? new UnitLook[0])
            {
                WalkerLook look = JsonUtility.FromJson<WalkerLook>(JsonUtility.ToJson(file.walker));
                look.lean_degrees = unit.lean_degrees;
                look.spike_height_fraction = unit.spike_height_fraction;
                look.body_width_ratio = unit.body_width_ratio;
                look.body_length_ratio = unit.body_length_ratio;
                look.spike_base_ratio = unit.spike_base_ratio;
                look.raid_cue = file.walker.raid_cue; // story 074: one cue for every type (its parsed colour is not serialized, so not copied)
                ColorUtility.TryParseHtmlString(unit.tint, out Color tint);
                _unitLooks[unit.type] = (look, tint);
                if (!string.IsNullOrEmpty(unit.shot_tint) && ColorUtility.TryParseHtmlString(unit.shot_tint, out Color shot)) _shotTints[unit.type] = shot;
            }
        }

        /// <summary>Parse the JSON text of the siege look data file.</summary>
        public static SiegeLookSettings Parse(string json)
        {
            FileDto file = string.IsNullOrEmpty(json) ? null : JsonUtility.FromJson<FileDto>(json);
            if (file == null || file.walker == null || file.shot == null || file.damage == null || file.marks == null || file.range == null || file.path_preview == null || file.keep == null || file.decor == null || file.moat == null)
                throw new System.FormatException("SiegeLookData.json is empty or is missing the walker, shot, damage, marks, range, path_preview, keep, decor or moat group.");
            // A storey shorter than nothing or taller than its level, or a step that closes the keep to a point, would break the stack.
            file.keep.storey_height = Mathf.Clamp(file.keep.storey_height, 0.05f, 1f);
            file.keep.step_inset = Mathf.Clamp(file.keep.step_inset, 0f, 0.5f);
            file.keep.cap_height = Mathf.Max(0f, file.keep.cap_height);
            file.keep.pole_margin = Mathf.Max(0f, file.keep.pole_margin);
            // Story 049: sizes that would turn the authored keep inside out, or close its storeys to a point.
            file.keep.authored_step_inset = Mathf.Clamp(file.keep.authored_step_inset, 0f, 0.3f);
            file.keep.size = Mathf.Clamp(file.keep.size, 0.5f, 1.5f);
            file.keep.smallest_apothem = Mathf.Clamp(file.keep.smallest_apothem, 0.05f, 0.5f);
            file.keep.foot_out = Mathf.Max(0f, file.keep.foot_out);
            file.keep.foot_upper_out = Mathf.Max(0f, file.keep.foot_upper_out);
            file.keep.foot_height = Mathf.Max(0.01f, file.keep.foot_height);
            file.keep.foot_upper_height = Mathf.Max(0.01f, file.keep.foot_upper_height);
            file.keep.turret_width = Mathf.Clamp(file.keep.turret_width, 0.02f, 0.3f);
            file.keep.turret_out = Mathf.Clamp(file.keep.turret_out, 0f, file.keep.turret_width);
            file.keep.turret_rise = Mathf.Max(0f, file.keep.turret_rise);
            file.keep.crenel_width = Mathf.Max(0.02f, file.keep.crenel_width);
            file.keep.crenel_gap = Mathf.Max(0f, file.keep.crenel_gap);
            file.keep.crenel_depth = Mathf.Max(0.02f, file.keep.crenel_depth);
            file.keep.crenel_height = Mathf.Max(0.02f, file.keep.crenel_height);
            file.keep.crenel_sink = Mathf.Max(0f, file.keep.crenel_sink);
            file.keep.roof_height = Mathf.Clamp(file.keep.roof_height, 0.2f, 1.5f);
            file.keep.roof_gap = Mathf.Clamp(file.keep.roof_gap, 0f, 0.1f);
            file.keep.door_width = Mathf.Clamp(file.keep.door_width, 0.05f, 0.3f);
            file.keep.door_height = Mathf.Clamp(file.keep.door_height, 0.05f, 0.3f);
            file.keep.door_frame = Mathf.Clamp(file.keep.door_frame, 0.02f, 0.1f);
            file.keep.door_reach = Mathf.Clamp(file.keep.door_reach, 0.005f, 0.08f);
            file.keep.window_width = Mathf.Clamp(file.keep.window_width, 0.03f, 0.2f);
            file.keep.window_height = Mathf.Clamp(file.keep.window_height, 0.05f, 0.3f);
            file.keep.window_out = Mathf.Clamp(file.keep.window_out, 0.001f, 0.03f);
            // Story 030 limits (SiegeLookData.md): a value outside them is pulled back in.
            DecorLook decor = file.decor;
            decor.banner_min_height = Mathf.Clamp(decor.banner_min_height, 2, 6);
            decor.pennant_height = Mathf.Clamp(decor.pennant_height, 0.3f, 0.9f);
            decor.torch_every_points = Mathf.Clamp(decor.torch_every_points, 2, 8);
            decor.tree_clearance = Mathf.Clamp(decor.tree_clearance, 1, 4);
            decor.tree_courtyard_clearance = Mathf.Clamp(decor.tree_courtyard_clearance, 1, 3);
            decor.tree_clump_chance = Mathf.Clamp(decor.tree_clump_chance, 0f, 0.5f);
            decor.tree_max_height = Mathf.Clamp(decor.tree_max_height, 0.4f, 1.5f);
            decor.decor_max_draw_calls = Mathf.Clamp(decor.decor_max_draw_calls, 8, 40);
            // Story 050: a patch front closer than 0.02 hides behind timber beams, farther than 0.03 reads as stuck on (owner decision 2026-12-24).
            file.damage.patch_stand_out = Mathf.Clamp(file.damage.patch_stand_out, 0.02f, 0.03f);
            // Story 050 (AC-9): below 1 ms a crack's search waits a frame for itself; above 16 the searches alone fill a 60 fps frame.
            file.damage.face_search_budget_ms = Mathf.Clamp(file.damage.face_search_budget_ms, 1f, 16f);
            // Story 077: the fire group is optional (older fixtures have none); its ranges are in SiegeLookData.md.
            FireLook fire = file.fire ?? (file.fire = new FireLook());
            fire.chip_flame_height = Mathf.Clamp(fire.chip_flame_height, 0.1f, 1.5f);
            fire.crack_flame_height = Mathf.Clamp(fire.crack_flame_height, fire.chip_flame_height, 2f); // a crack's flame is never smaller than a chip's
            fire.chip_flame_width = Mathf.Clamp(fire.chip_flame_width, MinimumFeature, 0.4f);
            fire.crack_flame_width = Mathf.Clamp(fire.crack_flame_width, fire.chip_flame_width, 0.5f);
            fire.chip_tongues = Mathf.Clamp(fire.chip_tongues, 1, 3);
            fire.crack_tongues = Mathf.Clamp(fire.crack_tongues, 1, 3);
            fire.side_tongue_scale = Mathf.Clamp(fire.side_tongue_scale, 0.3f, 1f);
            fire.flame_foot_drop = Mathf.Clamp(fire.flame_foot_drop, 0f, 0.5f);
            fire.flame_depth_ratio = Mathf.Clamp(fire.flame_depth_ratio, 0.3f, 1f);
            fire.core_scale = Mathf.Clamp(fire.core_scale, 0.2f, 0.9f);
            fire.core_emission_intensity = Mathf.Max(0f, fire.core_emission_intensity);
            fire.flicker_hertz = Mathf.Clamp(fire.flicker_hertz, 0f, FireLook.MaxFlickerHertz);
            fire.flicker_amount = Mathf.Clamp(fire.flicker_amount, 0f, 0.3f);
            fire.smoke_puffs = Mathf.Clamp(fire.smoke_puffs, 0, 6);
            fire.smoke_size = Mathf.Clamp(fire.smoke_size, MinimumFeature, 0.6f);
            fire.smoke_grow = Mathf.Clamp(fire.smoke_grow, 1f, 3f);
            fire.smoke_rise = Mathf.Clamp(fire.smoke_rise, 0.2f, 4f);
            fire.smoke_seconds = Mathf.Max(0.5f, fire.smoke_seconds);
            if (string.IsNullOrEmpty(fire.core_colour)) fire.core_colour = new FireLook().core_colour;
            if (string.IsNullOrEmpty(fire.smoke_colour)) fire.smoke_colour = new FireLook().smoke_colour;
            if (!ColorUtility.TryParseHtmlString(fire.core_colour, out fire.CoreColour))
                throw new System.FormatException("SiegeLookData.json: fire.core_colour is not a colour: " + fire.core_colour);
            if (!ColorUtility.TryParseHtmlString(fire.smoke_colour, out fire.SmokeColour))
                throw new System.FormatException("SiegeLookData.json: fire.smoke_colour is not a colour: " + fire.smoke_colour);
            // Story 029: the water lies below the grooves and above the plinth's base.
            file.moat.water_depth = Mathf.Clamp(file.moat.water_depth, 0.1f, 0.28f);
            if (!ColorUtility.TryParseHtmlString(file.moat.water_colour, out Color water))
                throw new System.FormatException("SiegeLookData.json: moat.water_colour is not a colour: " + file.moat.water_colour);
            file.moat.WaterColour = water;
            // Durations divide an age: a missing or zero key would turn the walker's pose into NaN.
            file.walker.fall_duration = Mathf.Max(MinimumDuration, file.walker.fall_duration);
            file.walker.hit_duration = Mathf.Max(MinimumDuration, file.walker.hit_duration);
            file.walker.body_length_ratio = file.walker.body_length_ratio > 0f ? file.walker.body_length_ratio : 1f;
            file.walker.model_height = Mathf.Clamp(file.walker.model_height, MinimumFeature, 1f); // story 076: a missing key must not hide the units
            // Story 074: the raid cue is required; a missing group reads as zeros, which would show nothing.
            RaidCueLook cue = file.walker.raid_cue;
            if (cue == null || !(cue.size > 0f) || !(cue.seconds > 0f))
                throw new System.FormatException("SiegeLookData.json: walker.raid_cue is missing, or its size or seconds is not above 0.");
            if (!ColorUtility.TryParseHtmlString(cue.colour, out Color cueColour))
                throw new System.FormatException("SiegeLookData.json: walker.raid_cue.colour is not a colour: " + cue.colour);
            cue.Colour = cueColour;
            cue.height_above_head = Mathf.Max(0f, cue.height_above_head);
            if (file.unit_looks != null)
                foreach (UnitLook unit in file.unit_looks)
                {
                    if (string.IsNullOrEmpty(unit.type)) throw new System.FormatException("SiegeLookData.json: an entry of unit_looks has no type.");
                    if (!ColorUtility.TryParseHtmlString(unit.tint, out _))
                        throw new System.FormatException("SiegeLookData.json: unit_looks " + unit.type + " tint is not a colour: " + unit.tint);
                    if (!string.IsNullOrEmpty(unit.shot_tint) && !ColorUtility.TryParseHtmlString(unit.shot_tint, out _))
                        throw new System.FormatException("SiegeLookData.json: unit_looks " + unit.type + " shot_tint is not a colour: " + unit.shot_tint);
                    unit.body_length_ratio = unit.body_length_ratio > 0f ? unit.body_length_ratio : 1f;
                }
            // A ring needs a few segments and dashes to be a circle; nothing is thinner than the art bible's minimum feature.
            file.range.segments = Mathf.Max(MinimumRingSegments, file.range.segments);
            file.range.dash_count = Mathf.Max(1, file.range.dash_count);
            file.range.ring_width = Mathf.Max(MinimumFeature, file.range.ring_width);
            // A dash that is not longer than nothing would never advance along the route.
            file.path_preview.line_width = Mathf.Max(MinimumFeature, file.path_preview.line_width);
            file.path_preview.dash_length = Mathf.Max(MinimumFeature, file.path_preview.dash_length);
            file.path_preview.dash_gap = Mathf.Max(0f, file.path_preview.dash_gap);
            file.path_preview.stamp_segments = Mathf.Max(MinimumRingSegments, file.path_preview.stamp_segments);
            if (!ColorUtility.TryParseHtmlString(file.path_preview.climber_line_colour, out Color climberLine))
                throw new System.FormatException("SiegeLookData.json: path_preview.climber_line_colour is not a colour: " + file.path_preview.climber_line_colour);
            file.path_preview.ClimberLineColour = climberLine;
            return new SiegeLookSettings(file);
        }

        private const float MinimumDuration = 0.01f;
        private const int MinimumRingSegments = 12;
        private const float MinimumFeature = 0.05f; // art bible 3.1
    }
}
