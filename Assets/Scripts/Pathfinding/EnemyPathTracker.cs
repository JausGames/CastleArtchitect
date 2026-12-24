using System;
using CastleArchitect.Building;

namespace CastleArchitect.Pathfinding
{
    /// <summary>Keeps the current enemy path up to date by recomputing whenever the castle changes.</summary>
    public sealed class EnemyPathTracker : IDisposable
    {
        private readonly VertexCastleState _castle;
        private readonly PathfindingSettings _settings;
        private EnemyPath _gatesAndWalls; // story 072: computed when first asked for after a change, since few waves have a ram
        private EnemyPath _climbing;      // story 073: the same for the climber, with the rule it was searched with
        private ClimbRule _climbRule;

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

        /// <summary>Raised after the path and <see cref="ClosedWall"/> were recomputed because the castle changed.</summary>
        public event Action<EnemyPath> PathChanged;

        /// <summary>Compute the initial path and follow <see cref="VertexCastleState.StateChanged"/>.</summary>
        public EnemyPathTracker(VertexCastleState castle, PathfindingSettings settings)
        {
            _castle = castle ?? throw new ArgumentNullException(nameof(castle));
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            Current = EnemyPathfinder.FindPath(_castle, _settings);
            ClosedWall = GateRule.Compute(_castle);
            _castle.StateChanged += Recompute;
        }

        /// <summary>Stop following the castle.</summary>
        public void Dispose() => _castle.StateChanged -= Recompute;

        private void Recompute()
        {
            Current = EnemyPathfinder.FindPath(_castle, _settings);
            ClosedWall = GateRule.Compute(_castle);
            _gatesAndWalls = null;
            _climbing = null;
            PathChanged?.Invoke(Current);
        }
    }
}
