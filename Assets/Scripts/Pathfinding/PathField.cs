using System.Collections.Generic;

namespace CastleArchitect.Pathfinding
{
    /// <summary>
    /// The cheapest route from every grid point to one goal (story 074), found by <see cref="EnemyPathfinder.FieldToward"/> in one search:
    /// each unit heading there with the same rules reads its route from where it stands. Describes the castle of the
    /// <see cref="PathGraph"/> it was searched on.
    /// </summary>
    public sealed class PathField
    {
        private readonly PathGraph _graph;
        private readonly float[] _costs;
        private readonly int[] _climbs;
        private readonly float[] _remaining;
        private readonly int[] _next;

        /// <summary>The goal grid point (the keep's when the field leads to the keep).</summary>
        public int Destination { get; }

        internal PathField(PathGraph graph, int destination, float[] costs, int[] climbs, float[] remaining, int[] next)
        {
            _graph = graph;
            Destination = destination;
            _costs = costs;
            _climbs = climbs;
            _remaining = remaining;
            _next = next;
        }

        /// <summary>
        /// The route from grid point <paramref name="start"/> to the goal, as <see cref="EnemyPathfinder.FindPath(PathGraph,
        /// PathfindingSettings, int, System.Predicate{PathCellKind}, ClimbRule?, int)"/> would cost it: the start's own entry cost included,
        /// the goal's not. A start with no route at all gives a one-step path of infinite cost.
        /// </summary>
        public EnemyPath PathFrom(int start)
        {
            var steps = new List<PathStep>();
            for (int v = start; v >= 0; v = v == Destination ? -1 : _next[v])
                steps.Add(new PathStep(v, _graph.Kinds[v], _graph.Ground[v], _climbs[v]));
            float total = start == Destination ? _costs[start] : _costs[start] + _remaining[start];
            return new EnemyPath(steps, total);
        }
    }
}
