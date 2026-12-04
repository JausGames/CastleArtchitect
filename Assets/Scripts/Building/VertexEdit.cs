using System;
using CastleArchitect.DualGrid;

namespace CastleArchitect.Building
{
    /// <summary>
    /// One vertex of a multi-vertex action (story 032, mirrors <see cref="BlockEdit"/>): place a block type and colour,
    /// or remove the block. A repaint is a placement of the block's own type in the new colour.
    /// </summary>
    public readonly struct VertexEdit
    {
        /// <summary>The grid point the edit applies to.</summary>
        public VertexAddress Vertex { get; }

        /// <summary>Block type to place, or null for a removal.</summary>
        public string TypeId { get; }

        /// <summary>Façade palette index of the placed block (ignored for a removal).</summary>
        public int ColorIndex { get; }

        /// <summary>Whether the edit removes the block at <see cref="Vertex"/>.</summary>
        public bool IsRemoval => TypeId == null;

        private VertexEdit(VertexAddress vertex, string typeId, int colorIndex)
        {
            Vertex = vertex;
            TypeId = typeId;
            ColorIndex = colorIndex;
        }

        /// <summary>Place <paramref name="typeId"/> in <paramref name="colorIndex"/> at <paramref name="vertex"/>.</summary>
        public static VertexEdit Place(VertexAddress vertex, string typeId, int colorIndex) =>
            new VertexEdit(vertex, typeId ?? throw new ArgumentNullException(nameof(typeId)), colorIndex);

        /// <summary>Remove the block at <paramref name="vertex"/>.</summary>
        public static VertexEdit Remove(VertexAddress vertex) => new VertexEdit(vertex, null, 0);

        /// <summary>The same edit at another vertex (the mirrored or pasted copy).</summary>
        public VertexEdit At(VertexAddress vertex) => new VertexEdit(vertex, TypeId, ColorIndex);
    }
}
