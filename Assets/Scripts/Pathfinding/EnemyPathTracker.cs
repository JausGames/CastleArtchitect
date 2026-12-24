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

        /// <summary>The latest path from the map edge to the keep.</summary>
        public EnemyPath Current { get; private set; }

        /// <summary>
        /// The latest path for a unit that may break only gates and walls (<see cref="EnemyPathfinder.IsGateOrWall"/>, the ram of story 072):
        /// it goes round houses and towers while any other route exists. Recomputed after a castle change, when first asked for.
        /// </summary>
        public EnemyPath GatesAndWalls => _gatesAndWalls ?? (_gatesAndWalls =
            EnemyPathfinder.FindPath(_castle, _settings, -1, EnemyPathfinder.IsGateOrWall));

        /// <summary>Raised after the path was recomputed because the castle changed.</summary>
        public event Action<EnemyPath> PathChanged;

        /// <summary>Compute the initial path and follow <see cref="VertexCastleState.StateChanged"/>.</summary>
        public EnemyPathTracker(VertexCastleState castle, PathfindingSettings settings)
        {
            _castle = castle ?? throw new ArgumentNullException(nameof(castle));
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            Current = EnemyPathfinder.FindPath(_castle, _settings);
            _castle.StateChanged += Recompute;
        }

        /// <summary>Stop following the castle.</summary>
        public void Dispose() => _castle.StateChanged -= Recompute;

        private void Recompute()
        {
            Current = EnemyPathfinder.FindPath(_castle, _settings);
            _gatesAndWalls = null;
            PathChanged?.Invoke(Current);
        }
    }
}
