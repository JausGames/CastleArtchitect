using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using CastleArchitect.Building;
using CastleArchitect.DualGrid;
using CastleArchitect.Grid;
using CastleArchitect.Pathfinding;
using UnityEngine;

namespace CastleArchitect.Siege
{
    /// <summary>
    /// Balance harness for story 087, started by <see cref="SiegeDirector"/> for <c>--siege-balance &lt;log path&gt;</c> in Siege mode. It
    /// plays one whole endless run the way a player with a fixed build plan would, at a fixed frame time, and writes what happened:
    /// <list type="bullet">
    /// <item>The castle (<c>--balance-castle walled|modest|spam</c>, default walled) is a build plan, a list of steps in priority order.
    /// Before every wave the harness clears the rubble, repairs what it can afford (all at once, else the keep, then towers, then
    /// the rest), then walks the plan from the top and buys each step whose blocks are missing (a block the siege destroyed is rebuilt
    /// at full price) until a step costs more than the credits left. Every castle gets the same credits: the data's start and income,
    /// and whatever the run earns. <c>walled</c>: a ring of walls <c>--balance-ring</c> grid steps from the keep (default 4) with one
    /// gate where the walkers' route crosses it, two towers flanking the gate (a gatehouse), a killing ground of towers inside the gate,
    /// towers by the keep, towers on the ring, then heights. <c>modest</c>: the same without the killing ground. <c>spam</c>: lone towers
    /// two blocks high in four rings round the keep, keeping the route lane open, then heights; <c>spam1</c>: the same sites one block
    /// high first (the balance review's literal plan).</item>
    /// <item>After each wave survived it takes one reward from the offer (<c>--balance-picker smart|worth|random|first|none</c>, default smart;
    /// see <see cref="CardValue"/> for the player the smart picker stands for; <c>worth</c> values cards by <c>--balance-worth</c>; <c>none</c>
    /// takes nothing, for control runs), and logs every card offered and the one taken.</item>
    /// <item>It counts, per unit type, the blocks that type destroyed and the damage it did to the keep
    /// (<see cref="SiegeDirector.BlockBroken"/>, <see cref="SiegeDirector.KeepStruck"/>).</item>
    /// </list>
    /// The run ends when the keep falls, or after <c>--balance-max-waves</c> waves (default 40). The log ends with machine-readable
    /// <c>summary</c> and <c>picks</c> lines. Two runs of the same build, data and arguments write the same file. Quits the player when done.
    /// Use <c>--run-save-file</c> and <c>--best-score-file</c> so the player's own run and best score are not touched.
    /// </summary>
    public sealed class SiegeBalanceStage : MonoBehaviour
    {
        /// <summary>The launch argument; the next argument is the log path.</summary>
        public const string Argument = "--siege-balance";

        /// <summary>The castle plan: walled, modest or spam.</summary>
        public const string CastleArgument = "--balance-castle";

        /// <summary>How rewards are taken: smart, worth, random, first or none.</summary>
        public const string PickerArgument = "--balance-picker";

        /// <summary>The run stops after this many waves even if the keep stands.</summary>
        public const string MaxWavesArgument = "--balance-max-waves";

        /// <summary>
        /// For the <c>worth</c> picker: a text file of lines <c>&lt;reward id&gt; &lt;worth&gt;</c> (waves gained, measured by holding the reward
        /// from the start against runs without it). Rewards it does not list are valued as the smart picker values them.
        /// </summary>
        public const string WorthArgument = "--balance-worth";

        /// <summary>The walled and modest castles' ring distance from the keep, in grid steps.</summary>
        public const string RingArgument = "--balance-ring";

        /// <summary>The walled and modest castles carry a tower on every Nth outer band point (default 4).</summary>
        public const string BandTowersArgument = "--balance-band-towers";

        // Harness timing and plan layout; none is a gameplay value.
        private const float FrameTime = 0.02f;         // fixed step: 50 frames a game second
        private const int SettleFrames = 3;
        private const int MaxWaveFrames = 30000;       // ten game minutes: a wave past this is logged as stuck and the run stops
        private const int DefaultMaxWaves = 40;
        private const int DefaultRing = 4;
        private const int RingTowerEvery = 4;          // default: every fourth outer band point (round the keep) carries a tower
        private const int WallChunk = 6;               // band points raised together in one step
        private const int BandChunk = 8;               // band points built together in one step
        private const int MaxTowerBlocks = 6;          // plans raise towers up to this many blocks
        private const int MaxSavingPhases = 2;         // build phases a player saves for one step before buying past it
        private static readonly int[] SpamRings = { 2, 4, 6, 8 };
        private const double PickerNoise = 0.45;       // the smart picker's spread: the log-normal sigma on each card's value

