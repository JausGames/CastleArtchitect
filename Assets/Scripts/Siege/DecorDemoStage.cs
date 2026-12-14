using System.Collections;
using System.Collections.Generic;
using CastleArchitect.Building;
using CastleArchitect.DualGrid;
using CastleArchitect.Grid;
using CastleArchitect.View;
using Unity.Profiling;
using UnityEngine;

namespace CastleArchitect.Siege
{
    /// <summary>
    /// Screenshot aid for story 030 (AC-11), started by <see cref="SiegeDirector"/> for
    /// <c>--decor-demo build|near|gate|far|test|review|courtyard|cutaway|draws</c>. Builds one castle through the normal edit path: a tight
    /// two-block ring round the keep (a walkway nobody can reach), an outer two-block ring with a gatehouse, a plain gate and
    /// three towers of different heights and façade colours, and a courtyard between the rings. <c>build</c> frames it from
    /// above, <c>near</c> the gatehouse from outside, <c>gate</c> the plain gate, <c>far</c> from the far camera, <c>test</c> starts the wave (torches lit),
    /// <c>review</c> breaches the plain gate and ends the wave, <c>courtyard</c> looks down on the trees between the rings, and
    /// <c>cutaway</c> cuts the view at level 2. <c>draws</c> measures what decor adds to the frame's draw calls during
    /// a wave (AC-10). It logs the decor counts and what the rule gave each run.
    /// </summary>
    public sealed class DecorDemoStage : MonoBehaviour
    {
        private const int InnerReach = 2;
        private static readonly int[] OuterReaches = { 7, 6, 5, 4 };
        private const int WallBlocks = 2;
        private static readonly int[] TowerHeights = { 3, 5, 4 };
        private static readonly int[] TowerColours = { 1, 2, 3 };
        private const int GatehouseColour = 2;
        private const int SettleFrames = 6;

        private SiegeDirector _director;
        private GridRenderer _grid;
        private string _demo;
        private VertexCastleState _castle;
        private string _typeId;

        /// <summary>Build the castle and frame <paramref name="demo"/>.</summary>
        public void Begin(SiegeDirector director, GridRenderer grid, string demo)
        {
            _director = director;
            _grid = grid;
            _demo = demo;
            StartCoroutine(Run());
        }

        private IEnumerator Run()
        {
            yield return null;
            _castle = _director.Placement.VertexState;
            foreach (BlockDefinition definition in _director.Placement.Palette.Definitions)
                if (definition.Id != _castle.KeepTypeId) { _typeId = definition.Id; break; }
            GridData data = _grid.Data;
            int keep = _castle.KeepVertex.VertexIndex;
            if (!BuildCastle(_castle, data, _typeId, out int gatehouse, out int plain)) yield break;
            Debug.Log("[decor-demo] gatehouse point " + gatehouse + " is " + _castle.Classify(new VertexAddress(gatehouse, 0)) +
                ", plain gate " + plain + " is " + _castle.Classify(new VertexAddress(plain, 0)));
            foreach (AccessRun run in _castle.Access.Runs)
                Debug.Log("[decor-demo] run at level " + run.Level + " of " + run.Walkways.Count + " points: reachable " + run.Reachable);

            _director.Placement.SetEditingAllowed(false); // no hover preview under a stray pointer
            for (int i = 0; i < SettleFrames; i++) yield return null;
            DecorSet decor = _director.DecorView.Decor;
            Debug.Log("[decor-demo] decor: " + decor.Pennants.Count + " pennants, " + decor.Banners.Count + " banners, " +
                decor.Torches.Count + " torches, " + decor.Trees.Count + " trees");

            Vector2 outward = (data.Vertices[gatehouse] - data.Vertices[keep]).normalized;
            switch (_demo)
            {
                case "near": Frame(data.Vertices[gatehouse], outward, 3.2f, 25f); break;
                case "gate": Frame(data.Vertices[plain], (data.Vertices[plain] - data.Vertices[keep]).normalized, 3.2f, 30f); break;
                case "far": Frame(data.Vertices[keep], outward, 14f, 50f); break;
                case "courtyard": Frame(data.Vertices[keep], outward, 5.5f, 65f); break;
                case "cutaway":
                    _director.Placement.Cutaway.Set(1);
                    Frame(data.Vertices[keep], outward, 9f, 50f);
                    break;
                case "test":
                    Frame(data.Vertices[keep], outward, 9f, 40f);
                    _director.StartWave();
                    break;
                case "draws":
                    Frame(data.Vertices[keep], outward, 9f, 40f);
                    _director.StartWave();
                    StartCoroutine(MeasureDraws());
                    break;
                case "review":
                    Frame(data.Vertices[plain], (data.Vertices[plain] - data.Vertices[keep]).normalized, 7f, 45f);
                    _director.BreachForDemo(plain, (data.Vertices[plain] - data.Vertices[keep]).normalized);
                    _director.Placement.SetEditingAllowed(false); // Review allows editing again
                    break;
                default: Frame(data.Vertices[keep], outward, 9f, 45f); break;
            }
        }

