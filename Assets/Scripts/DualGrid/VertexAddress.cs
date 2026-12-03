using System;

namespace CastleArchitect.DualGrid
{
    /// <summary>A block position in the dual-grid sandbox (story 031): one grid vertex at one level.</summary>
    public readonly struct VertexAddress : IEquatable<VertexAddress>
    {
        /// <summary>Index into <c>GridData.Vertices</c>.</summary>
        public int VertexIndex { get; }

        /// <summary>Block level, 0 on the ground.</summary>
        public int Level { get; }

        /// <summary>Address the block at <paramref name="vertexIndex"/> on <paramref name="level"/>.</summary>
        public VertexAddress(int vertexIndex, int level)
        {
            VertexIndex = vertexIndex;
            Level = level;
        }

        /// <inheritdoc />
        public bool Equals(VertexAddress other) => VertexIndex == other.VertexIndex && Level == other.Level;

        /// <inheritdoc />
        public override bool Equals(object obj) => obj is VertexAddress other && Equals(other);

        /// <inheritdoc />
        public override int GetHashCode() => HashCode.Combine(VertexIndex, Level);

        /// <inheritdoc />
        public override string ToString() => "v" + VertexIndex + "@" + Level;
    }
}
