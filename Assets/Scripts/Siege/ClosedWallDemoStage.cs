using System.Collections;
using System.Collections.Generic;
using CastleArchitect.Building;
using CastleArchitect.DualGrid;
using CastleArchitect.Grid;
using CastleArchitect.View;
using UnityEngine;

namespace CastleArchitect.Siege
{
    /// <summary>
    /// Screenshot aid for story 081, started by <see cref="SiegeDirector"/> for <c>--closed-wall-demo closed|gated|nested</c>.
    /// Builds a ring of walls round the keep (the outline of the cells near it) through the normal edit path: <c>closed</c>
    /// has no gate, <c>gated</c> leaves one
    /// point open as a gate, and <c>nested</c> adds an inner ring with no gate inside a gated outer one. It then presses Test
    /// and logs an <c>EVIDENCE closed-wall</c> line: whether the wave was refused, the HUD's reason and the path preview's ring
    /// marks. In <c>gated</c> Test is not pressed, so the picture stays in Build.
    /// </summary>
    public sealed class ClosedWallDemoStage : MonoBehaviour
    {
        private const int OuterSteps = 5, InnerSteps = 2; // each ring outlines the cells this many grid steps round the keep
        private const int SettleFrames = 6;
        private const int TimedRuns = 10, TimedBatches = 5;
        private const float CameraDistance = 11f, CameraPitch = 55f, CameraYaw = -30f;

        private SiegeDirector _director;
        private GridRenderer _grid;
        private string _demo;

        /// <summary>Build the castle and frame <paramref name="demo"/>.</summary>
        public void Begin(SiegeDirector director, GridRenderer grid, string demo)
        {
            _director = director;
            _grid = grid;
            _demo = demo;
            Application.runInBackground = true; // a capture must not wait for its window to get the focus
            StartCoroutine(Run());
        }

        private IEnumerator Run()
        {
            yield return null;
            VertexCastleState castle = _director.Placement.VertexState;
            string typeId = null;
            foreach (BlockDefinition definition in _director.Placement.Palette.Definitions)
                if (definition.Id != castle.KeepTypeId) { typeId = definition.Id; break; }
            int keep = castle.KeepVertex.VertexIndex;

            int outerGate = BuildRing(castle, typeId, Outline(_grid.Data, castle.Topology, keep, OuterSteps), _demo != "closed");
            if (_demo == "nested") BuildRing(castle, typeId, Outline(_grid.Data, castle.Topology, keep, InnerSteps), false);
            _director.Placement.SetEditingAllowed(false); // no hover preview under a stray pointer
            Frame(_grid.Data.Vertices[keep]);
            for (int i = 0; i < SettleFrames; i++) yield return null;

            // AC-4 in the player: the rule on this board as it stands, best of several batches.
            double best = double.MaxValue;
            for (int batch = 0; batch < TimedBatches; batch++)
            {
                var watch = System.Diagnostics.Stopwatch.StartNew();
                for (int i = 0; i < TimedRuns; i++) GateRule.Compute(castle);
                best = System.Math.Min(best, watch.Elapsed.TotalMilliseconds / TimedRuns);
            }

            bool refused = _demo != "gated" && !_director.StartWave();
            Debug.Log("EVIDENCE closed-wall demo=" + _demo + " points=" + castle.Topology.VertexCount + " gateRuleMs=" +
                best.ToString("F3") + " gate=" + outerGate + " closedWithoutGate=" +
                _director.ClosedWithoutGate + " cutOffByWater=" + _director.CutOffByWater + " ring=" +
                _director.ClosedWallRing.Count + " testRefused=" + refused + " phase=" + _director.Phases.Current +
                " ringMarks=" + (_director.PathPreview != null ? _director.PathPreview.RingMarks : -1) + " reason=\"" +
                _director.Placement.HoverPreview.Line(PlacementRefusal.ClosedWallNeedsGate) + "\"");
        }

        // Places a wall on every point of the ring; with `gated`, the first point (by index) that is left a gate when empty
        // stays open. Returns that gate's point, or -1.
        internal static int BuildRing(VertexCastleState castle, string typeId, List<int> ring, bool gated)
        {
            foreach (int point in ring) castle.TryPlace(new VertexAddress(point, 0), typeId);
            if (!gated) return -1;
            foreach (int point in ring)
            {
                var address = new VertexAddress(point, 0);
                if (!castle.TryRemove(address)) continue;
                if (VertexClassifier.IsGateway(castle.Classify(address))) return point;
                castle.TryPlace(address, typeId);
            }
            Debug.LogError("[closed-wall-demo] no point of the ring makes a gate");
            return -1;
        }

        // The outline of the cells whose corners are all within `steps` grid edges of `from`: the corners of the cell edges that
        // only one such cell has. Neighbouring outline points share a grid edge, so the blocks join into a wall, not towers.
        internal static List<int> Outline(GridData grid, QuadTopology topology, int from, int steps)
        {
            var distance = new Dictionary<int, int> { [from] = 0 };
            var queue = new Queue<int>();
            queue.Enqueue(from);
            while (queue.Count > 0)
            {
                int vertex = queue.Dequeue();
                if (distance[vertex] == steps) continue;
                foreach (int next in topology.GetVertexNeighbors(vertex))
                    if (!distance.ContainsKey(next))
                    {
                        distance[next] = distance[vertex] + 1;
                        queue.Enqueue(next);
                    }
            }
            var edges = new Dictionary<(int, int), int>();
            foreach (int[] quad in grid.Quads)
            {
                bool within = true;
                foreach (int corner in quad) within &= distance.ContainsKey(corner);
                if (!within) continue;
                for (int i = 0; i < quad.Length; i++)
                {
                    int a = quad[i], b = quad[(i + 1) % quad.Length];
                    var edge = a < b ? (a, b) : (b, a);
                    edges[edge] = edges.TryGetValue(edge, out int seen) ? seen + 1 : 1;
                }
            }
            var ring = new SortedSet<int>();
            foreach (KeyValuePair<(int, int), int> edge in edges)
                if (edge.Value == 1)
                {
                    ring.Add(edge.Key.Item1);
                    ring.Add(edge.Key.Item2);
                }
            return new List<int>(ring);
        }

        private void Frame(Vector2 point)
        {
            var orbit = FindFirstObjectByType<OrbitCamera>();
            var focus = new GameObject("Closed Wall Demo Focus").transform;
            focus.position = _grid.transform.TransformPoint(new Vector3(point.x, 0.2f, point.y));
            orbit.SetTarget(focus);
            orbit.SetMinimumDistance(2f);
            orbit.SetView(CameraYaw, CameraPitch, CameraDistance);
        }
    }
}
