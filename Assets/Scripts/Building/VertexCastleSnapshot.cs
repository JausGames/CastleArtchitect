using System.Collections.Generic;
using CastleArchitect.DualGrid;

namespace CastleArchitect.Building
{
    /// <summary>
    /// An immutable copy of every block on the vertex model, the keep included (story 032), to put back with
    /// <see cref="VertexCastleState.Restore"/>. The keep's position is the vertex holding the keep block.
    /// </summary>
    public sealed class VertexCastleSnapshot
    {
        private readonly Dictionary<VertexAddress, BlockRecord> _blocks;

        /// <summary>Copy the given blocks.</summary>
        public VertexCastleSnapshot(IEnumerable<KeyValuePair<VertexAddress, BlockRecord>> blocks) =>
            _blocks = new Dictionary<VertexAddress, BlockRecord>(blocks);

        /// <summary>The captured blocks, keyed by vertex and level.</summary>
        public IReadOnlyDictionary<VertexAddress, BlockRecord> Blocks => _blocks;

        /// <summary>Number of captured blocks, the keep included.</summary>
        public int Count => _blocks.Count;

        /// <summary>Read the block captured at a vertex, if any.</summary>
        public bool TryGet(VertexAddress vertex, out BlockRecord block) => _blocks.TryGetValue(vertex, out block);
    }
}
