using System;

namespace CastleArchitect.Building
{
    /// <summary>One side of a built cell, derived from the same castle state used by the solver.</summary>
    public readonly struct BuildingEdgeContext
    {
        public int NeighborQuad { get; }
        public CellShape NeighborShape { get; }
        public CellShape NeighborAboveShape { get; }
        public bool JoinsHouse { get; }
        public bool SharesRoof { get; }
        public bool TouchesLowerRoof { get; }
        public bool TouchesFortification { get; }

        internal BuildingEdgeContext(int neighborQuad, CellShape neighborShape,
            CellShape neighborAboveShape, bool joinsHouse, bool sharesRoof,
            bool touchesLowerRoof)
        {
            NeighborQuad = neighborQuad;
            NeighborShape = neighborShape;
            NeighborAboveShape = neighborAboveShape;
            JoinsHouse = joinsHouse;
            SharesRoof = sharesRoof;
            TouchesLowerRoof = touchesLowerRoof;
            TouchesFortification = neighborShape == CellShape.Wall ||
                neighborShape == CellShape.Tower;
        }
    }

    /// <summary>
    /// Neighbour, roof and ownership facts for one cell. The visual builder and later building
    /// rules can consume this without independently interpreting each side of the same edge.
    /// </summary>
    public sealed class BuildingCellContext
    {
        private readonly BuildingEdgeContext[] _edges;
        private readonly bool[] _ownsExteriorCorner;

        public CellAddress Cell { get; }
        public CellShape Shape { get; }
        public bool HasBlockAbove { get; }
        public bool HasBlockBelow { get; }
        public bool HasRoof => Shape == CellShape.House && !HasBlockAbove;

        public BuildingEdgeContext Edge(int side) => _edges[side];
        public bool OwnsExteriorCorner(int corner) => _ownsExteriorCorner[corner];

        private BuildingCellContext(CellAddress cell, CellShape shape, bool above, bool below,
            BuildingEdgeContext[] edges, bool[] cornerOwners)
        {
            Cell = cell;
            Shape = shape;
            HasBlockAbove = above;
            HasBlockBelow = below;
            _edges = edges;
            _ownsExteriorCorner = cornerOwners;
        }

        public static BuildingCellContext Build(CastleState state, CellAddress cell)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            QuadTopology topology = state.Topology;
            CellShape shape = state.Classify(cell);
            bool above = state.IsSolid(new CellAddress(cell.QuadIndex, cell.HeightStep + 1));
            bool below = cell.HeightStep > 0 &&
                state.IsSolid(new CellAddress(cell.QuadIndex, cell.HeightStep - 1));
            var edges = new BuildingEdgeContext[4];
            for (int side = 0; side < 4; side++)
            {
                int neighbor = topology.GetNeighbor(cell.QuadIndex, side);
                CellShape next = neighbor < 0 ? CellShape.Empty :
                    state.Classify(new CellAddress(neighbor, cell.HeightStep));
                CellShape nextAbove = neighbor < 0 ? CellShape.Empty :
                    state.Classify(new CellAddress(neighbor, cell.HeightStep + 1));
                bool joinsHouse = shape == CellShape.House && next == CellShape.House;
                bool sharesRoof = joinsHouse && !above &&
                    !state.IsSolid(new CellAddress(neighbor, cell.HeightStep + 1));
                bool lowerRoof = cell.HeightStep > 0 && neighbor >= 0 &&
                    state.Classify(new CellAddress(neighbor, cell.HeightStep - 1)) == CellShape.House &&
                    !state.IsSolid(new CellAddress(neighbor, cell.HeightStep));
                edges[side] = new BuildingEdgeContext(neighbor, next, nextAbove,
                    joinsHouse, sharesRoof, lowerRoof);
            }

            // A vertex may be shared by several house cells. Only the lowest-index exterior
            // owner draws its post/cap, including at concave corners and height steps.
            var cornerOwners = new bool[4];
            int[] corners = topology.GetCorners(cell.QuadIndex);
            for (int corner = 0; corner < 4; corner++)
            {
                bool exterior = shape == CellShape.House &&
                    ((!edges[corner].JoinsHouse && !edges[corner].TouchesFortification) ||
                     (!edges[(corner + 3) % 4].JoinsHouse &&
                      !edges[(corner + 3) % 4].TouchesFortification));
                if (!exterior) continue;
                int owner = cell.QuadIndex;
                foreach (int quad in topology.GetVertexQuads(corners[corner]))
                {
                    if (quad >= owner || state.Classify(new CellAddress(quad, cell.HeightStep)) != CellShape.House)
                        continue;
                    int[] otherCorners = topology.GetCorners(quad);
                    for (int otherCorner = 0; otherCorner < 4; otherCorner++)
                    {
                        if (otherCorners[otherCorner] != corners[corner]) continue;
                        int next = topology.GetNeighbor(quad, otherCorner);
                        int previous = topology.GetNeighbor(quad, (otherCorner + 3) % 4);
                        bool nextHouse = next >= 0 &&
                            state.Classify(new CellAddress(next, cell.HeightStep)) == CellShape.House;
                        bool previousHouse = previous >= 0 &&
                            state.Classify(new CellAddress(previous, cell.HeightStep)) == CellShape.House;
                        CellShape nextShape = next >= 0 ?
                            state.Classify(new CellAddress(next, cell.HeightStep)) : CellShape.Empty;
                        CellShape previousShape = previous >= 0 ?
                            state.Classify(new CellAddress(previous, cell.HeightStep)) : CellShape.Empty;
                        bool nextFacade = !nextHouse && nextShape != CellShape.Wall &&
                            nextShape != CellShape.Tower;
                        bool previousFacade = !previousHouse && previousShape != CellShape.Wall &&
                            previousShape != CellShape.Tower;
                        if (nextFacade || previousFacade) owner = quad;
                        break;
                    }
                }
                cornerOwners[corner] = owner == cell.QuadIndex;
            }
            return new BuildingCellContext(cell, shape, above, below, edges, cornerOwners);
        }
    }
}
