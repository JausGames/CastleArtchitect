using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using CastleArchitect.Building;
using CastleArchitect.DualGrid;
using CastleArchitect.Grid;
using CastleArchitect.Pathfinding;
using CastleArchitect.View;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace CastleArchitect.Siege
{
    /// <summary>
    /// Check and screenshot aid for story 074 (distraction score), started by <see cref="SiegeDirector"/> for
    /// <c>--distraction-check &lt;log path&gt;</c> (with <c>--mode sandbox</c>: Siege keeps damage between waves) and <c>--distraction-demo raid|cue|overlay</c>. Fixed frame time, staged castles on the
    /// cleared board. The check plays these scenarios and logs every divert, return and give-up
    /// (<c>frame N: runner#3 diverted to 812 (House) depth 0</c>), then per scenario raids per type, units per raid, kills, blocks lost by
    /// kind, give-ups, units stuck (alive at the timeout) and the shortest gap between a unit's return and its next divert:
    /// <list type="bullet">
    /// <item><c>houses</c>: the band of <see cref="WaveReplayStage.StageCastle"/> without its towers, with houses beside the route outside
    /// the walls; 8 runners, 6 brutes, 4 walkers (AC-3).</item>
    /// <item><c>tower-group</c>: the same walls and one lone tower beside the route outside them (AC-3, the tower part).</item>
    /// <item><c>cooldown</c>: the houses castle with a denser wave of runners; the gaps against the cooldown (AC-4).</item>
    /// <item><c>unreachable</c>: a tall tower beside the route shut in by its own pen two points thick; the keep stays open (story 081) (AC-5).</item>
    /// <item><c>tower-spam</c>: lone towers in four rings round the keep, no walls; three of each of the seven types (AC-6).</item>
    /// <item><c>perf</c>: 60 units at once on the houses castle with its towers (the busier case), distraction on and off; timings go to <c>&lt;log path&gt;.perf.txt</c>, so
    /// the main log holds no timing and two runs of the player diff clean (AC-2, AC-7).</item>
    /// </list>
    /// The demos: <c>raid</c> stops time a moment after the first raid starts, framed on it; <c>cue</c> stops time while a cue mark shows,
    /// close; <c>overlay</c> plays the houses scenario with <see cref="DistractionOverlay"/> on. Quits the player when the check is done.
    /// </summary>
    public sealed class DistractionCheckStage : MonoBehaviour
    {
        /// <summary>The launch argument of the screenshot stages; the next argument is the demo name.</summary>
        public const string DemoArgument = "--distraction-demo";

        /// <summary>The launch argument of the check; the next argument is the log path.</summary>
        public const string CheckArgument = "--distraction-check";

        // Layout and timing of the staged checks; none is a gameplay value.
        private const float FrameTime = 0.02f;          // fixed step: 50 frames a game second
        private const int SettleFrames = 5;
        private const int MaxScenarioFrames = 30000;    // ten game minutes: units alive past this are logged as stuck
        private const int MaxWaitFrames = 3000;         // a demo that waits longer for its moment gives up
        private const int HouseSites = 3;               // plus-shaped house clusters staged beside the route
        private const int FirstRouteStep = 2;           // houses start this many steps along the route, off the map edge
        private const float WaveRate = 2f;              // units a second in the staged waves
        private const int PenSite = 7;                  // grid steps from the keep the walled-in tower aims for, beside the route
        private const int PenInner = 2;                 // grid steps from the tower of the pen's inner points (the outer ones are one further)
        private const int InnerTowerBlocks = 6;         // the inner tower's height: tall enough to reach units outside the pen (range grows 0.5 a block)
        private static readonly int[] SpamRings = { 2, 4, 6, 8 }; // grid steps from the keep of the tower-spam rings
        private const int SpamTowerBlocks = 2;
        private const int PerfFrames = 3000;            // a perf run stops after a minute of game time
        private const int RaidDemoAfterFrames = 25;     // half a second into the first raid
        private const int CueDemoAfterFrames = 3;
        private const float RaidDistance = 2.2f, CueDistance = 1.6f, OverlayDistance = 5f, DemoYaw = 30f, DemoPitch = 50f;

        private SiegeDirector _director;
        private GridRenderer _grid;
        private string _demo, _logPath;
        private readonly StringBuilder _log = new StringBuilder();

        // Per scenario.
        private int _frame;
        private readonly Dictionary<Walker, int> _index = new Dictionary<Walker, int>();
        private readonly Dictionary<Walker, int> _lastReturn = new Dictionary<Walker, int>();
        private readonly Dictionary<int, (int Frame, int Raid)> _raidOnGoal = new Dictionary<int, (int, int)>();
        private readonly List<int> _raidSizes = new List<int>();
        private readonly SortedDictionary<string, int> _raidsByType = new SortedDictionary<string, int>();
        private int _giveUps, _returns, _minGap, _shortGaps;
        private int _firstDivertGoal = -1;
        private Walker _lastDiverted;

        /// <summary>Stage a demo (null for none) and/or run the check (null path for none).</summary>
        public void Begin(SiegeDirector director, GridRenderer grid, string demo, string logPath)
        {
            _director = director;
            _grid = grid;
            _demo = demo;
            _logPath = logPath;
            Application.runInBackground = true;
            Time.captureDeltaTime = FrameTime;
            _director.Distraction.Diverted += OnDiverted;
            _director.Distraction.Returned += OnReturned;
            StartCoroutine(logPath != null ? Check() : Demo());
        }

        private VertexCastleState Castle => _director.Placement.VertexState;

        // ---- the check ----

        private IEnumerator Check()
        {
            yield return null;
            DistractionSettings settings = _director.Distraction.Settings;
            _log.AppendLine($"distraction check, frame time {FrameTime}, near radius {settings.NearRadius}, cooldown {settings.CooldownSeconds} s, " +
                $"give-up cost {settings.GiveUpPathCost}, call radius {settings.RaidCallRadius}, chain factor {settings.RaidCallChainFactor}, " +
                $"mode {(_director.IsSiege ? "Siege" : "Sandbox")}");
            if (_director.IsSiege) _log.AppendLine("WARNING: run in Siege mode, which keeps damage between waves: launch with --mode sandbox");
            _log.AppendLine("group sizes: " + string.Join(", ", UnitRoster.TypeNames.Select(t => $"{t} {_director.Units[t].GroupSize}")));

            yield return StageHousesCastle(false);
            yield return Scenario("houses: 8 runners, 6 brutes, 4 walkers", Mix(WaveRate, ("runner", 8), ("brute", 6), ("walker", 4)));

            yield return StageTowerCastle();
            yield return Scenario("tower-group: 6 walkers, 4 runners", Mix(WaveRate, ("walker", 6), ("runner", 4)));

            yield return StageHousesCastle(false);
            yield return Scenario("cooldown: 16 runners", Mix(WaveRate * 2f, ("runner", 16)));

            yield return StageUnreachableCastle();
            yield return Scenario("unreachable: 6 walkers, 6 runners", Mix(WaveRate, ("walker", 6), ("runner", 6)));

            yield return StageSpamCastle();
            yield return Scenario("tower-spam: 3 of each type", Mix(WaveRate,
                UnitRoster.TypeNames.Select(t => (t, 3)).ToArray()));

            yield return Perf();

            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(_logPath)));
            File.WriteAllText(_logPath, _log.ToString());
            Debug.Log("[distraction-check] written " + _logPath);
            Application.Quit();
        }

        private static WaveDefinition Mix(float rate, params (string Type, int Count)[] groups) =>
            new WaveDefinition(groups.Select(g => new WaveGroup(g.Type, g.Count)).ToArray(), rate);

        private IEnumerator Scenario(string name, WaveDefinition wave)
        {
            VertexCastleState castle = Castle;
            _log.AppendLine("scenario: " + name);
            _log.AppendLine($"  blocks {castle.Blocks.Count()}, keep health {_director.Health.KeepHealth:F2}");
            ResetScenario();
            if (!_director.StartWaveForDemo(wave))
            {
                _log.AppendLine("  REFUSED to start: " + _director.LastStartRefusal);
                yield break;
            }
            while (_director.Phases.Current == GamePhase.Test && _frame < MaxScenarioFrames)
            {
                yield return null;
                _frame++;
                CatchUpIndex();
            }
            int stuck = _director.Phases.Current == GamePhase.Test ? _director.Spawner.Alive.Count : 0;
            if (stuck > 0) _director.EndWaveForDemo();
            int cooldownFrames = Mathf.RoundToInt(_director.Distraction.Settings.CooldownSeconds / FrameTime);
            _log.AppendLine($"  end after {_frame} frames: kills {_director.WalkersKilled}, units stuck {stuck}, keep health {_director.Health.KeepHealth:F2}");
            _log.AppendLine("  raids per type: " + (_raidsByType.Count == 0 ? "none" : string.Join(", ", _raidsByType.Select(p => $"{p.Key} {p.Value}"))));
            _log.AppendLine("  units per raid: " + (_raidSizes.Count == 0 ? "no raid" : string.Join(", ",
                _raidSizes.GroupBy(s => s).OrderBy(g => g.Key).Select(g => $"{g.Key} unit{(g.Key == 1 ? "" : "s")} x{g.Count()}"))) +
                $" ({_raidSizes.Count} raids)");
            _log.AppendLine($"  returns {_returns}, of which gave up {_giveUps}");
            _log.AppendLine($"  blocks lost {_director.PiecesLost}: " + (_director.BreachShapes.Count == 0 ? "none" :
                string.Join(", ", _director.BreachShapes.GroupBy(s => s).OrderBy(g => g.Key.ToString()).Select(g => $"{g.Key} x{g.Count()}"))));
            _log.AppendLine($"  return to next divert: shortest {(_minGap == int.MaxValue ? "none" : $"{_minGap} frames")}, " +
                $"cooldown {cooldownFrames} frames, gaps shorter than the cooldown {_shortGaps}");
            BackToBuild();
            for (int i = 0; i < SettleFrames; i++) yield return null;
        }

        // Back to Build for the next scenario: dismiss a lose screen, put the castle back and reset its health. Story 082: Siege never
        // restores (damage carries from wave to wave), so the check runs with --mode sandbox; each scenario stages its own castle anyway.
        private void BackToBuild()
        {
            _director.AcknowledgeLoss();
            _director.RestoreCastle();
            _director.Continue();
        }

        private void ResetScenario()
        {
            _frame = 0;
            _index.Clear();
            _lastReturn.Clear();
            _raidOnGoal.Clear();
            _raidSizes.Clear();
            _raidsByType.Clear();
            _giveUps = _returns = _shortGaps = 0;
            _minGap = int.MaxValue;
            _firstDivertGoal = -1;
            _lastDiverted = null;
        }

        // Spawn index of each unit: the alive list is in spawn order, so new units are numbered as they first appear in it.
        private void CatchUpIndex()
        {
            foreach (Walker unit in _director.Spawner.Alive)
                if (!_index.ContainsKey(unit)) _index[unit] = _index.Count;
        }

        private string Name(Walker unit)
        {
            CatchUpIndex();
            return $"{unit.Stats.Type}#{(_index.TryGetValue(unit, out int at) ? at : -1)}";
        }

        private void OnDiverted(Walker unit, int goal, int depth)
        {
            if (_firstDivertGoal < 0) _firstDivertGoal = goal;
            _lastDiverted = unit;
            if (_logPath == null) return;
            _log.AppendLine($"  frame {_frame}: {Name(unit)} diverted to {goal} ({_director.Distraction.KindAt(goal)}) depth {depth}");
            _raidsByType.TryGetValue(unit.Stats.Type, out int raids);
            _raidsByType[unit.Stats.Type] = raids + 1;
            // A raid is a unit its own score tipped, with the units its call chain brought in the same frame.
            if (depth > 0 && _raidOnGoal.TryGetValue(goal, out var raid) && raid.Frame == _frame) _raidSizes[raid.Raid]++;
            else
            {
                _raidOnGoal[goal] = (_frame, _raidSizes.Count);
                _raidSizes.Add(1);
            }
            if (_lastReturn.TryGetValue(unit, out int back))
            {
                int gap = _frame - back;
                _minGap = Mathf.Min(_minGap, gap);
                if (gap < Mathf.RoundToInt(_director.Distraction.Settings.CooldownSeconds / FrameTime)) _shortGaps++;
            }
        }

        private void OnReturned(Walker unit, int goal, bool gaveUp)
        {
            if (_logPath == null) return;
            _returns++;
            if (gaveUp) _giveUps++;
            _lastReturn[unit] = _frame;
            _log.AppendLine(gaveUp
                ? $"  frame {_frame}: {Name(unit)} gave up on {goal} ({_director.Distraction.KindAt(goal)})"
                : $"  frame {_frame}: {Name(unit)} returned from {goal}");
        }

        // ---- perf (AC-7) ----

        private IEnumerator Perf()
        {
            var perf = new StringBuilder();
            perf.AppendLine($"distraction perf, frame time {FrameTime}, houses castle with its towers, 60 units at once");
            WaveDefinition wave = Mix(0f, ("walker", 15), ("runner", 15), ("brute", 10), ("ram", 5), ("climber", 5), ("sapper", 5), ("archer", 5));
            // Frames split by whether a block broke in them or the frame before (a break re-meshes the castle, which costs more than
            // anything else in a wave, and raids break more blocks), so the field's own cost can be told from the castle's.
            int broken = 0;
            System.Action<VertexAddress> onBreak = _ => broken++;
            _director.Health.VertexDestroyed += onBreak;
            foreach (bool on in new[] { true, false })
            {
                yield return StageHousesCastle(true);
                _director.Distraction.Enabled = on;
                ResetScenario();
                if (!_director.StartWaveForDemo(wave)) { perf.AppendLine("  REFUSED to start"); continue; }
                var clock = Stopwatch.StartNew();
                double worst = 0, sum = 0, fieldWorst = 0, fieldSum = 0, worstQuiet = 0, worstBreak = 0;
                int frames = 0, breakFrames = 0, lastBroken = 0;
                bool brokeBefore = false;
                broken = 0;
                while (_director.Phases.Current == GamePhase.Test && frames < PerfFrames)
                {
                    clock.Restart();
                    yield return null;
                    double ms = clock.Elapsed.TotalMilliseconds;
                    double field = _director.Distraction.LastTickMilliseconds;
                    bool broke = broken != lastBroken;
                    lastBroken = broken;
                    frames++;
                    _frame++;
                    bool nearBreak = broke || brokeBefore;
                    brokeBefore = broke;
                    if (frames <= SettleFrames) continue; // the first frames build the units' looks
                    worst = System.Math.Max(worst, ms);
                    sum += ms;
                    fieldWorst = System.Math.Max(fieldWorst, field);
                    fieldSum += field;
                    if (nearBreak) { worstBreak = System.Math.Max(worstBreak, ms); breakFrames++; }
                    else worstQuiet = System.Math.Max(worstQuiet, ms);
                }
                int counted = Mathf.Max(1, frames - SettleFrames);
                perf.AppendLine($"distraction {(on ? "ON" : "OFF")}: {frames} frames, worst frame {worst:F2} ms, mean frame {sum / counted:F2} ms, " +
                    $"field update mean {fieldSum / counted:F4} ms, max {fieldWorst:F4} ms, raids {_raidSizes.Count}");
                perf.AppendLine($"  blocks broken {broken}; worst frame with no break in it or the frame before {worstQuiet:F2} ms, " +
                    $"worst frame at a break {worstBreak:F2} ms ({breakFrames} such frames)");
                if (_director.Phases.Current == GamePhase.Test) _director.EndWaveForDemo();
                BackToBuild();
                for (int i = 0; i < SettleFrames; i++) yield return null;
            }
            _director.Health.VertexDestroyed -= onBreak;
            _director.Distraction.Enabled = true;
            string path = _logPath + ".perf.txt";
            File.WriteAllText(path, perf.ToString());
            _log.AppendLine("perf: written to the .perf.txt file beside this log (timings are kept out of this file)");
        }

        // ---- staged castles ----

        // The replay castle (a closed band of walls), then plus-shaped house clusters beside the route outside it. Without its towers
        // (`towers` false) nothing shoots, so only passing the houses tips a unit: the houses scenario shows raids on houses and returns,
        // where tower hits would tip every runner toward a tower first. The perf run keeps the towers, as the busier case.
        private IEnumerator StageHousesCastle(bool towers)
        {
            ClearCastle();
            WaveReplayStage.StageCastle(_director);
            if (!towers)
                foreach (VertexAddress block in Castle.Blocks.Where(b => b.Key.Level > 0).Select(b => b.Key)
                             .OrderByDescending(b => b.Level).ThenBy(b => b.VertexIndex).ToArray())
                    Castle.TryRemove(block);
            for (int i = 0; i < SettleFrames; i++) yield return null;
            _log.AppendLine($"staged: replay band {(towers ? "with" : "without")} its towers, " +
                $"{Castle.Blocks.Count(b => b.Key.Level == 0 && Castle.Classify(b.Key) == CellShape.Tower)} ground points classify as towers");
            List<int> houses = StageHouses();
            for (int i = 0; i < SettleFrames; i++) yield return null;
            LogSites("house", houses);
        }

        private IEnumerator StageTowerCastle()
        {
            ClearCastle();
            WaveReplayStage.StageCastle(_director);
            for (int i = 0; i < SettleFrames; i++) yield return null;
            int tower = FindLoneTowerSite();
            if (tower >= 0) Castle.ApplyEdits(new[] { VertexEdit.Place(new VertexAddress(tower, 0), BuildingType(), 0) });
            for (int i = 0; i < SettleFrames; i++) yield return null;
            LogSites("lone tower", tower >= 0 ? new List<int> { tower } : new List<int>());
        }

        // A tall lone tower shut in by its own pen, two points thick (so no pen point reads as a tower and draws a raid it can reach),
        // beside the walkers' route, about PenSite steps from the keep. Story 081: a closed wall round the keep needs a gate, so the keep stays
        // open and only the tower is walled in. Its hits tip passing units toward a tower they can reach only by breaking the pen,
        // which costs more than give_up_path_cost: they give up (AC-5).
        private IEnumerator StageUnreachableCastle()
        {
            ClearCastle();
            for (int i = 0; i < SettleFrames; i++) yield return null;
            VertexCastleState castle = Castle;
            string type = BuildingType();
            // The pen's outer edge one step off the walkers' route, never on it, so the route stays where it was and passes the tower
            // PenInner + 2 steps away; among such sites, the one nearest PenSite steps from the keep (ties to the lowest grid point).
            int[] route = _director.CurrentPath.Steps.Select(s => s.VertexIndex).ToArray();
            Dictionary<int, int> fromRoute = Distances(PenInner + 2, route);
            Dictionary<int, int> fromKeep = Distances(PenSite * 3, Castle.KeepVertex.VertexIndex);
            int tower = -1;
            Dictionary<int, int> fromTower = null;
            foreach (int site in fromRoute.Where(p => p.Value == PenInner + 2 && fromKeep.ContainsKey(p.Key)).Select(p => p.Key)
                         .OrderBy(v => System.Math.Abs(fromKeep[v] - PenSite)).ThenBy(v => v))
            {
                Dictionary<int, int> around = Distances(PenInner + 1, site);
                if (!around.Keys.All(v => Buildable(v) && (!fromKeep.TryGetValue(v, out int k) || k > 1))) continue;
                tower = site;
                fromTower = around;
                break;
            }
            if (tower < 0)
            {
                _log.AppendLine("staged: no site beside the route has room for the walled-in tower (none found)");
                yield break;
            }
            int[] pen = fromTower.Where(p => p.Value == PenInner || p.Value == PenInner + 1).Select(p => p.Key).OrderBy(v => v).ToArray();
            var edits = pen.Select(v => VertexEdit.Place(new VertexAddress(v, 0), type, 0)).ToList();
            edits.AddRange(Enumerable.Range(0, InnerTowerBlocks).Select(l => VertexEdit.Place(new VertexAddress(tower, l), type, 0)));
            castle.ApplyEdits(edits);
            for (int i = 0; i < SettleFrames; i++) yield return null;
            int penTowers = pen.Count(v => castle.Classify(new VertexAddress(v, 0)) == CellShape.Tower);
            _log.AppendLine($"staged: pen of {pen.Length} points at {PenInner}-{PenInner + 1} steps round a {InnerTowerBlocks}-high tower at " +
                $"{tower} ({castle.Classify(new VertexAddress(tower, 0))}), {PenSite} steps from the keep; " +
                $"{penTowers} pen points classify as towers; keep closed in: {(_director.ClosedWithoutGate ? "yes" : "no")}");
            LogSites("walled-in tower", new List<int> { tower });
        }

        // Lone towers (a block with no block beside it) in four rings round the keep, no walls. Story 081: the stairs that form round
        // tall towers join them into closed rings for the gate rule, so the walkers' route on the cleared board stays open, no tower on
        // it or one step off it: the lane the gate would be.
        private IEnumerator StageSpamCastle()
        {
            ClearCastle();
            for (int i = 0; i < SettleFrames; i++) yield return null;
            HashSet<int> lane = new HashSet<int>(Distances(1, _director.CurrentPath.Steps.Select(st => st.VertexIndex).ToArray()).Keys);
            Dictionary<int, int> distance = Distances(SpamRings.Max());
            var planned = new HashSet<int>();
            var edits = new List<VertexEdit>();
            string type = BuildingType();
            foreach (int ring in SpamRings)
                foreach (int v in distance.Where(p => p.Value == ring).Select(p => p.Key).OrderBy(v => v))
                {
                    if (!Buildable(v) || lane.Contains(v) || Neighbours(v).Any(n => planned.Contains(n) || !Buildable(n))) continue;
                    planned.Add(v);
                    for (int level = 0; level < SpamTowerBlocks; level++) edits.Add(VertexEdit.Place(new VertexAddress(v, level), type, 0));
                }
            Castle.ApplyEdits(edits);
            for (int i = 0; i < SettleFrames; i++) yield return null;
            int towers = planned.Count(v => Castle.Classify(new VertexAddress(v, 0)) == CellShape.Tower);
            _log.AppendLine($"staged: tower spam, {planned.Count} lone points in rings {string.Join("/", SpamRings)}, {towers} classify as towers, " +
                $"route lane of {lane.Count} points kept open; keep closed in: {(_director.ClosedWithoutGate ? "yes" : "no")}");
        }

        // Plus-shaped clusters (a point and every neighbour: the point is a house) on free ground beside the route outside the walls,
        // within the near radius of a route point, each clear of every other block by a grid step. Grid order, so the same board always
        // gives the same sites.
        private List<int> StageHouses()
        {
            IReadOnlyList<PathStep> steps = _director.CurrentPath.Steps;
            int outside = 0;
            while (outside < steps.Count && !steps[outside].MustBreak && steps[outside].Kind != PathCellKind.Keep) outside++;
            var route = new HashSet<int>(steps.Select(s => s.VertexIndex));
            float reach = _director.Distraction.Settings.NearRadius;
            var sites = new List<int>();
            string type = BuildingType();
            for (int i = FirstRouteStep; i < outside && sites.Count < HouseSites; i++)
            {
                Vector2 at = Point(steps[i].VertexIndex);
                // The nearest free site to this route point (ties to the lowest grid point): a house at the very edge of the near
                // radius is barely noticed, while its ring of blocks (walls) is.
                int site = Enumerable.Range(0, Castle.Topology.VertexCount)
                    .Where(v => (Point(v) - at).sqrMagnitude <= reach * reach && HouseSiteFree(v, route))
                    .OrderBy(v => (Point(v) - at).sqrMagnitude).ThenBy(v => v)
                    .DefaultIfEmpty(-1).First();
                if (site < 0) continue;
                Castle.ApplyEdits(new[] { site }.Concat(Neighbours(site)).Select(v => VertexEdit.Place(new VertexAddress(v, 0), type, 0)).ToArray());
                sites.Add(site);
            }
            return sites;
        }

        private bool HouseSiteFree(int site, HashSet<int> route)
        {
            if (route.Contains(site) || !Buildable(site)) return false;
            foreach (int n in Neighbours(site))
            {
                if (route.Contains(n) || !Buildable(n)) return false;
                foreach (int far in Neighbours(n))
                    if (far != site && Castle.Contains(new VertexAddress(far, 0))) return false; // clear of every other block
            }
            return true;
        }

        // A free point beside the route outside the walls, within the near radius of it, whose every neighbour is free: a lone tower.
        private int FindLoneTowerSite()
        {
            IReadOnlyList<PathStep> steps = _director.CurrentPath.Steps;
            var route = new HashSet<int>(steps.Select(s => s.VertexIndex));
            float reach = _director.Distraction.Settings.NearRadius;
            for (int i = FirstRouteStep; i < steps.Count && !steps[i].MustBreak; i++)
            {
                Vector2 at = Point(steps[i].VertexIndex);
                int site = Enumerable.Range(0, Castle.Topology.VertexCount)
                    .Where(v => !route.Contains(v) && Buildable(v) && (Point(v) - at).sqrMagnitude <= reach * reach &&
                                Neighbours(v).All(n => Buildable(n) && !route.Contains(n)))
                    .DefaultIfEmpty(-1).Min();
                if (site >= 0) return site;
            }
            return -1;
        }

        private void LogSites(string what, List<int> sites)
        {
            IReadOnlyList<PathStep> steps = _director.CurrentPath.Steps;
            _log.AppendLine($"staged: {sites.Count} {what} site(s)" + (sites.Count == 0 ? " (none found)" : ": " + string.Join(", ", sites.Select(v =>
                $"{v} ({Castle.Classify(new VertexAddress(v, 0))}, {steps.Min(s => Vector2.Distance(Point(s.VertexIndex), Point(v))):F2} off the route)"))));
            _log.AppendLine($"  walker route: {steps.Count} points, cost {_director.CurrentPath.TotalCost:F0}, blocks {Castle.Blocks.Count()}");
        }

        // Free dry ground off the map edge, not the keep.
        private bool Buildable(int v) =>
            v != Castle.KeepVertex.VertexIndex && !Castle.Topology.IsBorderVertex(v) && !Castle.IsRock(v) && !Castle.IsWater(v) &&
            !Castle.Contains(new VertexAddress(v, 0));

        private int[] Neighbours(int v) => Castle.Topology.GetVertexNeighbors(v);

        private Vector2 Point(int v) => _grid.Data.Vertices[v];

        // Grid steps from the nearest of `from` (the keep when none is given), up to `max`.
        private Dictionary<int, int> Distances(int max, params int[] from)
        {
            int[] sources = from.Length > 0 ? from : new[] { Castle.KeepVertex.VertexIndex };
            var distance = new Dictionary<int, int>();
            var frontier = new Queue<int>();
            foreach (int source in sources)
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

        // Takes every block but the keep off the board, top first.
        private void ClearCastle()
        {
            VertexCastleState castle = Castle;
            foreach (VertexAddress block in castle.Blocks.Where(b => b.Value.TypeId != castle.KeepTypeId).Select(b => b.Key)
                         .OrderByDescending(b => b.Level).ThenBy(b => b.VertexIndex).ToArray())
                castle.TryRemove(block);
        }

        private string BuildingType() => _director.Placement.Palette.Definitions.First(d => d.Id != Castle.KeepTypeId).Id;

        // ---- screenshots ----

        private IEnumerator Demo()
        {
            yield return null;
            yield return StageHousesCastle(false);
            if (_demo == "overlay" && GetComponent<DistractionOverlay>() == null) gameObject.AddComponent<DistractionOverlay>().Begin(_director);
            if (!_director.StartWaveForDemo(Mix(WaveRate, ("runner", 8), ("brute", 6), ("walker", 4))))
            {
                Debug.Log("[distraction-demo] the wave did not start");
                yield break;
            }
            ResetScenario();
            if (_demo == "overlay")
            {
                IReadOnlyList<PathStep> steps = _director.CurrentPath.Steps;
                FrameAt(Point(steps[steps.Count / 2].VertexIndex), OverlayDistance, DemoYaw, DemoPitch);
                yield break;
            }
            for (int frame = 0; frame < MaxWaitFrames && _firstDivertGoal < 0; frame++) yield return null;
            if (_firstDivertGoal < 0) { Debug.Log("[distraction-demo] no raid was seen"); yield break; }
            if (_demo == "cue")
            {
                Walker unit = _lastDiverted;
                for (int i = 0; i < CueDemoAfterFrames; i++) yield return null;
                if (unit == null || !unit.IsAlive || !unit.CueShowing) unit = _director.Spawner.Alive.FirstOrDefault(u => u.CueShowing);
                if (unit == null) { Debug.Log("[distraction-demo] no cue showing"); yield break; }
                Time.timeScale = 0f;
                Vector3 here = unit.transform.localPosition;
                FrameAt(new Vector2(here.x, here.z), CueDistance, DemoYaw, DemoPitch, here.y);
                yield break;
            }
            Walker raider = _lastDiverted;
            for (int i = 0; i < RaidDemoAfterFrames; i++) yield return null;
            Time.timeScale = 0f;
            // Halfway between the raider and its target, so both, and the units turning with it, are in the frame.
            Vector2 target = Point(_firstDivertGoal), at = target;
            if (raider != null && raider.IsAlive) at = (target + new Vector2(raider.transform.localPosition.x, raider.transform.localPosition.z)) * 0.5f;
            FrameAt(at, RaidDistance, DemoYaw, DemoPitch);
        }

        private void FrameAt(Vector2 centre, float distance, float yaw, float pitch, float height = 0f)
        {
            var orbit = FindFirstObjectByType<OrbitCamera>();
            if (orbit == null) return;
            var focus = new GameObject("Distraction Demo Focus").transform;
            focus.position = _grid.transform.TransformPoint(new Vector3(centre.x, height, centre.y));
            orbit.SetTarget(focus);
            orbit.SetMinimumDistance(1f);
            orbit.SetView(yaw, pitch, distance);
        }
    }
}
