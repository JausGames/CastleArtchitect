using System;
using UnityEngine;

namespace CastleArchitect.Siege
{
    /// <summary>
    /// What a unit needs from the field beyond its route (story 073): the height of one block level, which a climber climbs, and for an
    /// archer the nearest tower in range and a way to shoot. Given to every <see cref="Walker"/> by the <see cref="WaveSpawner"/>.
    /// </summary>
    public sealed class UnitSurroundings
    {
        private readonly Func<Vector2, float, int> _nearestTower;

        /// <summary>World height of one block level (<c>BuildSettings.BlockHeight</c>).</summary>
        public float BlockHeight { get; }

        /// <summary>
        /// Shoots for an archer: (the shooter, grid point of the target, damage, direction from the target toward the shooter in grid XZ).
        /// The shot strikes when it arrives; null strikes at once.
        /// </summary>
        public Action<Walker, int, float, Vector2> Shoot { get; }

        /// <summary>
        /// Create the surroundings. <paramref name="nearestTower"/> gives the grid point of the nearest tower within a range (world units on
        /// the ground) of a grid XZ point, or -1 for none; null finds none.
        /// </summary>
        public UnitSurroundings(float blockHeight, Func<Vector2, float, int> nearestTower, Action<Walker, int, float, Vector2> shoot)
        {
            BlockHeight = blockHeight;
            _nearestTower = nearestTower;
            Shoot = shoot;
        }

        /// <summary>The grid point of the nearest tower within <paramref name="range"/> of <paramref name="point"/> (grid XZ), or -1.</summary>
        public int NearestTower(Vector2 point, float range) => _nearestTower != null ? _nearestTower(point, range) : -1;
    }
}
