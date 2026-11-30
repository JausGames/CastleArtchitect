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
        /// <summary>A wall block that must be broken.</summary>
        Wall,
        /// <summary>A tower block that must be broken.</summary>
        Tower,
        /// <summary>A house block that must be broken.</summary>
        House,
        /// <summary>The keep, the destination.</summary>
        Keep
    }

    /// <summary>One ground cell on a path.</summary>
    public readonly struct PathStep
    {
        /// <summary>Index into the grid's quad list.</summary>
        public int QuadIndex { get; }

        /// <summary>What the enemy meets in this cell.</summary>
        public PathCellKind Kind { get; }

        /// <summary>Create a path step.</summary>
        public PathStep(int quadIndex, PathCellKind kind)
        {
            QuadIndex = quadIndex;
            Kind = kind;
        }

        /// <summary>Whether the enemy has to break something to enter this cell.</summary>
        public bool MustBreak => Kind != PathCellKind.Open && Kind != PathCellKind.Keep;
    }

    /// <summary>The cheapest route from the map edge to the keep.</summary>
    public sealed class EnemyPath
    {
        /// <summary>Cells from the map edge (first) to the keep (last).</summary>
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
