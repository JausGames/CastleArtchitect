using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using CastleArchitect.Building;
using CastleArchitect.DualGrid;
using CastleArchitect.Grid;
using CastleArchitect.Pathfinding;
using CastleArchitect.View;
using Unity.Profiling;
using UnityEngine;

namespace CastleArchitect.Siege
{
    /// <summary>
    /// Screenshot and check aid for stories 072 (runner, brute, ram, sapper) and 073 (climber, archer), started by
    /// <see cref="SiegeDirector"/> for <c>--unit-demo lineup|lineup-near|mixed|climb-low|climb-tall|archer|preview-climber</c> and
    /// <c>--unit-check &lt;log path&gt;</c>. Both stage the fixed castle of <see cref="WaveReplayStage.StageCastle"/>. <c>lineup</c> stops
    /// time with one unit of each of the seven types standing side on in a row, at the far camera (<c>lineup-near</c>: close), for the
    /// grey-screenshot read; <c>mixed</c> plays a mixed wave and leaves the screenshot to <c>--screenshot</c> and <c>--after</c>.
    /// <c>climb-low</c> and <c>climb-tall</c> stop time with a climber half-way up a wall of one and of three levels; <c>archer</c> with an
    /// archer's shot in flight at a lone tower; <c>preview-climber</c> shows the Build path preview with the climbers' second line.
    /// Story 076: <c>lineup-default</c> is the row at the game's default view, <c>crowd</c> sixty units there with their draw calls logged.
    /// <c>--unit-check</c> plays scenarios at a fixed frame time and writes what each unit type struck, climbed and how it left the field:
    /// the evidence of AC-1 to AC-3 of story 072 and AC-1 to AC-4 of story 073. Does nothing without its arguments.
    /// </summary>
    public sealed class UnitDemoStage : MonoBehaviour
    {
        /// <summary>The launch argument of the screenshot stages; the next argument is the demo name.</summary>
        public const string DemoArgument = "--unit-demo";

        /// <summary>The launch argument of the check; the next argument is the log path.</summary>
        public const string CheckArgument = "--unit-check";

        private const float FrameTime = 0.02f;          // fixed step: 50 frames a game second
        private const int SettleFrames = 5;
        private const int MaxScenarioFrames = 30000;    // ten game minutes: a scenario past this is logged as stuck
        private const int MaxWaitFrames = 3000;         // a demo that waits longer for its moment gives up
        private const float LineupGap = 0.55f;          // between the units of the row, along their way; the ram is half a unit long
        private const int LineupAlongPath = 4;          // the row stands at this step of the route, which is on the board
        private const float FarDistance = 6f, NearDistance = 2.2f, LineupPitch = 38f; // art bible 3.3: the far camera is about 6 units
        private const float MixedDistance = 6f, MixedYaw = 30f, MixedPitch = 50f;
        // Story 076: the game's default view (BlockPlacementPreviewBuild sets 28, 62, 25; the orbit camera clamps the distance to 20).
        private const float DefaultDistance = 20f, DefaultYaw = 28f, DefaultPitch = 62f;
        private const int CrowdCount = 60, CrowdColumns = 10; // story 076 AC-4: sixty units on screen
        private const float CrowdGap = 0.3f;
        private const int CrowdPairs = 10, CrowdHoldFrames = 4; // the draw-call counter reports an earlier frame, so each state is held
        private const int TallWall = 3;                 // story 073: the tall wall's levels; towers are raised two above it
        private const float ClimbShotFraction = 0.6f;   // the climb screenshot is taken this far up the wall
        private const float ClimbSideways = 0.6f;       // the climb shot looks at the wall from outside, this much to the climber's side
        private const float ClimbPitch = 25f, ArcherDistance = 3.4f, ArcherPitch = 40f, PreviewPitch = 60f;
        private const int ArcherShotFrames = 6;         // frames after the archer's first shot: its shot is in flight

        private SiegeDirector _director;
        private string _demo, _logPath;
        private int _frame;
        private readonly StringBuilder _log = new StringBuilder();

