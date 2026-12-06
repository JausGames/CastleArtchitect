using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using CastleArchitect.Building;
using CastleArchitect.DualGrid;
using CastleArchitect.Grid;
using CastleArchitect.Siege;
using CastleArchitect.View;
using UnityEngine;
using UnityEngine;

namespace CastleArchitect.Pathfinding
{
    /// <summary>
    /// Screenshot and timing aid for story 014, started by <see cref="SiegeDirector"/> for
    /// <c>--path-preview-demo open|gate|wall</c> and <c>--path-preview-validate &lt;log path&gt;</c>.
    /// <c>open</c> leaves the board as it is (a route with nothing to break); <c>gate</c> walls the keep in with a band two
    /// points thick that has one opening, chosen so the route's first break is a gate; <c>wall</c> closes the band, so the
    /// route has to break a wall. Every demo frames the keep from above and logs what the route does. The validation edits
    /// the castle one block at a time on the route, times the preview rebuild (alone, and with the edit and the path
    /// recompute), undoes each edit, and writes the numbers to the given path.
    /// </summary>
    public sealed class PathPreviewDemoStage : MonoBehaviour
    {
        private const int BandDistance = 3;          // the band's inner ring, in grid edges from the keep
        private const int MaximumGateAttempts = 60;  // openings tried before giving up on a gate
        private const int ValidationEdits = 6;
        private const int SettleFrames = 3;
        private const float CameraDistance = 11f, CameraYaw = 25f, CameraPitch = 60f;
        private const float RebuildBudgetMs = 2f;    // story 014: a redraw after a one-block edit

        private SiegeDirector _director;
        private string _demo, _logPath;

        /// <summary>Stage <paramref name="demo"/> (null for none) and, when <paramref name="logPath"/> is set, time the preview redraw.</summary>
        public void Begin(SiegeDirector director, string demo, string logPath)
        {
            _director = director;
            _demo = demo;
            _logPath = logPath;
            StartCoroutine(Run());
        }

        private IEnumerator Run()
        {
            yield return null;
            VertexCastleState castle = _director.Placement.VertexState;
            if (_demo == "gate" || _demo == "wall") Stage(castle, _demo == "gate");
            if (_demo != null) Frame(castle);
            for (int i = 0; i < SettleFrames; i++) yield return null;
            if (_demo != null) LogRoute();
            if (_logPath != null) Validate(castle);
        }

        private void Stage(VertexCastleState castle, bool withGate)
        {
            GridData data = FindFirstObjectByType<GridRenderer>().Data;
            string typeId = null;
            foreach (BlockDefinition definition in _director.Placement.Palette.Definitions)
                if (definition.Id != castle.KeepTypeId) { typeId = definition.Id; break; }

            // The band: every non-border point BandDistance and BandDistance + 1 grid edges from the keep.
            int keep = castle.KeepVertex.VertexIndex;
            var distance = new Dictionary<int, int> { { keep, 0 } };
            var frontier = new Queue<int>();
            frontier.Enqueue(keep);
            var inner = new List<int>();
            var band = new List<int>();
            while (frontier.Count > 0)
            {
                int vertex = frontier.Dequeue();
                if (distance[vertex] > BandDistance) continue;
                foreach (int next in castle.Topology.GetVertexNeighbors(vertex))
                {
                    if (distance.ContainsKey(next)) continue;
                    distance[next] = distance[vertex] + 1;
                    frontier.Enqueue(next);
                    if (distance[next] < BandDistance || castle.Topology.IsBorderVertex(next)) continue;
                    band.Add(next);
                    if (distance[next] == BandDistance) inner.Add(next);
                }
            }

            if (!withGate)
            {
                Place(castle, band, -1, -1, typeId);
                return;
            }
            // Openings, best aligned with "down the board" first: a point of the inner ring, with or without the point beyond it.
            Vector2 keepPoint = data.Vertices[keep];
            inner.Sort((a, b) => Vector2.Dot((data.Vertices[b] - keepPoint).normalized, Vector2.down)
                .CompareTo(Vector2.Dot((data.Vertices[a] - keepPoint).normalized, Vector2.down)));
            int attempts = 0;
            foreach (int opening in inner)
            {
                var beyond = new List<int> { -1 };
                foreach (int next in castle.Topology.GetVertexNeighbors(opening))
                    if (distance.TryGetValue(next, out int d) && d == BandDistance + 1 && band.Contains(next)) beyond.Add(next);
                foreach (int second in beyond)
                {
                    if (++attempts > MaximumGateAttempts) return;
                    Place(castle, band, opening, second, typeId);
                    if (_director.CurrentPath.TryGetFirstBreakStep(out PathStep step) && step.Kind == PathCellKind.Gate) return;
                    castle.Undo();
                }
            }
        }

        private static void Place(VertexCastleState castle, List<int> band, int skipA, int skipB, string typeId)
        {
            var edits = new List<VertexEdit>();
            foreach (int vertex in band)
                if (vertex != skipA && vertex != skipB) edits.Add(VertexEdit.Place(new VertexAddress(vertex, 0), typeId, 0));
            castle.ApplyEdits(edits);
        }

