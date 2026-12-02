using System;
using UnityEngine;

namespace CastleArchitect.Grid
{
    /// <summary>Inspector data for a deterministic hexagonal map patch. Pass this to <see cref="GridGenerator.Generate"/>.</summary>
    [Serializable]
    public sealed class GridSettings
    {
        /// <summary>Highest terrain level a hill may reach. Keep it below the build level cap (BuildSettings).</summary>
        public const int MaximumTerrainLevelCap = 3;

        [Min(1)] [SerializeField] private int _radius = 5;
        [Min(0.01f)] [SerializeField] private float _hexSpacing = 1f;
        [Range(0f, 0.2f)] [SerializeField] private float _irregularity = 0.12f;
        [Range(0f, 1f)] [SerializeField] private float _relaxationStrength = 0.35f;
        [Min(0)] [SerializeField] private int _relaxationIterations = 5;
        [SerializeField] private int _seed = 173;

        // Story 028 (brief building-tool item 26). Off by default, so every scene built before it keeps a flat map.
        [Header("Terrain (story 028)")]
        [SerializeField] private bool _terrainEnabled;
        [Range(0, 4)] [SerializeField] private int _hillCount = 1;
        [Range(0, MaximumTerrainLevelCap)] [SerializeField] private int _maxTerrainLevels = 2;
        [Min(0.5f)] [SerializeField] private float _hillRadius = 3.2f;
        [Range(0, 8)] [SerializeField] private int _rockCount = 3;
        [Min(0.1f)] [SerializeField] private float _terrainLevelHeight = 0.36f;

        /// <summary>Hex rings from the centre, including the centre ring. For example, 5 makes a 91-hex patch.</summary>
        public int Radius { get => _radius; set => _radius = Math.Max(1, value); }

        /// <summary>Distance from each hex centre to a corner, in Unity world units.</summary>
        public float HexSpacing { get => _hexSpacing; set => _hexSpacing = Mathf.Max(0.01f, value); }

        /// <summary>Corner jitter as a fraction of hex spacing.</summary>
        public float Irregularity { get => _irregularity; set => _irregularity = Mathf.Clamp(value, 0f, 0.2f); }

        /// <summary>Fraction of the square target applied on each relaxation pass.</summary>
        public float RelaxationStrength { get => _relaxationStrength; set => _relaxationStrength = Mathf.Clamp01(value); }

        /// <summary>Number of shape relaxation passes.</summary>
        public int RelaxationIterations { get => _relaxationIterations; set => _relaxationIterations = Math.Max(0, value); }

        /// <summary>Stable map seed; vertex variation also hashes global hex position.</summary>
        public int Seed { get => _seed; set => _seed = value; }

        /// <summary>
        /// Story 028: whether the generator adds terrain (hills in whole levels, and rock outcrops). False gives the flat
        /// board every earlier story was validated on. A player build can also force it on with the <c>--terrain</c>
        /// launch argument (<see cref="GridRenderer"/>).
        /// </summary>
        public bool TerrainEnabled { get => _terrainEnabled; set => _terrainEnabled = value; }

        /// <summary><c>hill_count</c>: how many hills the seed places on the board.</summary>
        public int HillCount { get => Mathf.Clamp(_hillCount, 0, 4); set => _hillCount = Mathf.Clamp(value, 0, 4); }

        /// <summary>
        /// <c>max_terrain_levels</c>: the height of a hill top in whole block levels (0 to
        /// <see cref="MaximumTerrainLevelCap"/>). Neighbouring quads never differ by more than one level.
        /// </summary>
        public int MaxTerrainLevels
        {
            get => Mathf.Clamp(_maxTerrainLevels, 0, MaximumTerrainLevelCap);
            set => _maxTerrainLevels = Mathf.Clamp(value, 0, MaximumTerrainLevelCap);
        }

        /// <summary>Radius of a hill's footprint, in hex spacings. Each terrace ring is this divided by the levels plus one.</summary>
        public float HillRadius { get => Mathf.Max(0.5f, _hillRadius); set => _hillRadius = Mathf.Max(0.5f, value); }

        /// <summary><c>rock_count</c>: how many single-quad rock outcrops the seed places; unbuildable and impassable.</summary>
        public int RockCount { get => Mathf.Clamp(_rockCount, 0, 8); set => _rockCount = Mathf.Clamp(value, 0, 8); }

        /// <summary>
        /// World height of one terrain level. Keep it equal to the block height (<c>BuildSettings.BlockHeight</c>), so a
        /// block on a terrace stands on its top: terrain is counted in the same levels as blocks.
        /// </summary>
        public float TerrainLevelHeight { get => Mathf.Max(0.1f, _terrainLevelHeight); set => _terrainLevelHeight = Mathf.Max(0.1f, value); }
    }
}
