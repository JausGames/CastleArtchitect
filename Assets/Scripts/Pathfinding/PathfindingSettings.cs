using System;
using UnityEngine;

namespace CastleArchitect.Pathfinding
{
    /// <summary>Designer-tunable cost of entering each kind of ground cell. Breakable blocks are traversable at a high cost.</summary>
    [Serializable]
    public sealed class PathfindingSettings
    {
        /// <summary>Smallest cost the pathfinder accepts. Smaller or NaN serialized values are replaced by this.</summary>
        public const float MinimumCost = 0.01f;

        /// <summary>Largest cost the pathfinder accepts. Larger (including infinite) values are clamped to this, keeping path sums finite.</summary>
        public const float MaximumCost = 1e6f;

        [Min(MinimumCost)] [SerializeField] private float _openCost = 1f;
        [Min(MinimumCost)] [SerializeField] private float _gateBreakCost = 15f;
        [Min(MinimumCost)] [SerializeField] private float _wallBreakCost = 50f;
        [Min(MinimumCost)] [SerializeField] private float _towerBreakCost = 60f;
        [Min(MinimumCost)] [SerializeField] private float _houseBreakCost = 80f;
        [Min(0f)] [SerializeField] private float _uphillCost = 3f;

        /// <summary>Cost of walking into an empty ground cell.</summary>
        public float OpenCost { get => _openCost; set => _openCost = Mathf.Max(MinimumCost, value); }

        /// <summary>Cost of breaking through a gate cell. Keep this below the wall cost so gates are the weak points.</summary>
        public float GateBreakCost { get => _gateBreakCost; set => _gateBreakCost = Mathf.Max(MinimumCost, value); }

        /// <summary>Cost of breaking through a wall cell.</summary>
        public float WallBreakCost { get => _wallBreakCost; set => _wallBreakCost = Mathf.Max(MinimumCost, value); }

        /// <summary>Cost of breaking through a tower cell.</summary>
        public float TowerBreakCost { get => _towerBreakCost; set => _towerBreakCost = Mathf.Max(MinimumCost, value); }

        /// <summary>Cost of breaking through a house cell.</summary>
        public float HouseBreakCost { get => _houseBreakCost; set => _houseBreakCost = Mathf.Max(MinimumCost, value); }

        /// <summary>
        /// <c>uphill_cost</c> (story 028): extra cost of a step onto a quad one terrain level higher, on top of the cost of
        /// entering it, so high ground is a real defensive position. Walkers cannot climb two levels in one step at all.
        /// Has no effect on a flat map.
        /// </summary>
        public float UphillCost { get => _uphillCost; set => _uphillCost = Mathf.Max(0f, value); }
    }
}
