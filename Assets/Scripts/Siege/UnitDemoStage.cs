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
using UnityEngine;

namespace CastleArchitect.Siege
{
    /// <summary>
    /// Screenshot and check aid for story 072 (runner, brute, ram, sapper), started by <see cref="SiegeDirector"/> for
    /// <c>--unit-demo lineup|lineup-near|mixed</c> and <c>--unit-check &lt;log path&gt;</c>. Both stage the fixed castle of
    /// <see cref="WaveReplayStage.StageCastle"/>. <c>lineup</c> stops time with one unit of each type standing side on in a row, at
    /// the far camera (<c>lineup-near</c>: close), for the grey-screenshot read of AC-5; <c>mixed</c> plays a mixed wave and leaves
    /// the screenshot to <c>--screenshot</c> and <c>--after</c>. <c>--unit-check</c> plays scenarios at a fixed frame time and writes
    /// what each unit type struck and how it left the field: the evidence of AC-1 to AC-3. Does nothing without its arguments.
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
        private const float LineupGap = 0.55f;          // between the units of the row, along their way; the ram is half a unit long
        private const int LineupAlongPath = 4;          // the row stands at this step of the route, which is on the board
        private const float FarDistance = 6f, NearDistance = 2.2f, LineupPitch = 38f; // art bible 3.3: the far camera is about 6 units
        private const float MixedDistance = 6f, MixedYaw = 30f, MixedPitch = 50f;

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
            WaveReplayStage.StageCastle(_director);
            for (int i = 0; i < SettleFrames; i++) yield return null;
            bool lineup = _demo == "lineup" || _demo == "lineup-near";
            WaveDefinition wave = lineup
                ? new WaveDefinition(UnitRoster.TypeNames.Where(t => t != "climber" && t != "archer").Select(t => new WaveGroup(t, 1)).ToArray(), 0f)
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
                units[i].transform.localPosition = new Vector3(spot.x, units[i].transform.localPosition.y, spot.y);
                units[i].transform.localRotation = Quaternion.LookRotation(new Vector3(along.x, 0f, along.y));
            }
            Time.timeScale = 0f;
            // The camera looks along the row's side, so each unit shows its profile.
            Vector2 side = new Vector2(-along.y, along.x);
            Frame(steps[at].VertexIndex, _demo == "lineup-near" ? NearDistance : FarDistance,
                Mathf.Atan2(side.x, side.y) * Mathf.Rad2Deg, LineupPitch);
        }

        private void Frame(int vertexIndex, float distance, float yaw, float pitch)
        {
            var orbit = FindFirstObjectByType<OrbitCamera>();
            if (orbit == null) return;
            GridRenderer grid = FindFirstObjectByType<GridRenderer>();
            Vector2 centre = grid.Data.Vertices[vertexIndex];
            var focus = new GameObject("Unit Demo Focus").transform;
            focus.position = grid.transform.TransformPoint(new Vector3(centre.x, 0f, centre.y));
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

            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(_logPath)));
            File.WriteAllText(_logPath, _log.ToString());
            Debug.Log("[unit-check] written " + _logPath);
            Application.Quit();
        }

        private static WaveDefinition Mix(float rate, params (string Type, int Count)[] groups) =>
            new WaveDefinition(groups.Select(g => new WaveGroup(g.Type, g.Count)).ToArray(), rate);

        private IEnumerator Scenario(string name, WaveDefinition wave)
        {
            VertexCastleState castle = _director.Placement.VertexState;
            int keep = castle.KeepVertex.VertexIndex;
            _log.AppendLine("scenario: " + name);
            _log.AppendLine($"  keep health {_director.Health.KeepHealth:F2}, blocks {castle.Blocks.Count()}");
            if (!_director.StartWaveForDemo(wave))
            {
                _log.AppendLine("  REFUSED to start");
                yield break;
            }
            _frame = 0;
            var seen = new HashSet<(string, int)>();
            while (_director.Phases.Current == GamePhase.Test && _frame < MaxScenarioFrames)
            {
                yield return null;
                _frame++;
                foreach (Walker unit in _director.Spawner.Alive)
                {
                    if (unit.AttackedVertex < 0 || !seen.Add((unit.Stats.Type, unit.AttackedVertex))) continue;
                    string what = unit.AttackedVertex == keep ? "Keep" : castle.Classify(new VertexAddress(unit.AttackedVertex, 0)).ToString();
                    _log.AppendLine($"  frame {_frame}: {unit.Stats.Type} attacks {what} at point {unit.AttackedVertex}");
                }
            }
            _log.AppendLine($"  end: {(_frame >= MaxScenarioFrames ? "STUCK" : "over")} after {_frame} frames, kills {_director.WalkersKilled}, " +
                $"blocks lost {_director.PiecesLost}, breaches [{string.Join(",", _director.BreachShapes)}], " +
                $"keep health {_director.Health.KeepHealth:F2}");
            if (_director.RestoreCastle()) _director.Continue();
            for (int i = 0; i < SettleFrames; i++) yield return null;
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
            _log.AppendLine("  walker route: " + Describe(_director.PathFor(UnitStrikes.Any)));
            _log.AppendLine("  ram route:    " + Describe(_director.PathFor(UnitStrikes.GatesWalls)));
        }

        private static string Describe(EnemyPath path)
        {
            var kinds = path.Steps.Where(s => s.Kind != PathCellKind.Open).GroupBy(s => s.Kind).Select(g => $"{g.Key} x{g.Count()}");
            return $"{path.Steps.Count} points, cost {path.TotalCost:F0}, blocks: {(kinds.Any() ? string.Join(", ", kinds) : "none")}";
        }
    }
}
