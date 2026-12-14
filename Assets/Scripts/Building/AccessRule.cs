using System;
using System.Collections.Generic;
using CastleArchitect.DualGrid;
using CastleArchitect.Siege;

namespace CastleArchitect.Building
{
    /// <summary>A door (story 020) in a tower point, opening onto a walkway point that touches it at the run's level.</summary>
    public readonly struct AccessDoor
    {
        /// <summary>Grid point of the tower.</summary>
        public int Tower { get; }

        /// <summary>Grid point of the walkway the door opens onto.</summary>
        public int Walkway { get; }

        /// <summary>Create a door between a tower point and a walkway point.</summary>
        public AccessDoor(int tower, int walkway)
        {
            Tower = tower;
            Walkway = walkway;
        }
    }

    /// <summary>A derived stair (story 020): it stands on an empty ground point and climbs to the top of one wall point.</summary>
    public readonly struct AccessStair : IEquatable<AccessStair>
    {
        /// <summary>The ground point the stair stands on.</summary>
        public int Point { get; }

        /// <summary>The neighbouring wall point whose walkway the stair lands on.</summary>
        public int Wall { get; }

        /// <summary>Levels climbed, from the stair's own ground to the walkway. At least 1.</summary>
        public int Rise { get; }

        /// <summary>Create a stair.</summary>
        public AccessStair(int point, int wall, int rise)
        {
            Point = point;
            Wall = wall;
            Rise = rise;
        }

        /// <summary>Whether both stairs stand on the same point and climb to the same walkway.</summary>
        public bool Equals(AccessStair other) => Point == other.Point && Wall == other.Wall && Rise == other.Rise;

        /// <inheritdoc/>
        public override bool Equals(object obj) => obj is AccessStair other && Equals(other);

        /// <inheritdoc/>
        public override int GetHashCode() => HashCode.Combine(Point, Wall, Rise);
    }

    /// <summary>A run (story 020): walkways at one level joined by grid edges, and how defenders get onto it.</summary>
    public sealed class AccessRun
    {
        /// <summary>The level of the run's top blocks.</summary>
        public int Level { get; }

        /// <summary>The wall points of the run, lowest index first.</summary>
        public IReadOnlyList<int> Walkways { get; }

        /// <summary>One door for each place where a tower touches the run.</summary>
        public IReadOnlyList<AccessDoor> Doors { get; }

        /// <summary>Whether the run touches the top of a house at its own level.</summary>
        public bool TouchesHouse { get; }

        /// <summary>The stair the rule gives the run; null when it needs none, or when no point has room for one.</summary>
        public AccessStair? Stair { get; }

        /// <summary>Whether a door, a house top or a stair reaches the run. False means no room: it cannot be defended.</summary>
        public bool Reachable => Doors.Count > 0 || TouchesHouse || Stair.HasValue;

        /// <summary>Create a run.</summary>
        public AccessRun(int level, IReadOnlyList<int> walkways, IReadOnlyList<AccessDoor> doors, bool touchesHouse,
            AccessStair? stair)
        {
            Level = level;
            Walkways = walkways;
            Doors = doors;
            TouchesHouse = touchesHouse;
            Stair = stair;
        }
    }

    /// <summary>Every run of a castle, from <see cref="AccessRule.Compute"/>.</summary>
    public sealed class AccessMap
    {
        private readonly Dictionary<int, AccessRun> _runOf = new Dictionary<int, AccessRun>();

        /// <summary>The runs, ordered by their lowest wall point.</summary>
        public IReadOnlyList<AccessRun> Runs { get; }

        /// <summary>Index the runs by wall point.</summary>
        public AccessMap(IReadOnlyList<AccessRun> runs)
        {
            Runs = runs;
            foreach (AccessRun run in runs)
                foreach (int vertex in run.Walkways) _runOf.Add(vertex, run);
        }

        /// <summary>The run whose walkway is the top of the grid point, if it is one.</summary>
        public bool TryGetRun(int vertex, out AccessRun run) => _runOf.TryGetValue(vertex, out run);

        /// <summary>Whether the grid point's top is a walkway that is drawn with crenels: one in a reachable run.</summary>
        public bool HasCrenels(int vertex) => _runOf.TryGetValue(vertex, out AccessRun run) && run.Reachable;
    }