        /// <summary>Stage a demo (null for none) and/or run the check (null path for none).</summary>
        public void Begin(SiegeDirector director, string demo, string logPath)
        {
            _director = director;
            _demo = demo;
            _logPath = logPath;
            Application.runInBackground = true;
            Time.captureDeltaTime = FrameTime;
            StartCoroutine(logPath != null ? Check() : Demo());
        }

        // ---- screenshots ----

        private IEnumerator Demo()
        {
            yield return null;
            switch (_demo)
            {
                case "climb-low": yield return ClimbDemo(1); yield break;
                case "climb-tall": yield return ClimbDemo(TallWall); yield break;
                case "archer": yield return ArcherDemo(); yield break;
                case "preview-climber": yield return PreviewDemo(); yield break;
            }
            WaveReplayStage.StageCastle(_director);
            for (int i = 0; i < SettleFrames; i++) yield return null;
            if (_demo == "crowd") { yield return Crowd(); yield break; }
            bool lineup = _demo == "lineup" || _demo == "lineup-near" || _demo == "lineup-default";
            WaveDefinition wave = lineup
                ? new WaveDefinition(UnitRoster.TypeNames.Select(t => new WaveGroup(t, 1)).ToArray(), 0f)
                : new WaveDefinition(new[] { new WaveGroup("walker", 3), new WaveGroup("runner", 3), new WaveGroup("brute", 2),
                    new WaveGroup("ram", 2), new WaveGroup("sapper", 2) }, 1.5f);
            if (!_director.StartWaveForDemo(wave)) { Debug.Log("[unit-demo] the wave did not start"); yield break; }
            if (lineup) yield return StandInARow();
            else Frame(_director.Placement.VertexState.KeepVertex.VertexIndex, MixedDistance, MixedYaw, MixedPitch);
        }

        // One frame after the wave starts every unit is on the field at the same point: put them in a row along their way, side on to the
        // camera, and stop time. Their pose is the one they took facing the way they go.
        private IEnumerator StandInARow()
        {
            yield return null;
            IReadOnlyList<PathStep> steps = _director.CurrentPath.Steps;
            GridData data = FindFirstObjectByType<GridRenderer>().Data;
            int at = Mathf.Min(LineupAlongPath, steps.Count - 2);
            Vector2 from = data.Vertices[steps[at].VertexIndex], to = data.Vertices[steps[at + 1].VertexIndex];
            Vector2 along = (to - from).normalized;
            IReadOnlyList<Walker> units = _director.Spawner.Alive;
            for (int i = 0; i < units.Count; i++)
            {
                Vector2 spot = from + along * ((i - (units.Count - 1) * 0.5f) * LineupGap);
                // Story 073: the climber's route starts elsewhere, and it may already stand higher; everyone stands on the row's ground.
                float y = steps[at].GroundLevel * data.TerrainLevelHeight + units[i].Stats.BodyScale;
                units[i].transform.localPosition = new Vector3(spot.x, y, spot.y);
                units[i].transform.localRotation = Quaternion.LookRotation(new Vector3(along.x, 0f, along.y));
            }
            Time.timeScale = 0f;
            // The camera looks along the row's side, so each unit shows its profile.
            Vector2 side = new Vector2(-along.y, along.x);
            // Story 076: lineup-default looks at the row from the game's default distance and pitch, still side on.
            float distance = _demo == "lineup-near" ? NearDistance : _demo == "lineup-default" ? DefaultDistance : FarDistance;
            Frame(steps[at].VertexIndex, distance, Mathf.Atan2(side.x, side.y) * Mathf.Rad2Deg,
                _demo == "lineup-default" ? DefaultPitch : LineupPitch);
        }

