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

        /// <summary>
        /// Story 073: the block levels a climber goes over at this point instead of breaking it (a wall of that height); 0 for a point
        /// that is walked or broken. Only a route searched with a <see cref="ClimbRule"/> has climbed points.
        /// </summary>
        public int ClimbLevels { get; }

        /// <summary>Create a path step; <paramref name="climbLevels"/> above 0 makes it a point climbed over (story 073).</summary>
        public PathStep(int vertexIndex, PathCellKind kind, int groundLevel, int climbLevels = 0)
        {
            VertexIndex = vertexIndex;
            Kind = kind;
            GroundLevel = groundLevel;
            ClimbLevels = climbLevels;
        }

        /// <summary>Whether the enemy has to break something to enter this point: a block that is not climbed over (story 073).</summary>
        public bool MustBreak => Kind != PathCellKind.Open && Kind != PathCellKind.Keep && ClimbLevels == 0;

        /// <summary>Whether a climber goes over this point (story 073).</summary>
        public bool IsClimb => ClimbLevels > 0;
    }

    /// <summary>
    /// How a climber prices a wall (story 073): it goes over a wall of up to <see cref="MaxLevels"/> block levels at the open-ground cost
    /// plus <see cref="CostPerLevel"/> a level, when that is cheaper than breaking it. Towers, the keep and every other block are never
    /// climbed. A limit of 0 climbs nothing, so the route is the walkers'.
    /// </summary>
    public readonly struct ClimbRule : System.IEquatable<ClimbRule>
    {
        /// <summary>The tallest wall, in block levels, a climber goes over; a taller one is broken or gone round (story 083's reward lowers it).</summary>
        public int MaxLevels { get; }

        /// <summary>Path cost of one block level climbed, in the units of <see cref="PathfindingSettings"/>.</summary>
        public float CostPerLevel { get; }

        /// <summary>Create a climb rule; a negative limit or cost, or a NaN cost, is read as 0.</summary>
        public ClimbRule(int maxLevels, float costPerLevel)
        {
            MaxLevels = System.Math.Max(0, maxLevels);
            CostPerLevel = float.IsNaN(costPerLevel) ? 0f : System.Math.Max(0f, costPerLevel);
        }

        /// <inheritdoc/>
        public bool Equals(ClimbRule other) => MaxLevels == other.MaxLevels && CostPerLevel.Equals(other.CostPerLevel);

        /// <inheritdoc/>
        public override bool Equals(object obj) => obj is ClimbRule other && Equals(other);

        /// <inheritdoc/>
        public override int GetHashCode() => (MaxLevels * 397) ^ CostPerLevel.GetHashCode();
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
