using System;

namespace CastleArchitect.Building
{
    /// <summary>A block type placed on a particular grid point.</summary>
    public readonly struct BlockRecord
    {
        /// <summary>Data-defined identifier from the block palette.</summary>
        public string TypeId { get; }

        /// <summary>Player-selected façade palette index, stored with the block for stable redraws.</summary>
        public int ColorIndex { get; }

        /// <summary>Create a block record from its type identifier.</summary>
        public BlockRecord(string typeId, int colorIndex = 0)
        {
            TypeId = typeId;
            ColorIndex = colorIndex;
        }
    }

}