        private void LogRoute()
        {
            EnemyPath path = _director.CurrentPath;
            string stamp = "none";
            if (path.TryGetFirstBreakStep(out PathStep step)) stamp = step.Kind + " at vertex " + step.VertexIndex;
            UnityEngine.Debug.Log("[path-preview-demo] " + _demo + ": route of " + path.Steps.Count + " points, first break: " + stamp +
                ", preview shown: " + _director.PathPreview.IsShown + ", drew " + _director.PathPreview.DrawnSteps + " points");
        }

        private void Frame(VertexCastleState castle)
        {
            var orbit = FindFirstObjectByType<OrbitCamera>();
            if (orbit == null) return;
            GridRenderer grid = FindFirstObjectByType<GridRenderer>();
            Vector2 keep = grid.Data.Vertices[castle.KeepVertex.VertexIndex];
            // Gate and wall demos: halfway between the first break and the keep, so the stamp and the line toward the keep are
            // both in shot, clear of the HUD panels at the top corners.
            if (_director.CurrentPath.TryGetFirstBreakStep(out PathStep breakStep))
                keep = (keep + grid.Data.Vertices[breakStep.VertexIndex]) * 0.5f;
            var focus = new GameObject("Path Preview Demo Focus").transform;
            focus.position = grid.transform.TransformPoint(new Vector3(keep.x, 0f, keep.y));
            orbit.SetTarget(focus);
            orbit.SetMinimumDistance(4f);
            orbit.SetView(CameraYaw, CameraPitch, CameraDistance);
        }

        // One-block edits on the route: place, time the rebuild, undo, time the rebuild again.
        private void Validate(VertexCastleState castle)
        {
            PathPreviewView view = _director.PathPreview;
            string typeId = null;
            foreach (BlockDefinition definition in _director.Placement.Palette.Definitions)
                if (definition.Id != castle.KeepTypeId) { typeId = definition.Id; break; }
            view.Rebuild(); // warm-up, so the first timed run does not pay for JIT and list growth

            var log = new StringBuilder();
            log.AppendLine("Story 014 enemy path preview redraw timing, " + System.DateTime.Now.ToString("yyyy-MM-dd HH:mm"));
            log.AppendLine("Where: " + (Application.isEditor ? "Unity editor" : "player") + ", " + Application.platform +
                ", grid points: " + castle.Topology.VertexCount +
                ", route points before: " + _director.CurrentPath.Steps.Count);
            log.AppendLine("rebuild = PathPreviewView.Rebuild (line and stamp meshes); edit = TryPlace or Undo including the pathfinding the tracker runs on the change.");
            double worst = 0, worstTotal = 0;
            int done = 0;
            for (int attempt = 1; done < ValidationEdits; attempt++)
            {
                IReadOnlyList<PathStep> steps = _director.CurrentPath.Steps;
                int index = steps.Count * attempt / (ValidationEdits + 3);
                if (index >= steps.Count || attempt > ValidationEdits * 4) break;
                var target = new VertexAddress(steps[index].VertexIndex, 0);
                var edit = Stopwatch.StartNew();
                bool placed = castle.TryPlace(target, typeId);
                edit.Stop();
                if (!placed) continue;
                var rebuild = Stopwatch.StartNew();
                view.Rebuild();
                rebuild.Stop();
                var undo = Stopwatch.StartNew();
                castle.Undo();
                undo.Stop();
                var rebuildUndo = Stopwatch.StartNew();
                view.Rebuild();
                rebuildUndo.Stop();
                done++;
                double a = rebuild.Elapsed.TotalMilliseconds, b = rebuildUndo.Elapsed.TotalMilliseconds;
                worst = System.Math.Max(worst, System.Math.Max(a, b));
                worstTotal = System.Math.Max(worstTotal, System.Math.Max(edit.Elapsed.TotalMilliseconds + a, undo.Elapsed.TotalMilliseconds + b));
                log.AppendLine("Edit " + done + " at point " + target.VertexIndex + " (route point " + index + "): place " +
                    edit.Elapsed.TotalMilliseconds.ToString("F3") + " ms, rebuild " + a.ToString("F3") + " ms; undo " +
                    undo.Elapsed.TotalMilliseconds.ToString("F3") + " ms, rebuild " + b.ToString("F3") + " ms; route points drawn " +
                    view.DrawnSteps + ", stamp at " + view.StampVertex);
            }
            log.AppendLine("Edits timed: " + done);
            log.AppendLine("Worst rebuild: " + worst.ToString("F3") + " ms (budget " + RebuildBudgetMs.ToString("F1") + " ms): " +
                (done > 0 && worst <= RebuildBudgetMs ? "PASS" : "FAIL"));
            log.AppendLine("Worst edit + pathfinding + rebuild: " + worstTotal.ToString("F3") + " ms (budget " +
                RebuildBudgetMs.ToString("F1") + " ms, pathfinding included): " + (done > 0 && worstTotal <= RebuildBudgetMs ? "PASS" : "over"));
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(_logPath)));
            File.WriteAllText(_logPath, log.ToString());
            UnityEngine.Debug.Log("[path-preview-validate] wrote " + _logPath);
        }
    }
}
