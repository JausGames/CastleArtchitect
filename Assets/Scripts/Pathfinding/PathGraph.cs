using CastleArchitect.Building;
using CastleArchitect.DualGrid;

namespace CastleArchitect.Pathfinding
{
    /// <summary>
    /// The castle as <see cref="EnemyPathfinder"/> searches it, read once (story 074): each grid point's kind, terrain level, rock, water,
    /// border and neighbours, and optionally the climb height of every wall point. Reading the blocks is most of a search's cost, so the
    /// many searches of a siege on one unchanged castle (raids, returns) share one graph. A graph describes the castle as it was when built:
    /// build a new one after the castle changes (<see cref="VertexCastleState.StateChanged"/>).
    /// </summary>
    public sealed class PathGraph
    {
        /// <summary>The castle it was read from; asked live only for drawbridge steps over water.</summary>
        public VertexCastleState Castle { get; }

        /// <summary>Number of grid points.</summary>
        public int Count { get; }

        /// <summary>The keep's grid point.</summary>
        public int Keep { get; }

        /// <summary>What an enemy meets at each grid point (<see cref="EnemyPathfinder.KindOf"/>).</summary>
        public PathCellKind[] Kinds { get; }

        /// <summary>Terrain level of each grid point.</summary>
        public int[] Ground { get; }

        /// <summary>Whether each grid point is rock.</summary>
        public bool[] Rock { get; }

        /// <summary>Whether each grid point is water.</summary>
        public bool[] Water { get; }

        /// <summary>Whether each grid point is on the map border, where a wave enters.</summary>
        public bool[] Border { get; }

        /// <summary>The grid neighbours of each grid point.</summary>
        public int[][] Neighbors { get; }

        /// <summary>Whether <see cref="ClimbHeights"/> was read: a climber's search needs it.</summary>
        public bool HasClimbHeights { get; }

        /// <summary>
        /// The block levels a climber goes over at each wall point (<see cref="EnemyPathfinder.ClimbHeight"/>); 0 elsewhere. Null without
        /// <see cref="HasClimbHeights"/>.
        /// </summary>
        public int[] ClimbHeights { get; }

        /// <summary>Read <paramref name="castle"/>; with <paramref name="climbHeights"/> also the climb height of every wall point.</summary>
        public PathGraph(VertexCastleState castle, bool climbHeights)
        {
            Castle = castle ?? throw new System.ArgumentNullException(nameof(castle));
            QuadTopology topology = castle.Topology;
            Count = topology.VertexCount;
            Keep = castle.KeepVertex.VertexIndex;
            Kinds = new PathCellKind[Count];
            Ground = new int[Count];
            Rock = new bool[Count];
            Water = new bool[Count];
            Border = new bool[Count];
            Neighbors = new int[Count][];
            HasClimbHeights = climbHeights;
            if (climbHeights) ClimbHeights = new int[Count];
            for (int v = 0; v < Count; v++)
            {
                Ground[v] = castle.GroundLevel(v);
                Kinds[v] = EnemyPathfinder.KindOf(castle, v, Keep);
                Rock[v] = castle.IsRock(v);
                Border[v] = topology.IsBorderVertex(v);
                Neighbors[v] = topology.GetVertexNeighbors(v);
                if (climbHeights && Kinds[v] == PathCellKind.Wall && !Rock[v]) ClimbHeights[v] = EnemyPathfinder.ClimbHeight(castle, v);
            }
            foreach (int v in castle.Water) Water[v] = true;
        }
    }
}