        // AC-10: the draw calls of the whole frame (shadow, normals and colour passes) with decor switched on and off in turn.
        private IEnumerator MeasureDraws()
        {
            const int Pairs = 40, HoldFrames = 4; // the counter reports an earlier frame, so each state is held
            using ProfilerRecorder recorder = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
            var added = new List<long>();
            long with = 0, without = 0;
            for (int pair = 0; pair < Pairs; pair++)
            {
                _director.DecorView.enabled = true;
                for (int i = 0; i < HoldFrames; i++) yield return null;
                with = recorder.LastValue;
                _director.DecorView.enabled = false;
                for (int i = 0; i < HoldFrames; i++) yield return null;
                without = recorder.LastValue;
                added.Add(with - without);
            }
            _director.DecorView.enabled = true;
            added.Sort();
            Debug.Log("[decor-demo] draw calls in Test: last pair " + with + " with decor, " + without + " without; decor adds " +
                added[added.Count / 2] + " (median of " + Pairs + "), budget " + _director.Look.Decor.decor_max_draw_calls +
                "; recorder valid " + recorder.Valid);
        }

        /// <summary>
        /// Builds the demo castle on <paramref name="castle"/> (see the class summary) and returns the gatehouse point and the plain
        /// gate point. False when the grid has no room. Also used by the story 030 validation.
        /// </summary>
        internal static bool BuildCastle(VertexCastleState castle, GridData data, string typeId, out int gatehouse, out int plain)
        {
            gatehouse = plain = -1;
            QuadTopology topology = castle.Topology;
            int keep = castle.KeepVertex.VertexIndex;

            List<int> outer = null;
            foreach (int reach in OuterReaches)
            {
                List<int> ring = WallWalkDemoStage.RingAround(topology, keep, reach);
                if (!ring.Exists(topology.IsBorderVertex)) { outer = ring; break; }
            }
            if (outer == null) { Debug.LogError("[decor-demo] no room for the outer ring"); return false; }
            var edits = new List<VertexEdit>();
            foreach (int point in WallWalkDemoStage.RingAround(topology, keep, InnerReach)) AddStack(edits, typeId, point, 0, WallBlocks, 0);
            foreach (int point in outer) AddStack(edits, typeId, point, 0, WallBlocks, 0);
            castle.ApplyEdits(edits);

            // The gates: straight stretches of the outer ring (two ring neighbours that are not next to each other), south and north.
            var straight = new List<int>();
            var onRing = new HashSet<int>(outer);
            foreach (int point in outer)
            {
                int[] around = topology.GetVertexNeighbors(point);
                int first = -1, second = -1, count = 0;
                for (int i = 0; i < around.Length; i++)
                    if (onRing.Contains(around[i])) { count++; if (first < 0) first = i; else second = i; }
                bool closedEnds = !topology.IsBorderVertex(point) && first == 0 && second == around.Length - 1;
                if (count == 2 && second - first > 1 && !closedEnds) straight.Add(point);
            }
            straight.Sort((a, b) => data.Vertices[a].y.CompareTo(data.Vertices[b].y));
            if (straight.Count < 2) { Debug.LogError("[decor-demo] no straight wall for the gates"); return false; }
            gatehouse = straight[0];
            plain = straight[straight.Count - 1];

            edits.Clear();
            var used = new List<int> { gatehouse, plain };
            foreach (int gate in used)
                for (int level = 0; level < WallBlocks; level++) edits.Add(VertexEdit.Remove(new VertexAddress(gate, level)));
            castle.ApplyEdits(edits);
            edits.Clear();
            VertexClassifier.TryGetGateWalls(castle, gatehouse, out int wallA, out int wallB);
            int lower = Mathf.Min(wallA, wallB);
            edits.Add(VertexEdit.Place(new VertexAddress(lower, 0), typeId, GatehouseColour));
            AddStack(edits, typeId, wallA, WallBlocks, 1, 0);
            AddStack(edits, typeId, wallB, WallBlocks, 1, 0);

            // Three towers of different heights, each as far as it can be from the gates and from each other.
            foreach (int height in TowerHeights)
            {
                int best = -1;
                float bestGap = -1f;
                foreach (int point in outer)
                {
                    if (!castle.Contains(new VertexAddress(point, 0)) || point == wallA || point == wallB) continue;
                    float gap = float.PositiveInfinity;
                    foreach (int other in used) gap = Mathf.Min(gap, Vector2.Distance(data.Vertices[point], data.Vertices[other]));
                    if (gap > bestGap) { bestGap = gap; best = point; }
                }
                used.Add(best);
                int tower = used.Count - 3;
                AddStack(edits, typeId, best, WallBlocks, height - WallBlocks - 1, 0);
                edits.Add(VertexEdit.Place(new VertexAddress(best, height - 1), typeId, TowerColours[tower]));
            }
            castle.ApplyEdits(edits);
            return true;
        }

        // Blocks on levels first to first + count - 1 of one grid point.
        private static void AddStack(List<VertexEdit> edits, string typeId, int point, int first, int count, int colour)
        {
            for (int level = first; level < first + count; level++)
                edits.Add(VertexEdit.Place(new VertexAddress(point, level), typeId, colour));
        }

        // The camera stands on the `outward` side of the point, looking at it.
        private void Frame(Vector2 point, Vector2 outward, float distance, float pitch)
        {
            var orbit = FindFirstObjectByType<OrbitCamera>();
            if (orbit == null) return;
            var focus = new GameObject("Decor Demo Focus").transform;
            focus.position = _grid.transform.TransformPoint(new Vector3(point.x, 0.3f, point.y));
            Vector3 world = _grid.transform.TransformDirection(new Vector3(outward.x, 0f, outward.y));
            orbit.SetTarget(focus);
            orbit.SetMinimumDistance(2f);
            orbit.SetView(Mathf.Atan2(-world.x, -world.z) * Mathf.Rad2Deg, pitch, distance);
        }
    }
}
