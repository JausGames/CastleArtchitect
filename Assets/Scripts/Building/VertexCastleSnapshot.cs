using System.Collections.Generic;
using CastleArchitect.DualGrid;

namespace CastleArchitect.Building
{
    /// <summary>
    /// An immutable copy of every block on the vertex model, the keep included (story 032), and the water (story 029), to put back with
    /// <see cref="VertexCastleState.Restore"/>. The keep's position is the vertex holding the keep block.
    /// </summary>
    public sealed class VertexCastleSnapshot
    {
        private readonly Dictionary<VertexAddress, BlockRecord> _blocks;
        private readonly HashSet<int> _water;

        /// <summary>Copy the given blocks and dug points; no <paramref name="water"/> means a castle without a moat.</summary>
        public VertexCastleSnapshot(IEnumerable<KeyValuePair<VertexAddress, BlockRecord>> blocks, IEnumerable<int> water = null)
        {
            _blocks = new Dictionary<VertexAddress, BlockRecord>(blocks);
            _water = water == null ? new HashSet<int>() : new HashSet<int>(water);
        }

        /// <summary>The captured blocks, keyed by vertex and level.</summary>
        public IReadOnlyDictionary<VertexAddress, BlockRecord> Blocks => _blocks;

        /// <summary>The captured water points (story 029).</summary>
        public ISet<int> Water => _water;

        /// <summary>Number of captured blocks, the keep included.</summary>
        public int Count => _blocks.Count;

        /// <summary>Read the block captured at a vertex, if any.</summary>
        public bool TryGet(VertexAddress vertex, out BlockRecord block) => _blocks.TryGetValue(vertex, out block);
    }
}
