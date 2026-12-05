using System;
using CastleArchitect.Building;
using CastleArchitect.Grid;
using CastleArchitect.Pathfinding;
using CastleArchitect.View;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CastleArchitect.Siege
{
    /// <summary>How a wave ended.</summary>
    public enum WaveOutcome
    {
        /// <summary>Every walker was killed or reached the keep.</summary>
        Cleared,
        /// <summary>The keep was destroyed (reported by the health model through <see cref="SiegeDirector.NotifyKeepDestroyed"/>).</summary>
        KeepDestroyed
    }

    /// <summary>Which end screen, if any, the player has to deal with before playing on (Brief MVP feature 6).</summary>
    public enum SiegeEndState
    {
        /// <summary>No end screen.</summary>
        None,
        /// <summary>The wave was lost: the lose screen is up. Dismissing it returns to Build.</summary>
        WaveLost,
        /// <summary>Every wave was survived: the win screen is up. It offers a restart.</summary>
        RunWon
    }

    /// <summary>
    /// Runs the Build/Test/Review round (Brief MVP feature 5): owns the <see cref="PhaseMachine"/>, the path tracker
    /// and the wave spawner, and locks block placement outside Build and Review.
    /// </summary>
    public sealed class SiegeDirector : MonoBehaviour
    {
        private const string PhaseArgument = "--siege-phase";
        private const string DemoArgument = "--siege-demo";
        private const float FarCameraDistance = 6f; // the far camera of art bible 3.3

        [SerializeField] private BlockPlacementController _placement;
        [SerializeField] private GridRenderer _grid;
        [SerializeField] private TextAsset _waveData;
        [SerializeField] private Material _walkerMaterial;
        [SerializeField] private TextAsset _lookData;
        [SerializeField] private PathfindingSettings _pathSettings = new PathfindingSettings();

        private PhaseMachine _phases;
        private WaveSet _waves;
        private EnemyPathTracker _tracker;
        private WaveSpawner _spawner;
        private HealthModel _health;
        private SiegeLookSettings _look;
        private readonly Dictionary<int, Vector2> _attackFrom = new Dictionary<int, Vector2>();
        private CastleSnapshot _preWaveSnapshot;
        private readonly List<CellShape> _breachShapes = new List<CellShape>();
        private int _piecesLost;
        private int _waveIndex;
        private bool _ready;

        /// <summary>The one phase state machine. Other systems subscribe to <see cref="PhaseMachine.PhaseChanged"/>.</summary>
        public PhaseMachine Phases => _phases ?? (_phases = new PhaseMachine());

        /// <summary>The placement controller this director locks during Test.</summary>
        public BlockPlacementController Placement => _placement;

        /// <summary>The wave spawner; Story 006 reads <see cref="WaveSpawner.Alive"/> and calls <see cref="Walker.Kill"/>.</summary>
        public WaveSpawner Spawner => _spawner;

        /// <summary>Block and keep health. Null until the castle exists.</summary>
        public HealthModel Health => _health;

        /// <summary>The enemy path the next walkers follow.</summary>
        public EnemyPath CurrentPath => _tracker.Current;

        /// <summary>The siege art tuning (story 010). Null until the castle exists.</summary>
        public SiegeLookSettings Look => _look;

        /// <summary>
        /// The side the walkers struck the cell in grid quad <paramref name="quadIndex"/> from this wave: a unit vector in
        /// grid XZ pointing from the cell toward the attackers. False when nothing struck it (the rubble apron then has no side).
        /// </summary>
        public bool TryGetAttackDirection(int quadIndex, out Vector2 direction)
        {
            direction = Vector2.zero;
            if (!_attackFrom.TryGetValue(quadIndex, out Vector2 sum) || sum.sqrMagnitude < 1e-6f) return false;
            direction = sum.normalized;
            return true;
        }

        /// <summary>Blocks the walkers destroyed during the current or last wave (read by the Review report; reset when a wave starts).</summary>
        public int PiecesLost => _piecesLost;

        /// <summary>What each block or gate destroyed by walkers in the current or last wave was, in order (one entry per breach).</summary>
        public IReadOnlyList<CellShape> BreachShapes => _breachShapes;

        /// <summary>The end screen the player has to deal with, if any.</summary>
        public SiegeEndState EndState
        {
            get => _endState;
            private set
            {
                if (_endState == value) return;
                _endState = value;
                EndStateChanged?.Invoke(value);
            }
        }

        private SiegeEndState _endState;

        /// <summary>Raised when <see cref="EndState"/> changes (the lighting follows it: story 009a).</summary>
        public event Action<SiegeEndState> EndStateChanged;

        /// <summary>
        /// Whether the player can put the castle back to how it stood when the last wave started: a wave has been
        /// started, the wave is not running, and no win screen is up. Never happens by itself.
        /// </summary>
        public bool CanRestoreCastle =>
            _preWaveSnapshot != null && Phases.Current != GamePhase.Test && EndState != SiegeEndState.RunWon;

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
            Material walkerMaterial, TextAsset lookData)
        {
            _lookData = lookData;
            _placement = placement;
            _grid = grid;
            _waveData = waveData;
            _walkerMaterial = walkerMaterial;
        }

        /// <summary>The Test button: start the next wave. Only valid in Build.</summary>
        public bool StartWave()
        {
            if (!_ready || !Phases.TryTransition(GamePhase.Test)) return false;
            _preWaveSnapshot = _placement.State.Capture();
            _placement.State.FreezeColumns(); // story 013: no new column while the wave runs; broken ones stay broken
            _piecesLost = 0;
            _breachShapes.Clear();
            _attackFrom.Clear(); // aprons and damaged faces show where this wave attacked from
            _spawner.StartWave(_waves.Waves[_waveIndex]);
            return true;
        }

        /// <summary>
        /// The player-chosen full reset: every block and the keep go back to the pre-wave snapshot and all health is
        /// full. One undoable step. Returns false when there is no snapshot or the wave is running.
        /// </summary>
        public bool RestoreCastle()
        {
            if (!CanRestoreCastle) return false;
            _placement.State.Restore(_preWaveSnapshot);
            _health.ResetAll();
            return true;
        }

        /// <summary>Dismiss the lose screen and go back to Build with the castle as the wave left it.</summary>
        public void AcknowledgeLoss()
        {
            if (EndState != SiegeEndState.WaveLost) return;
            EndState = SiegeEndState.None;
            RefreshEditingLock();
            Continue();
        }

        /// <summary>
        /// The win screen restart: reload the scene for a fresh run. A scene outside the build list has no build index,
        /// so it is reloaded by path (the preview build lists its scene in the editor build settings).
        /// </summary>
        public void RestartRun()
        {
            if (EndState != SiegeEndState.RunWon) return;
            Scene scene = SceneManager.GetActiveScene();
            if (scene.buildIndex >= 0) SceneManager.LoadScene(scene.buildIndex);
            else SceneManager.LoadScene(scene.path);
        }

        /// <summary>The Continue button: leave Review for Build, ready for the next wave.</summary>
        public bool Continue() => _ready && Phases.TryTransition(GamePhase.Build);

        /// <summary>The health model calls this when the keep is destroyed: the wave ends at once and the same wave is offered again.</summary>
        public void NotifyKeepDestroyed()
        {
            if (_ready && Phases.Current == GamePhase.Test) EndWave(WaveOutcome.KeepDestroyed);
        }

        private void Awake() => Phases.PhaseChanged += OnPhaseChanged;

        private void RefreshEditingLock()
        {
            if (_placement != null) _placement.SetEditingAllowed(Phases.BuildingAllowed && EndState == SiegeEndState.None);
        }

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
            if (_health != null) _health.Dispose();
            if (_tracker != null)
            {
                _tracker.PathChanged -= OnPathChanged;
                _tracker.Dispose();
            }
        }

        private void Initialise()
        {
            _waves = WaveSet.Parse(_waveData.text);
            _look = SiegeLookSettings.Parse(_lookData.text);
            _tracker = new EnemyPathTracker(_placement.VertexState, _pathSettings);
            _tracker.PathChanged += OnPathChanged;
            _health = new HealthModel(_placement.State, _waves.Health);
            _health.KeepDestroyed += NotifyKeepDestroyed;
            _spawner = new WaveSpawner(_waves.Walker, _look.Walker, _walkerMaterial, _grid.transform, _grid.Data,
                () => _tracker.Current, OnStrike);
            RefreshEditingLock();
            _ready = true;

            // Launch arguments for run-and-observe: "--siege-phase test" starts wave 1 immediately;
            // "--siege-demo damage|lose|win|fire|far|late-damage[-test|-review]|damage-review|breach-review|tower-marks[-next]" stages a look for a screenshot.
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == PhaseArgument && args[i + 1] == "test") StartWave();
                if (args[i] == DemoArgument) StageDemo(args[i + 1]);
            }
        }

        private void StageDemo(string demo)
        {
            switch (demo)
            {
                case "damage": StageDamagedCastle(); break;
                case "lose": // the real flow: start the wave, then the keep takes all its health at once
                    StartWave();
                    _health.Damage(_placement.State.KeepCell, _health.KeepMaxHealth);
                    break;
                case "win":
                    EndState = SiegeEndState.RunWon;
                    RefreshEditingLock();
                    break;
                case "late-damage": // screenshot aid: damage the castle once --lighting-castle has finished building it
                    StartCoroutine(DamageWhenCastleSettles(GamePhase.Build));
                    break;
                case "late-damage-test": // the same, then the wave starts: crack rims on
                    StartCoroutine(DamageWhenCastleSettles(GamePhase.Test));
                    break;
                case "late-damage-review": // the same, then the wave is over: Review, rims off
                    StartCoroutine(DamageWhenCastleSettles(GamePhase.Review));
                    break;
                case "damage-review": // damage on the bare board, then Review
                    StageDamagedCastle();
                    StartWave();
                    EndWave(WaveOutcome.Cleared);
                    break;
                case "far": // the wave, with the camera at the far distance (~6 units) on the middle of the path
                    StartWave();
                    FrameDemo(_tracker.Current.Steps[_tracker.Current.Steps.Count / 2].VertexIndex, FarCameraDistance, 50f);
                    break;
                case "fire": // a tower three blocks tall beside the enemy path, then the wave: towers firing
                    StageFiringTower();
                    StartWave();
                    break;
                case "breach-review": // one breach where the path breaks in, then Review from overhead (brief goal)
                    StartCoroutine(BreachWhenCastleSettles());
                    break;
                case "tower-marks": // story 012: towers with 0, some and capped kills, in Review
                    StartCoroutine(TowerMarksDemo(false));
                    break;
                case "tower-marks-next": // the same, then the next wave starts and clears them
                    StartCoroutine(TowerMarksDemo(true));
                    break;
                default: // story 013: overhang-bridge|raised-house|long-overhang|column-fall[-before]|aqueduct
                    if (System.Array.IndexOf(OverhangDemoStage.Demos, demo) >= 0)
                        gameObject.AddComponent<OverhangDemoStage>().Begin(this, _grid, demo);
                    break;
            }
        }

        // Waits for --lighting-castle, breaches the first wall or gate on the enemy path from the side the path arrives
        // from, ends the wave and frames the breach from overhead: the Review view the player reads it in.
        private System.Collections.IEnumerator BreachWhenCastleSettles()
        {
            int last = -1, stable = 0;
            while (stable < 30)
            {
                int count = 0;
                foreach (var _ in _placement.State.Blocks) count++;
                stable = count == last && count > 1 ? stable + 1 : 0;
                last = count;
                yield return null;
            }
            StartWave();
            IReadOnlyList<PathStep> steps = _tracker.Current.Steps;
            CastleState castle = _placement.State;
            for (int i = 1; i < steps.Count; i++)
            {
                // The wall or gate the path breaks through; on a path through an open gap, the first block beside it.
                int quad = -1, from = steps[i - 1].VertexIndex;
                if (steps[i].Kind == PathCellKind.Wall || steps[i].Kind == PathCellKind.Gate) quad = steps[i].VertexIndex;
                else
                    for (int side = 0; side < 4 && quad < 0; side++)
                    {
                        int next = castle.Topology.GetNeighbor(steps[i].VertexIndex, side);
                        if (next >= 0 && next != castle.KeepCell.QuadIndex && !IsFreeGround(castle, next)) quad = next;
                    }
                if (quad < 0) continue;
                if (quad != steps[i].VertexIndex) from = steps[i].VertexIndex;
                Vector2 fromAttackers = QuadCentre(from) - QuadCentre(quad);
                OnStrike(quad, _health.MaxHealthOf(new CellAddress(quad, 0)), fromAttackers.normalized);
                FrameDemo(quad, 9f, 30f, 85f);
                break;
            }
            EndWave(WaveOutcome.Cleared);
        }

        // Waits until the block count has not changed for 30 frames (and is above the keep alone), then damages it.
        private System.Collections.IEnumerator DamageWhenCastleSettles(GamePhase finalPhase)
        {
            int last = -1, stable = 0;
            while (stable < 30)
            {
                int count = 0;
                foreach (var _ in _placement.State.Blocks) count++;
                stable = count == last && count > 1 ? stable + 1 : 0;
                last = count;
                yield return null;
            }
            StageDamagedCastle();
            if (finalPhase == GamePhase.Build) yield break;
            StartWave();
            if (finalPhase == GamePhase.Review) EndWave(WaveOutcome.Cleared);
        }

        // Stacks blocks on an isolated ground quad next to the middle of the current path (isolated, so it is a tower).
        private void StageFiringTower()
        {
            CastleState castle = _placement.State;
            string typeId = null;
            foreach (BlockDefinition definition in _placement.Palette.Definitions)
                if (definition.Id != castle.KeepTypeId) { typeId = definition.Id; break; }

            IReadOnlyList<PathStep> steps = _tracker.Current.Steps;
            var onPath = new HashSet<int>();
            foreach (PathStep step in steps) onPath.Add(step.VertexIndex);
            for (int i = 0; i < steps.Count; i++)
            {
                int along = (steps.Count / 2 + i) % steps.Count;
                for (int side = 0; side < 4; side++)
                {
                    int quad = castle.Topology.GetNeighbor(steps[along].VertexIndex, side);
                    if (quad < 0 || onPath.Contains(quad) || !IsFreeGround(castle, quad)) continue;
                    bool isolated = true;
                    for (int around = 0; around < 4; around++)
                    {
                        int next = castle.Topology.GetNeighbor(quad, around);
                        if (next >= 0 && !IsFreeGround(castle, next)) isolated = false;
                    }
                    if (!isolated) continue;
                    for (int level = 0; level < castle.MaximumHeightSteps - 1; level++)
                        castle.TryPlace(new CellAddress(quad, level), typeId);
                    FrameDemo(quad, 7f, 30f);
                    return;
                }
            }
        }

        // Screenshot aid for story 012: every few frames of the castle settling and of the towers being drawn.
        private const int DemoSettleFrames = 5;
        private const int DemoTowerBlocks = 3;
        private const float DemoMarksDistance = 7f, DemoMarksYaw = 30f, DemoMarksPitch = 60f;
        // Kills given to each staged tower, in order along the path; -1 is a tower that never fired.
        private static readonly int[] DemoMarkKills = { -1, 0, 2, 7 };

        // Waits until the block count has not changed for 30 frames (and is above the keep alone).
        private System.Collections.IEnumerator WaitForSettledCastle()
        {
            int last = -1, stable = 0;
            while (stable < 30)
            {
                int count = CountBlocks();
                stable = count == last && count > 1 ? stable + 1 : 0;
                last = count;
                yield return null;
            }
        }

        // "tower-marks": towers with no marks, soot only, 2 kills and a capped count, shown in Review.
        // "tower-marks-next": the same, then the next wave starts, which clears them. Marks go on through the controller's public path.
        private System.Collections.IEnumerator TowerMarksDemo(bool thenNextWave)
        {
            yield return WaitForSettledCastle();
            List<(int Quad, int PathQuad)> towers = StageDemoTowers();
            if (towers.Count == 0) yield break;
            for (int i = 0; i < DemoSettleFrames; i++) yield return null; // the tower pieces are drawn after the castle changes
            StartWave(); // starting a wave clears marks, so mark after it
            var fire = FindFirstObjectByType<TowerFireController>();
            Vector2 centre = Vector2.zero;
            for (int i = 0; i < towers.Count; i++)
            {
                centre += QuadCentre(towers[i].Quad);
                if (DemoMarkKills[i] < 0) continue;
                Vector2 towardPath = QuadCentre(towers[i].PathQuad) - QuadCentre(towers[i].Quad);
                fire.MarkFirstShot(towers[i].Quad, _grid.transform.TransformDirection(new Vector3(towardPath.x, 0f, towardPath.y)));
                for (int kill = 0; kill < DemoMarkKills[i]; kill++) fire.AddKillMark(towers[i].Quad);
            }
            FrameDemoAt(centre / towers.Count, DemoMarksDistance, DemoMarksYaw, DemoMarksPitch);
            EndWave(WaveOutcome.Cleared);
            if (!thenNextWave) yield break;
            for (int i = 0; i < DemoSettleFrames; i++) yield return null;
            Continue();
            StartWave();
        }

        // Builds isolated towers on free ground beside the middle of the path, as StageFiringTower does, one per entry of DemoMarkKills.
        private List<(int Quad, int PathQuad)> StageDemoTowers()
        {
            CastleState castle = _placement.State;
            string typeId = null;
            foreach (BlockDefinition definition in _placement.Palette.Definitions)
                if (definition.Id != castle.KeepTypeId) { typeId = definition.Id; break; }

            var towers = new List<(int Quad, int PathQuad)>();
            IReadOnlyList<PathStep> steps = _tracker.Current.Steps;
            var onPath = new HashSet<int>();
            foreach (PathStep step in steps) onPath.Add(step.VertexIndex);
            for (int i = 0; i < steps.Count; i++)
            {
                int along = (steps.Count / 2 + i) % steps.Count;
                for (int side = 0; side < 4; side++)
                {
                    int quad = castle.Topology.GetNeighbor(steps[along].VertexIndex, side);
                    if (quad < 0 || onPath.Contains(quad) || !IsFreeGround(castle, quad)) continue;
                    bool isolated = true;
                    for (int around = 0; around < 4; around++)
                    {
                        int next = castle.Topology.GetNeighbor(quad, around);
                        if (next >= 0 && !IsFreeGround(castle, next)) isolated = false;
                    }
                    if (!isolated) continue;
                    for (int level = 0; level < DemoTowerBlocks; level++)
                        castle.TryPlace(new CellAddress(quad, level), typeId);
                    towers.Add((quad, steps[along].VertexIndex));
                    if (towers.Count == DemoMarkKills.Length) return towers;
                }
            }
            return towers;
        }

        private Vector2 QuadCentre(int quadIndex)
        {
            int[] quad = _grid.Data.Quads[quadIndex];
            Vector2 centre = Vector2.zero;
            for (int i = 0; i < 4; i++) centre += _grid.Data.Vertices[quad[i]];
            return centre * 0.25f;
        }

        // Screenshot framing for the demos: orbit the camera around a quad at the given distance.
        private void FrameDemo(int quadIndex, float distance, float yaw, float pitch = 50f) =>
            FrameDemoAt(QuadCentre(quadIndex), distance, yaw, pitch);

        private void FrameDemoAt(Vector2 centre, float distance, float yaw, float pitch)
        {
            var orbit = FindFirstObjectByType<OrbitCamera>();
            if (orbit == null) return;
            var focus = new GameObject("Demo Tower Focus").transform;
            focus.position = _grid.transform.TransformPoint(new Vector3(centre.x, 0f, centre.y));
            orbit.SetTarget(focus);
            orbit.SetMinimumDistance(4f);
            orbit.SetView(yaw, pitch, distance);
        }

        private static bool IsFreeGround(CastleState castle, int quad) =>
            !castle.TryGetBlock(new CellAddress(quad, 0), out _);

        // Cycles the ground blocks through a chip, a crack and a breach, after taking the pre-wave snapshot.
        private void StageDamagedCastle()
        {
            CastleState castle = _placement.State;
            _preWaveSnapshot = castle.Capture();
            var ground = new List<CellAddress>();
            foreach (KeyValuePair<CellAddress, BlockRecord> block in castle.Blocks)
                if (block.Key.HeightStep == 0 && block.Value.TypeId != castle.KeepTypeId) ground.Add(block.Key);
            Vector2 keep = QuadCentre(castle.KeepCell.QuadIndex);
            for (int i = 0; i < ground.Count; i++)
            {
                // No walker struck these, so the staged attack comes from outside, away from the keep.
                _attackFrom[ground[i].QuadIndex] = (QuadCentre(ground[i].QuadIndex) - keep).normalized;
                float chipMid = (_waves.Health.ChipBelowFraction + _waves.Health.CrackBelowFraction) * 0.5f;
                float crackMid = _waves.Health.CrackBelowFraction * 0.5f;
                float remaining = i % 3 == 0 ? chipMid : i % 3 == 1 ? crackMid : 0f;
                _health.Damage(ground[i], (1f - remaining) * _health.MaxHealthOf(ground[i]));
            }
        }

        // Records the side of the strike before the damage, because a breach redraws its view as it happens.
        private void OnStrike(int quadIndex, float damage, Vector2 fromDirection)
        {
            _attackFrom.TryGetValue(quadIndex, out Vector2 sum);
            _attackFrom[quadIndex] = sum + fromDirection;
            if (quadIndex == _placement.State.KeepCell.QuadIndex)
            {
                _health.DamageAt(quadIndex, damage);
                return;
            }
            // A destroyed block takes the blocks stacked on it down too; the report counts all of them.
            var ground = new CellAddress(quadIndex, 0);
            CellShape shape = _placement.State.Classify(ground);
            if (shape == CellShape.Empty && _placement.State.IsColumn(ground)) shape = CellShape.Wall; // a support column
            int before = CountBlocks();
            if (!_health.DamageAt(quadIndex, damage)) return;
            _piecesLost += Mathf.Max(1, before - CountBlocks());
            _breachShapes.Add(shape);
        }

        private int CountBlocks()
        {
            int count = 0;
            foreach (var _ in _placement.State.Blocks) count++;
            return count;
        }

        private void EndWave(WaveOutcome outcome)
        {
            _spawner.Abort();
            bool lastWaveCleared = outcome == WaveOutcome.Cleared && _waveIndex == WaveCount - 1;
            if (outcome == WaveOutcome.KeepDestroyed)
            {
                _health.RestoreKeep(); // the castle stays as the wave left it; only the keep heals
                EndState = SiegeEndState.WaveLost;
            }
            else if (lastWaveCleared) EndState = SiegeEndState.RunWon;
            if (outcome == WaveOutcome.Cleared && _waveIndex < WaveCount - 1) _waveIndex++;
            WaveEnded?.Invoke(outcome);
            if (lastWaveCleared) AllWavesCleared?.Invoke();
            Phases.TryTransition(GamePhase.Review);
        }

        private void OnPathChanged(EnemyPath path) => _spawner.Repath(path);

        private void OnPhaseChanged(GamePhase previous, GamePhase next)
        {
            RefreshEditingLock();
            if (previous == GamePhase.Test) _placement.State.ThawColumns(); // columns follow occupancy again
            if (next == GamePhase.Review && _spawner != null) _spawner.ClearFallen(); // defeated walkers stay down until Review
        }
    }
}
