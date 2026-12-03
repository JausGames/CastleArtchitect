using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using CastleArchitect.Building;
using CastleArchitect.Grid;
using CastleArchitect.View;
using UnityEngine;

namespace CastleArchitect.DualGrid
{
    /// <summary>
    /// Screenshot aid for story 031, started by <c>--dual-demo NAME</c> on the dual-grid preview player. It builds a layout
    /// through <see cref="DualGridState"/>, frames it, and logs what it built as <c>EVIDENCE</c> lines. Does nothing
    /// without the argument.
    /// </summary>
    public sealed class DualGridDemoStage : MonoBehaviour
    {
        private const string Argument = "--dual-demo";

        /// <summary>The demo names this stage handles.</summary>
        public static readonly string[] Demos =
            { "wall-l", "courtyard", "diagonal", "valence", "border", "stepped", "floating", "undo" };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            string demo = Arg(Argument);
            if (demo == null || System.Array.IndexOf(Demos, demo) < 0) return;
            Application.runInBackground = true;
            var stage = new GameObject(nameof(DualGridDemoStage)).AddComponent<DualGridDemoStage>();
            stage.StartCoroutine(stage.Run(demo));
        }

        private static string Arg(string name)
        {
            string[] args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == name) return args[i + 1];
            return null;
        }

        private DualGridPlacementController _controller;
        private DualGridState _state;
        private GridData _grid;
        private QuadTopology _topology;
        private Transform _gridTransform;
        private OrbitCamera _orbit;
        private readonly StringBuilder _log = new StringBuilder();
        private int _lastChanged;

        private IEnumerator Run(string demo)
        {
            while (_controller == null || _controller.State == null)
            {
                _controller = FindFirstObjectByType<DualGridPlacementController>();
                yield return null;
            }
            _state = _controller.State;
            var gridRenderer = FindFirstObjectByType<GridRenderer>();
            _grid = gridRenderer.Data;
            _gridTransform = gridRenderer.transform;
            _topology = new QuadTopology(_grid);
            _orbit = FindFirstObjectByType<OrbitCamera>();
            _state.CellsChanged += cells => _lastChanged = cells.Count;
            float h = 0.36f;

            int centre = InteriorVertex(Vector2.zero, 4);
            switch (demo)
            {
                case "wall-l":
                {
                    List<int> line = Walk(centre, 5, false);
                    foreach (int v in line) Place(v, 0);
                    int start = InteriorVertex(Position(centre) + new Vector2(0f, -3.2f), 4);
                    List<int> l = Walk(start, 4, true);
                    foreach (int v in l) Place(v, 0);
                    Frame(Centroid(line.Concat(l)), 35f, 50f, 11f);
                    break;
                }
                case "courtyard":
                {
                    HashSet<int> inner = Ring(new HashSet<int> { centre });
                    HashSet<int> outer = Ring(inner);
                    outer.ExceptWith(inner);
                    foreach (int v in outer.OrderBy(v => v)) { Place(v, 0); Place(v, 1); }
                    Frame(Position(centre), 20f, 58f, 10f);
                    break;
                }
                case "diagonal":
                {
                    int quad = _topology.GetVertexQuads(centre)[0];
                    int[] corners = _grid.Quads[quad];
                    Place(corners[0], 0); Place(corners[2], 0);
                    Place(corners[0], 1); Place(corners[2], 1);
                    Frame(QuadCentre(quad), 30f, 55f, 5f);
                    break;
                }
                case "valence":
                {
                    int v3 = InteriorVertex(Vector2.zero, 3);
                    int v5 = InteriorVertex(Position(v3), 5);
                    Place(v3, 0);
                    _log.AppendLine($"EVIDENCE valence-3 vertex {v3}: incident quads {_topology.GetVertexQuads(v3).Count}, cells changed {_lastChanged}");
                    _controller.enabled = false;
                    ShowHover(new VertexAddress(v5, 0));
                    _log.AppendLine($"EVIDENCE valence-5 vertex {v5}: incident quads {_topology.GetVertexQuads(v5).Count} (hovered)");
                    Frame((Position(v3) + Position(v5)) * 0.5f, 0f, 89f, 6f);
                    break;
                }
                case "border":
                {
                    int b = BorderVertex();
                    List<int> along = BorderNeighbours(b);
                    Place(b, 0); Place(b, 1);
                    foreach (int v in along) Place(v, 0);
                    _log.AppendLine($"EVIDENCE border vertex {b}: incident quads {_topology.GetVertexQuads(b).Count}, border neighbours {along.Count}");
                    Vector2 p = Position(b);
                    float yaw = Mathf.Atan2(-p.x, -p.y) * Mathf.Rad2Deg + 180f;
                    Frame(p, yaw + 205f, 30f, 6f);
                    break;
                }
                case "stepped":
                {
                    List<int> line = Walk(centre, 3, false);
                    for (int level = 0; level < 3; level++) Place(line[0], level);
                    for (int level = 0; level < 2; level++) Place(line[1], level);
                    Place(line[2], 0);
                    Frame(Position(line[1]), 300f, 28f, 6f);
                    break;
                }
                case "floating":
                {
                    for (int level = 0; level < 3; level++) Place(centre, level);
                    _state.TryRemove(new VertexAddress(centre, 1), out DualRefusal refusal);
                    _log.AppendLine($"EVIDENCE removed middle of 3-stack at {centre}: {refusal}; top present {_state.Contains(new VertexAddress(centre, 2))}");
                    _orbit.enabled = false;
                    Vector3 focus = _gridTransform.TransformPoint(new Vector3(Position(centre).x, 2f * h, Position(centre).y));
                    Transform camera = _orbit.transform;
                    camera.position = focus + new Vector3(1.6f, -0.62f, -1.6f);
                    camera.LookAt(focus);
                    break;
                }
                case "undo":
                {
                    List<int> line = Walk(centre, 6, false);
                    var snapshots = new List<HashSet<VertexAddress>> { new HashSet<VertexAddress>(_state.Occupied) };
                    foreach (int v in line) { Place(v, 0); snapshots.Add(new HashSet<VertexAddress>(_state.Occupied)); }
                    _state.TryRemove(new VertexAddress(line[2], 0), out _);
                    snapshots.Add(new HashSet<VertexAddress>(_state.Occupied));
                    bool ok = true;
                    for (int i = snapshots.Count - 2; i >= snapshots.Count - 7; i--)
                    {
                        _state.Undo();
                        bool same = snapshots[i].SetEquals(_state.Occupied);
                        ok &= same;
                        _log.AppendLine($"EVIDENCE undo -> step {i}: occupancy matches {same}");
                    }
                    for (int i = snapshots.Count - 6; i < snapshots.Count; i++)
                    {
                        _state.Redo();
                        bool same = snapshots[i].SetEquals(_state.Occupied);
                        ok &= same;
                        _log.AppendLine($"EVIDENCE redo -> step {i}: occupancy matches {same}");
                    }
                    _log.AppendLine($"EVIDENCE undo/redo 6 steps each way: {(ok ? "PASS" : "FAIL")}");
                    Frame(Centroid(line), 35f, 50f, 9f);
                    break;
                }
            }

            _log.AppendLine($"EVIDENCE demo {demo}: occupied {_state.Occupied.Count()}");
            Debug.Log(_log.ToString());
        }

        private void Place(int vertex, int level)
        {
            bool ok = _state.TryPlace(new VertexAddress(vertex, level), out DualRefusal refusal);
            if (!ok) _log.AppendLine($"EVIDENCE place ({vertex},{level}) refused {refusal}");
        }

        private void ShowHover(VertexAddress target)
        {
            MethodInfo method = typeof(DualGridPlacementController).GetMethod("ShowHover",
                BindingFlags.Instance | BindingFlags.NonPublic);
            method.Invoke(_controller, new object[] { (VertexAddress?)target });
        }

        private void Frame(Vector2 point, float yaw, float pitch, float distance)
        {
            var target = new GameObject("Demo Focus").transform;
            target.position = _gridTransform.TransformPoint(new Vector3(point.x, 0f, point.y));
            _orbit.SetMinimumDistance(1f);
            _orbit.SetTarget(target);
            _orbit.SetView(yaw, pitch, distance);
        }

        private Vector2 Position(int vertex) => _grid.Vertices[vertex];

        private Vector2 QuadCentre(int quad)
        {
            Vector2 sum = Vector2.zero;
            foreach (int v in _grid.Quads[quad]) sum += Position(v);
            return sum * 0.25f;
        }

        private Vector2 Centroid(IEnumerable<int> vertices)
        {
            Vector2 sum = Vector2.zero;
            int count = 0;
            foreach (int v in vertices) { sum += Position(v); count++; }
            return sum / count;
        }

        private bool IsBorder(int vertex)
        {
            foreach (int quad in _topology.GetVertexQuads(vertex))
            {
                int i = System.Array.IndexOf(_grid.Quads[quad], vertex);
                if (_topology.GetNeighbor(quad, i) < 0 || _topology.GetNeighbor(quad, (i + 3) % 4) < 0) return true;
            }
            return false;
        }

        // Nearest non-border vertex to a point whose valence (and that of its neighbours, so the area is regular) matches.
        private int InteriorVertex(Vector2 near, int valence)
        {
            int best = -1;
            float bestDistance = float.PositiveInfinity;
            for (int v = 0; v < _grid.Vertices.Count; v++)
            {
                if (_topology.GetVertexQuads(v).Count != valence || IsBorder(v)) continue;
                float d = (Position(v) - near).sqrMagnitude;
                if (d < bestDistance) { bestDistance = d; best = v; }
            }
            return best;
        }

        private IEnumerable<int> EdgeNeighbours(int vertex)
        {
            var result = new SortedSet<int>();
            foreach (int quad in _topology.GetVertexQuads(vertex))
            {
                int[] corners = _grid.Quads[quad];
                int i = System.Array.IndexOf(corners, vertex);
                result.Add(corners[(i + 1) % 4]);
                result.Add(corners[(i + 3) % 4]);
            }
            return result;
        }

        // A path along grid edges: straight (the neighbour most opposite the previous step), or turning once halfway.
        private List<int> Walk(int start, int count, bool turn)
        {
            var path = new List<int> { start };
            int next = EdgeNeighbours(start).First();
            Vector2 direction = (Position(next) - Position(start)).normalized;
            while (path.Count < count)
            {
                int current = path[path.Count - 1];
                bool turning = turn && path.Count == count / 2 + 1;
                int pick = -1;
                float bestScore = float.NegativeInfinity;
                foreach (int n in EdgeNeighbours(current))
                {
                    if (path.Contains(n)) continue;
                    Vector2 step = (Position(n) - Position(current)).normalized;
                    float score = turning ? -Mathf.Abs(Vector2.Dot(step, direction)) + Mathf.Max(0f, Cross(direction, step)) * 0.01f
                        : Vector2.Dot(step, direction);
                    if (score > bestScore) { bestScore = score; pick = n; }
                }
                if (pick < 0) break;
                direction = (Position(pick) - Position(current)).normalized;
                path.Add(pick);
            }
            return path;
        }

        private static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;

        // Every corner of every quad touching the set.
        private HashSet<int> Ring(HashSet<int> vertices)
        {
            var result = new HashSet<int>();
            foreach (int v in vertices)
                foreach (int quad in _topology.GetVertexQuads(v))
                    foreach (int corner in _grid.Quads[quad]) result.Add(corner);
            return result;
        }

        private int BorderVertex()
        {
            int best = -1;
            float bestDistance = float.PositiveInfinity;
            for (int v = 0; v < _grid.Vertices.Count; v++)
            {
                if (!IsBorder(v) || _topology.GetVertexQuads(v).Count != 2) continue;
                float d = (Position(v) - new Vector2(0f, -100f)).sqrMagnitude;
                if (d < bestDistance) { bestDistance = d; best = v; }
            }
            return best;
        }

        private List<int> BorderNeighbours(int vertex) => EdgeNeighbours(vertex).Where(IsBorder).ToList();
    }
}
