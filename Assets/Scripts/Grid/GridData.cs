using System;
using System.Collections.Generic;
using UnityEngine;

namespace CastleArchitect.Grid
{
    /// <summary>
    /// A shared-vertex, canonical counter-clockwise quad patch in the XZ plane, with an optional terrain level and rock
    /// flag per quad (story 028). A flat map has every terrain level at 0 and no rocks.
    /// </summary>
    public sealed class GridData
    {
        /// <summary>World height of one terrain level when the grid carries no terrain settings.</summary>
        public const float DefaultTerrainLevelHeight = 0.36f;

        private readonly Vector2[] _vertices;
        private readonly int[][] _quads;
        private readonly int[] _terrain;
        private readonly bool[] _rocks;
        private readonly float _terrainLevelHeight;

        internal GridData(Vector2[] vertices, int[][] quads)
            : this(vertices, quads, null, null, DefaultTerrainLevelHeight)
        {
        }

        /// <summary>
        /// A grid with terrain. <paramref name="terrainLevels"/> and <paramref name="rocks"/> hold one entry per quad, or
        /// are null for a flat board with no rocks.
        /// </summary>
        internal GridData(Vector2[] vertices, int[][] quads, int[] terrainLevels, bool[] rocks, float terrainLevelHeight)
        {
            _vertices = vertices;
            _quads = quads;
            if (terrainLevels != null && terrainLevels.Length != quads.Length)
                throw new ArgumentException("One terrain level per quad is required.", nameof(terrainLevels));
            if (rocks != null && rocks.Length != quads.Length)
                throw new ArgumentException("One rock flag per quad is required.", nameof(rocks));
            _terrain = HasAny(terrainLevels) ? terrainLevels : null;
            _rocks = HasAny(rocks) ? rocks : null;
            _terrainLevelHeight = Mathf.Max(0.1f, terrainLevelHeight);
        }

        /// <summary>Shared corner positions in the XZ plane. Treat the returned list as read only.</summary>
        public IReadOnlyList<Vector2> Vertices => _vertices;

        /// <summary>Quad vertex indices, counter-clockwise in XZ and starting at the lexicographically lowest corner. Treat as read only.</summary>
        public IReadOnlyList<int[]> Quads => _quads;

        /// <summary>Whether any quad is raised or is a rock. False for every map generated with terrain off.</summary>
        public bool HasTerrain => _terrain != null || _rocks != null;

        /// <summary>World height of one terrain level (equal to one block level).</summary>
        public float TerrainLevelHeight => _terrainLevelHeight;

        /// <summary>
        /// The quad's terrain level in whole block levels: 0 is the board, 1 is one terrace up. A block standing on the
        /// quad's ground has this as its <c>HeightStep</c>. For example, a quad on a two-level hill top returns 2.
        /// </summary>
        public int TerrainLevel(int quad) => _terrain == null ? 0 : _terrain[quad];

        /// <summary>World Y of the quad's ground (the top of its terrain), in grid-local units.</summary>
        public float TerrainHeight(int quad) => TerrainLevel(quad) * _terrainLevelHeight;

        /// <summary>Whether the quad is a rock outcrop: nothing can be built there and walkers cannot enter it.</summary>
        public bool IsRock(int quad) => _rocks != null && _rocks[quad];

        /// <summary>Stable bitwise checksum for repeatability checks. For example, compare two calls with the same settings and region.</summary>
        public ulong ComputeChecksum()
        {
            const ulong offset = 14695981039346656037UL;
            const ulong prime = 1099511628211UL;
            ulong hash = offset;
            for (int i = 0; i < _vertices.Length; i++)
            {
                hash = (hash ^ (uint)BitConverter.ToInt32(BitConverter.GetBytes(_vertices[i].x), 0)) * prime;
                hash = (hash ^ (uint)BitConverter.ToInt32(BitConverter.GetBytes(_vertices[i].y), 0)) * prime;
            }
            for (int i = 0; i < _quads.Length; i++)
                for (int j = 0; j < 4; j++)
                    hash = (hash ^ (uint)_quads[i][j]) * prime;
            // Terrain only enters the checksum when present, so flat maps keep the checksums earlier stories recorded.
            if (_terrain != null)
                for (int i = 0; i < _terrain.Length; i++) hash = (hash ^ (uint)_terrain[i]) * prime;
            if (_rocks != null)
                for (int i = 0; i < _rocks.Length; i++) hash = (hash ^ (_rocks[i] ? 1u : 0u)) * prime;
            return hash;
        }

        private static bool HasAny(int[] values)
        {
            if (values == null) return false;
            foreach (int value in values) if (value != 0) return true;
            return false;
        }

        private static bool HasAny(bool[] values)
        {
            if (values == null) return false;
            foreach (bool value in values) if (value) return true;
            return false;
        }
    }
}
