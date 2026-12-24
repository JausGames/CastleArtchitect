using System;
using UnityEngine;

namespace CastleArchitect.Siege
{
    /// <summary>
    /// Tower fire tuning, parsed from <c>Assets/Data/Towers/TowerData.json</c> at runtime (schema in
    /// <c>TowerData.md</c>). Brief MVP feature 7.
    /// </summary>
    public sealed class TowerFireSettings
    {
        // Wire format: field names are the snake_case JSON keys, bound by exact name.
        [Serializable] private sealed class FileDto
        {
            public float base_range; public float range_per_height_step; public float fire_rate;
            public float damage; public float projectile_speed; public float projectile_size;
            public float flank_damage_bonus; public float flank_min_projection;
        }

        /// <summary>Range in world units of a tower one block high.</summary>
        public float BaseRange { get; }

        /// <summary>World units of range added for each block of height above the first.</summary>
        public float RangePerHeightStep { get; }

        /// <summary>Shots per second; zero or less means towers never fire.</summary>
        public float FireRate { get; }

        /// <summary>Damage each shot deals to the walker it hits.</summary>
        public float Damage { get; }

        /// <summary>Shot travel speed in world units per second.</summary>
        public float ProjectileSpeed { get; }

        /// <summary>Diameter of the shot sphere in world units.</summary>
        public float ProjectileSize { get; }

        /// <summary>
        /// Extra damage, as a fraction of <see cref="Damage"/>, a flanking tower's shot deals to a walker standing next to
        /// the wall it flanks (story 018). 0.5 means half again as much.
        /// </summary>
        public float FlankDamageBonus { get; }

        /// <summary>
        /// How far beyond a wall's outer face a tower's centre must stand to flank it, in cell depths across that face
        /// (story 018, <see cref="FlankingRule"/>). A tower just outside the wall stands about one depth beyond it.
        /// </summary>
        public float FlankMinProjection { get; }

        /// <summary>
        /// Story 083: the range rewards' factor on every tower's range (1 without one). Set by whoever holds the rewards, so the
        /// range rings, the flanking reach and the shots all follow it.
        /// </summary>
        public float RangeFactor { get; set; } = 1f;

        /// <summary>Story 083: added to <see cref="FlankDamageBonus"/> by the flanking reward (0 without one).</summary>
        public float FlankBonusAdd { get; set; }

        private TowerFireSettings(FileDto file)
        {
            BaseRange = file.base_range;
            RangePerHeightStep = file.range_per_height_step;
            FireRate = file.fire_rate;
            Damage = file.damage;
            ProjectileSpeed = file.projectile_speed;
            ProjectileSize = file.projectile_size;
            FlankDamageBonus = Mathf.Max(0f, file.flank_damage_bonus);
            FlankMinProjection = file.flank_min_projection;
        }

        /// <summary>Parse the JSON text of a tower data file.</summary>
        public static TowerFireSettings Parse(string json) => new TowerFireSettings(JsonUtility.FromJson<FileDto>(json));

        /// <summary>
        /// Damage of one shot: <see cref="Damage"/>, plus <see cref="FlankDamageBonus"/> of it when the shot comes from a
        /// tower flanking the wall its target stands next to (story 018).
        /// </summary>
        public float DamageAgainst(bool flanked) => flanked ? Damage * (1f + FlankDamageBonus + FlankBonusAdd) : Damage;

        /// <summary>Range in world units of a tower whose column is <paramref name="heightInBlocks"/> blocks tall.</summary>
        public float RangeFor(int heightInBlocks) => (BaseRange + RangePerHeightStep * (heightInBlocks - 1)) * RangeFactor;

        /// <summary>
        /// Horizontal reach on the ground of a tower <paramref name="heightInBlocks"/> blocks tall whose muzzle stands
        /// <paramref name="muzzleHeight"/> world units above the ground: the radius of the circle of ground points within
        /// <see cref="RangeFor"/> of the muzzle (the siege measures range from the muzzle, in 3D). Zero when the range
        /// does not reach the ground. Story 015 draws the range ring at this radius.
        /// </summary>
        public float GroundReachFor(int heightInBlocks, float muzzleHeight)
        {
            float range = RangeFor(heightInBlocks);
            float squared = range * range - muzzleHeight * muzzleHeight;
            return squared > 0f ? Mathf.Sqrt(squared) : 0f;
        }
    }
}
