using System;
using System.Collections.Generic;
using UnityEngine;

namespace CastleArchitect.Grid
{
    /// <summary>A shared-vertex, canonical counter-clockwise quad patch in the XZ plane.</summary>
    public sealed class GridData
    {
        private readonly Vector2[] _vertices;
        private readonly int[][] _quads;

        internal GridData(Vector2[] vertices, int[][] quads)
        {
            _vertices = vertices;
            _quads = quads;
        }

        /// <summary>Shared corner positions in the XZ plane. Treat the returned list as read only.</summary>
        public IReadOnlyList<Vector2> Vertices => _vertices;

        /// <summary>Quad vertex indices, counter-clockwise in XZ and starting at the lexicographically lowest corner. Treat as read only.</summary>
        public IReadOnlyList<int[]> Quads => _quads;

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
            return hash;
        }
    }
}