        // Story 076 AC-4: sixty units of the seven types stand in a block, time stopped, at the game's default view; the draw calls of
        // the whole frame are logged with the units shown and hidden in turn. With --unit-placeholders the same is counted for the
        // placeholder looks. The units are shown again at the end, for the screenshot.
        private IEnumerator Crowd()
        {
            string[] types = UnitRoster.TypeNames;
            WaveGroup[] groups = types.Select((type, i) =>
                new WaveGroup(type, CrowdCount / types.Length + (i < CrowdCount % types.Length ? 1 : 0))).ToArray();
            if (!_director.StartWaveForDemo(new WaveDefinition(groups, 0f))) { Debug.Log("[unit-demo] the wave did not start"); yield break; }
            yield return null;
            IReadOnlyList<PathStep> steps = _director.CurrentPath.Steps;
            GridData data = FindFirstObjectByType<GridRenderer>().Data;
            int at = Mathf.Min(LineupAlongPath, steps.Count - 2);
            Vector2 from = data.Vertices[steps[at].VertexIndex], to = data.Vertices[steps[at + 1].VertexIndex];
            Vector2 along = (to - from).normalized, side = new Vector2(-along.y, along.x);
            IReadOnlyList<Walker> units = _director.Spawner.Alive;
            int rows = (units.Count + CrowdColumns - 1) / CrowdColumns;
            var renderers = new List<Renderer>();
            for (int i = 0; i < units.Count; i++)
            {
                Vector2 spot = from + side * ((i % CrowdColumns - (CrowdColumns - 1) * 0.5f) * CrowdGap) +
                    along * ((i / CrowdColumns - (rows - 1) * 0.5f) * CrowdGap);
                float y = steps[at].GroundLevel * data.TerrainLevelHeight + units[i].Stats.BodyScale;
                units[i].transform.localPosition = new Vector3(spot.x, y, spot.y);
                units[i].transform.localRotation = Quaternion.LookRotation(new Vector3(along.x, 0f, along.y));
                renderers.AddRange(units[i].GetComponentsInChildren<Renderer>());
            }
            Time.timeScale = 0f;
            Frame(steps[at].VertexIndex, DefaultDistance, DefaultYaw, DefaultPitch);

            using ProfilerRecorder recorder = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
            var added = new List<long>();
            long shown = 0, hidden = 0;
            for (int pair = 0; pair < CrowdPairs; pair++)
            {
                foreach (Renderer r in renderers) r.enabled = true;
                for (int i = 0; i < CrowdHoldFrames; i++) yield return null;
                shown = recorder.LastValue;
                foreach (Renderer r in renderers) r.enabled = false;
                for (int i = 0; i < CrowdHoldFrames; i++) yield return null;
                hidden = recorder.LastValue;
                added.Add(shown - hidden);
            }
            foreach (Renderer r in renderers) r.enabled = true;
            added.Sort();
            bool models = renderers.Any(r => r.name == "Model");
            Debug.Log($"[unit-demo] crowd: {units.Count} units, {renderers.Count} renderers, looks: {(models ? "models" : "placeholders")}; " +
                $"draw calls last pair {shown} with units, {hidden} without; units add {added[added.Count / 2]} (median of {CrowdPairs}, " +
                $"range {added[0]} to {added[added.Count - 1]})");
        }

        // Story 073: a climber alone, stopped part-way up the first wall it climbs (one level, or the raised tall wall), seen side on.
        private IEnumerator ClimbDemo(int levels)
        {
            WaveReplayStage.StageCastle(_director);
            RemoveTowers(_director.Placement.VertexState); // they would kill it before it is half-way up
            if (levels > 1) RaiseWalls(_director.Placement.VertexState, levels);
            HoldTowerFire(true); // raised walls make a few tower points of their own, and the keep fires too
            for (int i = 0; i < SettleFrames; i++) yield return null;
            if (!_director.StartWaveForDemo(Mix(0f, ("climber", 1)))) { Debug.Log("[unit-demo] the wave did not start"); yield break; }
            float rise = levels * _director.Placement.BlockHeight;
            float startY = float.NaN;
            for (int frame = 0; frame < MaxWaitFrames; frame++)
            {
                yield return null;
                Walker climber = _director.Spawner.Alive.FirstOrDefault();
                if (climber == null) break;
                if (climber.ClimbingVertex < 0) continue;
                if (float.IsNaN(startY)) startY = climber.transform.localPosition.y;
                if (climber.transform.localPosition.y - startY < rise * ClimbShotFraction) continue;
                Time.timeScale = 0f;
                Vector3 forward3 = climber.transform.forward;
                Vector2 forward = new Vector2(forward3.x, forward3.z).normalized, side = new Vector2(-forward.y, forward.x);
                Vector2 look = (forward - side * ClimbSideways).normalized; // the camera stands outside the wall, a little to one side
                Vector2 wall = FindFirstObjectByType<GridRenderer>().Data.Vertices[climber.ClimbingVertex];
                // Aimed at the climber's height, and further back for the tall wall, so the whole wall face is in view.
                FrameAt(wall, NearDistance + rise, Mathf.Atan2(look.x, look.y) * Mathf.Rad2Deg, ClimbPitch,
                    climber.transform.localPosition.y * 0.6f);
                yield break;
            }
            Debug.Log("[unit-demo] no climb was seen");
        }

