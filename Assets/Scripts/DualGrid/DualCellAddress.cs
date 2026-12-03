using System;

namespace CastleArchitect.DualGrid
{
    /// <summary>
    /// One quad at one level in the dual-grid sandbox (story 031). Kept apart from <c>CellAddress</c> on purpose, so the
    /// cell-occupancy model and the vertex-occupancy model cannot be mixed up.
    /// </summary>
    public readonly struct DualCellAddress : IEquatable<DualCellAddress>
    {
        /// <summary>Index into <c>GridData.Quads</c>.</summary>
        public int QuadIndex { get; }

        /// <summary>Block level, 0 on the ground.</summary>
        public int Level { get; }

        /// <summary>Address the quad <paramref name="quadIndex"/> on <paramref name="level"/>.</summary>
        public DualCellAddress(int quadIndex, int level)
        {
            QuadIndex = quadIndex;
            Level = level;
        }

        /// <inheritdoc />
        public bool Equals(DualCellAddress other) => QuadIndex == other.QuadIndex && Level == other.Level;

        /// <inheritdoc />
        public override bool Equals(object obj) => obj is DualCellAddress other && Equals(other);

        /// <inheritdoc />
        public override int GetHashCode() => HashCode.Combine(QuadIndex, Level);

        /// <inheritdoc />
        public override string ToString() => "q" + QuadIndex + "@" + Level;
    }
}
