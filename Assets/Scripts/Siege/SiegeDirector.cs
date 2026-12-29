using System;
using CastleArchitect.Building;
using CastleArchitect.DualGrid;
using CastleArchitect.Grid;
using CastleArchitect.Mode;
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

    /// <summary>How a Sandbox attack ended (story 078): the report says which.</summary>
    public enum SandboxAttackEnd
    {
        /// <summary>No attack has ended yet (none started, or one is running).</summary>
        None,
        /// <summary>The keep fell.</summary>
        KeepFell,
        /// <summary>The player pressed Stop: the units still on the field or still to come were removed.</summary>
        Stopped,
        /// <summary>Every unit was killed or left the field.</summary>
        AllDown
    }

    /// <summary>Which end screen, if any, the player has to deal with before playing on (Brief MVP feature 6).</summary>
    public enum SiegeEndState
    {
        /// <summary>No end screen.</summary>
        None,
        /// <summary>The wave was lost: the lose screen is up. Dismissing it returns to Build.</summary>
        WaveLost,
        /// <summary>Every wave was survived: the win screen is up. It offers a restart.</summary>
        RunWon,
        /// <summary>
        /// Siege (story 082): the keep fell and the endless run is over. The end of run screen shows the score and the best;
        /// it offers a new run.
        /// </summary>
        RunOver
    }

    /// <summary>
    /// Runs the Build/Test/Review round (Brief MVP feature 5): owns the <see cref="PhaseMachine"/>, the path tracker
    /// and the wave spawner, and locks block placement outside Build and Review.
    /// </summary>
    public sealed class SiegeDirector : MonoBehaviour
    {
        private const string PhaseArgument = "--siege-phase";
        private const string DemoArgument = "--siege-demo";
        private const string OverhangArgument = "--overhang-demo";
        private const string PathPreviewDemoArgument = "--path-preview-demo";
        private const string PathPreviewValidateArgument = "--path-preview-validate";
        private const string GatehouseDemoArgument = "--gatehouse-demo";
        private const string GatehouseValidateArgument = "--gatehouse-validate";
        private const string KeepDemoArgument = "--keep-demo";
        private const string KeepValidateArgument = "--keep-validate";
        private const string WallWalkArgument = "--wall-walk-demo";
        private const string HouseRoofArgument = "--house-roof-demo";
        private const string HouseRoofCheckArgument = "--house-roof-check";
        private const string CutawayArgument = "--cutaway";
        private const string DecorDemoArgument = "--decor-demo";
        private const string MoatDemoArgument = "--moat-demo";
        private const string CreditsDemoArgument = "--credits-demo"; // story 080 evidence
        private const string BetweenWavesDemoArgument = "--between-waves-demo"; // story 082 evidence
        private const string BestScoreFileArgument = "--best-score-file"; // story 082: keep the best score elsewhere (checks)
        private const float FarCameraDistance = 6f; // the far camera of art bible 3.3
        private const string UnitPlaceholdersArgument = "--unit-placeholders"; // story 076: the placeholder looks, for the draw-call baseline

        [SerializeField] private BlockPlacementController _placement;
        [SerializeField] private GridRenderer _grid;
        [SerializeField] private TextAsset _waveData;
        [SerializeField] private Material _walkerMaterial;
        [SerializeField] private TextAsset _lookData;
        [SerializeField] private TextAsset _economyData; // story 080: Assets/Data/Siege/EconomyData.json, read in Siege only
        [SerializeField] private TextAsset _rewardData;  // story 083: Assets/Data/Siege/RewardData.json; the rewards work in both modes, offers only in Siege
        private const string RewardsDemoArgument = "--rewards-demo"; // story 083 evidence stage
        private const string RewardsArgument = "--rewards"; // story 083 check aid: "--rewards tower_damage:2,splash" starts the run holding them
        private RunRewards _rewards;
        private RewardOffer _offer;
        private EconomySettings _baseEconomy; // the economy file's prices, before a reward changes them
        [SerializeField] private Material _decorMaterial;
        [SerializeField] private Material _decorGlowMaterial;

        /// <summary>Story 077: the decor's matte material (GPU instancing on), from which the house smoke takes its own; null in a preview without decor.</summary>
        internal Material DecorMaterial => _decorMaterial;

        /// <summary>Story 077: the torch flame material (GPU instancing on), which the house flames share; null in a preview without decor.</summary>
        internal Material DecorGlowMaterial => _decorGlowMaterial;
        [SerializeField] private UnitModelSet _unitModels; // story 076: Assets/Data/Siege/UnitModels.asset; null keeps the placeholder looks
        [SerializeField] private PathfindingSettings _pathSettings = new PathfindingSettings();

        private PhaseMachine _phases;
        private WaveSet _waves;
        private EnemyPathTracker _tracker;
        private WaveSpawner _spawner;
        private HealthModel _health;
        private SiegeLookSettings _look;
        private readonly Dictionary<int, Vector2> _attackFrom = new Dictionary<int, Vector2>();
        private VertexCastleSnapshot _preWaveSnapshot;
        private readonly List<CellShape> _breachShapes = new List<CellShape>();
        private int _piecesLost;
        private int _bridgesFallen;
        private int _walkersKilled;
        private BossChallenge _challenge;          // story 085: the running boss wave's, fixed when Test started
        private ChallengeResult? _lastChallenge;   // story 085: the last survived boss wave's, for the Review report
        private ChallengeKind? _nextChallenge;     // story 085: the draw for wave index _nextChallengeWave, on the castle as it is
        private int _nextChallengeWave = -1;       // -1: draw again (the wave number or the castle changed)
        private int _waveIndex;
        private bool _customWave; // a wave started by StartWaveForDemo: it moves neither the wave number nor the win
        private bool _ready;
        private RunSettings _run;
        private WaveGenerator _generator;   // story 084: the endless waves; null in Sandbox and without the endless block
        private GeneratedWave _plan;        // the generated next wave, kept until the wave number changes
        private WaveDefinition _generated;  // _plan with sides; null again after any castle change
        private CreditLedger _ledger;
        private string _strikerType; // story 087: the archer type while its shot strikes
        private SiegeRun _score;
        private BetweenWaves _betweenWaves;
        // Story 082: the run a New run or Retry this board asked for, read by the reloaded scene's director in Awake.
        private static RunSettings s_nextRun;
        // Story 086: the saved run Continue asked for, read by the reloaded scene's director in Awake, and this director's copy.
        private static string s_resumeJson;
        private string _resumeJson;
        private bool _runSaved; // story 086: this run has a save (it autosaved, or was continued); a leave may then replace it
        private const string ContinueArgument = "--continue";          // story 086: launch straight into the saved run
        private const string RunSaveFileArgument = "--run-save-file";   // story 086: keep the run save elsewhere (checks)
        private int _climbLimit = int.MaxValue; // story 073: walls taller than this, in block levels, are not climbed
        private float _meanEdge;                // story 073: average grid edge length, to price a climb from its time
        private readonly List<int> _towerPoints = new List<int>(); // story 073: what archers aim at; re-derived after a castle change
        private bool _towerPointsStale = true;
        private PathGraph _pathGraph;           // story 074: the castle read once for raid and return searches; null after any change
        private readonly Dictionary<(int Goal, UnitStats Stats), PathField> _fields =
            new Dictionary<(int, UnitStats), PathField>(); // story 074: routes to each raid goal (or the keep), for _pathGraph's castle
        private TowerFireController _fire;      // story 073: flies the archers' shots with the tower shot's look
        private WaveDefinition _nextWaveForDemo; // story 073: the wave the path preview plans for, in place of the preset's next
        private BoardSides _boardSides;          // story 075: the six sides of the board
        private int[] _attackSides;              // story 075: the sides set from outside, or null
        private WaveFormation _attackFormation;  // story 075: one group per side of _attackSides, or null
        private DistractionField _distraction;   // story 074: raids; null for an old-format wave file
        private SandboxAttack _sandbox;          // story 078: the Sandbox attack setup; null in Siege
        private WaveDefinition _sandboxWave;     // story 078: _sandbox as a wave, rebuilt when its version moves; null at 0 units
        private WaveDefinition _sandboxPreview;  // story 078: one unit, so the path preview still shows a route at 0 units
        private int _sandboxSynced = -1;         // story 078: the setup version _sandboxWave and the attack sides follow; -1 resyncs
        private readonly List<int> _sandboxSides = new List<int>();
        private bool _sandboxAttack;             // story 078: the running or last wave is a Sandbox attack
        private SandboxAttackEnd _attackEnd;
        private float _attackSeconds;            // story 078: time the attack has run (frozen under Pause, time scale 0)
        private int _refusalFrame = -1;          // story 078: AttackRefusal is worked out once per frame
        private string _refusal;
        private const string SandboxDemoArgument = "--sandbox-demo"; // story 078 evidence and checks
        // Story 074: the threshold stream of a wave started by StartWaveForDemo (a preset wave uses its index), so a staged check repeats.
        private const int CustomWaveSeed = 74;

        /// <summary>
        /// Story 074: the distraction field that turns units aside to raid buildings, ticked during Test. Null until the castle exists,
        /// and for a wave file in the format before story 071 (no distraction).
        /// </summary>
        public DistractionField Distraction => _distraction;

        /// <summary>
        /// Story 073 check and screenshot aid: plan the path preview for <paramref name="wave"/> instead of the preset's next wave (null
        /// goes back to the preset). Starts nothing.
        /// </summary>
        public void ShowNextWaveForDemo(WaveDefinition wave) => _nextWaveForDemo = wave;

        /// <summary>
        /// Story 084 check and screenshot aid: make wave number <paramref name="wave"/> (from 1) the next one without playing the ones
        /// before. Only in Build; the score and the credits stay as they are.
        /// </summary>
        public bool SkipToWaveForDemo(int wave)
        {
            if (!_ready || Phases.Current != GamePhase.Build || wave < 1) return false;
            _waveIndex = wave - 1;
            return true;
        }

        /// <summary>
        /// Story 084: the wave the previews show and <see cref="StartWave()"/> starts (the one of <see cref="ShowNextWaveForDemo"/> in
        /// its place when set), before the attack sides replace its formation. The same object until the wave number or the castle
        /// changes. Null until the castle exists.
        /// </summary>
        public WaveDefinition NextWaveDefinition => NextWave();

        /// <summary>
        /// Story 085: the challenge <see cref="StartWave()"/> would carry now, for the next-wave panel: null unless the next wave is
        /// a boss wave of a Siege run with the <c>challenges</c> settings. Drawn again when the castle changes
        /// (<see cref="BossChallenge.Draw"/>) and fixed when Test starts. A staged preview wave carries none.
        /// </summary>
        public ChallengeKind? NextChallenge
        {
            get
            {
                if (!_ready || _nextWaveForDemo != null || _sandbox != null) return null;
                if (_nextChallengeWave != _waveIndex)
                {
                    _nextChallenge = ChallengeFor(UpcomingWave());
                    _nextChallengeWave = _waveIndex;
                }
                return _nextChallenge;
            }
        }

        /// <summary>
        /// Story 085: how the challenge of the boss wave just survived ended, for the Review report; null after any other wave.
        /// </summary>
        public ChallengeResult? LastChallenge => _lastChallenge;

        private ChallengeKind? ChallengeFor(WaveDefinition wave) =>
            IsSiege && wave.IsBoss && _ledger != null && _ledger.Economy.HasChallenges
                ? BossChallenge.Draw(_run.Seed, _waveIndex + 1, _placement.VertexState)
                : (ChallengeKind?)null;

        /// <summary>Story 084: the endless wave generator of this run; null in Sandbox and for a wave file without <c>endless</c>.</summary>
        public WaveGenerator Generator => _generator;

        /// <summary>Story 075: the six sides of the board, which the attack sides and formations name. Null until the castle exists.</summary>
        public BoardSides BoardSides => _boardSides;

        /// <summary>
        /// Story 075 AC-3: the attack sides set from outside (<see cref="TrySetAttackSides"/>), or null when none are set and each wave
        /// comes in the formation of its data.
        /// </summary>
        public IReadOnlyList<int> AttackSides => _attackSides;

        /// <summary>
        /// Why the last <see cref="StartWave()"/> or <see cref="StartWaveForDemo"/> was refused, in plain words; null after a start that
        /// went ahead (story 075).
        /// </summary>
        public string LastStartRefusal { get; private set; }

        /// <summary>
        /// Story 075 AC-3 (story 078, Sandbox): make every wave started from now on come as one group per side of
        /// <paramref name="sides"/> (each 0 to 5, see <see cref="Pathfinding.BoardSides"/>), in place of its data formation; the mix is
        /// split evenly over the groups and they all start within <c>formation_window</c>. Null or empty clears it. Refused, changing
        /// nothing, when a side is not 0 to 5, comes twice, or has no reachable spawn point (<see cref="IsSideReachable"/>);
        /// <paramref name="reason"/> then names the side in plain words.
        /// </summary>
        public bool TrySetAttackSides(IReadOnlyList<int> sides, out string reason)
        {
            reason = null;
            if (sides == null || sides.Count == 0)
            {
                _attackSides = null;
                _attackFormation = null;
                return true;
            }
            if (!_ready)
            {
                reason = "The board is not ready yet.";
                return false;
            }
            if (!_boardSides.TryValidate(sides, _placement.VertexState, RouteFrom, out reason)) return false;
            _attackSides = new int[sides.Count];
            for (int i = 0; i < sides.Count; i++) _attackSides[i] = sides[i];
            _attackFormation = WaveFormation.FromSides(_attackSides, _waves.FormationWindow);
            return true;
        }

        /// <summary>
        /// Story 075 AC-3: whether units can come from <paramref name="side"/> now: it is 0 to 5, its edge is not all rock, and water
        /// does not cut its route off. <paramref name="reason"/> says why not, naming the side; null when reachable.
        /// </summary>
        public bool IsSideReachable(int side, out string reason)
        {
            if (!_ready)
            {
                reason = "The board is not ready yet.";
                return false;
            }
            return _boardSides.IsReachable(_placement.VertexState, side, RouteFrom, out reason);
        }

        /// <summary>
        /// Story 075: the walkers' route from <paramref name="side"/> (0 to 5); <see cref="Pathfinding.BoardSides.Any"/> is
        /// <see cref="CurrentPath"/>. The same object until the castle changes.
        /// </summary>
        public EnemyPath RouteFrom(int side) => _tracker.CurrentFrom(side);

        /// <summary>
        /// Story 075 AC-4: fill <paramref name="sides"/> with the sides the next wave comes from (the wave <see cref="StartWave()"/>
        /// would start, or the one of <see cref="ShowNextWaveForDemo"/>, with the attack sides applied): one entry per side that has a
        /// group, in group order, <see cref="Pathfinding.BoardSides.Any"/> for a group from any side. Allocates nothing.
        /// </summary>
        public void GetNextWaveSides(List<int> sides)
        {
            sides.Clear();
            WaveDefinition next = NextWave();
            if (next == null) return;
            IReadOnlyList<FormationGroup> groups = (_attackFormation ?? next.Formation).Groups;
            for (int g = 0; g < groups.Count; g++) // indexed: foreach over the interface would allocate every frame
                if (!sides.Contains(groups[g].Side)) sides.Add(groups[g].Side);
        }

        // The wave the next StartWave() starts, or the demo's; in Sandbox the attack setup's (story 078); null before the castle exists.
        private WaveDefinition NextWave() =>
            !_ready ? null : _nextWaveForDemo ?? (_sandbox != null ? SandboxWave() : UpcomingWave());

        // Story 084 AC-4: the one source of the wave StartWave() starts, for the previews too. The generated wave's sides depend on
        // which sides are reachable, so it is put together again after a castle change.
        private WaveDefinition UpcomingWave()
        {
            if (_generator == null) return _waves.Waves[SiegeRun.PresetIndex(_waveIndex, WaveCount)]; // stories 071, 082
            if (_plan == null || _plan.Number != _waveIndex + 1)
            {
                _plan = _generator.Generate(_waveIndex + 1);
                _generated = null;
            }
            return _generated ?? (_generated = _plan.Arriving(
                side => _boardSides.IsReachable(_placement.VertexState, side, RouteFrom, out _), _waves.FormationWindow));
        }

        /// <summary>
        /// Story 078: whether this run follows the Sandbox rules: building without limit or cost, one attack staged from
        /// <see cref="AttackSetup"/> at a time, free repairs, and Reset to the castle before the attack.
        /// </summary>
        public bool IsSandbox => _run != null && _run.Mode == GameMode.Sandbox;

        /// <summary>
        /// Story 078: the Sandbox attack setup (counts per unit type and sides), kept for the next attack while the run lasts. Null in
        /// Siege and until the castle exists. Change it from the HUD; the path preview follows it.
        /// </summary>
        public SandboxAttack AttackSetup => _sandbox;

        /// <summary>Story 078: whether a Sandbox attack is running (Test, started by <see cref="StartAttack"/>).</summary>
        public bool AttackRunning => _sandboxAttack && Phases.Current == GamePhase.Test;

        /// <summary>Story 078: how the last Sandbox attack ended; <see cref="SandboxAttackEnd.None"/> while one runs or before the first.</summary>
        public SandboxAttackEnd LastAttackEnd => _attackEnd;

        /// <summary>
        /// Story 078: seconds the running or last Sandbox attack has lasted. Once it ended, how long the keep held: the whole attack,
        /// or until the keep fell. Under Pause it does not move.
        /// </summary>
        public float AttackSeconds => _attackSeconds;

        /// <summary>Story 078: units of the running attack still on the field or still to come.</summary>
        public int UnitsLeft => _spawner == null ? 0 : _spawner.Alive.Count + _spawner.Unspawned;

        /// <summary>
        /// Story 078 AC-5: why <see cref="StartAttack"/> would be refused now, in plain words, or null when it would start: no unit,
        /// no side, not in Build, water or a closed wall cutting the keep off, or a chosen side that cannot be reached (named by its
        /// compass name, as the side chips). Worked out once per frame.
        /// </summary>
        public string AttackRefusal
        {
            get
            {
                if (_refusalFrame == Time.frameCount) return _refusal;
                _refusalFrame = Time.frameCount;
                return _refusal = WorkOutAttackRefusal();
            }
        }

        private string WorkOutAttackRefusal()
        {
            if (!_ready || _sandbox == null) return "The board is not ready yet.";
            string setup = _sandbox.Refusal;
            if (setup != null) return setup;
            if (Phases.Current != GamePhase.Build) return "An attack starts only from Build.";
            if (CutOffByWater) return "Water leaves the enemy no way to the keep.";
            if (ClosedWithoutGate) return ClosedWallLine();
            _sandbox.GetSides(_sandboxSides);
            foreach (int side in _sandboxSides)
                if (!IsSideReachable(side, out string reason)) return SandboxAttack.NameSides(reason);
            return null;
        }

        private string ClosedWallLine() => _placement.HoverPreview != null
            ? _placement.HoverPreview.Line(PlacementRefusal.ClosedWallNeedsGate) : PlacementRefusal.ClosedWallNeedsGate.ToString();

        // Story 078: the setup as a wave, and its sides as the attack sides, rebuilt only when the setup (or the castle's routes) changed.
        // A side that cannot be reached leaves the attack sides clear until it can; AttackRefusal names it.
        private WaveDefinition SandboxWave()
        {
            if (_sandbox.Version != _sandboxSynced)
            {
                _sandboxSynced = _sandbox.Version;
                _sandboxWave = _sandbox.ToWave();
                _sandbox.GetSides(_sandboxSides);
                if (!TrySetAttackSides(_sandbox.AnySide ? null : _sandboxSides, out _)) TrySetAttackSides(null, out _);
            }
            return _sandboxWave ?? _sandboxPreview;
        }

        /// <summary>
        /// Story 078, the Sandbox Attack button: start one attack of exactly the setup's units from its sides (Sandbox Build only). It
        /// moves no wave number. Refused, starting nothing, for the reasons of <see cref="AttackRefusal"/>; <see cref="LastStartRefusal"/>
        /// then says why. The attack ends when the keep falls, on <see cref="StopAttack"/>, or when every unit is down, into Review with
        /// the report.
        /// </summary>
        public bool StartAttack()
        {
            _refusalFrame = -1;
            string refusal = AttackRefusal;
            if (refusal != null)
            {
                LastStartRefusal = refusal;
                return false;
            }
            WaveDefinition wave = SandboxWave();
            _sandbox.GetSides(_sandboxSides);
            if (!TrySetAttackSides(_sandbox.AnySide ? null : _sandboxSides, out string reason))
            {
                LastStartRefusal = SandboxAttack.NameSides(reason);
                return false;
            }
            if (!StartWave(wave, true))
            {
                LastStartRefusal = SandboxAttack.NameSides(LastStartRefusal);
                return false;
            }
            _sandboxAttack = true;
            _attackEnd = SandboxAttackEnd.None;
            _attackSeconds = 0f;
            var mix = new System.Text.StringBuilder();
            foreach (WaveGroup group in wave.Mix) mix.Append(mix.Length > 0 ? ", " : "").Append(group.Count).Append(' ').Append(group.Type);
            Debug.Log("Sandbox attack: " + mix + " from " + (_sandbox.AnySide ? "any side" : "sides " + string.Join(",", _sandboxSides)));
            return true;
        }

        /// <summary>
        /// Story 078, Stop (S): end the running Sandbox attack now. The units still on the field or still to come are removed (not
        /// kills) and the report shows. False when no Sandbox attack runs.
        /// </summary>
        public bool StopAttack()
        {
            if (!AttackRunning) return false;
            _attackEnd = SandboxAttackEnd.Stopped;
            EndWave(WaveOutcome.Cleared);
            return true;
        }

        /// <summary>Story 078: whether Reset to before the attack is offered: Sandbox, in the report after an attack.</summary>
        public bool CanResetAttack => IsSandbox && Phases.Current == GamePhase.Review && CanRestoreCastle;

        /// <summary>
        /// Story 078, Reset to before the attack (Ctrl+R): put every block back as it stood when the attack started, with full health
        /// (as a reload of that castle), and go back to Build. False when it is not offered (<see cref="CanResetAttack"/>).
        /// </summary>
        public bool ResetAttack()
        {
            if (!CanResetAttack || !RestoreCastle()) return false;
            return Continue();
        }

        /// <summary>
        /// Story 073: the tallest wall, in block levels, a climber goes over; a taller one it breaks or goes round, as a walker. No limit
        /// by default; 0 makes a climber take the walkers' route. Set from outside (story 083's reward); units on the field re-route.
        /// </summary>
        public int ClimbLimit
        {
            get => _climbLimit;
            set
            {
                int limit = Mathf.Max(0, value);
                if (limit == _climbLimit) return;
                _climbLimit = limit;
                _fields.Clear(); // story 074: raid and return routes were searched with the old limit
                if (_spawner != null) _spawner.Repath((stats, side) => PathFor(stats, side));
            }
        }

        /// <summary>
        /// Story 073 AC-2: the climbers' route for the path preview, when the next wave has climbers coming from any side and their route
        /// differs from the walkers'; null otherwise. The same object until the castle or the climb rule changes.
        /// </summary>
        public EnemyPath ClimberRoute => ClimberRouteFrom(Pathfinding.BoardSides.Any);

        /// <summary>
        /// Story 075 AC-4: the climbers' route from <paramref name="side"/> for the path preview, when a group of the next wave on that side
        /// (attack sides applied) holds climbers and their route differs from the walkers' route from that side; null otherwise.
        /// </summary>
        public EnemyPath ClimberRouteFrom(int side)
        {
            WaveDefinition next = NextWave();
            if (next == null) return null;
            WaveFormation formation = _attackFormation ?? next.Formation;
            for (int m = 0; m < next.Mix.Count; m++) // indexed: called every frame for each side, foreach would allocate
            {
                WaveGroup entry = next.Mix[m];
                if (!_waves.Units.Has(entry.Type) || !_waves.Units[entry.Type].Climbs) continue;
                for (int g = 0; g < formation.Groups.Count; g++)
                {
                    if (formation.Groups[g].Side != side || formation.ShareOf(entry.Count, g) == 0) continue;
                    EnemyPath route = PathFor(_waves.Units[entry.Type], side);
                    return SameRoute(route, RouteFrom(side)) ? null : route;
                }
            }
            return null;
        }

        /// <summary>The one phase state machine. Other systems subscribe to <see cref="PhaseMachine.PhaseChanged"/>.</summary>
        public PhaseMachine Phases => _phases ?? (_phases = new PhaseMachine());

        /// <summary>The placement controller this director locks during Test.</summary>
        public BlockPlacementController Placement => _placement;

        /// <summary>Damage multiplier of the two towers flanking a gatehouse against walkers attacking it (<c>gatehouse_fire_bonus</c>).</summary>
        public float GatehouseFireBonus => RewardCombat.GatehouseFireBonus(_waves.GatehouseFireBonus, _rewards?.Modifiers);

        /// <summary>Whether the siege systems exist (the first frame the castle stands), so the run can be read and changed.</summary>
        public bool Ready => _ready;

        /// <summary>Story 079: whether rewards can be switched now: Sandbox, with reward data, and no attack running.</summary>
        public bool CanSwitchRewards => _ready && IsSandbox && _rewards != null && !AttackRunning;

        /// <summary>
        /// Story 079, the Sandbox reward list: switch the reward <paramref name="id"/> on (one stack) or off. It stays on until
        /// switched off and applies to the next attack as it does in Siege. False, changing nothing, outside Sandbox, while an
        /// attack runs, or for a reward Sandbox cannot switch (<see cref="SandboxScenario.CanSwitch"/>).
        /// </summary>
        public bool SwitchReward(string id, bool on)
        {
            if (!CanSwitchRewards || !SandboxScenario.CanSwitch(_rewards.Settings.Find(id))) return false;
            _rewards.Set(id, on ? 1 : 0);
            return true;
        }

        /// <summary>Story 079: the attack setup and switched-on rewards to save with the castle; null outside Sandbox.</summary>
        public CastleScenario CaptureScenario() =>
            _ready && IsSandbox ? SandboxScenario.Capture(_sandbox, _rewards) : null;

        /// <summary>
        /// Story 079: take a loaded scenario's attack setup and rewards, after its castle was restored, with every block and the
        /// keep at full health, so the same file gives the same attack. False, changing nothing, outside Sandbox or while an
        /// attack runs; <paramref name="skipped"/> counts the entries that could not be used.
        /// </summary>
        public bool TryApplyScenario(CastleScenario scenario, out int skipped)
        {
            skipped = 0;
            if (scenario == null || !_ready || !IsSandbox || AttackRunning) return false;
            skipped = SandboxScenario.Apply(scenario, _sandbox, _rewards);
            _health.ResetAll();
            return true;
        }

        /// <summary>
        /// Story 083: the rewards the run holds (null in a scene without <c>RewardData.json</c>). Both modes have them: Siege takes them
        /// from offers, Sandbox (story 079) switches them from outside with <see cref="RunRewards.Set"/>.
        /// </summary>
        public RunRewards Rewards => _rewards;

        /// <summary>Story 083: the offer after the last survived wave (Siege): open until a reward is taken, or until the next wave starts. Null when there is none.</summary>
        public RewardOffer Offer => _offer;

        /// <summary>Story 083: whether an offer waits for a pick. The HUD keeps Continue locked while it does (UX spec "Reward picker").</summary>
        public bool RewardPending => _offer != null && !_offer.Picked;

        /// <summary>Story 083: whether the player hid the picker to look at the castle (Esc); a new offer shows it again.</summary>
        public bool PickerHidden
        {
            get => _pickerHidden;
            set
            {
                if (_pickerHidden == value) return;
                _pickerHidden = value;
                RefreshEditingLock();
            }
        }

        private bool _pickerHidden;
        private bool _pickerWasShowing; // story 083: the picker showed at the last editing-lock refresh
        private int _pickerClosedFrame = -1; // the frame the picker closed in: building waits one frame, so its 1/2/3 or Esc stays the picker's

        /// <summary>
        /// Story 083 (owner, 2026-12-24): whether the reward picker is up, waiting for a pick. Building pauses meanwhile, so its keys
        /// 1, 2 and 3 pick a card and never switch the build tool too; "Look at the castle" or a pick lets building go on. Mending has
        /// its own input and is not paused.
        /// </summary>
        public bool PickerShowing => RewardPending && !_pickerHidden;

        /// <summary>
        /// Story 083: whether a unit type has appeared in the waves played so far, the next one included. A reward that needs a type
        /// (climbers, brutes and rams) is offered only once it has. With the endless waves of story 084 a type has appeared from the
        /// wave that introduces it (<c>first_wave</c>).
        /// </summary>
        public bool UnitTypeAppeared(string type)
        {
            if (_waves == null) return false;
            if (_generator != null) return _generator.Introduced(type, _waveIndex + 1);
            int last = SiegeRun.PresetIndex(_waveIndex, WaveCount);
            for (int i = 0; i <= last; i++)
                foreach (WaveGroup group in _waves.Waves[i].Mix)
                    if (group.Type == type) return true;
            return false;
        }

        // Story 083: the rewards changed. Everything they touch follows at once: health, unit speed, the climb limit and the prices.
        private void OnRewardsChanged()
        {
            RewardModifiers mods = _rewards.Modifiers;
            if (_health != null) _health.Rewards = mods;
            if (_spawner != null) _spawner.SpeedFactor = mods.UnitSpeedFactor;
            ClimbLimit = mods.ClimbLimit;
            _ledger?.SetEconomy(_baseEconomy.WithRewards(mods.HouseCostFactor, mods.RepairFactor));
        }

        /// <summary>The wave spawner; Story 006 reads <see cref="WaveSpawner.Alive"/> and calls <see cref="Walker.Kill"/>.</summary>
        public WaveSpawner Spawner => _spawner;

        /// <summary>Block and keep health. Null until the castle exists.</summary>
        public HealthModel Health => _health;

        /// <summary>Stats of every enemy type, from the wave data file (story 071). Null until the castle exists.</summary>
        public UnitRoster Units => _waves?.Units;

        /// <summary>The enemy path the next walkers follow.</summary>
        public EnemyPath CurrentPath => _tracker.Current;

        /// <summary>The siege art tuning (story 010). Null until the castle exists.</summary>
        public SiegeLookSettings Look => _look;

        /// <summary>The growing keep's storeys, cap and pennant pole geometry (story 023). Null until the castle exists.</summary>
        public KeepStoreyView KeepView { get; private set; }

        /// <summary>The automatic decor: pennants, banners, torches and trees (story 030). Null until the castle exists.</summary>
        public DecorView DecorView { get; private set; }

        /// <summary>
        /// Whether water leaves the enemy no way to the keep (story 029 AC-7). <see cref="StartWave"/> refuses while it is true, and
        /// the HUD says why. Always false for a castle without a moat; a route that breaks through walls is a way in.
        /// </summary>
        public bool CutOffByWater => _ready && EnemyPathfinder.IsCutOffByWater(_placement.VertexState, _tracker.Current);

        /// <summary>
        /// Story 081: a ring of blocks with no gate shuts the keep in (<see cref="GateRule"/>), in both modes. <see cref="StartWave"/>
        /// refuses while it is true and the HUD says why (<see cref="PlacementRefusal.ClosedWallNeedsGate"/>). False while
        /// <see cref="CutOffByWater"/> is, so the player reads one reason at a time.
        /// </summary>
        public bool ClosedWithoutGate => _ready && !CutOffByWater && _tracker.ClosedWall.NeedsGate;

        /// <summary>The blocks of the closed wall the path preview marks (story 081); empty unless <see cref="ClosedWithoutGate"/>.</summary>
        public IReadOnlyList<int> ClosedWallRing =>
            ClosedWithoutGate ? _tracker.ClosedWall.Ring : ClosedWall.Open.Ring;

        /// <summary>The enemy path preview drawn during Build (story 014). Null until the castle exists.</summary>
        public PathPreviewView PathPreview { get; private set; }

        /// <summary>
        /// The side the walkers struck grid point <paramref name="vertexIndex"/> from this wave: a unit vector in
        /// grid XZ pointing from the point toward the attackers. False when nothing struck it (the rubble apron then has no side).
        /// </summary>
        public bool TryGetAttackDirection(int vertexIndex, out Vector2 direction)
        {
            direction = Vector2.zero;
            if (!_attackFrom.TryGetValue(vertexIndex, out Vector2 sum) || sum.sqrMagnitude < 1e-6f) return false;
            direction = sum.normalized;
            return true;
        }

        /// <summary>Blocks the walkers destroyed during the current or last wave (read by the Review report; reset when a wave starts).</summary>
        public int PiecesLost => _piecesLost;

        /// <summary>Walkers the towers killed during the current or last wave (despawned walkers are not kills; reset when a wave starts).</summary>
        public int WalkersKilled => _walkersKilled;

        /// <summary>What each block or gate destroyed by walkers in the current or last wave was, in order (one entry per breach). Drawbridges are counted in <see cref="BridgesFallen"/>.</summary>
        public IReadOnlyList<CellShape> BreachShapes => _breachShapes;

        /// <summary>
        /// Story 087: a unit's strike destroyed a block (not a drawbridge): the striking unit's type (null when no unit struck, as in
        /// a staged breach) and the shape the block had. The balance harness counts breaches per unit type with it.
        /// </summary>
        public event Action<string, CellShape> BlockBroken;

        /// <summary>Story 087: a unit's strike reached the keep: the striking unit's type (null when none) and the damage dealt.</summary>
        public event Action<string, float> KeepStruck;

        /// <summary>Drawbridges the walkers broke during the current or last wave (story 029; reset when a wave starts).</summary>
        public int BridgesFallen => _bridgesFallen;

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
        /// started, the wave is not running, and no win screen is up. Never happens by itself. Never in Siege (story 082):
        /// damage carries from wave to wave there, and only repairs undo it.
        /// </summary>
        public bool CanRestoreCastle =>
            !IsSiege && _preWaveSnapshot != null && Phases.Current != GamePhase.Test && EndState != SiegeEndState.RunWon;

        /// <summary>Zero-based index of the wave the Test button will start next (or the one running).</summary>
        public int WaveIndex => _waveIndex;

        /// <summary>Number of waves in the preset. In Siege the run goes on past it (<see cref="Endless"/>).</summary>
        public int WaveCount => _waves == null ? 0 : _waves.Waves.Length;

        /// <summary>
        /// Whether this run follows the Siege rules of story 082: endless waves (generated by story 084; without the
        /// <c>endless</c> block the last preset wave repeats),
        /// damage that carries between waves, no restore, and a run that ends when the keep falls.
        /// </summary>
        public bool IsSiege => _run != null && _run.Mode == GameMode.Siege;

        /// <summary>Whether waves never run out: true in Siege. The HUD then shows no "of N".</summary>
        public bool Endless => IsSiege;

        /// <summary>Story 082: the score of this Siege run (waves survived, the best, a new best). Null in Sandbox.</summary>
        public SiegeRun Score => _score;

        /// <summary>
        /// Story 082: repairs and rubble between waves, paid from <see cref="Ledger"/>; in Sandbox (story 078) free, with no ledger.
        /// Null in a Siege scene without credits.
        /// Only act on it while <see cref="CanMend"/>.
        /// </summary>
        public BetweenWaves Mending => _betweenWaves;

        /// <summary>Whether the player may repair and clear rubble now: Siege with credits or Sandbox, no wave running, no end screen.</summary>
        public bool CanMend => _ready && _betweenWaves != null && Phases.Current != GamePhase.Test && EndState == SiegeEndState.None;

        /// <summary>Raised when a wave ends, just before the Review phase begins.</summary>
        public event Action<WaveOutcome> WaveEnded;

        /// <summary>Raised when the last wave of the preset was cleared. Story 006 can turn this into the win.</summary>
        public event Action AllWavesCleared;

        /// <summary>
        /// Story 070: the mode and board seed of this run, read from the launch arguments in Awake (null outside Play
        /// mode). The HUD shows <see cref="RunSettings.Seed"/>; systems that differ by mode read <see cref="RunSettings.Mode"/>.
        /// </summary>
        public RunSettings Run => _run;

        /// <summary>
        /// Story 080: the run's credits, in Siege only (null in Sandbox, outside Play mode, or without the economy data file).
        /// Every player edit is paid from it; the siege itself never moves credits. Story 082 pays the wave income into it.
        /// </summary>
        public CreditLedger Ledger => _ledger;

        /// <summary>
        /// Start this run with <paramref name="run"/>: log it and build the board from its seed. Awake calls it with the
        /// launch arguments; call it again before anything reads the grid (any Start) to start differently.
        /// </summary>
        public void ApplyRun(RunSettings run)
        {
            _run = run ?? throw new ArgumentNullException(nameof(run));
            Debug.Log(run.Describe());
            if (_grid != null) _grid.ApplyRunSeed(run.Seed);
        }

        /// <summary>Bind scene references when authoring a preview through Unity Editor APIs.</summary>
        public void Configure(BlockPlacementController placement, GridRenderer grid, TextAsset waveData,
            Material walkerMaterial, TextAsset lookData, Material decorMaterial, Material decorGlowMaterial,
            TextAsset economyData = null, TextAsset rewardData = null, UnitModelSet unitModels = null)
        {
            if (economyData != null) _economyData = economyData; // a re-configure keeps the economy file
            if (rewardData != null) _rewardData = rewardData; // and the reward file
            if (unitModels != null) _unitModels = unitModels; // story 076: a re-configure keeps the models
            _decorMaterial = decorMaterial;
            _decorGlowMaterial = decorGlowMaterial;
            _lookData = lookData;
            _placement = placement;
            _grid = grid;
            _waveData = waveData;
            _walkerMaterial = walkerMaterial;
        }

        /// <summary>
        /// The Test button: start the next wave. Only valid in Build, and refused while <see cref="CutOffByWater"/> or
        /// <see cref="ClosedWithoutGate"/> (story 081), or while a side the wave comes from (story 075: its formation, or the attack sides)
        /// is not reachable; <see cref="LastStartRefusal"/> says why.
        /// </summary>
        public bool StartWave() => _ready && StartWave(UpcomingWave(), false); // stories 082, 084: endless in Siege

        /// <summary>
        /// Screenshot and check aid (story 072): start a wave of your own, a mix of the roster's types, instead of the next one of the
        /// preset. Refused in the same cases as <see cref="StartWave()"/>; it moves neither the preset's wave number nor the win.
        /// </summary>
        public bool StartWaveForDemo(WaveDefinition wave) => _ready && StartWave(wave, true);

        /// <summary>The roster of unit types and the preset waves, as read from the wave data. Null until the castle exists.</summary>
        public WaveSet Waves => _waves;

        private bool StartWave(WaveDefinition wave, bool custom)
        {
            if (CutOffByWater)
            {
                LastStartRefusal = "Water leaves the enemy no way to the keep.";
                return false;
            }
            if (ClosedWithoutGate) // story 081: the same line the HUD shows
            {
                LastStartRefusal = ClosedWallLine();
                return false;
            }
            // Story 075: the attack sides replace the data formation; every side the wave comes from must still be reachable.
            if (_attackFormation != null) wave = wave.WithFormation(_attackFormation);
            foreach (FormationGroup group in wave.Formation.Groups)
                if (group.Side != Pathfinding.BoardSides.Any &&
                    !_boardSides.IsReachable(_placement.VertexState, group.Side, RouteFrom, out string reason))
                {
                    LastStartRefusal = reason;
                    return false;
                }
            if (!Phases.TryTransition(GamePhase.Test))
            {
                LastStartRefusal = "A wave starts only from Build.";
                return false;
            }
            LastStartRefusal = null;
            _customWave = custom;
            _sandboxAttack = false; // story 078: StartAttack marks its own wave once it started
            _offer = null; // story 083: an offer nobody took is gone once the next wave starts
            _pickerHidden = false;
            // Story 086: the run as this wave begins, before the siege marks anything; quitting mid-wave restarts from here.
            if (!custom) Autosave(SavedRunPhase.Build, "wave start");
            // Story 085: the challenge is fixed now, on the castle as Test finds it. A staged wave carries none.
            _lastChallenge = null;
            _challenge = null;
            ChallengeKind? challenge = custom ? (ChallengeKind?)null : ChallengeFor(wave);
            if (challenge.HasValue)
            {
                _challenge = new BossChallenge(challenge.Value, _placement.VertexState, wave.EnemyCount,
                    _ledger.Economy.ChallengeKillSeconds, _ledger.Economy.ChallengeBonus);
                Debug.Log("Challenge for wave " + (_waveIndex + 1) + ": " + challenge.Value);
            }
            _preWaveSnapshot = _placement.VertexState.Capture();
            _placement.VertexState.BeginSiege(); // story 040: columns freeze for the wave, no new ones, destroyed ones stay broken; the drawbridges go up (story 029)
            _ledger?.MarkWaveFaced(_placement.VertexState); // story 080: what stands now faces this wave and refunds nothing
            _piecesLost = 0;
            _walkersKilled = 0;
            _breachShapes.Clear();
            _bridgesFallen = 0;
            _attackFrom.Clear(); // aprons and damaged faces show where this wave attacked from
            // Story 074: the same wave always draws the same thresholds. A generated wave (story 084) joins the run seed to its index.
            if (_distraction != null)
                _distraction.StartWave(custom ? CustomWaveSeed
                    : _generator != null ? WaveGenerator.StreamSeed(_run.Seed, _waveIndex) : _waveIndex);
            _spawner.StartWave(wave);
            return true;
        }

        /// <summary>
        /// The player-chosen full reset: every block and the keep go back to the pre-wave snapshot and all health is
        /// full. One undoable step. Returns false when there is no snapshot or the wave is running.
        /// </summary>
        public bool RestoreCastle()
        {
            if (!CanRestoreCastle) return false;
            VertexCastleState castle = _placement.VertexState;
            if (_ledger == null) castle.Restore(_preWaveSnapshot);
            else if (!_ledger.TryApply(castle, c => c.Restore(_preWaveSnapshot), out EditQuote quote))
            {
                // Story 080: rebuilding what the wave destroyed is paid at full price, like any other edit.
                if (quote.Refusal == PlacementRefusal.NotEnoughCredits) return false;
                castle.Restore(_preWaveSnapshot); // no block or water changes: nothing to pay, but the siege state is forgotten
            }
            _health.ResetAll();
            return true;
        }

        /// <summary>
        /// Screenshot aid (story 017): start a wave, strike grid point <paramref name="vertexIndex"/> with its full health from
        /// <paramref name="fromDirection"/> (the siege's own strike path, so it breaches and leaves rubble), and end the wave
        /// into Review.
        /// </summary>
        public void BreachForDemo(int vertexIndex, Vector2 fromDirection)
        {
            StartWave();
            OnStrike(vertexIndex, _health.MaxHealthOf(new VertexAddress(vertexIndex, 0)), fromDirection);
            EndWave(WaveOutcome.Cleared);
        }

        /// <summary>Screenshot aid: finish an active staged wave through the normal abort, report and Review path.</summary>
        public bool EndWaveForDemo()
        {
            if (!_ready || Phases.Current != GamePhase.Test) return false;
            EndWave(WaveOutcome.Cleared);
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

        /// <summary>
        /// Story 082, the end of run screen: start a new Siege run by reloading the scene, on a new random board, or on the
        /// same board when <paramref name="sameBoard"/> (Retry this board). Only while <see cref="SiegeEndState.RunOver"/> is up.
        /// </summary>
        public void NewRun(bool sameBoard)
        {
            if (EndState != SiegeEndState.RunOver) return;
            s_nextRun = sameBoard ? new RunSettings(GameMode.Siege, _run.Seed, SeedSource.Typed)
                : new RunSettings(GameMode.Siege, RunSettings.NewRandomSeed(), SeedSource.Random);
            Scene scene = SceneManager.GetActiveScene();
            if (scene.buildIndex >= 0) SceneManager.LoadScene(scene.buildIndex);
            else SceneManager.LoadScene(scene.path);
        }

        /// <summary>
        /// Story 061: the run the next loaded play scene starts with, in place of the launch arguments (a mode button on
        /// Title queues it, then reloads the scene). Read once, by the next director's Awake.
        /// </summary>
        public static void QueueRun(RunSettings run) => s_nextRun = run ?? throw new ArgumentNullException(nameof(run));

        /// <summary>The Continue button: leave Review for Build, ready for the next wave.</summary>
        public bool Continue() => _ready && Phases.TryTransition(GamePhase.Build);

        /// <summary>The health model calls this when the keep is destroyed: the wave ends at once and the same wave is offered again.</summary>
        public void NotifyKeepDestroyed()
        {
            if (_ready && Phases.Current == GamePhase.Test) EndWave(WaveOutcome.KeepDestroyed);
        }

        private void Awake()
        {
            Phases.PhaseChanged += OnPhaseChanged;
            if (!Application.isPlaying) return;
            RunSettings next = s_nextRun;
            s_nextRun = null;
            // Story 086: Continue (from the title, or "--continue") builds the saved run's board; Initialise puts the run back.
            _resumeJson = s_resumeJson;
            s_resumeJson = null;
            if (_resumeJson == null && next == null && Array.IndexOf(Environment.GetCommandLineArgs(), ContinueArgument) >= 0)
                next = TakeSavedRun(out _resumeJson);
            ApplyRun(next ?? RunSettings.Parse(Environment.GetCommandLineArgs(), _grid != null ? _grid.Seed : 0,
                RunSettings.NewRandomSeed, Debug.LogWarning));
        }

        // ---- Story 086: the run autosave ----

        /// <summary>
        /// Story 086: the store of the one Siege run save: <c>persistentDataPath/siege-run.json</c>, or
        /// <c>--run-save-file &lt;absolute path&gt;</c> for a check that must not touch the player's own run.
        /// </summary>
        public static IRunSaveStore RunSaveStore()
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == RunSaveFileArgument) return new FileRunSaveStore(args[i + 1]);
            if (Array.IndexOf(args, ChallengeDemoStage.Argument) >= 0) // story 085: the demo never writes the player's run
                return new FileRunSaveStore(ChallengeDemoStage.DemoFile(ChallengeDemoStage.RunFile));
            return FileRunSaveStore.Default();
        }

        /// <summary>
        /// Story 086, for the title screen: whether a saved run can be continued, and which (see <see cref="MeetSavedRun"/>: a broken
        /// save is set aside as it is found, so this says Damaged once and finds no save after).
        /// </summary>
        public static RunSavePeek PeekSavedRun() => MeetSavedRun(RunSaveStore());

        /// <summary>
        /// Story 086 AC-6: peek at the save in <paramref name="store"/> and, when it is broken (truncated, corrupted, not a run save),
        /// set it aside under a dated name beside it, never deleting it, and log where it went (see
        /// <see cref="RunAutosave.PeekAndSetAside"/>). Every path that can meet the save first comes through here: the title,
        /// Continue and <c>--continue</c>, a new run chosen on the title, and a run's first autosave. An older- or newer-format save
        /// is left as it is.
        /// </summary>
        public static RunSavePeek MeetSavedRun(IRunSaveStore store)
        {
            RunSavePeek peek = RunAutosave.PeekAndSetAside(store, DateTime.Now);
            if (peek.SetAsideAs != null)
                Debug.LogWarning("Run save set aside (" + peek.Refusal + "): " + peek.SetAsideAs);
            else if (peek.SetAsideError != null)
                Debug.LogWarning("The unreadable run save could not be set aside (" + peek.Refusal + "): " + peek.SetAsideError);
            return peek;
        }

        /// <summary>
        /// Story 086, the title screen's Continue: reload the scene on the saved run's board and put the run back as it was saved.
        /// Returns false, changing nothing, when there is no save this version can read (<see cref="PeekSavedRun"/> says why).
        /// </summary>
        public static bool ContinueSavedRun()
        {
            if (QueueSavedRun() == null) return false;
            Scene scene = SceneManager.GetActiveScene();
            if (scene.buildIndex >= 0) SceneManager.LoadScene(scene.buildIndex);
            else SceneManager.LoadScene(scene.path);
            return true;
        }

        /// <summary>
        /// Story 086, for a caller that reloads the scene itself (the title screen): queue the saved run, so the next scene load
        /// builds its board and puts it back. Returns the run (Siege on the saved seed), or null, changing nothing, when there is
        /// no save this version can read.
        /// </summary>
        public static RunSettings QueueSavedRun()
        {
            RunSettings run = TakeSavedRun(out string json);
            if (run == null) return null;
            s_nextRun = run;
            s_resumeJson = json;
            return run;
        }

        /// <summary>
        /// Story 086: delete the saved run (a new Siege run the player chose over it on the title screen). A broken save is set
        /// aside instead, never deleted (AC-6).
        /// </summary>
        public static void DiscardSavedRun()
        {
            IRunSaveStore store = RunSaveStore();
            RunSavePeek peek = MeetSavedRun(store);
            if (!store.Exists || peek.Damaged) return; // set aside, or left in place when that failed: never deleted
            try
            {
                store.Delete();
                Debug.Log("Run save deleted (new run)");
            }
            catch (Exception exception) when (exception is System.IO.IOException || exception is UnauthorizedAccessException)
            {
                Debug.LogWarning("The saved run could not be deleted: " + exception.Message);
            }
        }

        // The saved run's settings (Siege on its seed) and text, or null with a logged reason when it cannot be continued.
        private static RunSettings TakeSavedRun(out string json)
        {
            json = null;
            IRunSaveStore store = RunSaveStore();
            RunSavePeek peek = MeetSavedRun(store); // AC-6: a broken save is set aside here, before the new run can write over it
            if (!peek.Loadable)
            {
                Debug.LogWarning("Continue: " + (peek.Exists ? peek.Refusal : "there is no saved run."));
                return null;
            }
            try { json = store.Read(); }
            catch (Exception exception) when (exception is System.IO.IOException || exception is UnauthorizedAccessException)
            {
                Debug.LogWarning("Continue: the saved run could not be read: " + exception.Message);
                return null;
            }
            return new RunSettings(GameMode.Siege, peek.Seed, SeedSource.Typed);
        }

        /// <summary>
        /// Story 086: whether this Siege run has a save to continue from: it saved at least once (a wave started) or was itself
        /// continued, and has not ended. The Quit confirm shows the "saved" lines only then.
        /// </summary>
        public bool RunAutosaved => _ready && IsSiege && _runSaved && _score != null && !_score.Ended;

        /// <summary>Story 086: whether this run was put back from its save (Continue).</summary>
        public bool Resumed { get; private set; }

        /// <summary>Story 086: why Continue could not put the saved run back (this run then starts fresh on that board), or null.</summary>
        public string ResumeRefusal { get; private set; }

        /// <summary>
        /// Story 086: save the run now, as the player leaves it (Quit, the title screen). Only outside a wave, with no end screen,
        /// and only once the run has a save (<see cref="RunAutosaved"/>): a fresh run left before its first wave never replaces
        /// the saved one. A wave in progress keeps its wave-start save, so it restarts. Returns whether it saved.
        /// </summary>
        public bool AutosaveNow()
        {
            if (!RunAutosaved || Phases.Current == GamePhase.Test || EndState != SiegeEndState.None) return false;
            return Autosave(Phases.Current == GamePhase.Review ? SavedRunPhase.Review : SavedRunPhase.Build, "leave");
        }

        private void OnApplicationQuit() => AutosaveNow();

        // Story 086: write the one save slot. Siege only. A failed write is logged; the run goes on.
        private bool Autosave(SavedRunPhase phase, string why)
        {
            if (!_ready || !IsSiege || _score == null || _score.Ended) return false;
            try
            {
                IRunSaveStore store = RunSaveStore();
                // AC-6: a run's first save meets whatever is in the slot (a run started without the title, from a seed): a broken
                // save is set aside first, and when that fails it is not written over.
                if (!_runSaved && MeetSavedRun(store).SetAsideError != null)
                {
                    Debug.LogWarning("Run autosave skipped (" + why + "): the unreadable run save is still in its place.");
                    return false;
                }
                store.Write(RunAutosave.Write(Parts(phase), DateTime.UtcNow));
            }
            catch (Exception exception) when (exception is System.IO.IOException || exception is UnauthorizedAccessException)
            {
                Debug.LogWarning("Run autosave failed (" + why + "): " + exception.Message);
                return false;
            }
            _runSaved = true;
            Debug.Log("Run autosaved (" + why + "): " + phase + ", wave " + (_waveIndex + 1) + ", survived " + _score.WavesSurvived +
                ", credits " + (_ledger != null ? _ledger.Credits.ToString() : "none") + ", rewards " + (_rewards?.Active.Count ?? 0) +
                ", offer " + (_offer == null ? "none" : _offer.Picked ? "picked" : "open (" + _offer.RerollsDone + " rerolls)"));
            return true;
        }

        private RunParts Parts(SavedRunPhase phase) => new RunParts
        {
            Seed = _run.Seed,
            Castle = _placement.VertexState,
            Board = GridIdentity.From(_grid.Data, null, Vector2Int.zero),
            Phase = phase,
            WaveIndex = _waveIndex,
            Score = _score,
            Ledger = _ledger,
            Health = _health,
            Rewards = _rewards,
            Offer = _offer,
            Challenge = phase == SavedRunPhase.Review ? _lastChallenge : null
        };

        // Story 086: the run ended; its save goes (the best score has its own file and stays).
        private void DeleteRunSave()
        {
            try { RunSaveStore().Delete(); }
            catch (Exception exception) when (exception is System.IO.IOException || exception is UnauthorizedAccessException)
            {
                Debug.LogWarning("The ended run's save could not be deleted: " + exception.Message);
            }
            _runSaved = false;
            Debug.Log("Run save deleted: the run is over.");
        }

        // Story 086: put the saved run back once every system exists. A refused save leaves this fresh run on the saved board.
        private void Resume(string json)
        {
            if (!IsSiege)
            {
                ResumeRefusal = "A Siege run can only be continued in Siege.";
                Debug.LogWarning("Continue refused: " + ResumeRefusal);
                return;
            }
            var rules = SaveLoadRules.For(_placement.VertexState, _grid.Data.Vertices.Count, GridIdentity.From(_grid.Data, null, Vector2Int.zero),
                id => _placement.Palette != null && _placement.Palette.Find(id) != null);
            RunLoadResult save = RunAutosave.Read(json, rules, _rewards?.Settings);
            if (!save.Success)
            {
                ResumeRefusal = save.Message;
                Debug.LogWarning("Continue refused: " + save.Message);
                SetAsideRefusedSave(json, save.Message);
                return;
            }
            _waveIndex = save.WaveIndex; // first: which unit types have appeared decides the offer's cards
            _offer = RunAutosave.Apply(save, Parts(save.Phase), UnitTypeAppeared);
            if (_offer != null) _offer.Changed += OnOfferChanged;
            _lastChallenge = save.Phase == SavedRunPhase.Review ? save.Challenge : null; // story 085: shown again, never paid again
            PickerHidden = false;
            if (save.Phase == SavedRunPhase.Review) Phases.ResumeInReview();
            RefreshEditingLock(); // story 083: an open offer pauses building
            Resumed = true;
            _runSaved = true;
            Debug.Log("Run continued: " + save.Phase + ", wave " + (_waveIndex + 1) + ", survived " + save.WavesSurvived +
                ", credits " + (_ledger != null ? _ledger.Credits.ToString() : "none") + ", rewards " + save.Rewards.Count +
                ", damaged " + save.Damage.Count + ", rubble " + save.Rubble.Count + ", keep " + save.KeepFraction.ToString("0.###") +
                ", offer " + (_offer == null ? (save.HasOffer && save.OfferPicked ? "picked" : "none")
                    : "open (" + _offer.RerollsDone + " rerolls): " + OfferCards(_offer)));
        }

        // Story 086 AC-6: a save that looked whole but failed its checks on load (a field out of range, another board) cannot be
        // continued either: set it aside, never deleted, before this fresh run's first autosave writes over it. Only the very save
        // Continue read: a slot that has changed since is left alone.
        private static void SetAsideRefusedSave(string json, string reason)
        {
            IRunSaveStore store = RunSaveStore();
            try
            {
                if (!store.Exists || store.Read() != json) return;
                Debug.LogWarning("Run save set aside (" + reason + "): " + store.SetAside(DateTime.Now));
            }
            catch (Exception exception) when (exception is System.IO.IOException || exception is UnauthorizedAccessException)
            {
                Debug.LogWarning("The refused run save could not be set aside (" + reason + "): " + exception.Message);
            }
        }

        private static string OfferCards(RewardOffer offer)
        {
            var ids = new List<string>();
            foreach (RewardDef card in offer.Cards) ids.Add(card.Id);
            return string.Join(", ", ids);
        }

        // Story 083: a pick lets building go on. Story 086: a reroll or a pick changes the run (credits, the cards, a reward): save it
        // at once, so quitting never undoes it.
        private void OnOfferChanged()
        {
            RefreshEditingLock();
            if (_offer == null) return;
            Autosave(Phases.Current == GamePhase.Review ? SavedRunPhase.Review : SavedRunPhase.Build,
                _offer.Picked ? "reward picked" : "reroll");
        }

        private void RefreshEditingLock()
        {
            bool showing = PickerShowing;
            if (_pickerWasShowing && !showing) _pickerClosedFrame = Time.frameCount;
            _pickerWasShowing = showing;
            bool justClosed = _pickerClosedFrame == Time.frameCount; // Update lets building on again next frame
            if (_placement != null)
                _placement.SetEditingAllowed(Phases.BuildingAllowed && EndState == SiegeEndState.None && !showing && !justClosed);
        }

        private void Update()
        {
            if (!_ready)
            {
                if (_placement.VertexState == null) return;
                Initialise();
            }
            if (_pickerClosedFrame >= 0 && Time.frameCount > _pickerClosedFrame)
            {
                _pickerClosedFrame = -1;
                RefreshEditingLock(); // the key that closed the picker is gone: building may go on
            }
            if (Phases.Current != GamePhase.Test) return;
            _challenge?.Tick(Time.deltaTime); // story 085: game time, so a pause stops the kill timer
            if (_sandboxAttack) _attackSeconds += Time.deltaTime; // story 078: how long the keep holds
            _spawner.Tick(Time.deltaTime);
            if (_distraction != null) _distraction.Tick(Time.deltaTime); // story 074: after the spawner, so a new unit is scored at once
            if (_spawner.IsWaveOver) EndWave(WaveOutcome.Cleared);
        }

        private void OnDestroy()
        {
            Phases.PhaseChanged -= OnHousePhaseChanged;
            if (_health != null) _health.Dispose();
            if (_tracker != null)
            {
                _tracker.PathChanged -= OnPathChanged;
                _tracker.Dispose();
            }
            if (_ready && _placement != null && _placement.VertexState != null) _placement.VertexState.StateChanged -= MarkTowerPointsStale;
            if (_distraction != null) _distraction.Dispose();
        }

        private void Initialise()
        {
            if (_run != null)
                Debug.Log("Run board: seed " + _grid.Seed + ", " + _grid.Data.Quads.Count + " quads, checksum " +
                    _grid.Data.ComputeChecksum().ToString("x16"));
            _waves = WaveSet.Parse(_waveData.text);
            if (IsSiege && _waves.Endless != null) _generator = new WaveGenerator(_waves.Endless, _waves.Waves, _run.Seed);
            _look = SiegeLookSettings.Parse(_lookData.text);
            if (Array.IndexOf(Environment.GetCommandLineArgs(), UnitPlaceholdersArgument) < 0) _look.AttachModels(_unitModels);
            _boardSides = new BoardSides(_grid.Data, _placement.VertexState.Topology);
            _tracker = new EnemyPathTracker(_placement.VertexState, _pathSettings, _boardSides);
            _tracker.PathChanged += OnPathChanged;
            PathPreview = gameObject.AddComponent<PathPreviewView>();
            PathPreview.Begin(this, _tracker, _grid.transform, _grid.Data, _look.PathPreview);
            _health = new HealthModel(_placement.VertexState, _waves.Health);
            _health.KeepDestroyed += NotifyKeepDestroyed;
            KeepView = gameObject.AddComponent<KeepStoreyView>();
            KeepView.Begin(this, _grid);
            DecorView = gameObject.AddComponent<DecorView>();
            DecorView.Begin(this, _grid, _decorMaterial, _decorGlowMaterial);
            Phases.PhaseChanged += OnHousePhaseChanged;
            _placement.SetHouseLook(_decorGlowMaterial,_look.Decor,()=>Phases.Current==GamePhase.Build?null:DecorView.Decor,Phases.Current==GamePhase.Test);
            gameObject.AddComponent<MoatView>().Begin(this, _grid);
            _placement.SetGateLook(Phases.Current == GamePhase.Build, Phases.Current == GamePhase.Test);
            _meanEdge = MeanEdgeLength(_placement.VertexState.Topology, _grid.Data);
            _placement.VertexState.StateChanged += MarkTowerPointsStale;
            _spawner = new WaveSpawner(_waves.Units, _look.Walker, _walkerMaterial, _grid.transform, _grid.Data,
                (stats, side) => PathFor(stats, side), OnStrike, _look, new UnitSurroundings(_placement.BlockHeight, NearestTower, Shoot));
            _spawner.EnemyRemoved += (walker, reason) =>
            {
                if (reason != WalkerRemoval.Killed) return;
                _walkersKilled++;
                _challenge?.EnemyKilled(); // story 085
            };
            if (_waves.Distraction != null)
                _distraction = new DistractionField(_waves.Distraction, new CastleBuildings(_placement.VertexState, () => Graph), _grid.Data.Vertices,
                    _spawner.Alive, RaidPath, ReturnPath, kind => EnemyPathfinder.CostOf(kind, _pathSettings));
            RefreshEditingLock();
            if (_rewardData != null)
            {
                _rewards = new RunRewards(RewardSettings.Parse(_rewardData.text));
                _rewards.Changed += OnRewardsChanged;
            }
            StartCredits();
            if (IsSandbox) StartSandbox();
            if (_rewards != null)
            {
                OnRewardsChanged();
                HoldRewardsFromArguments();
            }
            _ready = true;
            if (_resumeJson != null) Resume(_resumeJson); // story 086: before any demo stage reads the run
            _resumeJson = null;

            // Launch arguments for run-and-observe: "--siege-phase test" starts wave 1 immediately;
            // "--siege-demo damage|lose|win|fire|far|late-damage[-test|-review]|damage-review|breach-review|tower-marks[-next]" stages a look for a screenshot.
            string[] args = Environment.GetCommandLineArgs();
            string overhang = null;
            bool startTest = false;
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == OverhangArgument) overhang = args[i + 1];
                if (args[i] == PhaseArgument && args[i + 1] == "test") startTest = true;
            }
            // "--overhang-demo bridge|overhang|aqueduct|collapse" (story 040): the stage builds first, then starts the wave.
            if (overhang != null) gameObject.AddComponent<OverhangDemoStage>().Begin(this, overhang, startTest);
            // "--path-preview-demo open|gate|wall" and "--path-preview-validate <log path>" (story 014).
            string pathDemo = null, pathValidate = null;
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == PathPreviewDemoArgument) pathDemo = args[i + 1];
                if (args[i] == PathPreviewValidateArgument) pathValidate = args[i + 1];
            }
            if (pathDemo != null || pathValidate != null)
                gameObject.AddComponent<PathPreviewDemoStage>().Begin(this, pathDemo, pathValidate);
            // "--gatehouse-demo build|test|build-close|test-close|plain-straight|plain-angle|paint-1|paint-2|paint-3" and
            // "--gatehouse-validate <log path>" (stories 017, 046).
            string gatehouseDemo = null, gatehouseValidate = null;
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == GatehouseDemoArgument) gatehouseDemo = args[i + 1];
                if (args[i] == GatehouseValidateArgument) gatehouseValidate = args[i + 1];
            }
            if (gatehouseDemo != null || gatehouseValidate != null)
                gameObject.AddComponent<GatehouseDemoStage>().Begin(this, gatehouseDemo, gatehouseValidate);
            // "--keep-demo 1|2|max" and "--keep-validate <log path>" (story 023).
            string keepDemo = null, keepValidate = null;
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == KeepDemoArgument) keepDemo = args[i + 1];
                if (args[i] == KeepValidateArgument) keepValidate = args[i + 1];
            }
            if (keepDemo != null || keepValidate != null)
                gameObject.AddComponent<KeepDemoStage>().Begin(this, keepDemo, keepValidate);
            // "--closed-wall-demo closed|gated|nested" stages story 081 evidence.
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == "--closed-wall-demo") gameObject.AddComponent<ClosedWallDemoStage>().Begin(this, _grid, args[i + 1]);
            // "--wall-walk-demo ring|tower|noroom" (story 020).
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == WallWalkArgument) gameObject.AddComponent<WallWalkDemoStage>().Begin(this, _grid, args[i + 1]);
            // "--house-roof-demo single|gable|hip|l|t|wide-hip|wide-l|wide-t|wall|tower|height|colours|cutaway|damage|breach|wide-breach" stages story 022 evidence.
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == HouseRoofArgument) gameObject.AddComponent<HouseRoofDemoStage>().Begin(this, _grid, args[i + 1]);
            // "--decor-demo build|near|gate|far|test|review|courtyard|cutaway|draws" stages story 030 evidence.
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == DecorDemoArgument) gameObject.AddComponent<DecorDemoStage>().Begin(this, _grid, args[i + 1]);
            // "--moat-demo build|test|review|terrace|near|blocked|tool|wave|perf" stages story 029 evidence.
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == MoatDemoArgument) gameObject.AddComponent<MoatDemoStage>().Begin(this, _grid, args[i + 1]);
            // "--credits-demo price|refuse" stages story 080 evidence: towers bought with credits, then a pinned hover with its price.
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == CreditsDemoArgument) gameObject.AddComponent<CreditsDemoStage>().Begin(this, _grid, args[i + 1]);
            // "--between-waves-demo repair|rubble|endless|end|retry" stages story 082 evidence.
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == BetweenWavesDemoArgument) gameObject.AddComponent<BetweenWavesDemoStage>().Begin(this, _grid, args[i + 1]);
            // "--sandbox-demo setup|refused|attack|stop|keep|cleared|continue|reset [<log path>]" stages story 078 evidence and checks.
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == SandboxDemoArgument)
                    gameObject.AddComponent<SandboxAttackDemoStage>().Begin(this, _grid, args[i + 1],
                        i + 2 < args.Length && !args[i + 2].StartsWith("--", StringComparison.Ordinal) ? args[i + 2] : null);
            // "--scenario-demo rewards|save|load|replay|siege [<log path>]" stages story 079 evidence and checks.
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == ScenarioDemoStage.Argument)
                    gameObject.AddComponent<ScenarioDemoStage>().Begin(this, _grid, args[i + 1],
                        i + 2 < args.Length && !args[i + 2].StartsWith("--", StringComparison.Ordinal) ? args[i + 2] : null);
            // "--rewards-demo picker|reroll|list|offers|fight|keys" stages story 083 evidence; "--rewards id:n,id" holds rewards from the start.
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == RewardsDemoArgument) gameObject.AddComponent<RewardsDemoStage>().Begin(this, args[i + 1]);
            // "--autosave-demo state|pick|build|wave|lose" stages story 086 evidence, usually after "--continue".
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == RunAutosaveDemoStage.Argument) gameObject.AddComponent<RunAutosaveDemoStage>().Begin(this, args[i + 1]);
            // "--house-roof-check play|load|wave --house-roof-check-out <absolute folder>" runs story 022's checks in the player.
            string roofCheckOut = null;
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == HouseRoofCheckStage.OutArgument) roofCheckOut = args[i + 1];
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == HouseRoofCheckArgument && roofCheckOut != null)
                    gameObject.AddComponent<HouseRoofCheckStage>().Begin(this, _grid, args[i + 1], roofCheckOut);
            // "--unit-demo lineup|lineup-near|lineup-default|crowd|mixed|climb-low|climb-tall|archer|preview-climber" and "--unit-check <log path>"
            // (stories 072, 073): a fixed castle with the new unit types.
            string unitDemo = null, unitCheck = null;
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == UnitDemoStage.DemoArgument) unitDemo = args[i + 1];
                if (args[i] == UnitDemoStage.CheckArgument) unitCheck = args[i + 1];
            }
            if (unitDemo != null || unitCheck != null) gameObject.AddComponent<UnitDemoStage>().Begin(this, unitDemo, unitCheck);
            // "--distraction-overlay" (story 074): each unit's top score, threshold and raid state over its head, for tuning.
            if (_distraction != null && Array.IndexOf(args, DistractionOverlay.Argument) >= 0) gameObject.AddComponent<DistractionOverlay>().Begin(this);
            // "--distraction-demo raid|cue|overlay" and "--distraction-check <log path>" (story 074): staged raids on fixed castles.
            string distractionDemo = null, distractionCheck = null;
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == DistractionCheckStage.DemoArgument) distractionDemo = args[i + 1];
                if (args[i] == DistractionCheckStage.CheckArgument) distractionCheck = args[i + 1];
            }
            if (_distraction != null && (distractionDemo != null || distractionCheck != null))
                gameObject.AddComponent<DistractionCheckStage>().Begin(this, _grid, distractionDemo, distractionCheck);
            // "--siege-balance <log path>" (story 087): a whole Siege run with a fixed build plan and reward picker, for balance logs.
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == SiegeBalanceStage.Argument) gameObject.AddComponent<SiegeBalanceStage>().Begin(this, _grid, args[i + 1]);
            // "--wave-replay <log path>" (story 071 AC-1): a fixed castle plays the preset waves at a fixed frame time.
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == WaveReplayStage.Argument) gameObject.AddComponent<WaveReplayStage>().Begin(this, args[i + 1]);
            // "--wave-formation-demo one-column|three-groups|sides-override <screenshot path>" (story 075): path previews and a wave per formation.
            for (int i = 0; i < args.Length - 2; i++)
                if (args[i] == WaveFormationDemoStage.Argument)
                    gameObject.AddComponent<WaveFormationDemoStage>().Begin(this, args[i + 1], args[i + 2]);
            // "--challenge-demo <output folder>" (story 085): a boss wave's challenge in the preview, met and missed in Review.
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == ChallengeDemoStage.Argument) gameObject.AddComponent<ChallengeDemoStage>().Begin(this, args[i + 1]);
            // "--wave-generator-demo <output folder>" (story 084): the generated waves in a log, the next-wave panel and a boss wave.
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == WaveGeneratorDemoStage.Argument)
                    gameObject.AddComponent<WaveGeneratorDemoStage>().Begin(this, args[i + 1]);
            // "--cutaway <level>" (story 025): start with the view cut at that level, counted from 1 like the HUD.
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == CutawayArgument && int.TryParse(args[i + 1], out int cut)) _placement.Cutaway.Set(cut - 1);
                if (args[i] == PhaseArgument && args[i + 1] == "test" && overhang == null) StartWave();
                if (args[i] == DemoArgument) StageDemo(args[i + 1]);
            }
        }

        // Story 080: a Siege run pays for its building. Sandbox, and a scene without the economy file, has no credits. What the
        // scene already stands (the keep, a seeded preview block) came with the board and is marked as faced, so it refunds nothing.
        private void StartCredits()
        {
            if (!IsSiege) return;
            _score = new SiegeRun(BestScoreStore()); // story 082: the run is scored even in a scene without credits
            if (_economyData == null)
            {
                Debug.LogWarning("Siege has no EconomyData.json: building is free in this scene.");
                return;
            }
            _baseEconomy = EconomySettings.Parse(_economyData.text);
            _ledger = new CreditLedger(_baseEconomy);
            _ledger.MarkWaveFaced(_placement.VertexState);
            _placement.SetLedger(_ledger);
            _betweenWaves = new BetweenWaves(_health, _ledger);
            Debug.Log("Siege credits: " + _ledger.Credits + ", best score " + _score.Best);
        }

        // Story 078: Sandbox stages its attacks from a setup of every roster type, counts 0, any side; repairs cost nothing.
        private void StartSandbox()
        {
            var types = new List<string>();
            foreach (string type in UnitRoster.TypeNames)
                if (_waves.Units.Has(type)) types.Add(type);
            _sandbox = new SandboxAttack(types, SandboxAttackSettings.Load());
            _sandboxPreview = new WaveDefinition(new[] { new WaveGroup(types.Contains("walker") ? "walker" : types[0], 1) },
                _sandbox.Settings.SpawnRate);
            _betweenWaves = new BetweenWaves(_health, null);
        }

        // Story 082: the best score lives under persistentDataPath, or at "--best-score-file <path>" for a check that must not
        // touch the player's own best.
        // Story 083 check aid: "--rewards tower_damage:2,splash" starts the run holding those rewards (an id, and a count after a colon).
        private void HoldRewardsFromArguments()
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] != RewardsArgument) continue;
                foreach (string item in args[i + 1].Split(','))
                {
                    string[] parts = item.Split(':');
                    int stacks = parts.Length > 1 && int.TryParse(parts[1], out int n) ? n : 1;
                    if (_rewards.Settings.Find(parts[0]) == null) Debug.LogWarning("--rewards: no reward " + parts[0]);
                    else _rewards.Set(parts[0], stacks);
                }
            }
        }

        private static IBestScoreStore BestScoreStore()
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == BestScoreFileArgument) return new FileBestScoreStore(args[i + 1]);
            if (Array.IndexOf(args, ChallengeDemoStage.Argument) >= 0) // story 085: nor the player's best
                return new FileBestScoreStore(ChallengeDemoStage.DemoFile(ChallengeDemoStage.BestFile));
            return FileBestScoreStore.Default();
        }

        /// <summary>
        /// Story 049 evidence aid, called by <see cref="KeepDemoStage"/> once it has staged the keep (<c>--keep-siege</c>): "wave" starts the wave;
        /// "chip" and "crack" start it and damage the keep to the middle of that tier, struck from <paramref name="from"/> (a grid direction);
        /// "win" shows the won run; "lose" starts the wave and takes all the keep's health, as <c>--siege-demo lose</c> does.
        /// </summary>
        internal void StageKeepSiege(string look, Vector2 from)
        {
            VertexAddress keep = _placement.VertexState.KeepVertex;
            switch (look)
            {
                case "wave": StartWave(); break;
                case "chip":
                case "crack":
                    StartWave(); // clears the attack sides, so the strike side is set after it
                    _attackFrom[keep.VertexIndex] = from.normalized;
                    float remaining = look == "chip" ? (_waves.Health.ChipBelowFraction + _waves.Health.CrackBelowFraction) * 0.5f
                        : _waves.Health.CrackBelowFraction * 0.5f;
                    _health.Damage(keep, (1f - remaining) * _health.MaxHealthOf(keep));
                    break;
                case "win":
                    EndState = SiegeEndState.RunWon;
                    RefreshEditingLock();
                    break;
                case "lose":
                    StartWave();
                    _health.Damage(keep, _health.KeepMaxHealth);
                    break;
                default: Debug.LogWarning("--keep-siege: no look " + look); break;
            }
        }

        private void StageDemo(string demo)
        {
            switch (demo)
            {
                case "damage": StageDamagedCastle(); break;
                case "lose": // the real flow: start the wave, then the keep takes all its health at once
                    StartWave();
                    _health.Damage(_placement.VertexState.KeepVertex, _health.KeepMaxHealth);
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
            }
        }

        // Waits for --lighting-castle, breaches the first wall or gate on the enemy path from the side the path arrives
        // from, ends the wave and frames the breach from overhead: the Review view the player reads it in.
        private System.Collections.IEnumerator BreachWhenCastleSettles()
        {
            EnsureDemoWalls();
            yield return null;
            StartWave();
            IReadOnlyList<PathStep> steps = _tracker.Current.Steps;
            VertexCastleState castle = _placement.VertexState;
            for (int i = 1; i < steps.Count; i++)
            {
                // The wall or gate the path breaks through; on a path through an open gap, the first block beside it.
                int target = -1, from = steps[i - 1].VertexIndex;
                if (steps[i].Kind == PathCellKind.Wall || steps[i].Kind == PathCellKind.Gate ||
                    steps[i].Kind == PathCellKind.Gatehouse) target = steps[i].VertexIndex;
                else
                    foreach (int next in castle.Topology.GetVertexNeighbors(steps[i].VertexIndex))
                        if (next != castle.KeepVertex.VertexIndex && !IsFreeGround(castle, next)) { target = next; break; }
                if (target < 0) continue;
                if (target != steps[i].VertexIndex) from = steps[i].VertexIndex;
                Vector2 fromAttackers = VertexPoint(from) - VertexPoint(target);
                OnStrike(target, _health.MaxHealthOf(new VertexAddress(target, 0)), fromAttackers.normalized);
                FrameDemo(target, 9f, 30f, 85f);
                break;
            }
            EndWave(WaveOutcome.Cleared);
        }

        // Builds the demo walls, damages them, then moves on to the requested phase.
        private System.Collections.IEnumerator DamageWhenCastleSettles(GamePhase finalPhase)
        {
            StageDamagedCastle();
            if (finalPhase == GamePhase.Build) yield break;
            StartWave();
            if (finalPhase == GamePhase.Review) EndWave(WaveOutcome.Cleared);
        }

        // Stacks blocks on an isolated ground point next to the middle of the current path (isolated, so it is a tower).
        private void StageFiringTower()
        {
            EnsureDemoWalls();
            VertexCastleState castle = _placement.VertexState;
            string typeId = DemoBlockType(castle);
            foreach ((int vertex, int _) in FindDemoTowerSites(castle))
            {
                for (int level = 0; level < castle.LevelCap - 1; level++)
                    castle.TryPlace(new VertexAddress(vertex, level), typeId);
                FrameDemo(vertex, 7f, 30f);
                return;
            }
        }

        // Screenshot aid for story 012: every few frames of the castle settling and of the towers being drawn.
        private const float DemoDamageDistance = 10f;
        private const int DemoSettleFrames = 5;
        private const int DemoTowerBlocks = 3;
        private const float DemoMarksDistance = 7f, DemoMarksYaw = 30f, DemoMarksPitch = 60f;
        // Kills given to each staged tower, in order along the path; -1 is a tower that never fired.
        private static readonly int[] DemoMarkKills = { -1, 0, 2, 7 };

        // "tower-marks": towers with no marks, soot only, 2 kills and a capped count, shown in Review.
        // "tower-marks-next": the same, then the next wave starts, which clears them. Marks go on through the controller's public path.
        private System.Collections.IEnumerator TowerMarksDemo(bool thenNextWave)
        {
            EnsureDemoWalls();
            List<(int Vertex, int PathVertex)> towers = StageDemoTowers();
            if (towers.Count == 0) yield break;
            for (int i = 0; i < DemoSettleFrames; i++) yield return null; // the tower pieces are drawn after the castle changes
            StartWave(); // starting a wave clears marks, so mark after it
            var fire = FindFirstObjectByType<TowerFireController>();
            Vector2 centre = Vector2.zero;
            for (int i = 0; i < towers.Count; i++)
            {
                centre += VertexPoint(towers[i].Vertex);
                if (DemoMarkKills[i] < 0) continue;
                Vector2 towardPath = VertexPoint(towers[i].PathVertex) - VertexPoint(towers[i].Vertex);
                fire.MarkFirstShot(towers[i].Vertex, _grid.transform.TransformDirection(new Vector3(towardPath.x, 0f, towardPath.y)));
                for (int kill = 0; kill < DemoMarkKills[i]; kill++) fire.AddKillMark(towers[i].Vertex);
            }
            FrameDemoAt(centre / towers.Count, DemoMarksDistance, DemoMarksYaw, DemoMarksPitch);
            EndWave(WaveOutcome.Cleared);
            if (fire.Ranges != null) fire.Ranges.ShowAll = true; // rings show outside Test: this is the range look
            if (!thenNextWave) yield break;
            for (int i = 0; i < DemoSettleFrames; i++) yield return null;
            Continue();
            StartWave();
        }

        // Builds isolated towers on free ground beside the middle of the path, one per entry of DemoMarkKills.
        private List<(int Vertex, int PathVertex)> StageDemoTowers()
        {
            VertexCastleState castle = _placement.VertexState;
            string typeId = DemoBlockType(castle);
            var towers = new List<(int Vertex, int PathVertex)>();
            foreach ((int vertex, int pathVertex) in FindDemoTowerSites(castle))
            {
                for (int level = 0; level < DemoTowerBlocks; level++)
                    castle.TryPlace(new VertexAddress(vertex, level), typeId);
                towers.Add((vertex, pathVertex));
                if (towers.Count == DemoMarkKills.Length) break;
            }
            return towers;
        }

        // The demo board starts with the keep and one lone block, so the staged looks need a castle: when there is no ground
        // wall yet, a band of walls two points thick goes up around the keep (the grid points DemoRingDistance and one more
        // edge steps away, skipping the map border). Each band point has two neighbours in the band, so it classifies as wall.
        private const int DemoRingDistance = 3;
        private void EnsureDemoWalls()
        {
            VertexCastleState castle = _placement.VertexState;
            foreach (KeyValuePair<VertexAddress, BlockRecord> block in castle.Blocks)
                if (block.Key.Level == 0 && castle.Classify(block.Key) == CellShape.Wall) return;
            string typeId = DemoBlockType(castle);
            int keep = castle.KeepVertex.VertexIndex;
            var distance = new Dictionary<int, int> { { keep, 0 } };
            var frontier = new Queue<int>();
            frontier.Enqueue(keep);
            var edits = new List<VertexEdit>();
            while (frontier.Count > 0)
            {
                int vertex = frontier.Dequeue();
                if (distance[vertex] >= DemoRingDistance + 1) continue;
                foreach (int next in castle.Topology.GetVertexNeighbors(vertex))
                {
                    if (distance.ContainsKey(next)) continue;
                    distance[next] = distance[vertex] + 1;
                    frontier.Enqueue(next);
                    if (distance[next] >= DemoRingDistance && !castle.Topology.IsBorderVertex(next))
                        edits.Add(VertexEdit.Place(new VertexAddress(next, 0), typeId, 0));
                }
            }
            castle.ApplyEdits(edits);
        }

        private string DemoBlockType(VertexCastleState castle)
        {
            foreach (BlockDefinition definition in _placement.Palette.Definitions)
                if (definition.Id != castle.KeepTypeId) return definition.Id;
            return null;
        }

        // Free ground points beside the path, outward from its middle, whose every grid neighbour is free too (so a block
        // there is an isolated tower), with the path point they stand beside.
        private IEnumerable<(int Vertex, int PathVertex)> FindDemoTowerSites(VertexCastleState castle)
        {
            IReadOnlyList<PathStep> steps = _tracker.Current.Steps;
            var onPath = new HashSet<int>();
            foreach (PathStep step in steps) onPath.Add(step.VertexIndex);
            for (int i = 0; i < steps.Count; i++)
            {
                int along = (steps.Count / 2 + i) % steps.Count;
                foreach (int vertex in castle.Topology.GetVertexNeighbors(steps[along].VertexIndex))
                {
                    if (onPath.Contains(vertex) || !IsFreeGround(castle, vertex)) continue;
                    bool isolated = true;
                    foreach (int next in castle.Topology.GetVertexNeighbors(vertex))
                        if (!IsFreeGround(castle, next)) isolated = false;
                    if (isolated) yield return (vertex, steps[along].VertexIndex);
                }
            }
        }

        private Vector2 VertexPoint(int vertexIndex) => _grid.Data.Vertices[vertexIndex];

        // Screenshot framing for the demos: orbit the camera around a grid point at the given distance.
        private void FrameDemo(int vertexIndex, float distance, float yaw, float pitch = 50f) =>
            FrameDemoAt(VertexPoint(vertexIndex), distance, yaw, pitch);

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

        private static bool IsFreeGround(VertexCastleState castle, int vertex) =>
            !castle.Contains(new VertexAddress(vertex, 0));

        // Cycles the ground blocks through a chip, a crack and a breach, after taking the pre-wave snapshot.
        private void StageDamagedCastle()
        {
            EnsureDemoWalls();
            VertexCastleState castle = _placement.VertexState;
            FrameDemo(castle.KeepVertex.VertexIndex, DemoDamageDistance, 30f, 55f);
            _preWaveSnapshot = castle.Capture();
            var ground = new List<VertexAddress>();
            foreach (KeyValuePair<VertexAddress, BlockRecord> block in castle.Blocks)
                if (block.Key.Level == 0 && block.Value.TypeId != castle.KeepTypeId) ground.Add(block.Key);
            Vector2 keep = VertexPoint(castle.KeepVertex.VertexIndex);
            for (int i = 0; i < ground.Count; i++)
            {
                // No walker struck these, so the staged attack comes from outside, away from the keep.
                _attackFrom[ground[i].VertexIndex] = (VertexPoint(ground[i].VertexIndex) - keep).normalized;
                float chipMid = (_waves.Health.ChipBelowFraction + _waves.Health.CrackBelowFraction) * 0.5f;
                float crackMid = _waves.Health.CrackBelowFraction * 0.5f;
                float remaining = i % 3 == 0 ? chipMid : i % 3 == 1 ? crackMid : 0f;
                _health.Damage(ground[i], (1f - remaining) * _health.MaxHealthOf(ground[i]));
            }
        }

        // Records the side of the strike before the damage, because a breach redraws its view as it happens.
        private void OnStrike(int vertexIndex, float damage, Vector2 fromDirection)
        {
            _attackFrom.TryGetValue(vertexIndex, out Vector2 sum);
            _attackFrom[vertexIndex] = sum + fromDirection;
            string striker = _strikerType ?? _spawner?.StrikingType; // story 087: who struck, for the balance harness
            if (vertexIndex == _placement.VertexState.KeepVertex.VertexIndex)
            {
                KeepStruck?.Invoke(striker, damage);
                _health.DamageAt(vertexIndex, damage);
                return;
            }
            // A destroyed block takes the blocks stacked on it down too (and a gate its frame); the report counts all of them.
            CellShape shape = _placement.VertexState.Classify(new VertexAddress(vertexIndex, 0));
            int before = CountBlocks();
            if (!_health.DamageAt(vertexIndex, damage)) return;
            _piecesLost += Mathf.Max(1, before - CountBlocks());
            if (shape == CellShape.Drawbridge) _bridgesFallen++; // story 029: a fallen drawbridge is no breach
            else
            {
                _breachShapes.Add(shape);
                BlockBroken?.Invoke(striker, shape);
            }
        }

        private int CountBlocks()
        {
            int count = 0;
            foreach (var _ in _placement.VertexState.Blocks) count++;
            return count;
        }

        // Story 083: what a survived Siege wave pays and ends. The free repair, the wave income and the interest come first; then the
        // timed rewards lose a wave, and the offer for the next pick opens. Interest counts the credits left before the income lands.
        // Story 085: a boss wave's challenge is settled in the same step, before the income, so interest counts its bonus.
        private void PayWaveRewards()
        {
            WaveRewardPay.Pay(_health, _ledger, _rewards, _challenge, _placement.VertexState);
            _lastChallenge = _challenge?.Result;
            if (_lastChallenge is ChallengeResult result)
                Debug.Log("Challenge " + result.Kind + ": " + (result.Met ? "met, paid " + result.Bonus : "missed"));
            if (_rewards == null) return;
            _rewards.WaveCleared();
            _offer = new RewardOffer(_rewards, _run.Seed, _score.WavesSurvived, UnitTypeAppeared);
            if (_offer.Cards.Count == 0) _offer = null; // nothing left to offer: no picker, and Continue is not locked
            else _offer.Changed += OnOfferChanged; // a pick lets building go on; story 086: a reroll or a pick is saved at once
            _pickerHidden = false;
            RefreshEditingLock();
        }

        private void EndWave(WaveOutcome outcome)
        {
            _spawner.Abort();
            if (_sandboxAttack && _attackEnd == SandboxAttackEnd.None) // story 078: Stop sets its own end first
                _attackEnd = outcome == WaveOutcome.KeepDestroyed ? SandboxAttackEnd.KeepFell : SandboxAttackEnd.AllDown;
            bool siege = IsSiege;
            // A demo wave (story 072, StartWaveForDemo) moves neither the wave number, the win, nor the run's end or score.
            bool lastWaveCleared = !_customWave && !siege && outcome == WaveOutcome.Cleared && _waveIndex == WaveCount - 1;
            if (outcome == WaveOutcome.KeepDestroyed && siege && !_customWave)
            {
                // Story 082: the keep fell, the endless run is over. The score is counted (and a new best saved) at once.
                _score.End();
                EndState = SiegeEndState.RunOver;
                Debug.Log("Siege run over: " + _score.WavesSurvived + " waves survived, best " + _score.Best +
                    (_score.NewBest ? " (new best)" : ""));
            }
            else if (outcome == WaveOutcome.KeepDestroyed && _sandboxAttack)
                _health.RestoreKeep(); // story 078: the report shows, no lose screen; the castle stays as the attack left it
            else if (outcome == WaveOutcome.KeepDestroyed)
            {
                _health.RestoreKeep(); // the castle stays as the wave left it; only the keep heals
                EndState = SiegeEndState.WaveLost;
            }
            else if (lastWaveCleared) EndState = SiegeEndState.RunWon;
            if (!_customWave && outcome == WaveOutcome.Cleared && siege)
            {
                // Story 082: waves never run out; each one survived scores and pays the wave income.
                _waveIndex++;
                _score.WaveSurvived();
                PayWaveRewards();
            }
            else if (!_customWave && outcome == WaveOutcome.Cleared && _waveIndex < WaveCount - 1) _waveIndex++;
            _challenge = null; // story 085: settled once above; a keep that fell pays nothing
            // Story 079: the free-repair reward mends a Sandbox attack's damage however it ended (Siege does it in PayWaveRewards).
            if (_sandboxAttack) WaveRewardPay.Pay(_health, null, _rewards);
            WaveEnded?.Invoke(outcome);
            if (lastWaveCleared) AllWavesCleared?.Invoke();
            Phases.TryTransition(GamePhase.Review);
            // Story 086: after the transition, which ends the siege and marks what faced the wave. The wave just played is
            // counted before the player can act, so quitting now can never bring it back; a lost run deletes its save.
            if (siege && !_customWave)
            {
                if (EndState == SiegeEndState.RunOver) DeleteRunSave();
                else if (outcome == WaveOutcome.Cleared) Autosave(SavedRunPhase.Review, "wave end");
            }
        }

        /// <summary>
        /// The route a unit of type <paramref name="stats"/> takes: the walkers' own; the ram's round houses and towers (story 072); or a
        /// climber's over walls where climbing is cheaper (story 073, <see cref="ClimbRuleOf"/>).
        /// </summary>
        public EnemyPath PathFor(UnitStats stats) => PathFor(stats, Pathfinding.BoardSides.Any);

        /// <summary>
        /// Story 075: as <see cref="PathFor(UnitStats)"/>, for a unit coming from <paramref name="side"/> (0 to 5, see
        /// <see cref="Pathfinding.BoardSides"/>); <see cref="Pathfinding.BoardSides.Any"/> is the route from any side.
        /// </summary>
        public EnemyPath PathFor(UnitStats stats, int side) =>
            stats.Climbs ? _tracker.ClimbingFrom(side, ClimbRuleOf(stats))
            : stats.Strikes == UnitStrikes.GatesWalls ? _tracker.GatesAndWallsFrom(side) : _tracker.CurrentFrom(side);

        /// <summary>
        /// How a climber of type <paramref name="stats"/> prices a wall (story 073): up to <see cref="ClimbLimit"/> levels, each level at
        /// the path cost of the ground it would walk in the same time (<see cref="UnitStats.ClimbTimePerLevel"/> times its speed, in
        /// average grid edges, at the open-ground cost), so the route weighs a climb against walking round by time.
        /// </summary>
        public ClimbRule ClimbRuleOf(UnitStats stats) => ClimbRuleFor(stats, _climbLimit, _meanEdge, _pathSettings.OpenCost);

        /// <summary>
        /// <see cref="ClimbRuleOf"/> without a scene, for the tests: a climber crosses walls up to <paramref name="climbLimit"/> levels
        /// (the climb-limit reward lowers it), each level priced as the ground it would walk in the same time.
        /// </summary>
        public static ClimbRule ClimbRuleFor(UnitStats stats, int climbLimit, float meanEdge, float openCost) =>
            new ClimbRule(stats.Climbs ? climbLimit : 0, meanEdge > 0f ? stats.ClimbTimePerLevel * stats.Speed / meanEdge * openCost : 0f);

        private static Predicate<PathCellKind> BreakRuleOf(UnitStrikes strikes) => strikes == UnitStrikes.GatesWalls ? EnemyPathfinder.IsGateOrWall : (Predicate<PathCellKind>)null;

        // Story 074: a unit's route from the grid point it last stood on to a raid's goal, with its strike and climb rules.
        private EnemyPath RaidPath(Walker unit, int goal) =>
            FieldToward(goal, unit.Stats).PathFrom(unit.LastPoint);

        // Story 074: a raider's way back, a fresh route to the keep from a grid point, with its strike and climb rules.
        private Func<int, EnemyPath> ReturnPath(Walker unit) => point => FieldToward(-1, unit.Stats).PathFrom(point);

        // Story 074: the castle as the pathfinder reads it, built on first use after each change (climb heights included, for climbers),
        // so the raids, returns and building scan of one frame read the blocks once.
        private PathGraph Graph
        {
            get
            {
                if (_pathGraph != null) return _pathGraph;
                _fields.Clear();
                return _pathGraph = new PathGraph(_placement.VertexState, true);
            }
        }

        // Story 074: every grid point's route to a goal (-1: the keep) for units of one type, searched once per castle state, so a group
        // called to one raid, or raiders going back together, share one search.
        private PathField FieldToward(int goal, UnitStats stats)
        {
            PathGraph graph = Graph;
            if (_fields.TryGetValue((goal, stats), out PathField field)) return field;
            return _fields[(goal, stats)] = EnemyPathfinder.FieldToward(graph, _pathSettings, BreakRuleOf(stats.Strikes),
                stats.Climbs ? ClimbRuleOf(stats) : (ClimbRule?)null, goal);
        }

        private void OnPathChanged(EnemyPath path)
        {
            _sandboxSynced = -1; // story 078: a side the castle cut off may be reachable again, or the other way round
            VertexCastleState castle = _placement.VertexState;
            if (castle.Water.Count == 0) _spawner.Repath((stats, side) => PathFor(stats, side)); // story 075: each from its own side
            // Story 029: heading straight for the nearest point of the new route could cut across water.
            else if (Phases.Current == GamePhase.Test)
                _spawner.RepathFrom((stats, point) => EnemyPathfinder.FindPath(castle, _pathSettings, point, BreakRuleOf(stats.Strikes),
                    stats.Climbs ? ClimbRuleOf(stats) : (ClimbRule?)null));
        }

        /// <summary>
        /// Whether two routes are one: the same points, each climbed over or not alike (story 073: a climber that crosses a wall where the
        /// walkers break it takes another route through the same points).
        /// </summary>
        public static bool SameRoute(EnemyPath a, EnemyPath b)
        {
            if (a.Steps.Count != b.Steps.Count) return false;
            for (int i = 0; i < a.Steps.Count; i++)
                if (a.Steps[i].VertexIndex != b.Steps[i].VertexIndex || a.Steps[i].ClimbLevels != b.Steps[i].ClimbLevels) return false;
            return true;
        }

        private static float MeanEdgeLength(QuadTopology topology, GridData grid)
        {
            float sum = 0f;
            int count = 0;
            for (int v = 0; v < topology.VertexCount; v++)
                foreach (int next in topology.GetVertexNeighbors(v))
                {
                    sum += Vector2.Distance(grid.Vertices[v], grid.Vertices[next]);
                    count++;
                }
            return count > 0 ? sum / count : 0f;
        }

        private void MarkTowerPointsStale()
        {
            _towerPointsStale = true;
            _pathGraph = null;
            _generated = null; // story 084: the sides units can come from may have changed
            _nextChallengeWave = -1; // story 085: the last tower or house may have gone, or a first one been built
        }

        // Story 073: the nearest grid point within `range` (on the ground) of `point` whose ground block is a tower, or -1. A tower standing
        // on a wall is not one: the archer would only hit the wall under it.
        private int NearestTower(Vector2 point, float range)
        {
            VertexCastleState castle = _placement.VertexState;
            if (_towerPointsStale)
            {
                _towerPointsStale = false;
                _towerPoints.Clear();
                foreach (KeyValuePair<VertexAddress, BlockRecord> block in castle.Blocks)
                    if (block.Key.Level == 0 && castle.Classify(block.Key) == CellShape.Tower) _towerPoints.Add(block.Key.VertexIndex);
                _towerPoints.Sort(); // the same castle always gives the same order, so ties resolve the same way
            }
            int nearest = -1;
            float best = range * range;
            foreach (int tower in _towerPoints)
            {
                float distance = (_grid.Data.Vertices[tower] - point).sqrMagnitude;
                if (distance > best) continue;
                best = distance;
                nearest = tower;
            }
            return nearest;
        }

        // Story 073: an archer's shot, flown by the tower fire with the tower shot's look in the type's shot tint, at the foot of the target.
        // It strikes when it arrives. Without the tower fire (an editor check) it strikes at once.
        private void Shoot(Walker archer, int vertex, float damage, Vector2 fromDirection)
        {
            if (_fire == null) _fire = FindFirstObjectByType<TowerFireController>();
            string type = archer.Stats.Type;
            if (_fire == null)
            {
                StrikeAs(type, vertex, damage, fromDirection);
                return;
            }
            Vector2 point = _grid.Data.Vertices[vertex];
            float foot = _placement.VertexState.GroundLevel(vertex) * _grid.Data.TerrainLevelHeight + _placement.BlockHeight * 0.5f;
            Vector3 target = _grid.transform.TransformPoint(new Vector3(point.x, foot, point.y));
            Color tint = _look.TryGetShotTint(archer.Stats.Type, out Color shot) ? shot : Color.white;
            _fire.FireUnitShot(archer.transform.position, target, tint, () => StrikeAs(type, vertex, damage, fromDirection));
        }

        // Story 087: a strike credited to a unit type (an archer's shot lands after the archer may be gone).
        private void StrikeAs(string type, int vertex, float damage, Vector2 fromDirection)
        {
            _strikerType = type;
            try { OnStrike(vertex, damage, fromDirection); }
            finally { _strikerType = null; }
        }

        // Registered after DecorView, so its Build recomputation has completed before Test freezes opening reservations.
        private void OnHousePhaseChanged(GamePhase previous,GamePhase next)
        {
            if(_placement!=null && _look!=null)_placement.SetHouseLook(_decorGlowMaterial,_look.Decor,()=>next==GamePhase.Build?null:DecorView?.Decor,next==GamePhase.Test);
        }

        private void OnPhaseChanged(GamePhase previous, GamePhase next)
        {
            RefreshEditingLock();
            if (_placement != null) _placement.SetGateLook(next == GamePhase.Build, next == GamePhase.Test);

            if (_placement != null) _placement.Cutaway.SetSuspended(next == GamePhase.Test); // the whole castle shows in Test
            if (previous == GamePhase.Test && _placement != null && _placement.VertexState != null)
            {
                _placement.VertexState.EndSiege();
                // Story 080: after EndSiege, so the columns it derives again are marked too. What the siege destroyed is
                // forgotten and costs full price to rebuild.
                _ledger?.MarkWaveFaced(_placement.VertexState);
            }
            if (next == GamePhase.Build && _placement != null && _placement.VertexState != null)
                _placement.VertexState.ReleaseDrawbridges(); // story 029: a fallen one lies across the water through Review
            if (next == GamePhase.Review && _spawner != null) _spawner.ClearFallen(); // defeated walkers stay down until Review
        }
    }
}