        // Story 073: an archer alone on an open board with one lone tower a little off its route; time stops with its shot in flight.
        private IEnumerator ArcherDemo()
        {
            int tower = StageLoneTower(_director.Placement.VertexState);
            for (int i = 0; i < SettleFrames; i++) yield return null;
            if (!_director.StartWaveForDemo(Mix(0f, ("archer", 1)))) { Debug.Log("[unit-demo] the wave did not start"); yield break; }
            for (int frame = 0; frame < MaxWaitFrames; frame++)
            {
                yield return null;
                Walker archer = _director.Spawner.Alive.FirstOrDefault();
                if (archer == null || archer.AttackedVertex < 0) continue;
                for (int i = 0; i < ArcherShotFrames; i++) yield return null;
                Time.timeScale = 0f;
                GridData data = FindFirstObjectByType<GridRenderer>().Data;
                Vector2 at = new Vector2(archer.transform.localPosition.x, archer.transform.localPosition.z), target = data.Vertices[tower];
                Vector2 along = (target - at).normalized, side = new Vector2(-along.y, along.x);
                FrameAt((at + target) * 0.5f, ArcherDistance, Mathf.Atan2(side.x, side.y) * Mathf.Rad2Deg, ArcherPitch);
                yield break;
            }
            Debug.Log("[unit-demo] the archer never shot");
        }

        // Story 073 AC-2: the Build preview with the next wave planned as climbers, over the staged castle's walls.
        private IEnumerator PreviewDemo()
        {
            WaveReplayStage.StageCastle(_director);
            _director.ShowNextWaveForDemo(Mix(1f, ("walker", 3), ("climber", 3)));
            for (int i = 0; i < SettleFrames; i++) yield return null;
            EnemyPath route = _director.ClimberRoute;
            if (route == null) { Debug.Log("[unit-demo] the climbers take the walkers' route"); yield break; }
            PathStep climbed = route.Steps.FirstOrDefault(s => s.IsClimb);
            Frame(climbed.VertexIndex, FarDistance, MixedYaw, PreviewPitch);
        }

        private void Frame(int vertexIndex, float distance, float yaw, float pitch) =>
            FrameAt(FindFirstObjectByType<GridRenderer>().Data.Vertices[vertexIndex], distance, yaw, pitch);

        private void FrameAt(Vector2 centre, float distance, float yaw, float pitch, float height = 0f)
        {
            var orbit = FindFirstObjectByType<OrbitCamera>();
            if (orbit == null) return;
            GridRenderer grid = FindFirstObjectByType<GridRenderer>();
            var focus = new GameObject("Unit Demo Focus").transform;
            focus.position = grid.transform.TransformPoint(new Vector3(centre.x, height, centre.y));
            orbit.SetTarget(focus);
            orbit.SetMinimumDistance(2f);
            orbit.SetView(yaw, pitch, distance);
        }

        // ---- the check ----