    /// <summary>
    /// Wall-walk access (story 020, <c>design/game-brief.md</c> expansion item 18). Pure and static, so the castle, the view, the
    /// hover preview, the pathfinder and the health model read the same answer. A walkway is the top block of a Wall point;
    /// walkways that touch along a grid edge at the same level form a run. A run is reached by a door from a Tower point with a
    /// block at the run's level, or over a House top at that level; any other run gets one stair, if a point has room for it.
    /// Levels are the castle's own: counted from the ground under each point.
    /// </summary>
    public static class AccessRule
    {
        /// <summary>
        /// The runs of the castle with their doors and stairs. Reads only the blocks, the columns and the map, never the stairs
        /// that stand now. Runs choose in the order of their lowest wall point, and a point holds one stair, so the same castle
        /// always gives the same stairs.
        /// </summary>
        public static AccessMap Compute(VertexCastleState castle)
        {
            if (castle == null) throw new ArgumentNullException(nameof(castle));
            var tops = new Dictionary<int, int>();
            foreach (KeyValuePair<VertexAddress, BlockRecord> block in castle.Blocks)
                if (!tops.TryGetValue(block.Key.VertexIndex, out int top) || block.Key.Level > top)
                    tops[block.Key.VertexIndex] = block.Key.Level;
            var walkways = new List<int>();
            foreach (KeyValuePair<int, int> top in tops)
                if (castle.Classify(new VertexAddress(top.Key, top.Value)) == CellShape.Wall) walkways.Add(top.Key);
            walkways.Sort();

            var unvisited = new HashSet<int>(walkways);
            var stairPoints = new HashSet<int>();
            var runs = new List<AccessRun>();
            foreach (int first in walkways)
                if (unvisited.Remove(first)) runs.Add(BuildRun(castle, first, tops, unvisited, stairPoints));
            return new AccessMap(runs);
        }

        // Collects the run that holds `first`, taking its points out of `unvisited`, and finds what reaches it.
        private static AccessRun BuildRun(VertexCastleState castle, int first, Dictionary<int, int> tops,
            HashSet<int> unvisited, HashSet<int> stairPoints)
        {
            int level = tops[first];
            var points = new List<int> { first };
            var doors = new List<AccessDoor>();
            bool touchesHouse = false;
            for (int i = 0; i < points.Count; i++)
                foreach (int next in castle.Topology.GetVertexNeighbors(points[i]))
                {
                    var beside = new VertexAddress(next, level);
                    if (!castle.Contains(beside)) continue;
                    if (tops[next] == level && unvisited.Remove(next))
                    {
                        points.Add(next);
                        continue;
                    }
                    CellShape shape = castle.Classify(beside);
                    if (shape == CellShape.Tower) doors.Add(new AccessDoor(next, points[i]));
                    else if (shape == CellShape.House && tops[next] == level) touchesHouse = true;
                }
            points.Sort();
            AccessStair? stair = doors.Count > 0 || touchesHouse ? null : FindStair(castle, points, level, stairPoints);
            if (stair.HasValue) stairPoints.Add(stair.Value.Point);
            return new AccessRun(level, points, doors, touchesHouse, stair);
        }

        // The free point beside the run that is farthest from the map edge (ties: lowest index), among those farther from it
        // than the wall point they stand beside. A point beside several such wall points climbs to the one with the lowest index.
        private static AccessStair? FindStair(VertexCastleState castle, List<int> points, int level, HashSet<int> stairPoints)
        {
            IReadOnlyList<int> distance = castle.BorderDistances;
            AccessStair? best = null;
            foreach (int wall in points)
                foreach (int point in castle.Topology.GetVertexNeighbors(wall))
                {
                    if (distance[point] <= distance[wall] || stairPoints.Contains(point)) continue;
                    if (best.HasValue && (distance[point] < distance[best.Value.Point] ||
                        (distance[point] == distance[best.Value.Point] && point >= best.Value.Point))) continue;
                    int rise = castle.GroundLevel(wall) + level + 1 - castle.GroundLevel(point);
                    if (HasRoom(castle, point, rise)) best = new AccessStair(point, wall, rise);
                }
            return best;
        }

        // Buildable ground that is no gate, with nothing in the way of the climb or directly over its head.
        private static bool HasRoom(VertexCastleState castle, int point, int rise)
        {
            if (rise < 1 || castle.IsRock(point) || castle.IsWater(point)) return false;
            for (int level = 0; level <= rise; level++)
            {
                var address = new VertexAddress(point, level);
                if (castle.Contains(address) || castle.IsColumn(address)) return false;
            }
            return !VertexClassifier.IsBetweenGateWalls(castle, point);
        }
    }
}
