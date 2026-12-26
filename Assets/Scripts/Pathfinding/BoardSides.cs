using System;
using System.Collections.Generic;
using CastleArchitect.Building;
using CastleArchitect.Grid;
using UnityEngine;

namespace CastleArchitect.Pathfinding
{
    /// <summary>
    /// The six sides of the board an attack can come from (story 075, brief item 34). The board is a hex patch whose outline is a
    /// hexagon with its corners at 0, 60, 120, 180, 240 and 300 degrees around the board centre (the mean of all grid points), so each
    /// side is one straight edge of the outline: side <c>k</c> holds the border grid points
    /// (<see cref="QuadTopology.IsBorderVertex"/>) whose angle around the centre is in [60k, 60k + 60) degrees, and faces outward at
    /// 30 + 60k degrees. Angles are measured in grid space from grid +X toward grid +Y (world +Z under an unrotated grid),
    /// counter-clockwise seen from above:
    /// side 0 faces 30 degrees (right, toward the back), side 1 faces 90 degrees (+Z, the back edge), side 2 faces 150 degrees (left,
    /// toward the back), side 3 faces 210 degrees (left, toward the front), side 4 faces 270 degrees (-Z, the front edge) and side 5
    /// faces 330 degrees (right, toward the front). The grid never changes during a run, so the sides are worked out once.
    /// </summary>
    public sealed class BoardSides
    {
        /// <summary>How many sides the board has.</summary>
        public const int Count = 6;

        /// <summary>A side that is not one of the six: "any side", which seeds a route search from every border point.</summary>
        public const int Any = -1;

        private const float DegreesPerSide = 360f / Count;

        private readonly QuadTopology _topology;
        private readonly int[] _sideOf;
        private readonly List<int>[] _points = new List<int>[Count];

        /// <summary>The board centre the sides are measured around: the mean of every grid point.</summary>
        public Vector2 Centre { get; }

        /// <summary>Work out the sides of the board <paramref name="grid"/> with its <paramref name="topology"/>.</summary>
        public BoardSides(GridData grid, QuadTopology topology)
        {
            if (grid == null) throw new ArgumentNullException(nameof(grid));
            _topology = topology ?? throw new ArgumentNullException(nameof(topology));
            Vector2 sum = Vector2.zero;
            for (int v = 0; v < grid.Vertices.Count; v++) sum += grid.Vertices[v];
            Centre = grid.Vertices.Count > 0 ? sum / grid.Vertices.Count : Vector2.zero;
            for (int side = 0; side < Count; side++) _points[side] = new List<int>();
            _sideOf = new int[topology.VertexCount];
            for (int v = 0; v < _sideOf.Length; v++)
            {
                _sideOf[v] = Any;
                if (!topology.IsBorderVertex(v)) continue;
                Vector2 offset = grid.Vertices[v] - Centre;
                float degrees = Mathf.Atan2(offset.y, offset.x) * Mathf.Rad2Deg;
                if (degrees < 0f) degrees += 360f;
                int side = Mathf.Clamp(Mathf.FloorToInt(degrees / DegreesPerSide), 0, Count - 1);
                _sideOf[v] = side;
                _points[side].Add(v);
            }
        }

        /// <summary>Whether <paramref name="side"/> is one of the six sides, 0 to 5.</summary>
        public static bool IsSide(int side) => side >= 0 && side < Count;

        /// <summary>The border grid points of <paramref name="side"/> (0 to 5), in grid point order.</summary>
        public IReadOnlyList<int> PointsOf(int side)
        {
            if (!IsSide(side)) throw new ArgumentOutOfRangeException(nameof(side), side, "a side is 0 to 5");
            return _points[side];
        }

        /// <summary>The side of grid point <paramref name="vertex"/>, or <see cref="Any"/> when it is not on the border.</summary>
        public int SideOf(int vertex) => _sideOf[vertex];

        /// <summary>
        /// Whether units can come from <paramref name="side"/> on <paramref name="castle"/>: it is one of the six, it has a border point
        /// that is not rock, and the route from it (<paramref name="routeFrom"/>, asked only when the rest holds) is not cut off by water
        /// (<see cref="EnemyPathfinder.IsCutOffByWater"/>). <paramref name="reason"/> says why not in plain words, naming the side; null
        /// when reachable.
        /// </summary>
        public bool IsReachable(VertexCastleState castle, int side, Func<int, EnemyPath> routeFrom, out string reason)
        {
            if (!IsSide(side))
            {
                reason = $"Side {side} is not a side of the board: the sides are 0 to {Count - 1}.";
                return false;
            }
            bool open = false;
            foreach (int point in _points[side])
                if (!castle.IsRock(point)) { open = true; break; }
            if (!open)
            {
                reason = $"Side {side} has nowhere to spawn: its whole edge is rock.";
                return false;
            }
            if (EnemyPathfinder.IsCutOffByWater(castle, routeFrom(side)))
            {
                reason = $"Side {side} is cut off by water: no way from it reaches the keep.";
                return false;
            }
            reason = null;
            return true;
        }

        /// <summary>
        /// Whether <paramref name="sides"/> can be the attack sides on <paramref name="castle"/>: each one is reachable
        /// (<see cref="IsReachable"/>) and none comes twice. <paramref name="reason"/> names the first side refused; null when accepted.
        /// An empty or null list is accepted (it means no sides are set).
        /// </summary>
        public bool TryValidate(IReadOnlyList<int> sides, VertexCastleState castle, Func<int, EnemyPath> routeFrom, out string reason)
        {
            reason = null;
            if (sides == null) return true;
            for (int i = 0; i < sides.Count; i++)
            {
                for (int j = 0; j < i; j++)
                    if (sides[j] == sides[i])
                    {
                        reason = $"Side {sides[i]} is chosen twice: choose each side once.";
                        return false;
                    }
                if (!IsReachable(castle, sides[i], routeFrom, out reason)) return false;
            }
            return true;
        }
    }
}
