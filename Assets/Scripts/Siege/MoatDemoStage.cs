using System.Collections;
using System.Collections.Generic;
using CastleArchitect.Building;
using CastleArchitect.DualGrid;
using CastleArchitect.Grid;
using CastleArchitect.View;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace CastleArchitect.Siege
{
    /// <summary>
    /// Screenshot aid for story 029 (AC-12), started by <see cref="SiegeDirector"/> for
    /// <c>--moat-demo build|test|review|terrace|near|blocked|tool|wave|perf</c>. Builds a walled ring with a gatehouse and a moat round it
    /// through the normal edit path. <c>build</c> shows it with the drawbridge down, <c>test</c> starts the wave against a plain gate and stops time when
    /// enemies strike the raised bridge, <c>review</c> breaks the bridge and ends the wave, <c>terrace</c> (with <c>--terrain</c>) digs
    /// on raised ground, <c>blocked</c> closes the gate so water leaves no way in, <c>tool</c> digs with simulated key and mouse
    /// input, <c>wave</c> plays a whole wave against a plain gate and logs whether any walker ever stood over open water, and
    /// <c>perf</c> times a stroke of 100 dug points against one of 100 painted blocks on the empty board (AC-11).
    /// </summary>
    public sealed class MoatDemoStage : MonoBehaviour
    {
        private static readonly int[] Reaches = { 4, 3, 5 };
        private const int WallBlocks = 2, TowerBlocks = 3;
        private const int SettleFrames = 6;
        private const int StrikersShown = 2;
        private const float WaveTimeLimit = 240f, WaveSpeed = 4f; // game seconds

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
            Application.runInBackground = true; // a capture must not wait for its window to get the focus
            StartCoroutine(Run());
        }

        private IEnumerator Run()
        {
            yield return null;
            _castle = _director.Placement.VertexState;
            foreach (BlockDefinition definition in _director.Placement.Palette.Definitions)
                if (definition.Id != _castle.KeepTypeId) { _typeId = definition.Id; break; }
            if (_demo == "terrace") { yield return Terrace(); yield break; }
            if (_demo == "perf") { yield return Perf(); yield break; }
            // Without gatehouse towers the first wave lives long enough to reach the bridge.
            if (!BuildCastle(_castle, _typeId, _demo != "wave" && _demo != "test", out Drawbridge bridge))
            {
                Debug.LogError("[moat-demo] no room for the castle");
                yield break;
            }
            Debug.Log("[moat-demo] " + _castle.Water.Count + " water points; bridge over " + bridge.Water + " from " +
                _castle.Classify(new VertexAddress(bridge.Gate, 0)) + " " + bridge.Gate + " to " + bridge.FarBank);
            IReadOnlyList<Vector2> points = _grid.Data.Vertices;
            Vector2 keep = points[_castle.KeepVertex.VertexIndex], gate = points[bridge.Gate];
            Vector2 outward = (points[bridge.FarBank] - gate).normalized;
            if (_demo != "tool") _director.Placement.SetEditingAllowed(false); // no hover preview under a stray pointer
            for (int i = 0; i < SettleFrames; i++) yield return null;
            switch (_demo)
            {
                case "test":
                    Frame(gate, Turned(outward, -35f), 3.6f, 30f);
                    _director.StartWave();
                    yield return UntilStruck(bridge.Water);
                    break;
                case "review":
                    Frame(gate, Turned(outward, -10f), 3.2f, 42f);
                    _director.BreachForDemo(bridge.Water, outward);
                    _director.Placement.SetEditingAllowed(false); // Review allows editing again
                    break;
                case "blocked":
                    _castle.TryPlace(new VertexAddress(bridge.Gate, 0), _typeId);
                    Frame(keep, outward, 10f, 50f);
                    bool started = _director.StartWave();
                    Debug.Log("[moat-demo] gate walled up: " + _castle.Drawbridges.Count + " bridges, cut off " + _director.CutOffByWater +
                        ", the wave started " + started);
                    break;
                case "tool": yield return UseTool(outward); break;
                case "wave": yield return PlayWave(bridge); break;
                case "near": Frame(gate, Turned(outward, 35f), 3f, 25f); break;
                default: Frame(keep, Turned(outward, -10f), 7.5f, 45f); break;
            }
        }

        // Time runs until enough walkers strike the raised bridge, then stops for the picture.
        private IEnumerator UntilStruck(int water)
        {
            float until = Time.time + WaveTimeLimit;
            while (Time.time < until)
            {
                int strikers = 0;
                foreach (Walker walker in _director.Spawner.Alive) if (walker.AttackedVertex == water) strikers++;
                if (strikers >= StrikersShown || _director.Phases.Current != GamePhase.Test) break;
                yield return null;
            }
            Time.timeScale = 0f;
            Debug.Log("[moat-demo] " + _director.Phases.Current + " at " + Time.time.ToString("F0") + " s; bridge standing " + _castle.IsDrawbridge(new VertexAddress(water, 0)) + ", raised " +
                _castle.DrawbridgesRaised + ", health " + _director.Health.HealthOf(new VertexAddress(water, 0)));
        }

        // AC-5, AC-6: every frame of a real wave, where each walker stands against the water, and what the bridge does.
        private IEnumerator PlayWave(Drawbridge bridge)
        {
            Frame(_grid.Data.Vertices[bridge.Gate], (_grid.Data.Vertices[bridge.FarBank] - _grid.Data.Vertices[bridge.Gate]).normalized, 8f, 45f);
            var deck = new VertexAddress(bridge.Water, 0);
            bool wasDown = _castle.IsDrawbridge(deck) && !_castle.DrawbridgesRaised;
            bool started = _director.StartWave(), raised = _castle.IsDrawbridge(deck) && _castle.DrawbridgesRaised;
            int samples = 0, inWater = 0, onDeck = 0, onRaised = 0, brokenAt = -1, gateAt = -1;
            bool stayedDown = true;
            Time.timeScale = WaveSpeed;
            float until = Time.time + WaveTimeLimit;
            while (_director.Phases.Current == GamePhase.Test && Time.time < until)
            {
                bool standing = _castle.IsDrawbridge(deck);
                if (!standing && brokenAt < 0) brokenAt = samples;
                if (brokenAt >= 0 && standing) stayedDown = false;
                if (gateAt < 0 && !VertexClassifier.IsGateway(_castle.Classify(new VertexAddress(bridge.Gate, 0)))) gateAt = samples;
                foreach (Walker walker in _director.Spawner.Alive)
                {
                    Vector3 at = walker.transform.localPosition;
                    int point = MoatView.RegionAt(_grid.Data, new Vector2(at.x, at.z));
                    samples++;
                    if (!_castle.IsWater(point)) continue;
                    if (_castle.IsOpenWater(point)) inWater++;
                    else if (standing) onRaised++;
                    else onDeck++;
                }
                yield return null;
            }
            Time.timeScale = 1f;
            bool downInReview = !_castle.IsDrawbridge(deck) && _castle.TryGetDrawbridge(bridge.Water, out _);
            GamePhase ended = _director.Phases.Current;
            // Review: fill the moat in and undo it. The rubble beside it follows the ground, and the bridge is still broken.
            yield return null; // the marks the last strike replaced are gone by then
            List<float> laid = Rubble();
            _castle.ApplyWater(new List<int>(_castle.Water), false);
            yield return null;
            List<float> filled = Rubble();
            _castle.Undo();
            yield return null;
            List<float> back = Rubble();
            int raisedUp = 0;
            bool same = laid.Count == filled.Count && laid.Count == back.Count;
            for (int i = 0; same && i < laid.Count; i++)
            {
                if (filled[i] > laid[i] + 0.01f) raisedUp++;
                same &= Mathf.Approximately(laid[i], back[i]);
            }
            bool stillBroken = !_castle.IsDrawbridge(deck) && _castle.TryGetDrawbridge(bridge.Water, out _);
            _director.AcknowledgeLoss();
            _director.Continue();
            void Line(string rule, bool passed) => Debug.Log("[moat-demo] " + (passed ? "PASS: " : "FAIL: ") + rule);
            Line("AC-5 the bridge is down in Build and raised when the wave starts", wasDown && started && raised);
            Line("AC-5 the walkers broke the bridge, then the gate (samples " + brokenAt + ", " + gateAt + ")", brokenAt >= 0 && gateAt > brokenAt);
            Line("AC-5 the bridge stayed down after its gate fell and through " + ended, stayedDown && downInReview);
            Line("AC-5 filling the moat in during " + ended + " and undoing it leaves the bridge broken", stillBroken);
            Line("AC-10 rubble in the moat (" + raisedUp + " of " + laid.Count + " pieces) comes up when it is filled in, and sinks again on undo",
                same && raisedUp > 0);
            Line("AC-5 Build returns (" + _director.Phases.Current + "): the bridge follows the castle again, gate standing " +
                VertexClassifier.IsGateway(_castle.Classify(new VertexAddress(bridge.Gate, 0))),
                _director.Phases.Current == GamePhase.Build && !_castle.DrawbridgesRaised &&
                _castle.IsDrawbridge(deck) == MoatRule.Compute(_castle).Exists(each => each.Water == bridge.Water));
            Line("AC-6 no walker stood over open water (" + inWater + " of " + samples + " samples) or on the raised bridge (" + onRaised +
                "); they crossed the fallen one (" + onDeck + ")", samples > 0 && inWater == 0 && onRaised == 0 && onDeck > 0);
        }

        // Heights of the rubble beside every damage mark, lowest first.
        private List<float> Rubble()
        {
            var heights = new List<float>();
            foreach (MeshRenderer part in _grid.transform.Find("Damage Marks").GetComponentsInChildren<MeshRenderer>())
                if (part.name == "Rubble apron" || part.name == "Kiln Core chunk") heights.Add(part.transform.position.y);
            heights.Sort();
            return heights;
        }

        // The Moat tool's brush, Line, Box and Mirror, each driven by key and mouse on the open ground before the castle and compared
        // with the points the tool should give. Each stroke is undone in one step.
        private IEnumerator CheckTools()
        {
            var tools = new VertexBuildTools(_grid.Data, _castle, new BuildToolSettings());
            int left = BareNear(0.38f, 0.13f), right = BareNear(0.66f, 0.13f), low = BareNear(0.60f, 0.04f);
            Vector2 a = Screen(_grid.Data.Vertices[left]), b = Screen(_grid.Data.Vertices[right]), c = Screen(_grid.Data.Vertices[low]);
            var start = new HashSet<int>(_castle.Water);
            HashSet<int> Expected(List<int> points)
            {
                points.RemoveAll(point => !start.Contains(point) && !_castle.CanDig(point, out _));
                points.AddRange(start);
                return new HashSet<int>(points);
            }
            void Line(string rule, bool passed) => Debug.Log("[moat-demo] " + (passed ? "PASS: " : "FAIL: ") + rule);

            yield return Drag(a, b, MouseButton.Right);
            int brushed = _castle.Water.Count - start.Count;
            yield return Drag(a, b, MouseButton.Left);
            bool empty = start.SetEquals(_castle.Water);
            _castle.Undo();
            int back = _castle.Water.Count - start.Count;
            _castle.Undo();
            Line("AC-1 input: a right drag digs " + brushed + " points, a left drag over them fills all of them in, and one undo brings back " + back,
                brushed > 3 && empty && back == brushed && start.SetEquals(_castle.Water));

            HashSet<int> wanted = Expected(tools.Line(left, right));
            yield return Press(Key.L);
            yield return Drag(a, b, MouseButton.Right);
            bool dug = wanted.SetEquals(_castle.Water);
            yield return Drag(a, b, MouseButton.Left);
            bool filled = start.SetEquals(_castle.Water);
            _castle.Undo();
            _castle.Undo();
            Line("AC-1 input: Line digs exactly its " + (wanted.Count - start.Count) + " points and the left button fills them in; two undos",
                dug && filled && wanted.Count > start.Count + 3 && start.SetEquals(_castle.Water));

            yield return Press(Key.M);
            wanted = Expected(tools.WithMirror(tools.Line(left, right), MirrorAxis.LeftRight));
            int plain = Expected(tools.Line(left, right)).Count;
            yield return Drag(a, b, MouseButton.Right);
            dug = wanted.SetEquals(_castle.Water);
            _castle.Undo();
            Line("AC-1 input: Mirror adds the other side: " + (wanted.Count - start.Count) + " points instead of " + (plain - start.Count) + "; one undo",
                dug && wanted.Count > plain && start.SetEquals(_castle.Water));
            yield return Press(Key.M);
            yield return Press(Key.M);

            yield return Press(Key.B);
            Vector2[] corners = VertexBuildTools.AlignedCorners(tools.Position(left), tools.Position(low));
            wanted = Expected(tools.Box(corners, false));
            yield return Drag(a, c, MouseButton.Right);
            dug = wanted.SetEquals(_castle.Water);
            _castle.Undo();
            HashSet<int> full = Expected(tools.Box(corners, true));
            InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState(Key.LeftAlt));
            yield return Drag(a, c, MouseButton.Right);
            InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState());
            bool dugFull = full.SetEquals(_castle.Water);
            _castle.Undo();
            Line("AC-1 input: Box digs its outline (" + (wanted.Count - start.Count) + " points) and with Alt all of it (" + (full.Count - start.Count) +
                "); one undo each", dug && dugFull && wanted.Count > start.Count + 3 && full.Count >= wanted.Count && start.SetEquals(_castle.Water));
            yield return Press(Key.B);
        }

        // The diggable point drawn nearest to a place on the screen, given as fractions of its width and height.
        private int BareNear(float x, float y)
        {
            var place = new Vector2(x * UnityEngine.Screen.width, y * UnityEngine.Screen.height);
            int best = -1;
            for (int point = 0; point < _castle.Topology.VertexCount; point++)
                if (_castle.CanDig(point, out _) && (best < 0 || Vector2.Distance(Screen(_grid.Data.Vertices[point]), place) <
                    Vector2.Distance(Screen(_grid.Data.Vertices[best]), place))) best = point;
            return best;
        }

        // AC-1 through the real input path: 3, then a right drag over bare ground, then the pointer rests on a wall.
        private IEnumerator UseTool(Vector2 outward)
        {
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            IReadOnlyList<Vector2> points = _grid.Data.Vertices;
            int keep = _castle.KeepVertex.VertexIndex;
            Frame(points[keep], outward, 10f, 60f);
            for (int i = 0; i < SettleFrames; i++) yield return null;
            int before = _castle.Water.Count;
            // A run of bare points along one line: the courtyard beside the keep.
            List<int> run = null;
            foreach (int first in _castle.Topology.GetVertexNeighbors(keep))
                if (run == null && _castle.CanDig(first, out _))
                    foreach (int second in _castle.Topology.GetVertexNeighbors(first))
                        if (second != keep && _castle.CanDig(second, out _)) { run = new List<int> { first, second }; break; }
            yield return Press(Key.Digit3);
            bool selected = _director.Placement.MoatSelected;
            Vector2 from = Screen(points[run[0]]), to = Screen(points[run[1]]);
            yield return Drag(from, to, MouseButton.Right);
            int dug = _castle.Water.Count - before;
            _castle.Undo();
            int undone = _castle.Water.Count - before;
            _castle.Redo();
            yield return Drag(from, from, MouseButton.Left);
            int filled = _castle.Water.Count - before;
            _castle.Undo();
            Debug.Log("[moat-demo] " + (selected && dug >= 2 && undone == 0 && filled == dug - 1 ? "PASS" : "FAIL") +
                ": AC-1 key 3 selects the Moat tool (" + selected + "); a right drag digs " + dug + " points, one undo leaves " + undone +
                ", a left click leaves " + filled);
            yield return CheckTools();
            int block = -1;
            foreach (KeyValuePair<VertexAddress, BlockRecord> each in _castle.Blocks)
                if (each.Value.TypeId != _castle.KeepTypeId && each.Key.Level == WallBlocks - 1 &&
                    (block < 0 || points[each.Key.VertexIndex].x < points[block].x)) block = each.Key.VertexIndex;
            Vector2 wall = Screen(points[block], WallBlocks * _director.Placement.BlockHeight);
            while (true)
            {
                Send(wall, null); // the real pointer may move: keep the picture's one where it is
                yield return null;
            }
        }

        // AC-11: the same 100 points, dug and painted in turn, with everything that follows the castle in the scene. A live stroke
        // changes one point at a time, as a drag does; a batch is one line or box. Each is undone before the next.
        private IEnumerator Perf()
        {
            const int Points = 100, Runs = 15;
            var points = new List<int>();
            for (int point = 0; point < _castle.Topology.VertexCount && points.Count < Points; point++)
                if (_castle.CanDig(point, out _)) points.Add(point);
            foreach (bool live in new[] { true, false })
            {
                var dig = new List<double>();
                var paint = new List<double>();
                int changed = 0;
                for (int run = 0; run <= Runs; run++)
                    foreach (bool water in new[] { true, false })
                    {
                        yield return null;
                        var watch = System.Diagnostics.Stopwatch.StartNew();
                        _castle.BeginStroke();
                        if (!live && water) _castle.ApplyWater(points, true);
                        else if (!live)
                        {
                            var edits = new List<VertexEdit>();
                            foreach (int point in points) edits.Add(VertexEdit.Place(new VertexAddress(point, 0), _typeId, 0));
                            _castle.ApplyEdits(edits);
                        }
                        else
                            foreach (int point in points)
                                if (water) _castle.ApplyWater(new[] { point }, true);
                                else _castle.TryPlace(new VertexAddress(point, 0), _typeId);
                        _castle.EndStroke();
                        watch.Stop();
                        if (water) changed = _castle.Water.Count;
                        if (run > 0) (water ? dig : paint).Add(watch.Elapsed.TotalMilliseconds); // the first pair warms up
                        yield return null;
                        _castle.Undo();
                    }
                dig.Sort();
                paint.Sort();
                double dug = dig[Runs / 2], painted = paint[Runs / 2];
                Debug.Log("[moat-demo] " + (changed == Points && dug <= painted ? "PASS" : "FAIL") + ": AC-11 " + (live ? "live stroke, point by point" :
                    "one batch (line or box)") + ": " + changed + " points dug in " + dug.ToString("F2") + " ms, " + Points + " blocks painted in " +
                    painted.ToString("F2") + " ms (median of " + Runs + ", same scene and machine)");
            }
        }

        private Vector2 Screen(Vector2 point, float height = 0f) =>
            UnityEngine.Camera.main.WorldToScreenPoint(_grid.transform.TransformPoint(new Vector3(point.x, height, point.y)));

        private static void Send(Vector2 position, MouseButton? button)
        {
            var state = new MouseState { position = position };
            InputSystem.QueueStateEvent(Mouse.current, button.HasValue ? state.WithButton(button.Value) : state);
        }

        private static IEnumerator Press(Key key)
        {
            InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState(key));
            yield return null;
            InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState());
            yield return null;
        }

        private static IEnumerator Drag(Vector2 from, Vector2 to, MouseButton button)
        {
            const int Steps = 8;
            Send(from, null);
            yield return null;
            for (int i = 0; i <= Steps; i++)
            {
                Send(Vector2.Lerp(from, to, i / (float)Steps), button);
                yield return null;
            }
            Send(to, null);
            yield return null;
            yield return null;
        }

        // A tower with a moat round it on the widest raised ground the map has, dug where the rule allows it.
        private IEnumerator Terrace()
        {
            QuadTopology topology = _castle.Topology;
            int best = -1;
            List<int> bestWater = null;
            for (int centre = 0; centre < topology.VertexCount; centre++)
            {
                if (!_castle.CanDig(centre, out _) || _castle.GroundLevel(centre) < 1) continue;
                var near = new HashSet<int> { centre };
                var water = new List<int>();
                foreach (int quad in topology.GetVertexQuads(centre))
                    foreach (int corner in topology.GetCorners(quad))
                        if (near.Add(corner) && _castle.CanDig(corner, out _) && _castle.GroundLevel(corner) == _castle.GroundLevel(centre))
                            water.Add(corner);
                if (bestWater != null && water.Count <= bestWater.Count) continue;
                best = centre;
                bestWater = water;
            }
            if (best < 0) { Debug.LogError("[moat-demo] no raised ground: run with --terrain"); yield break; }
            int dug = _castle.ApplyWater(bestWater, true);
            _castle.ApplyEdits(new[]
                { VertexEdit.Place(new VertexAddress(best, 0), _typeId, 0), VertexEdit.Place(new VertexAddress(best, 1), _typeId, 0) });
            Debug.Log("[moat-demo] terrace at level " + _castle.GroundLevel(best) + ": " + dug + " points dug round point " + best);
            _director.Placement.SetEditingAllowed(false);
            Vector2 point = _grid.Data.Vertices[best];
            Frame(point, (point - _grid.Data.Vertices[_castle.KeepVertex.VertexIndex]).normalized, 4.5f, 35f,
                _castle.GroundLevel(best) * _grid.Data.TerrainLevelHeight);
        }

        /// <summary>
        /// Builds the demo castle on <paramref name="castle"/>: a two-block ring of walls round the keep with one gate, its two wall
        /// points raised to towers when <paramref name="gatehouse"/>, and one ring of water outside it. False when the board has no
        /// room. Also used by the story 029 validation.
        /// </summary>
        internal static bool BuildCastle(VertexCastleState castle, string typeId, bool gatehouse, out Drawbridge bridge)
        {
            bridge = default;
            QuadTopology topology = castle.Topology;
            foreach (int reach in Reaches)
            {
                List<int> ring = WallWalkDemoStage.RingAround(topology, castle.KeepVertex.VertexIndex, reach);
                List<int> moat = OutsideOf(castle, ring);
                if (moat == null) continue;
                var walls = new List<VertexEdit>();
                foreach (int point in ring)
                    for (int level = 0; level < WallBlocks; level++) walls.Add(VertexEdit.Place(new VertexAddress(point, level), typeId, 0));
                castle.ApplyEdits(walls);
                castle.ApplyWater(moat, true);
                foreach (int gate in ring)
                {
                    var opening = new List<VertexEdit>();
                    for (int level = WallBlocks - 1; level >= 0; level--) opening.Add(VertexEdit.Remove(new VertexAddress(gate, level)));
                    castle.ApplyEdits(opening);
                    if (VertexClassifier.TryGetGateWalls(castle, gate, out int wallA, out int wallB))
                    {
                        var towers = new List<VertexEdit>();
                        for (int level = WallBlocks; gatehouse && level < TowerBlocks; level++)
                            foreach (int wall in new[] { wallA, wallB }) towers.Add(VertexEdit.Place(new VertexAddress(wall, level), typeId, 0));
                        castle.ApplyEdits(towers);
                        foreach (Drawbridge each in castle.Drawbridges) bridge = each;
                        if (castle.Drawbridges.Count == 1 && bridge.Gate == gate && castle.Classify(new VertexAddress(gate, 0)) ==
                            (gatehouse ? CellShape.Gatehouse : CellShape.Gate)) return true;
                        if (towers.Count > 0) castle.Undo();
                    }
                    castle.Undo();
                }
                castle.Undo();
                castle.Undo();
            }
            return false;
        }

        // Every point outside the ring that shares a cell with it, or null when one of them cannot hold water.
        private static List<int> OutsideOf(VertexCastleState castle, List<int> ring)
        {
            QuadTopology topology = castle.Topology;
            var inside = new HashSet<int>(ring);
            var frontier = new Queue<int>();
            inside.Add(castle.KeepVertex.VertexIndex);
            frontier.Enqueue(castle.KeepVertex.VertexIndex);
            while (frontier.Count > 0)
                foreach (int next in topology.GetVertexNeighbors(frontier.Dequeue()))
                    if (inside.Add(next)) frontier.Enqueue(next);
            var outside = new SortedSet<int>();
            foreach (int point in ring)
                foreach (int quad in topology.GetVertexQuads(point))
                    foreach (int corner in topology.GetCorners(quad))
                        if (!inside.Contains(corner)) outside.Add(corner);
            foreach (int point in outside)
                if (!castle.CanDig(point, out _) && !castle.Contains(new VertexAddress(point, 0))) return null;
            return new List<int>(outside);
        }

        private static Vector2 Turned(Vector2 direction, float degrees) => Quaternion.Euler(0f, 0f, degrees) * direction;

        // The camera stands on the `outward` side of the point, looking at it.
        private void Frame(Vector2 point, Vector2 outward, float distance, float pitch, float height = 0f)
        {
            var orbit = FindFirstObjectByType<OrbitCamera>();
            var focus = new GameObject("Moat Demo Focus").transform;
            focus.position = _grid.transform.TransformPoint(new Vector3(point.x, height + 0.2f, point.y));
            Vector3 world = _grid.transform.TransformDirection(new Vector3(outward.x, 0f, outward.y));
            orbit.SetTarget(focus);
            orbit.SetMinimumDistance(2f);
            orbit.SetView(Mathf.Atan2(-world.x, -world.z) * Mathf.Rad2Deg, pitch, distance);
        }
    }
}
