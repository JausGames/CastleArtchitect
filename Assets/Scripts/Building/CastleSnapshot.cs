using System.Collections.Generic;

namespace CastleArchitect.Building
{
    /// <summary>
    /// An immutable copy of every placed block, the keep included, so the castle can be put back with
    /// <see cref="CastleState.Restore"/>. Plain C#; the keep's position is the cell holding the keep block. It is also the
    /// in-memory shape of a saved castle (story 027, <see cref="CastleSaveFile"/>): only blocks are kept, never derived
    /// state (columns, gates, stairs, keep storeys), which the castle recomputes on restore.
    /// </summary>
    public sealed class CastleSnapshot
    {
        private readonly Dictionary<CellAddress, BlockRecord> _blocks;

        /// <summary>Copy the given blocks.</summary>
        public CastleSnapshot(IEnumerable<KeyValuePair<CellAddress, BlockRecord>> blocks) =>
            _blocks = new Dictionary<CellAddress, BlockRecord>(blocks);

        /// <summary>The captured blocks, keyed by cell.</summary>
        public IReadOnlyDictionary<CellAddress, BlockRecord> Blocks => _blocks;

        /// <summary>Number of captured blocks, the keep included.</summary>
        public int Count => _blocks.Count;

        /// <summary>Read the block captured in a cell, if any.</summary>
        public bool TryGet(CellAddress cell, out BlockRecord block) => _blocks.TryGetValue(cell, out block);
    }
}
