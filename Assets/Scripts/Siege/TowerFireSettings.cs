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

        private TowerFireSettings(FileDto file)
        {
            BaseRange = file.base_range;
            RangePerHeightStep = file.range_per_height_step;
            FireRate = file.fire_rate;
            Damage = file.damage;
            ProjectileSpeed = file.projectile_speed;
            ProjectileSize = file.projectile_size;
        }

        /// <summary>Parse the JSON text of a tower data file.</summary>
        public static TowerFireSettings Parse(string json) => new TowerFireSettings(JsonUtility.FromJson<FileDto>(json));

        /// <summary>Range in world units of a tower whose column is <paramref name="heightInBlocks"/> blocks tall.</summary>
        public float RangeFor(int heightInBlocks) => BaseRange + RangePerHeightStep * (heightInBlocks - 1);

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
