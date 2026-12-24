using System;
using System.Collections.Generic;
using CastleArchitect.Building;

namespace CastleArchitect.Pathfinding
{
    /// <summary>
    /// Keeps the current enemy path up to date by recomputing whenever the castle changes. Story 075: with the board's
    /// <see cref="BoardSides"/>, it also gives the routes from one side, computed when first asked for after a change.
    /// </summary>
    public sealed class EnemyPathTracker : IDisposable
    {
        private readonly VertexCastleState _castle;
        private readonly PathfindingSettings _settings;
        private readonly BoardSides _sides;
        private EnemyPath _gatesAndWalls; // story 072: computed when first asked for after a change, since few waves have a ram
        private EnemyPath _climbing;      // story 073: the same for the climber, with the rule it was searched with
        private ClimbRule _climbRule;
        // Story 075: routes from one side, by side; dropped on a castle change like the caches above.
        private readonly Dictionary<int, EnemyPath> _sideWalker = new Dictionary<int, EnemyPath>();
        private readonly Dictionary<int, EnemyPath> _sideGatesAndWalls = new Dictionary<int, EnemyPath>();
        private readonly Dictionary<int, (ClimbRule Rule, EnemyPath Path)> _sideClimbing = new Dictionary<int, (ClimbRule, EnemyPath)>();

        /// <summary>The latest path from the map edge to the keep.</summary>
        public EnemyPath Current { get; private set; }

        /// <summary>
        /// Story 081: whether a closed wall with no gate shuts the keep in (<see cref="GateRule"/>). Worked out with the path, so
        /// Test, the HUD and the path preview read it without a flood of their own.
        /// </summary>
        public ClosedWall ClosedWall { get; private set; }

        /// <summary>
        /// The latest path for a unit that may break only gates and walls (<see cref="EnemyPathfinder.IsGateOrWall"/>, the ram of story 072):
        /// it goes round houses and towers while any other route exists. Recomputed after a castle change, when first asked for.
        /// </summary>
        public EnemyPath GatesAndWalls => _gatesAndWalls ?? (_gatesAndWalls =
            EnemyPathfinder.FindPath(_castle, _settings, -1, EnemyPathfinder.IsGateOrWall));

        /// <summary>
        /// The latest path for a climber with <paramref name="rule"/> (story 073): over walls where climbing is cheaper than breaking them
        /// or going round. Recomputed after a castle change, or when asked with another rule; until then the same object is returned.
        /// </summary>
        public EnemyPath Climbing(ClimbRule rule)
        {
            if (_climbing == null || !_climbRule.Equals(rule))
            {
                _climbRule = rule;
                _climbing = EnemyPathfinder.FindPath(_castle, _settings, -1, null, rule);
            }
            return _climbing;
        }

        /// <summary>
        /// Story 075: the walkers' route from <paramref name="side"/> (0 to 5); <see cref="BoardSides.Any"/> is <see cref="Current"/>. The
        /// same object until the castle changes. Needs the tracker to have been made with the board's sides.
        /// </summary>
        public EnemyPath CurrentFrom(int side) =>
            side == BoardSides.Any ? Current : Cached(_sideWalker, side, null);

        /// <summary>Story 075: <see cref="GatesAndWalls"/> from <paramref name="side"/>; <see cref="BoardSides.Any"/> is that route.</summary>
        public EnemyPath GatesAndWallsFrom(int side) =>
            side == BoardSides.Any ? GatesAndWalls : Cached(_sideGatesAndWalls, side, EnemyPathfinder.IsGateOrWall);

        /// <summary>Story 075: <see cref="Climbing"/> from <paramref name="side"/>; <see cref="BoardSides.Any"/> is that route.</summary>
        public EnemyPath ClimbingFrom(int side, ClimbRule rule)
        {
            if (side == BoardSides.Any) return Climbing(rule);
            if (_sideClimbing.TryGetValue(side, out (ClimbRule Rule, EnemyPath Path) cached) && cached.Rule.Equals(rule)) return cached.Path;
            EnemyPath path = EnemyPathfinder.FindPath(_castle, _settings, SidePoints(side), null, rule);
            _sideClimbing[side] = (rule, path);
            return path;
        }

        /// <summary>Raised after the path and <see cref="ClosedWall"/> were recomputed because the castle changed.</summary>
        public event Action<EnemyPath> PathChanged;

        /// <summary>
        /// Compute the initial path and follow <see cref="VertexCastleState.StateChanged"/>. <paramref name="sides"/> (story 075) gives the
        /// border points of each side for the routes from one side; without it only the any-side routes are available.
        /// </summary>
        public EnemyPathTracker(VertexCastleState castle, PathfindingSettings settings, BoardSides sides = null)
        {
            _castle = castle ?? throw new ArgumentNullException(nameof(castle));
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _sides = sides;
            Current = EnemyPathfinder.FindPath(_castle, _settings);
            ClosedWall = GateRule.Compute(_castle);
            _castle.StateChanged += Recompute;
        }

        /// <summary>Stop following the castle.</summary>
        public void Dispose() => _castle.StateChanged -= Recompute;

        private EnemyPath Cached(Dictionary<int, EnemyPath> cache, int side, Predicate<PathCellKind> canBreak)
        {
            if (cache.TryGetValue(side, out EnemyPath path)) return path;
            return cache[side] = EnemyPathfinder.FindPath(_castle, _settings, SidePoints(side), canBreak, null);
        }

        private IReadOnlyList<int> SidePoints(int side)
        {
            if (_sides == null) throw new InvalidOperationException("this tracker was made without the board's sides");
            return _sides.PointsOf(side);
        }

        private void Recompute()
        {
            Current = EnemyPathfinder.FindPath(_castle, _settings);
            ClosedWall = GateRule.Compute(_castle);
            _gatesAndWalls = null;
            _climbing = null;
            _sideWalker.Clear();
            _sideGatesAndWalls.Clear();
            _sideClimbing.Clear();
            PathChanged?.Invoke(Current);
        }
    }
}
