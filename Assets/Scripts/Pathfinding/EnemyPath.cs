using System.Collections.Generic;

namespace CastleArchitect.Pathfinding
{
    /// <summary>What an enemy meets in a ground cell on its way.</summary>
    public enum PathCellKind
    {
        /// <summary>Empty ground, walkable.</summary>
        Open,
        /// <summary>A gate cell: passable by breaking it, the weakest point of a wall line.</summary>
        Gate,
        /// <summary>A wall block, or the derived stair beside one (story 020), that must be broken.</summary>
        Wall,
        /// <summary>A tower block that must be broken.</summary>
        Tower,
        /// <summary>A house block that must be broken.</summary>
        House,
        /// <summary>The keep, the destination.</summary>
        Keep,
        /// <summary>A support column standing on the ground (story 040): a block of the castle, broken like a wall.</summary>
        Column,
        /// <summary>A gatehouse (story 017): a gate between two towers, broken like a gate and costed as one.</summary>
        Gatehouse,
        /// <summary>A raised drawbridge over one point of water (story 029), attacked from the far bank; broken, it is <see cref="Open"/>.</summary>
        Drawbridge
    }

    /// <summary>One ground-level grid point on a path.</summary>
    public readonly struct PathStep
    {
        /// <summary>Index into the grid's vertex list.</summary>
        public int VertexIndex { get; }

        /// <summary>What the enemy meets at this point.</summary>
        public PathCellKind Kind { get; }

        /// <summary>Terrain level of the point (<c>VertexCastleState.GroundLevel</c>), which the walker stands on.</summary>
        public int GroundLevel { get; }

        /// <summary>Create a path step.</summary>
        public PathStep(int vertexIndex, PathCellKind kind, int groundLevel)
        {
            VertexIndex = vertexIndex;
            Kind = kind;
            GroundLevel = groundLevel;
        }

        /// <summary>Whether the enemy has to break something to enter this point.</summary>
        public bool MustBreak => Kind != PathCellKind.Open && Kind != PathCellKind.Keep;
    }

    /// <summary>The cheapest route from the map edge to the keep.</summary>
    public sealed class EnemyPath
    {
        /// <summary>Grid points from the map border (first) to the keep (last), joined by grid edges.</summary>
        public IReadOnlyList<PathStep> Steps { get; }

        /// <summary>Sum of the entry costs of all steps.</summary>
        public float TotalCost { get; }

        /// <summary>Create a path result.</summary>
        public EnemyPath(IReadOnlyList<PathStep> steps, float totalCost)
        {
            Steps = steps;
            TotalCost = totalCost;
        }

        /// <summary>The first cell on the path that must be broken, if any. The keep is never returned.</summary>
        public bool TryGetFirstBreakStep(out PathStep step)
        {
            foreach (PathStep candidate in Steps)
                if (candidate.MustBreak)
                {
                    step = candidate;
                    return true;
                }
            step = default;
            return false;
        }
    }
}