        private SiegeDirector _director;
        private GridRenderer _grid;
        private string _logPath, _castleName, _picker;
        private int _maxWaves, _ring, _seed, _bandTowerEvery;
        private readonly StringBuilder _log = new StringBuilder();
        private readonly List<PlanStep> _plan = new List<PlanStep>();
        private readonly HashSet<PlanStep> _blocked = new HashSet<PlanStep>();
        private readonly Dictionary<PlanStep, int> _saving = new Dictionary<PlanStep, int>();
        private readonly Dictionary<string, double> _worth = new Dictionary<string, double>();
        private readonly HashSet<PlanStep> _built = new HashSet<PlanStep>();
        private string _typeId;
        private System.Random _random;

        // Per wave and per run counts.
        private readonly SortedDictionary<string, int> _brokenByType = new SortedDictionary<string, int>();
        private readonly SortedDictionary<string, int> _brokenShapes = new SortedDictionary<string, int>();
        private readonly SortedDictionary<string, float> _keepByType = new SortedDictionary<string, float>();
        private readonly SortedDictionary<string, int> _runBrokenByType = new SortedDictionary<string, int>();
        private readonly SortedDictionary<string, float> _runKeepByType = new SortedDictionary<string, float>();
        private readonly SortedDictionary<string, int> _offered = new SortedDictionary<string, int>();
        private readonly SortedDictionary<string, int> _picked = new SortedDictionary<string, int>();
        private readonly List<string> _pickOrder = new List<string>();
        private int _spentBuilding, _spentRepairs, _stuckWaves;

        private sealed class PlanStep
        {
            public readonly string Name;
            public readonly List<VertexAddress> Blocks;
            public readonly bool Plug; // a stretch of wall: rebuilt before anything else once it has stood
            public PlanStep(string name, IEnumerable<VertexAddress> blocks, bool plug)
            {
                Name = name;
                Plug = plug;
                Blocks = blocks.OrderBy(b => b.Level).ThenBy(b => b.VertexIndex).ToList();
            }
        }

        /// <summary>Read the harness arguments and play the run, writing to <paramref name="logPath"/>.</summary>
        public void Begin(SiegeDirector director, GridRenderer grid, string logPath)
        {
            _director = director;
            _grid = grid;
            _logPath = logPath;
            string[] args = Environment.GetCommandLineArgs();
            _castleName = ArgumentValue(args, CastleArgument) ?? "walled";
            _picker = ArgumentValue(args, PickerArgument) ?? "smart";
            _maxWaves = int.TryParse(ArgumentValue(args, MaxWavesArgument), out int max) ? max : DefaultMaxWaves;
            _ring = int.TryParse(ArgumentValue(args, RingArgument), out int ring) ? ring : DefaultRing;
            _bandTowerEvery = int.TryParse(ArgumentValue(args, BandTowersArgument), out int every) && every > 0 ? every : RingTowerEvery;
            string worthPath = ArgumentValue(args, WorthArgument);
            if (worthPath != null && File.Exists(worthPath))
                foreach (string line in File.ReadAllLines(worthPath))
                {
                    string[] parts = line.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
                    if (parts.Length >= 2 && double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out double w)) _worth[parts[0]] = w;
                }
            Application.runInBackground = true;
            Time.captureDeltaTime = FrameTime;
            StartCoroutine(Run());
        }

