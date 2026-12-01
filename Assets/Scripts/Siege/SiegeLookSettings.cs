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

        /// <summary>Damage marks, rubble aprons and scorch (art bible 1.2, 3.2, 4.3, 6). Sizes are fractions of the cell's shortest edge or of one block height.</summary>
        [Serializable]
        public sealed class DamageLook
        {
            /// <summary>Distance of a patch from the cell centre, outward along its face.</summary>
            public float patch_centre;
            /// <summary>Depth of a patch through the face.</summary>
            public float patch_depth;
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
            /// <summary>Radius of a tower's scorch mark.</summary>
            public float scorch_radius;
            /// <summary>How far the scorch is pushed toward the target the tower fired at.</summary>
            public float scorch_offset;
            /// <summary>Thickness of the scorch mark in world units.</summary>
            public float scorch_thickness;
            /// <summary>Scorch streak width across the firing line, as a fraction of its length.</summary>
            public float scorch_width_ratio;
        }

        [Serializable] private sealed class FileDto { public WalkerLook walker; public ShotLook shot; public DamageLook damage; }

        /// <summary>Walker look settings.</summary>
        public WalkerLook Walker { get; }

        /// <summary>Tower shot look settings.</summary>
        public ShotLook Shot { get; }

        /// <summary>Damage, rubble and scorch look settings.</summary>
        public DamageLook Damage { get; }

        private SiegeLookSettings(FileDto file)
        {
            Walker = file.walker;
            Shot = file.shot;
            Damage = file.damage;
        }

        /// <summary>Parse the JSON text of the siege look data file.</summary>
        public static SiegeLookSettings Parse(string json)
        {
            FileDto file = string.IsNullOrEmpty(json) ? null : JsonUtility.FromJson<FileDto>(json);
            if (file == null || file.walker == null || file.shot == null || file.damage == null)
                throw new System.FormatException("SiegeLookData.json is empty or is missing the walker, shot or damage group.");
            // Durations divide an age: a missing or zero key would turn the walker's pose into NaN.
            file.walker.fall_duration = Mathf.Max(MinimumDuration, file.walker.fall_duration);
            file.walker.hit_duration = Mathf.Max(MinimumDuration, file.walker.hit_duration);
            return new SiegeLookSettings(file);
        }

        private const float MinimumDuration = 0.01f;
    }
}