        private IEnumerator Check()
        {
            yield return null;
            VertexCastleState castle = _director.Placement.VertexState;
            _log.AppendLine($"unit check, frame time {FrameTime}, castle of WaveReplayStage.StageCastle");
            _director.Spawner.EnemyRemoved += (unit, reason) =>
                _log.AppendLine($"  frame {_frame}: {unit.Stats.Type} {reason} after {unit.HitsTaken} tower hits");
            _director.WaveEnded += outcome => _log.AppendLine($"  frame {_frame}: wave ended, {outcome}");

            // An empty board first: nothing is on the route but the keep. Sappers blast the keep; rams may not strike it, so they wait
            // and give up. All at once (rate 0), so the keep cannot shoot them one by one before they arrive.
            yield return Scenario("open board: 3 sappers at once, nothing on their route", Mix(0f, ("sapper", 3)));
            yield return Scenario("open board: 4 rams at once, nothing on their route but the keep", Mix(0f, ("ram", 4)));
            WaveReplayStage.StageCastle(_director);
            for (int i = 0; i < SettleFrames; i++) yield return null;
            _log.AppendLine($"castle staged: {castle.Blocks.Count()} blocks");
            LogRoutes();

            yield return Scenario("race: 2 walkers, then 2 runners", Mix(1f, ("walker", 2), ("runner", 2)));
            yield return Scenario("1 walker alone", Mix(1f, ("walker", 1)));
            yield return Scenario("1 runner alone", Mix(1f, ("runner", 1)));
            yield return Scenario("1 brute alone", Mix(1f, ("brute", 1)));
            yield return Scenario("1 ram alone", Mix(1f, ("ram", 1)));
            yield return Scenario("1 sapper alone", Mix(1f, ("sapper", 1)));
            yield return Scenario("2 sappers", Mix(1f, ("sapper", 2)));
            yield return Scenario("mixed: 2 each of walker, runner, brute, ram, sapper (1.5 a second)",
                Mix(1.5f, ("walker", 2), ("runner", 2), ("brute", 2), ("ram", 2), ("sapper", 2)));

            // A gate on the route: the two band points the walkers break through are opened, and what they become is logged.
            OpenTheRoute(castle);
            LogRoutes();
            yield return Scenario("gate: 1 ram alone", Mix(1f, ("ram", 1)));
            yield return Scenario("gate: 1 walker alone", Mix(1f, ("walker", 1)));

            yield return CheckClimberAndArcher(castle);

            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(_logPath)));
            File.WriteAllText(_logPath, _log.ToString());
            Debug.Log("[unit-check] written " + _logPath);
            Application.Quit();
        }

        // Story 073: everything after the scenarios of story 072, so that part of the log stays line for line the same.
        private IEnumerator CheckClimberAndArcher(VertexCastleState castle)
        {
            _log.AppendLine("--- story 073: climber and archer ---");
            ClearCastle(castle);
            WaveReplayStage.StageCastle(_director);
            int towers = RemoveTowers(castle); // the staged towers kill a climber in about a second, before it is over the wall
            for (int i = 0; i < SettleFrames; i++) yield return null;
            _log.AppendLine($"castle staged again, its {towers} towers taken out: {castle.Blocks.Count()} blocks, walls 1 level");
            LogClimberRoute(castle);
            LogPreview("next wave of walkers and climbers", Mix(1f, ("walker", 3), ("climber", 3)));
            LogPreview("next wave of walkers only", Mix(1f, ("walker", 3)));
            _director.ShowNextWaveForDemo(null);
            yield return Scenario("climber: 1 alone, walls 1 level", Mix(1f, ("climber", 1)));

            RaiseWalls(castle, TallWall);
            for (int i = 0; i < SettleFrames; i++) yield return null;
            var tops = new Dictionary<int, int>();
            TowerRangeView.CollectTowerTops(castle, tops);
            _log.AppendLine($"walls raised to {TallWall} levels: {castle.Blocks.Count()} blocks, " +
                $"{tops.Count} points count as towers now [{string.Join(",", tops.Keys.OrderBy(v => v))}]");
            LogClimberRoute(castle);
            HoldTowerFire(true);
            _log.AppendLine("  tower and keep fire held for the next scenario, so the climb can be timed");
            yield return Scenario($"climber: 1 alone, walls {TallWall} levels", Mix(1f, ("climber", 1)), stopAtKeep: true);
            HoldTowerFire(false);

            _director.ClimbLimit = 0;
            _log.AppendLine("climb limit 0:");
            LogClimberRoute(castle);
            yield return Scenario("climb limit 0: 1 climber alone", Mix(1f, ("climber", 1)));
            _director.ClimbLimit = TallWall - 1;
            _log.AppendLine($"climb limit {TallWall - 1} (walls are {TallWall}):");
            LogClimberRoute(castle);
            _director.ClimbLimit = int.MaxValue;

            yield return Scenario($"archers: 2 at once, staged castle without towers (walls {TallWall})", Mix(0f, ("archer", 2)));

            int tower = StageLoneTower(castle);
            for (int i = 0; i < SettleFrames; i++) yield return null;
            GridData data = FindFirstObjectByType<GridRenderer>().Data;
            float offRoute = _director.CurrentPath.Steps.Min(s => Vector2.Distance(data.Vertices[s.VertexIndex], data.Vertices[tower]));
            _log.AppendLine($"open board with one lone tower ({castle.Classify(new VertexAddress(tower, 0))}) at point {tower}, " +
                $"{offRoute:F2} off the walkers' route");
            yield return Scenario("archers: 2 at once, lone tower beside their route", Mix(0f, ("archer", 2)));
        }

        private static WaveDefinition Mix(float rate, params (string Type, int Count)[] groups) =>
            new WaveDefinition(groups.Select(g => new WaveGroup(g.Type, g.Count)).ToArray(), rate);

        // stopAtKeep (story 073): once a unit attacks the keep the check kills the units left, for a run with tower fire held.
        private IEnumerator Scenario(string name, WaveDefinition wave, bool stopAtKeep = false)
        {
            VertexCastleState castle = _director.Placement.VertexState;
            int keep = castle.KeepVertex.VertexIndex;
            GridData data = FindFirstObjectByType<GridRenderer>().Data;
            _log.AppendLine("scenario: " + name);
            _log.AppendLine($"  keep health {_director.Health.KeepHealth:F2}, blocks {castle.Blocks.Count()}");
            if (!_director.StartWaveForDemo(wave))
            {
                _log.AppendLine("  REFUSED to start");
                yield break;
            }
            _frame = 0;
            var seen = new HashSet<(string, int)>();
            var climbing = new Dictionary<Walker, (int Vertex, int Frame, int Levels)>();
            while (_director.Phases.Current == GamePhase.Test && _frame < MaxScenarioFrames)
            {
                yield return null;
                _frame++;
                foreach (Walker unit in _director.Spawner.Alive)
                {
                    if (unit.Stats.Climbs) LogClimb(unit, climbing);
                    if (unit.AttackedVertex < 0 || !seen.Add((unit.Stats.Type, unit.AttackedVertex))) continue;
                    string what = unit.AttackedVertex == keep ? "Keep" : castle.Classify(new VertexAddress(unit.AttackedVertex, 0)).ToString();
                    // Story 073: how far an archer stands from what it shoots, on the ground.
                    string from = !unit.Stats.Ranged ? "" : $" from {Vector2.Distance(data.Vertices[unit.AttackedVertex], new Vector2(unit.transform.localPosition.x, unit.transform.localPosition.z)):F2}";
                    _log.AppendLine($"  frame {_frame}: {unit.Stats.Type} attacks {what} at point {unit.AttackedVertex}{from}");
                }
                if (stopAtKeep && _director.Spawner.Alive.Any(u => u.AttackedVertex == keep))
                {
                    _log.AppendLine($"  frame {_frame}: the check stops here and kills the units left");
                    foreach (Walker unit in _director.Spawner.Alive.ToArray()) unit.Kill();
                }
            }
            _log.AppendLine($"  end: {(_frame >= MaxScenarioFrames ? "STUCK" : "over")} after {_frame} frames, kills {_director.WalkersKilled}, " +
                $"blocks lost {_director.PiecesLost}, breaches [{string.Join(",", _director.BreachShapes)}], " +
                $"keep health {_director.Health.KeepHealth:F2}");
            if (_director.RestoreCastle()) _director.Continue();
            for (int i = 0; i < SettleFrames; i++) yield return null;
        }

        // Story 073: when a climber starts up a wall and when it reaches the top, with the time the climb took.
        private void LogClimb(Walker unit, Dictionary<Walker, (int Vertex, int Frame, int Levels)> climbing)
        {
            int vertex = unit.ClimbingVertex;
            bool was = climbing.TryGetValue(unit, out var climb);
            if (vertex >= 0 && !was)
            {
                VertexCastleState castle = _director.Placement.VertexState;
                int levels = EnemyPathfinder.ClimbHeight(castle, vertex);
                climbing[unit] = (vertex, _frame, levels);
                _log.AppendLine($"  frame {_frame}: {unit.Stats.Type} starts up the {castle.Classify(new VertexAddress(vertex, 0))} at point {vertex} ({levels} levels)");
            }
            else if (vertex < 0 && was)
            {
                climbing.Remove(unit);
                _log.AppendLine($"  frame {_frame}: {unit.Stats.Type} on top of point {climb.Vertex} after {(_frame - climb.Frame) * FrameTime:F2} s " +
                    $"({climb.Levels} levels x {unit.Stats.ClimbTimePerLevel:F2} s = {climb.Levels * unit.Stats.ClimbTimePerLevel:F2} s)");
            }
        }

        // Takes out, top first, every block of the points the walkers' route breaks through, then logs what each point is now.
        private void OpenTheRoute(VertexCastleState castle)
        {
            int[] points = _director.CurrentPath.Steps.Where(s => s.MustBreak).Select(s => s.VertexIndex).ToArray();
            foreach (int point in points)
                for (int level = castle.Blocks.Where(b => b.Key.VertexIndex == point).Select(b => b.Key.Level).DefaultIfEmpty(-1).Max(); level >= 0; level--)
                    castle.TryRemove(new VertexAddress(point, level));
            foreach (int point in points)
                _log.AppendLine($"  opened point {point}: now {castle.Classify(new VertexAddress(point, 0))}");
        }

        // The route of the walkers and the route of the ram, as the kinds of cell they meet.
        private void LogRoutes()
        {
            _log.AppendLine("  walker route: " + Describe(_director.PathFor(Stats("walker"))));
            _log.AppendLine("  ram route:    " + Describe(_director.PathFor(Stats("ram"))));
        }

        // Story 073: the climbers' route beside the walkers', what each climbed point is and how high, and whether the two are one route.
        private void LogClimberRoute(VertexCastleState castle)
        {
            EnemyPath walkers = _director.CurrentPath, climbers = _director.PathFor(Stats("climber"));
            _log.AppendLine("  walker route:  " + Describe(walkers));
            _log.AppendLine("  climber route: " + Describe(climbers));
            var climbed = climbers.Steps.Where(s => s.IsClimb).ToArray();
            _log.AppendLine($"  climber climbs {climbed.Length} points: " + (climbed.Length == 0 ? "none" : string.Join(", ",
                climbed.Select(s => $"{castle.Classify(new VertexAddress(s.VertexIndex, 0))} at {s.VertexIndex} ({s.ClimbLevels} levels)"))));
            bool points = walkers.Steps.Select(s => s.VertexIndex).SequenceEqual(climbers.Steps.Select(s => s.VertexIndex));
            _log.AppendLine($"  climber route is the walkers' route: {(SiegeDirector.SameRoute(walkers, climbers) ? "yes" : "no")}" +
                $" (same points: {(points ? "yes" : "no")})");
        }

        // Story 073 AC-2: what the Build path preview draws when the next wave is `wave`.
        private void LogPreview(string name, WaveDefinition wave)
        {
            _director.ShowNextWaveForDemo(wave);
            _director.PathPreview.Rebuild();
            _log.AppendLine($"  preview, {name}: walkers' line {_director.PathPreview.DrawnSteps} points (stamp at {_director.PathPreview.StampVertex}), " +
                $"climbers' line {_director.PathPreview.DrawnClimberSteps} points");
        }

        private UnitStats Stats(string type) => _director.Units[type];

        private static string Describe(EnemyPath path)
        {
            var kinds = path.Steps.Where(s => s.Kind != PathCellKind.Open).GroupBy(s => s.Kind).Select(g => $"{g.Key} x{g.Count()}");
            return $"{path.Steps.Count} points, cost {path.TotalCost:F0}, blocks: {(kinds.Any() ? string.Join(", ", kinds) : "none")}";
        }

        // Story 073: every wall point (a column of wall masonry) grows to `levels` blocks, and every tower two above that, so the towers
        // stay towers and the walls stay walls.
        private void RaiseWalls(VertexCastleState castle, int levels)
        {
            string typeId = BuildingType(castle);
            var walls = castle.Blocks.Where(b => b.Key.Level == 0 && EnemyPathfinder.ClimbHeight(castle, b.Key.VertexIndex) > 0)
                .Select(b => b.Key.VertexIndex).Distinct().ToArray();
            var towers = castle.Blocks.Where(b => b.Key.Level == 0 && castle.Classify(b.Key) == CellShape.Tower)
                .Select(b => b.Key.VertexIndex).Distinct().ToArray();
            var edits = new List<VertexEdit>();
            foreach (int wall in walls)
                for (int level = 1; level < levels; level++)
                    if (!castle.Contains(new VertexAddress(wall, level))) edits.Add(VertexEdit.Place(new VertexAddress(wall, level), typeId, 0));
            foreach (int tower in towers)
                for (int level = 1; level < Mathf.Min(levels + 2, castle.LevelCap); level++)
                    if (!castle.Contains(new VertexAddress(tower, level))) edits.Add(VertexEdit.Place(new VertexAddress(tower, level), typeId, 0));
            castle.ApplyEdits(edits);
        }

        // Story 073: an empty board with one block standing alone (a tower) two grid steps off the walkers' route, half-way along it.
        private int StageLoneTower(VertexCastleState castle)
        {
            ClearCastle(castle);
            IReadOnlyList<PathStep> steps = _director.CurrentPath.Steps;
            var route = new HashSet<int>(steps.Select(s => s.VertexIndex));
            var near = new HashSet<int>(route.SelectMany(v => castle.Topology.GetVertexNeighbors(v)));
            int middle = steps[steps.Count / 2].VertexIndex;
            int tower = castle.Topology.GetVertexNeighbors(middle).SelectMany(v => castle.Topology.GetVertexNeighbors(v))
                .Where(v => !route.Contains(v) && !near.Contains(v) && !castle.Topology.IsBorderVertex(v) && !castle.IsRock(v))
                .DefaultIfEmpty(-1).Min();
            if (tower >= 0) castle.ApplyEdits(new[] { VertexEdit.Place(new VertexAddress(tower, 0), BuildingType(castle), 0) });
            return tower;
        }

        // Story 073: stops (or restarts) the towers' and the keep's fire, for the runs that time a climb.
        private static void HoldTowerFire(bool hold)
        {
            var fire = FindFirstObjectByType<TowerFireController>();
            if (fire != null) fire.enabled = !hold;
        }

        // Story 073: takes every tower column off the board, top first; returns how many there were.
        private static int RemoveTowers(VertexCastleState castle)
        {
            int[] towers = castle.Blocks.Where(b => b.Key.Level == 0 && castle.Classify(b.Key) == CellShape.Tower)
                .Select(b => b.Key.VertexIndex).Distinct().OrderBy(v => v).ToArray();
            foreach (VertexAddress block in castle.Blocks.Where(b => towers.Contains(b.Key.VertexIndex)).Select(b => b.Key)
                         .OrderByDescending(b => b.Level).ToArray())
                castle.TryRemove(block);
            return towers.Length;
        }

        // Takes every block but the keep off the board, top first.
        private static void ClearCastle(VertexCastleState castle)
        {
            foreach (VertexAddress block in castle.Blocks.Where(b => b.Value.TypeId != castle.KeepTypeId).Select(b => b.Key)
                         .OrderByDescending(b => b.Level).ThenBy(b => b.VertexIndex).ToArray())
                castle.TryRemove(block);
        }

        // The block type the staged castle is built of (WaveReplayStage.StageCastle): the palette's first that is not the keep.
        private string BuildingType(VertexCastleState castle) =>
            _director.Placement.Palette.Definitions.First(d => d.Id != castle.KeepTypeId).Id;
    }
}
