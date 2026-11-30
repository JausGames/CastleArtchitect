using System;
using CastleArchitect.Building;
using CastleArchitect.Grid;
using CastleArchitect.Pathfinding;
using UnityEngine;

namespace CastleArchitect.Siege
{
    /// <summary>How a wave ended.</summary>
    public enum WaveOutcome
    {
        /// <summary>Every walker was killed or reached the keep.</summary>
        Cleared,
        /// <summary>The keep was destroyed (reported by Story 006 through <see cref="SiegeDirector.NotifyKeepDestroyed"/>).</summary>
        KeepDestroyed
    }

    /// <summary>
    /// Runs the Build/Test/Review round (Brief MVP feature 5): owns the <see cref="PhaseMachine"/>, the path tracker
    /// and the wave spawner, and locks block placement outside Build and Review.
    /// </summary>
    public sealed class SiegeDirector : MonoBehaviour
    {
        private const string PhaseArgument = "--siege-phase";

        [SerializeField] private BlockPlacementController _placement;
        [SerializeField] private GridRenderer _grid;
        [SerializeField] private TextAsset _waveData;
        [SerializeField] private Material _walkerMaterial;
        [SerializeField] private PathfindingSettings _pathSettings = new PathfindingSettings();

        private PhaseMachine _phases;
        private WaveSet _waves;
        private EnemyPathTracker _tracker;
        private WaveSpawner _spawner;
        private int _waveIndex;
        private bool _ready;

        /// <summary>The one phase state machine. Other systems subscribe to <see cref="PhaseMachine.PhaseChanged"/>.</summary>
        public PhaseMachine Phases => _phases ?? (_phases = new PhaseMachine());

        /// <summary>The placement controller this director locks during Test.</summary>
        public BlockPlacementController Placement => _placement;

        /// <summary>The wave spawner; Story 006 reads <see cref="WaveSpawner.Alive"/> and calls <see cref="Walker.Kill"/>.</summary>
        public WaveSpawner Spawner => _spawner;

        /// <summary>Zero-based index of the wave the Test button will start next (or the one running).</summary>
        public int WaveIndex => _waveIndex;

        /// <summary>Number of waves in the preset.</summary>
        public int WaveCount => _waves == null ? 0 : _waves.Waves.Length;

        /// <summary>Raised when a wave ends, just before the Review phase begins.</summary>
        public event Action<WaveOutcome> WaveEnded;

        /// <summary>Raised when the last wave of the preset was cleared. Story 006 can turn this into the win.</summary>
        public event Action AllWavesCleared;

        /// <summary>Bind scene references when authoring a preview through Unity Editor APIs.</summary>
        public void Configure(BlockPlacementController placement, GridRenderer grid, TextAsset waveData,
            Material walkerMaterial)
        {
            _placement = placement;
            _grid = grid;
            _waveData = waveData;
            _walkerMaterial = walkerMaterial;
        }

        /// <summary>The Test button: start the next wave. Only valid in Build.</summary>
        public bool StartWave()
        {
            if (!_ready || !Phases.TryTransition(GamePhase.Test)) return false;
            _spawner.StartWave(_waves.Waves[_waveIndex]);
            return true;
        }

        /// <summary>The Continue button: leave Review for Build, ready for the next wave.</summary>
        public bool Continue() => _ready && Phases.TryTransition(GamePhase.Build);

        /// <summary>Story 006 calls this when the keep is destroyed: the wave ends at once and the same wave is offered again.</summary>
        public void NotifyKeepDestroyed()
        {
            if (_ready && Phases.Current == GamePhase.Test) EndWave(WaveOutcome.KeepDestroyed);
        }

        private void Awake() => Phases.PhaseChanged += OnPhaseChanged;

        private void Update()
        {
            if (!_ready)
            {
                if (_placement.State == null) return;
                Initialise();
            }
            if (Phases.Current != GamePhase.Test) return;
            _spawner.Tick(Time.deltaTime);
            if (_spawner.IsWaveOver) EndWave(WaveOutcome.Cleared);
        }

        private void OnDestroy()
        {
            if (_tracker != null)
            {
                _tracker.PathChanged -= OnPathChanged;
                _tracker.Dispose();
            }
        }

        private void Initialise()
        {
            _waves = WaveSet.Parse(_waveData.text);
            _tracker = new EnemyPathTracker(_placement.State, _pathSettings);
            _tracker.PathChanged += OnPathChanged;
            _spawner = new WaveSpawner(_waves.Walker, _walkerMaterial, _grid.transform, _grid.Data,
                () => _tracker.Current);
            _placement.SetEditingAllowed(Phases.BuildingAllowed);
            _ready = true;

            // Launch argument for run-and-observe: "--siege-phase test" starts wave 1 immediately.
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == PhaseArgument && args[i + 1] == "test") StartWave();
        }

        private void EndWave(WaveOutcome outcome)
        {
            _spawner.Abort();
            bool lastWaveCleared = outcome == WaveOutcome.Cleared && _waveIndex == WaveCount - 1;
            if (outcome == WaveOutcome.Cleared && _waveIndex < WaveCount - 1) _waveIndex++;
            WaveEnded?.Invoke(outcome);
            if (lastWaveCleared) AllWavesCleared?.Invoke();
            Phases.TryTransition(GamePhase.Review);
        }

        private void OnPathChanged(EnemyPath path) => _spawner.Repath(path);

        private void OnPhaseChanged(GamePhase previous, GamePhase next)
        {
            if (_placement != null) _placement.SetEditingAllowed(Phases.BuildingAllowed);
        }
    }
}