        private static string ArgumentValue(string[] args, string name)
        {
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == name) return args[i + 1];
            return null;
        }

        private VertexCastleState Castle => _director.Placement.VertexState;

        private IEnumerator Run()
        {
            yield return null;
            while (!_director.Ready) yield return null;
            if (!_director.IsSiege || _director.Ledger == null)
            {
                Finish("REFUSED: the harness needs Siege mode with credits (launch with --mode siege)");
                yield break;
            }
            _seed = _director.Run.Seed;
            _random = new System.Random(_seed * 7919 + 87);
            _typeId = _director.Placement.Palette.Definitions.First(d => d.Id != Castle.KeepTypeId).Id;
            _director.BlockBroken += (type, shape) =>
            {
                Count(_brokenByType, type ?? "none", 1);
                Count(_brokenShapes, shape.ToString(), 1);
            };
            _director.KeepStruck += (type, damage) => Count(_keepByType, type ?? "none", damage);
            ClearCastle();
            for (int i = 0; i < SettleFrames; i++) yield return null;

            EconomySettings economy = _director.Ledger.Economy;
            _log.AppendLine($"siege balance: castle {_castleName} (ring {_ring}, band tower every {_bandTowerEvery}), seed {_seed}, picker {_picker}{(_worth.Count > 0 ? $" ({_worth.Count} measured worths)" : "")}, " +
                $"max waves {_maxWaves}, frame time {FrameTime}");
            _log.AppendLine($"economy: start {economy.StartingCredits}, income {economy.WaveIncome}, repair factor {F(economy.RepairFactor)}, " +
                $"keep repair {economy.KeepRepairValue}, challenge bonus {economy.ChallengeBonus} ({economy.ChallengeKillSeconds} s), " +
                $"ground costs wall {CostRule.BlockCost(economy, 0, CellShape.Wall)} tower {CostRule.BlockCost(economy, 0, CellShape.Tower)} " +
                $"house {CostRule.BlockCost(economy, 0, CellShape.House)}, gatehouse {economy.GatehouseCost}");
            _log.AppendLine("held at start: " + (_director.Rewards == null || _director.Rewards.Active.Count == 0 ? "none"
                : string.Join(", ", _director.Rewards.Active.Select(a => $"{a.Def.Id} x{a.Stacks}"))));
            if (!BuildPlan(out string why))
            {
                Finish("REFUSED: no plan: " + why);
                yield break;
            }
            _log.AppendLine($"plan: {_plan.Count} steps, {_plan.Sum(s => s.Blocks.Count)} blocks; route {_director.CurrentPath.Steps.Count} points on the empty board");

            string stop = null;
            while (stop == null)
            {
                int wave = _director.WaveIndex + 1;
                int creditsBefore = _director.Ledger.Credits;
                string between = Between();
                for (int i = 0; i < SettleFrames; i++) yield return null;
                WaveDefinition next = _director.NextWaveDefinition;
                CastleCounts counts = Counts();
                _log.AppendLine($"wave {wave}{(next.IsBoss ? " (boss)" : "")}: {next.EnemyCount} units [{Mix(next)}], health x{F(next.HealthFactor)}, " +
                    $"challenge {(_director.NextChallenge?.ToString() ?? "none")}");
                _log.AppendLine($"  build: credits {creditsBefore} -> {_director.Ledger.Credits}; {between}");
                _log.AppendLine($"  castle: {counts.Blocks} blocks, towers {counts.Towers} (tallest {counts.TallestTower}, " +
                    $"3+ high {counts.TallTowers}), walls {counts.Walls} (tallest {counts.TallestWall}), gates {counts.Gates}, " +
                    $"gatehouses {counts.Gatehouses}, keep health {F(_director.Health.KeepHealth)}");
                EnemyPath path = _director.CurrentPath;
                _log.AppendLine($"  route: {path.Steps.Count} points, cost {F(path.TotalCost)}, breaks [" +
                    string.Join(", ", path.Steps.Where(st => st.MustBreak).Select(st => $"{st.Kind}@{st.VertexIndex}")) + "]");
                _brokenByType.Clear();
                _keepByType.Clear();
                if (!_director.StartWave())
                {
                    stop = "wave refused: " + _director.LastStartRefusal;
                    break;
                }
                int frames = 0;
                while (_director.Phases.Current == GamePhase.Test && frames < MaxWaveFrames)
                {
                    yield return null;
                    frames++;
                }
                bool stuck = frames >= MaxWaveFrames;
                if (stuck)
                {
                    _stuckWaves++;
                    _log.AppendLine("  STUCK: still alive " + string.Join(", ", _director.Spawner.Alive.Select(u =>
                        $"{u.Stats.Type} {F(Vector2.Distance(new Vector2(u.transform.localPosition.x, u.transform.localPosition.z), Point(Castle.KeepVertex.VertexIndex)))} from the keep" +
                        (u.IsRaiding ? " raiding" : ""))) + $", unspawned {_director.Spawner.Unspawned}; the wave is ended as cleared");
                    _director.EndWaveForDemo();
                }
                foreach (var p in _brokenByType) Count(_runBrokenByType, p.Key, p.Value);
                foreach (var p in _keepByType) Count(_runKeepByType, p.Key, p.Value);
                bool over = _director.EndState == SiegeEndState.RunOver;
                string outcome = stuck ? "STUCK" : over ? "keep fell" : "cleared";
                ChallengeResult? challenge = _director.LastChallenge;
                _log.AppendLine($"  end: {outcome} after {frames} frames, kills {_director.WalkersKilled}/{next.EnemyCount}, " +
                    $"blocks lost {_director.PiecesLost}, keep health {F(_director.Health.KeepHealth)}" +
                    (challenge.HasValue ? $", challenge {challenge.Value.Kind} {(challenge.Value.Met ? "met +" + challenge.Value.Bonus : "missed")}" : ""));
                _log.AppendLine("  broken by: " + Join(_brokenByType) + "; keep hit by: " + Join(_keepByType));
                if (over) stop = "keep fell";
                else if (wave >= _maxWaves) stop = "max waves";
                if (stop == null) yield return null;
            }

            int survived = _director.Score != null ? _director.Score.WavesSurvived : _director.WaveIndex;
            _log.AppendLine($"run over: {stop}");
            _log.AppendLine($"summary castle={_castleName} seed={_seed} picker={_picker} survived={survived} stop={stop.Replace(' ', '_')} " +
                $"spent_building={_spentBuilding} spent_repairs={_spentRepairs} credits_left={_director.Ledger.Credits} stuck_waves={_stuckWaves} " +
                $"broken={JoinCompact(_runBrokenByType)} shapes={JoinCompact(_brokenShapes)} keep_hits={JoinCompact(_runKeepByType)}");
            _log.AppendLine("picks " + string.Join(",", _pickOrder));
            _log.AppendLine("offers " + string.Join(",", _offered.Select(p => $"{p.Key}:{p.Value}:{(_picked.TryGetValue(p.Key, out int n) ? n : 0)}")));
            Finish(null);
        }

        private void Finish(string error)
        {
            if (error != null) _log.AppendLine(error);
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(_logPath)));
            File.WriteAllText(_logPath, _log.ToString());
            Debug.Log("[siege-balance] written " + _logPath);
            Application.Quit();
        }

        // ---- between waves ----

        // The reward pick, rubble, repairs and the plan; returns a line on what was done.
        private string Between()
        {
            var said = new List<string>();
            if (_director.RewardPending && _picker != "none") said.Add(Pick());
            if (_director.Phases.Current != GamePhase.Build) _director.Continue();
            BetweenWaves mending = _director.Mending;
            int rubble = 0;
            foreach (VertexAddress breach in _director.Health.Breaches.ToArray())
                if (mending.ClearRubble(breach)) rubble++;
            if (rubble > 0) said.Add($"cleared rubble {rubble}");

            int before = _director.Ledger.Credits;
            int damaged = _director.Health.DamagedVertices.Count();
            if (damaged > 0)
            {
                if (!mending.TryRepairAll(out int all))
                {
                    // Not all of it: the keep first, then towers, then the rest, each while it can be paid.
                    foreach (VertexAddress v in _director.Health.DamagedVertices.OrderBy(RepairOrder).ThenBy(v => v.VertexIndex).ThenBy(v => v.Level).ToArray())
                        mending.TryRepair(v, out _);
                }
                int left = _director.Health.DamagedVertices.Count();
                said.Add($"repaired {damaged - left}/{damaged} for {before - _director.Ledger.Credits}");
            }
            _spentRepairs += before - _director.Ledger.Credits;

            before = _director.Ledger.Credits;
            int steps = 0, blocks = 0;
            string waiting = "";
            // Holes in the wall first: a band segment that stood before and lost blocks is rebuilt ahead of the plan's order.
            IEnumerable<PlanStep> order = _plan.Where(st => st.Plug && _built.Contains(st)).Concat(_plan);
            foreach (PlanStep step in order)
            {
                if (_blocked.Contains(step)) continue;
                List<VertexAddress> missing = step.Blocks.Where(b => !Castle.Contains(b)).ToList();
                if (missing.Count == 0) continue;
                if (!missing.All(b => b.Level == 0 || Castle.Contains(new VertexAddress(b.VertexIndex, b.Level - 1)) ||
                                      missing.Contains(new VertexAddress(b.VertexIndex, b.Level - 1))))
                    continue; // waits for the step below it to be rebuilt
                VertexEdit[] edits = missing.Select(b => VertexEdit.Place(b, _typeId, 0)).ToArray();
                if (!_director.Ledger.TryApply(Castle, c => c.ApplyEdits(edits) > 0, out EditQuote quote))
                {
                    if (quote.Refusal == PlacementRefusal.NotEnoughCredits)
                    {
                        // A player saves for the next step, but not for ever: after saving through MaxSavingPhases build phases
                        // for a step it never had, it buys what it can further down the plan. What the siege destroyed is
                        // always rebuilt first.
                        _saving.TryGetValue(step, out int phases);
                        _saving[step] = phases + 1;
                        bool skip = phases >= MaxSavingPhases && !_built.Contains(step);
                        waiting = $"; saving for '{step.Name}' ({quote.Price}){(skip ? ", buying past it" : "")}";
                        if (skip) continue;
                        break;
                    }
                    _blocked.Add(step);
                    _log.AppendLine($"  plan step '{step.Name}' cannot be placed; dropped");
                    continue;
                }
                if (GateRule.Compute(Castle).NeedsGate || EnemyPathfinder.IsCutOffByWater(Castle, _director.CurrentPath))
                {
                    _director.Ledger.TryUndo(Castle, out _);
                    _blocked.Add(step);
                    _log.AppendLine($"  plan step '{step.Name}' would close the keep in; undone and dropped");
                    continue;
                }
                steps++;
                blocks += missing.Count;
                _saving.Remove(step);
                _built.Add(step);
            }
            _spentBuilding += before - _director.Ledger.Credits;
            said.Add($"built {steps} steps, {blocks} blocks for {before - _director.Ledger.Credits}{waiting}");
            return string.Join("; ", said);
        }

        private int RepairOrder(VertexAddress v)
        {
            if (v.Equals(Castle.KeepVertex)) return 0;
            return _director.Health.ShapeAt(v) == CellShape.Tower ? 1 : 2;
        }

        // ---- rewards ----

        private string Pick()
        {
            RewardOffer offer = _director.Offer;
            IReadOnlyList<RewardDef> cards = offer.Cards;
            foreach (RewardDef card in cards) Count(_offered, card.Id, 1);
            int choice = 0;
            if (_picker == "random") choice = _random.Next(cards.Count);
            else if (_picker == "smart" || _picker == "worth")
            {
                CastleCounts counts = Counts();
                double best = double.NegativeInfinity;
                for (int i = 0; i < cards.Count; i++)
                {
                    double worth = _picker == "worth" && _worth.TryGetValue(cards[i].Id, out double measured) ? measured : CardValue(cards[i], counts);
                    double value = Math.Max(0.02, worth) * Math.Exp(PickerNoise * Gaussian());
                    if (value > best) { best = value; choice = i; }
                }
            }
            RewardDef taken = cards[choice];
            offer.Pick(choice);
            Count(_picked, taken.Id, 1);
            _pickOrder.Add(taken.Id);
            return $"offer [{string.Join(", ", cards.Select(c => c.Id))}] took {taken.Id}";
        }

        /// <summary>
        /// The smart picker's estimate of a card, for a player who reads the cards against the castle in front of them: a rough
        /// worth in waves, from what the card says and what the castle has. Global attack cards are worth more with more towers; a
        /// card that needs a feature the castle lacks (towers 3 high for double shot, a gate for gate cards, walls 2 high for the
        /// climb limit) is worth little; economy cards are worth more early; one-wave cards are worth more before a boss. A log-normal
        /// spread then stands for the differences between players. These are a player model for the harness, not gameplay values.
        /// </summary>
        private double CardValue(RewardDef card, CastleCounts c)
        {
            int wave = _director.WaveIndex + 1;
            bool boss = _director.NextWaveDefinition.IsBoss;
            double towers = Math.Min(1.5, c.Towers / 10.0);
            double early = Math.Max(0.25, 1.0 - wave / 20.0);
            bool brutes = _director.UnitTypeAppeared("brute") || _director.UnitTypeAppeared("ram");
            switch (card.Effect)
            {
                case RewardEffect.TowerDamage:
                case RewardEffect.FireRate: return 0.6 + 0.5 * towers;
                case RewardEffect.TowerRange: return 0.4 + 0.4 * towers;
                case RewardEffect.FireArrows: return (brutes ? 0.8 : 0.4) + 0.3 * towers;
                case RewardEffect.Splash: return 0.5 + 0.5 * towers;
                case RewardEffect.Piercing: return brutes ? 0.9 : 0.3;
                case RewardEffect.DoubleShot: return c.Towers == 0 ? 0 : 2.0 * c.TowersAtLeast((int)card.Value) / (double)c.Towers;
                case RewardEffect.FlankBonus: return c.Gates + c.Gatehouses > 0 ? 0.4 : 0.05;
                case RewardEffect.WallHealth: return c.Walls > 0 ? 0.2 + Math.Min(0.4, c.Walls / 60.0) : 0.02;
                case RewardEffect.GateHealth: return c.Gates + c.Gatehouses > 0 ? 0.4 : 0.02;
                case RewardEffect.Gatehouse: return c.Gatehouses > 0 ? 0.7 : 0.02;
                case RewardEffect.BatterBonus: return c.TallestWall >= 3 ? 0.4 : 0.05;
                case RewardEffect.KeepHealth: return 0.5;
                case RewardEffect.ClimbLimit: return _director.UnitTypeAppeared("climber") && c.TallestWall >= (int)card.Value2 ? 1.0 : 0.1;
                case RewardEffect.WaveIncome: return 1.2 * early;
                case RewardEffect.Interest: return 0.9 * early;
                case RewardEffect.RepairDiscount: return 0.6;
                case RewardEffect.HouseDiscount: return c.Houses > 0 ? 0.4 : 0.05;
                case RewardEffect.RerollDiscount: return 0.3;
                case RewardEffect.SlowUnits: return boss ? 1.2 : 0.5;
                case RewardEffect.DoubleDamage: return boss ? 1.4 : 0.6;
                case RewardEffect.FreeRepair: return 0.6;
                default: return 0.3;
            }
        }

        private double Gaussian()
        {
            double u1 = 1.0 - _random.NextDouble(), u2 = _random.NextDouble();
            return Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Cos(2.0 * Math.PI * u2);
        }

        // ---- castle counts ----

        private struct CastleCounts
        {
            public int Blocks, Towers, TallTowers, TallestTower, Walls, TallestWall, Gates, Gatehouses, Houses;
            public List<int> TowerHeights;
            public int TowersAtLeast(int blocks) => TowerHeights.Count(h => h >= blocks);
        }

        private CastleCounts Counts()
        {
            VertexCastleState castle = Castle;
            var c = new CastleCounts { TowerHeights = new List<int>() };
            var ground = new HashSet<int>();
            foreach (var block in castle.Blocks)
            {
                if (block.Value.TypeId == castle.KeepTypeId) continue;
                c.Blocks++;
                if (block.Key.Level == 0) ground.Add(block.Key.VertexIndex);
            }
            var nearGround = new HashSet<int>();
            foreach (int v in ground)
            {
                int height = 0;
                while (castle.Contains(new VertexAddress(v, height))) height++;
                switch (castle.Classify(new VertexAddress(v, 0)))
                {
                    case CellShape.Tower:
                        c.Towers++;
                        c.TowerHeights.Add(height);
                        c.TallestTower = Math.Max(c.TallestTower, height);
                        if (height >= 3) c.TallTowers++;
                        break;
                    case CellShape.Wall:
                        c.Walls++;
                        c.TallestWall = Math.Max(c.TallestWall, height);
                        break;
                    case CellShape.House: c.Houses++; break;
                }
                foreach (int n in castle.Topology.GetVertexNeighbors(v)) nearGround.Add(n);
            }
            foreach (int v in nearGround)
            {
                if (ground.Contains(v)) continue;
                CellShape shape = castle.Classify(new VertexAddress(v, 0));
                if (shape == CellShape.Gate) c.Gates++;
                else if (shape == CellShape.Gatehouse) c.Gatehouses++;
            }
            return c;
        }

        // ---- plans ----

        private bool BuildPlan(out string why)
        {
            why = null;
            _plan.Clear();
            int keep = Castle.KeepVertex.VertexIndex;
            Dictionary<int, int> fromKeep = Distances(64, keep);
            int[] route = _director.CurrentPath.Steps.Select(s => s.VertexIndex).ToArray();
            var onRoute = new HashSet<int>(route);
            switch (_castleName)
            {
                case "spam":
                case "spam1": return SpamPlan(fromKeep, route, _castleName == "spam1", out why);
                case "walled":
                case "modest": return WalledPlan(fromKeep, route, onRoute, _castleName == "walled", out why);
                default:
                    why = "unknown castle " + _castleName;
                    return false;
            }
        }

        // The walled and modest plans. The wall is a band two grid points thick (`_ring` and one more steps from the keep): points the
        // same distance from the keep never share a grid edge, so a band of one would be a row of lone towers. The gate is a passage
        // through it, an outer point where the walkers' route crosses and the inner point next to it, as in WaveReplayStage.
        private bool WalledPlan(Dictionary<int, int> fromKeep, int[] route, HashSet<int> onRoute, bool killingGround, out string why)
        {
            why = null;
            int border = fromKeep.Where(p => Castle.Topology.IsBorderVertex(p.Key)).Select(p => p.Value).DefaultIfEmpty(int.MaxValue).Min();
            if (_ring + 2 >= border)
            {
                why = $"ring {_ring} reaches the map edge ({border} steps)";
                return false;
            }
            List<int> band = fromKeep.Where(p => (p.Value == _ring || p.Value == _ring + 1) && Buildable(p.Key)).Select(p => p.Key).OrderBy(v => v).ToList();
            var bandSet = new HashSet<int>(band);
            int crossing = route.FirstOrDefault(v => fromKeep.TryGetValue(v, out int d) && d == _ring + 1);
            Vector2 crossAt = Point(crossing);
            // The passage: the outer point nearest the crossing, with an inner point beside it, whose walls the classifier reads as a
            // gate once the rest of the band stands (tried on a scratch copy). On some maps the nearest pair leaves no gate, only a
            // hole, so the next pair is tried; failing all, the nearest pair is kept.
            int gateOuter = -1, gateInner = -1;
            int[] gateWalls = null;
            List<int> walls = null;
            foreach (int outer in band.Where(v => fromKeep[v] == _ring + 1).OrderBy(v => (Point(v) - crossAt).sqrMagnitude).ThenBy(v => v))
            {
                foreach (int step in Neighbours(outer).Where(n => bandSet.Contains(n) && fromKeep[n] == _ring)
                    .OrderBy(n => onRoute.Contains(n) ? 0 : 1).ThenBy(n => n))
                {
                    List<int> rest = band.Where(v => v != outer && v != step).ToList();
                    VertexCastleState scratch = Castle.CreateScratchCopy();
                    scratch.ApplyEdits(rest.Select(v => VertexEdit.Place(At(v, 0), _typeId, 0)).ToArray());
                    int[] sides = VertexClassifier.TryGetGateWalls(scratch, outer, out int wallA, out int wallB) ? new[] { wallA, wallB }
                        : VertexClassifier.TryGetGateWalls(scratch, step, out wallA, out wallB) ? new[] { wallA, wallB } : null;
                    if (sides != null)
                    {
                        // The gatehouse towers too: with them up, the band must still leave the keep a way out through a gate.
                        scratch.ApplyEdits(sides.Select(v => VertexEdit.Place(At(v, 1), _typeId, 0)).ToArray());
                        if (GateRule.Compute(scratch).NeedsGate) sides = null;
                    }
                    if (gateOuter < 0 || (gateWalls == null && sides != null))
                    {
                        gateOuter = outer;
                        gateInner = step;
                        walls = rest;
                        gateWalls = sides;
                    }
                    if (sides != null) break;
                }
                if (gateWalls != null) break;
            }
            if (gateOuter < 0)
            {
                why = "no outer band point has an inner one beside it for a gate";
                return false;
            }
            // Failing a gate the classifier reads, the walls beside the passage nearest the crossing carry the gatehouse towers.
            if (gateWalls == null)
            {
                _log.AppendLine("  no band passage reads as a gate on this map; the castle keeps an open passage");
                int o = gateOuter, n = gateInner;
                gateWalls = Neighbours(o).Concat(Neighbours(n)).Where(v => walls.Contains(v)).Distinct()
                    .OrderBy(v => (Point(v) - crossAt).sqrMagnitude).ThenBy(v => v).Take(2).ToArray();
            }
            Vector2 gateAt = Point(gateOuter);

            // Lone tower sites inside the band, from two steps off the keep to two steps in from the band, nearest the gate first. The
            // walled castle takes them all (its killing ground); the modest one only the two farthest from the gate (by the keep).
            var taken = new HashSet<int>(band);
            List<int> sites = LoneSites(fromKeep.Where(p => p.Value >= 2 && p.Value <= _ring - 2).Select(p => p.Key), onRoute, taken,
                v => (Point(v) - gateAt).sqrMagnitude, killingGround ? int.MaxValue : 64);
            List<int> inner = killingGround ? sites : sites.Skip(Math.Max(0, sites.Count - 2)).ToList();
            List<int> first = inner.Take(2).ToList();

            // Towers first (two inside, then the two that will flank the gate, standing alone until the band joins them), then the band.
            foreach (int v in first) Add("inner tower", new[] { At(v, 0), At(v, 1) });
            Add("gatehouse towers", gateWalls.SelectMany(v => new[] { At(v, 0), At(v, 1) }));
            // The band in segments round the keep, starting beside the gate, so no single step costs much more than a wave's income;
            // the last one closes the band (the gate passage stays open). An inner tower follows each segment, so a wide band does not
            // leave the castle without towers while it goes up.
            List<int> bandRound = walls.OrderBy(v => Angle(v, gateAt)).ToList();
            List<int> later = inner.Skip(2).ToList();
            int next = 0;
            for (int i = 0; i < bandRound.Count; i += BandChunk)
            {
                Add("band of walls", bandRound.Skip(i).Take(BandChunk).Select(v => At(v, 0)), plug: true);
                if (next < later.Count) Add("inner tower", new[] { At(later[next], 0), At(later[next++], 1) });
            }
            foreach (int v in later.Skip(next)) Add("inner tower", new[] { At(v, 0), At(v, 1) });

            // Towers on the outer band: every fourth point round the keep, counted from the gate, not the gate's own.
            List<int> round = walls.Where(v => fromKeep[v] == _ring + 1 && !gateWalls.Contains(v)).OrderBy(v => Angle(v, gateAt)).ToList();
            List<int> ringTowers = round.Where((v, i) => i % _bandTowerEvery == _bandTowerEvery / 2).ToList();
            foreach (int v in ringTowers) Add("band tower", new[] { At(v, 1) });
            Add("gatehouse towers 3 high", gateWalls.Select(v => At(v, 2)));
            foreach (int v in ringTowers) Add("band tower 3 high", new[] { At(v, 2) });
            List<int> plainWalls = walls.Where(v => !ringTowers.Contains(v) && !gateWalls.Contains(v)).OrderBy(v => Angle(v, gateAt)).ToList();
            for (int i = 0; i < plainWalls.Count; i += WallChunk)
                Add("walls 2 high", plainWalls.Skip(i).Take(WallChunk).Select(v => At(v, 1)));
            List<int> towers = gateWalls.Concat(ringTowers).Concat(inner).ToList();
            for (int level = 2; level < MaxTowerBlocks; level++)
                foreach (int v in towers)
                    if (level >= 3 || inner.Contains(v)) Add($"tower {level + 1} high", new[] { At(v, level) });
            float bandDistance = band.Where(v => fromKeep[v] == _ring).Min(v => Vector2.Distance(Point(v), Point(Castle.KeepVertex.VertexIndex)));
            _log.AppendLine($"plan {_castleName}: band of {walls.Count} walls {_ring}-{_ring + 1} steps out (inner edge {F(bandDistance)} from the keep), gate passage {gateOuter}/{gateInner} " +
                $"({gateWalls.Length} gatehouse towers), {inner.Count} inner towers, {ringTowers.Count} band towers");
            return true;
        }

        // `oneHigh`: the balance review's literal plan (spam1), every site one block high before any is raised; otherwise each tower
        // goes up two blocks high at once, as a player facing archers (range 1.6, beyond a one-block tower's 1.5) would build it.
        private bool SpamPlan(Dictionary<int, int> fromKeep, int[] route, bool oneHigh, out string why)
        {
            why = null;
            var lane = new HashSet<int>(Distances(1, route).Keys);
            var planned = new List<int>();
            var plannedSet = new HashSet<int>();
            foreach (int ring in SpamRings)
                foreach (int v in fromKeep.Where(p => p.Value == ring).Select(p => p.Key).OrderBy(v => v))
                {
                    if (!Buildable(v) || lane.Contains(v) || Neighbours(v).Any(n => plannedSet.Contains(n) || !Buildable(n))) continue;
                    planned.Add(v);
                    plannedSet.Add(v);
                }
            if (planned.Count == 0)
            {
                why = "no lone tower site";
                return false;
            }
            if (oneHigh)
            {
                foreach (int v in planned) Add("spam tower", new[] { At(v, 0) });
                foreach (int v in planned) Add("spam tower 2 high", new[] { At(v, 1) });
            }
            else foreach (int v in planned) Add("spam tower", new[] { At(v, 0), At(v, 1) });
            for (int level = 2; level < MaxTowerBlocks; level++)
                foreach (int v in planned) Add($"spam tower {level + 1} high", new[] { At(v, level) });
            _log.AppendLine($"plan {_castleName}: {planned.Count} lone tower sites in rings {string.Join("/", SpamRings)}, route lane of {lane.Count} points kept open");
            return true;
        }

        // Up to `count` sites from `candidates`, nearest first by `order`: buildable, off the route, with no taken or chosen neighbour.
        private List<int> LoneSites(IEnumerable<int> candidates, HashSet<int> onRoute, HashSet<int> taken, Func<int, float> order, int count)
        {
            var chosen = new List<int>();
            foreach (int v in candidates.OrderBy(order).ThenBy(v => v))
            {
                if (chosen.Count >= count) break;
                if (!Buildable(v) || onRoute.Contains(v) || taken.Contains(v)) continue;
                if (Neighbours(v).Any(n => taken.Contains(n) || n == Castle.KeepVertex.VertexIndex)) continue;
                chosen.Add(v);
                taken.Add(v);
            }
            return chosen;
        }

        private void Add(string name, IEnumerable<VertexAddress> blocks, bool plug = false)
        {
            var list = blocks.ToList();
            if (list.Count > 0 && list.All(b => b.Level < Castle.LevelCap)) _plan.Add(new PlanStep(name, list, plug));
        }

        private static VertexAddress At(int vertex, int level) => new VertexAddress(vertex, level);

        private float Angle(int v, Vector2 from)
        {
            Vector2 keep = Point(Castle.KeepVertex.VertexIndex);
            float a = Vector2.SignedAngle(from - keep, Point(v) - keep);
            return a < 0 ? a + 360f : a;
        }

        // ---- helpers ----

        private bool Buildable(int v) =>
            v != Castle.KeepVertex.VertexIndex && !Castle.Topology.IsBorderVertex(v) && !Castle.IsRock(v) && !Castle.IsWater(v);

        private int[] Neighbours(int v) => Castle.Topology.GetVertexNeighbors(v);

        private Vector2 Point(int v) => _grid.Data.Vertices[v];

        private Dictionary<int, int> Distances(int max, params int[] from)
        {
            var distance = new Dictionary<int, int>();
            var frontier = new Queue<int>();
            foreach (int source in from)
                if (distance.TryAdd(source, 0)) frontier.Enqueue(source);
            while (frontier.Count > 0)
            {
                int v = frontier.Dequeue();
                if (distance[v] >= max) continue;
                foreach (int next in Neighbours(v))
                {
                    if (distance.ContainsKey(next)) continue;
                    distance[next] = distance[v] + 1;
                    frontier.Enqueue(next);
                }
            }
            return distance;
        }

        private void ClearCastle()
        {
            VertexCastleState castle = Castle;
            foreach (VertexAddress block in castle.Blocks.Where(b => b.Value.TypeId != castle.KeepTypeId).Select(b => b.Key)
                         .OrderByDescending(b => b.Level).ThenBy(b => b.VertexIndex).ToArray())
                castle.TryRemove(block);
        }

        private static string Mix(WaveDefinition wave) =>
            string.Join(", ", wave.Mix.GroupBy(g => g.Type).Select(g => $"{g.Key} {g.Sum(x => x.Count)}"));

        private static void Count(SortedDictionary<string, int> counts, string key, int amount)
        {
            counts.TryGetValue(key, out int was);
            counts[key] = was + amount;
        }

        private static void Count(SortedDictionary<string, float> counts, string key, float amount)
        {
            counts.TryGetValue(key, out float was);
            counts[key] = was + amount;
        }

        private static string Join<T>(SortedDictionary<string, T> counts) =>
            counts.Count == 0 ? "nothing" : string.Join(", ", counts.Select(p => $"{p.Key} {Fmt(p.Value)}"));

        private static string JoinCompact<T>(SortedDictionary<string, T> counts) =>
            counts.Count == 0 ? "-" : string.Join(",", counts.Select(p => $"{p.Key}:{Fmt(p.Value)}"));

        private static string Fmt<T>(T value) => value is float f ? F(f) : Convert.ToString(value, CultureInfo.InvariantCulture);

        private static string F(float value) => value.ToString("0.##", CultureInfo.InvariantCulture);
    }
}
