using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using CastleArchitect.Building;
using CastleArchitect.DualGrid;
using CastleArchitect.Grid;
using UnityEditor;
using UnityEngine;

namespace CastleArchitect.Siege.Editor
{
    /// <summary>
    /// Validation for story 030 (automatic decor): the rule checks of AC-1, AC-2, AC-3, AC-5 and AC-6, the wave freeze, siege and
    /// state checks of AC-7 and AC-8, the cutaway of AC-9, and the AC-10 timing of a 100-point painted stroke with and without
    /// decor. Run in batch mode with <c>-executeMethod CastleArchitect.Siege.Editor.DecorValidation.Run</c>; add
    /// <c>-decorBaselineMs &lt;median&gt;</c> (the median ApplyEdits time of commit 66a99bd, measured with
    /// <c>HouseRoofPerformanceValidation</c> in a checkout of it) to log the change against that commit. Writes
    /// <c>production/qa/evidence/story-030-automatic-decor/validation.log</c>.
    /// </summary>
    public static class DecorValidation
    {
        private const int Side = 25;
        private const int Runs = 25;
        private const string LookPath = "Assets/Data/Siege/SiegeLookData.json";
        private const string LogPath = "production/qa/evidence/story-030-automatic-decor/validation.log";
        private const string BaselineArgument = "-decorBaselineMs";
        private const float AllowedChange = 0.10f;
        private const float LocalReach = 5f; // grid units: an edit may change decor this close to it

        private static readonly StringBuilder Log = new StringBuilder();
        private static bool _passed;

        /// <summary>Run every check and write the log.</summary>
        [MenuItem("Castle Architect/Siege/Validate Decor")]
        public static void Run()
        {
            Log.Clear();
            _passed = true;
            Log.AppendLine("Story 030 decor validation, " + DateTime.Now.ToString("yyyy-MM-dd HH:mm"));
            SiegeLookSettings.DecorLook look = SiegeLookSettings.Parse(File.ReadAllText(LookPath)).Decor;
            GridData grid = Grid();
            Rules(grid, look);
            SiegeChecks(grid, look);
            Timing(grid, look);
            Log.AppendLine(_passed ? "RESULT: PASS" : "RESULT: FAIL");
            string output = OutputPath();
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output)));
            File.WriteAllText(output, Log.ToString());
            UnityEngine.Debug.Log(Log.ToString());
        }

        private static string OutputPath()
        {
            string[] args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, "-validationPath");
            return index >= 0 && index + 1 < args.Length ? args[index + 1] : LogPath;
        }

        private static Material Matte => AssetDatabase.LoadAssetAtPath<Material>(SiegePreviewBuild.DecorMaterialPath);
        private static Material Glow => AssetDatabase.LoadAssetAtPath<Material>(SiegePreviewBuild.DecorGlowMaterialPath);

        private static void Check(string rule, bool passed)
        {
            _passed &= passed;
            Log.AppendLine((passed ? "PASS: " : "FAIL: ") + rule);
        }

        private static VertexCastleState Castle(GridData grid, out int gatehouse, out int plain)
        {
            var castle = new VertexCastleState(grid, new QuadTopology(grid), new BuildSettings(), "keep", (Side / 2) * Side + Side / 2);
            gatehouse = plain = -1;
            if (!DecorDemoStage.BuildCastle(castle, grid, "building", out gatehouse, out plain))
                throw new InvalidOperationException("The staged castle does not fit the validation grid.");
            return castle;
        }

        private static string Signature(DecorSet set)
        {
            var text = new StringBuilder();
            foreach (DecorPennant p in set.Pennants) text.Append("P" + p.Vertex + "," + p.Level + "," + p.ColorIndex + ";");
            foreach (DecorBanner b in set.Banners) text.Append("B" + b.Gate + "," + b.ColorIndex + "," + b.Outward + ";");
            foreach (DecorTorch t in set.Torches) text.Append("T" + t.Vertex + "," + t.Level + "," + t.Gate + ";");
            foreach (DecorTree t in set.Trees) text.Append("R" + t.Cell + "," + t.Position.x.ToString("F4", CultureInfo.InvariantCulture) + "," + t.Position.y.ToString("F4", CultureInfo.InvariantCulture) + ";");
            return text.ToString();
        }

        private static HashSet<string> Trees(DecorSet set)
        {
            var keys = new HashSet<string>();
            foreach (DecorTree t in set.Trees) keys.Add(t.Cell + ":" + t.Position.x.ToString("F4", CultureInfo.InvariantCulture) + "," + t.Position.y.ToString("F4", CultureInfo.InvariantCulture));
            return keys;
        }

        // ---- Rules: AC-1, AC-2, AC-3, AC-5, AC-6 ----

        private static void Rules(GridData grid, SiegeLookSettings.DecorLook look)
        {
            VertexCastleState castle = Castle(grid, out int gatehouse, out int plain);
            DecorSet decor = DecorRule.Compute(castle, grid, look);
            Log.AppendLine("Castle: " + decor.Pennants.Count + " pennants, " + decor.Banners.Count + " banners, " + decor.Torches.Count +
                " torches, " + decor.Trees.Count + " trees; gatehouse point " + gatehouse + " is " +
                castle.Classify(new VertexAddress(gatehouse, 0)) + ", plain gate " + plain + " is " + castle.Classify(new VertexAddress(plain, 0)));

            // AC-1: same castle, same decor; an edit far away changes decor only near it.
            Check("AC-1 the same castle gets the same decor twice", Signature(decor) == Signature(DecorRule.Compute(castle, grid, look)));
            int far = 2 * Side + 2;
            string before = Signature(decor);
            HashSet<string> treesBefore = Trees(decor);
            castle.TryPlace(new VertexAddress(far, 0), "building", 0);
            DecorSet after = DecorRule.Compute(castle, grid, look);
            var changed = new HashSet<string>(treesBefore);
            changed.SymmetricExceptWith(Trees(after));
            bool near = true;
            foreach (string key in changed)
            {
                string[] xy = key.Substring(key.IndexOf(':') + 1).Split(',');
                var point = new Vector2(float.Parse(xy[0], CultureInfo.InvariantCulture), float.Parse(xy[1], CultureInfo.InvariantCulture));
                near &= Vector2.Distance(point, grid.Vertices[far]) <= LocalReach;
            }
            Check("AC-1 a block far from the castle changes only trees near it (" + changed.Count + " changed) and no pennant, banner or torch",
                near && Signature(after).Replace(TreesPart(Signature(after)), "") == before.Replace(TreesPart(before), ""));
            castle.Undo();
            Check("AC-1 / AC-6 undo brings back exactly the decor before the edit", Signature(DecorRule.Compute(castle, grid, look)) == before);
            castle.Redo();
            castle.Undo();

            // AC-2: pennants on Tower tops that are tall enough, nowhere else, none on the keep.
            int expected = 0;
            var tops = new Dictionary<int, int>();
            foreach (KeyValuePair<VertexAddress, BlockRecord> block in castle.Blocks)
                if (!tops.TryGetValue(block.Key.VertexIndex, out int top) || block.Key.Level > top) tops[block.Key.VertexIndex] = block.Key.Level;
            foreach (KeyValuePair<int, int> top in tops)
                if (top.Key != castle.KeepVertex.VertexIndex && top.Value + 1 >= look.banner_min_height &&
                    castle.Classify(new VertexAddress(top.Key, top.Value)) == CellShape.Tower) expected++;
            Check("AC-2 a pennant on each tower at least " + look.banner_min_height + " blocks tall (" + decor.Pennants.Count + " of " + expected + ")",
                expected > 0 && decor.Pennants.Count == expected);

            // AC-3 and AC-4: one banner for the gatehouse, none for the plain gate, in the colour of the lower wall point.
            VertexClassifier.TryGetGateWalls(castle, gatehouse, out int wallA, out int wallB);
            castle.TryGetBlock(new VertexAddress(Mathf.Min(wallA, wallB), 0), out BlockRecord lower);
            var gatehouses = new HashSet<int>();
            for (int point = 0; point < castle.Topology.VertexCount; point++)
                if (castle.Classify(new VertexAddress(point, 0)) == CellShape.Gatehouse)
                {
                    gatehouses.Add(point);
                    VertexClassifier.TryGetGatehouse(castle, new VertexAddress(point, 0), out int a, out int b, out int ta, out int tb);
                    Log.AppendLine("Gatehouse at point " + point + ": walls " + a + " and " + b + ", towers " + ta + " and " + tb);
                }
            Check("AC-3 one banner on each point classified Gatehouse (" + gatehouses.Count + "), none on the plain gate",
                gatehouses.Contains(gatehouse) && !gatehouses.Contains(plain) &&
                gatehouses.SetEquals(decor.Banners.ConvertAll(b => b.Gate)) && decor.Banners.Count == gatehouses.Count);
            Check("AC-4 the gatehouse banner takes the colour of its lower-index wall point (" + lower.ColorIndex + ")",
                decor.Banners.Find(b => b.Gate == gatehouse).ColorIndex == lower.ColorIndex);

            // AC-5: gate torches in pairs on one side; walkway torches spaced and only on reachable runs.
            foreach (int gate in new[] { gatehouse, plain })
            {
                var pair = decor.Torches.FindAll(t => t.Gate == gate);
                Check("AC-5 gate " + gate + " has one torch on each wall point, on the same side",
                    pair.Count == 2 && pair[0].Vertex != pair[1].Vertex && pair[0].Outward == pair[1].Outward && pair[0].Outward != Vector2.zero);
            }
            bool sawUnreachable = false;
            foreach (AccessRun run in castle.Access.Runs)
            {
                var onRun = new HashSet<int>(run.Walkways);
                var torches = decor.Torches.FindAll(t => t.Gate < 0 && onRun.Contains(t.Vertex) && t.Level == run.Level);
                if (!run.Reachable)
                {
                    sawUnreachable = true;
                    Check("AC-5 an unreachable run of " + run.Walkways.Count + " points has no torch", torches.Count == 0);
                    continue;
                }
                bool spaced = true;
                foreach (DecorTorch a in torches)
                {
                    var steps = new Dictionary<int, int> { { a.Vertex, 0 } };
                    var queue = new Queue<int>();
                    queue.Enqueue(a.Vertex);
                    while (queue.Count > 0)
                    {
                        int at = queue.Dequeue();
                        foreach (int next in castle.Topology.GetVertexNeighbors(at))
                            if (onRun.Contains(next) && !steps.ContainsKey(next)) { steps[next] = steps[at] + 1; queue.Enqueue(next); }
                    }
                    foreach (DecorTorch b in torches)
                        if (b.Vertex != a.Vertex && steps.TryGetValue(b.Vertex, out int apart) && apart < look.torch_every_points) spaced = false;
                }
                bool clear = true;
                foreach (AccessDoor door in run.Doors) clear &= torches.TrueForAll(t => t.Vertex != door.Walkway) || run.Walkways.Count == 1;
                Check("AC-5 a reachable run of " + run.Walkways.Count + " points has " + torches.Count + " torch(es), at least " +
                    look.torch_every_points + " steps apart, clear of its doors", torches.Count >= 1 && spaced && clear);
            }
            Log.AppendLine((sawUnreachable ? "NOTE: " : "NOTE (no unreachable run staged on this grid): ") + "unreachable-run check " +
                (sawUnreachable ? "ran" : "skipped"));

            TreeChecks(castle, grid, look, decor);
        }

        private static string TreesPart(string signature)
        {
            int at = signature.IndexOf('R');
            return at < 0 ? "" : signature.Substring(at);
        }

        // AC-6 with a flood and a distance field written again here, not taken from the rule.
        private static void TreeChecks(VertexCastleState castle, GridData grid, SiegeLookSettings.DecorLook look, DecorSet decor)
        {
            QuadTopology topology = castle.Topology;
            var distance = new int[topology.VertexCount];
            var blocked = new bool[topology.VertexCount];
            var queue = new Queue<int>();
            for (int i = 0; i < distance.Length; i++) distance[i] = int.MaxValue;
            foreach (KeyValuePair<VertexAddress, BlockRecord> block in castle.Blocks)
            {
                if (distance[block.Key.VertexIndex] != 0) { distance[block.Key.VertexIndex] = 0; queue.Enqueue(block.Key.VertexIndex); }
                if (block.Key.Level == 0) blocked[block.Key.VertexIndex] = true;
            }
            for (int gate = 0; gate < distance.Length; gate++)
                if (VertexClassifier.IsGateway(castle.Classify(new VertexAddress(gate, 0)))) { distance[gate] = 0; blocked[gate] = true; queue.Enqueue(gate); }
            foreach (AccessStair stair in castle.Stairs) if (distance[stair.Point] != 0) { distance[stair.Point] = 0; queue.Enqueue(stair.Point); }
            while (queue.Count > 0)
            {
                int at = queue.Dequeue();
                foreach (int next in topology.GetVertexNeighbors(at))
                    if (distance[next] == int.MaxValue) { distance[next] = distance[at] + 1; queue.Enqueue(next); }
            }
            var reached = new bool[distance.Length];
            for (int i = 0; i < reached.Length; i++)
                if (topology.IsBorderVertex(i) && !blocked[i]) { reached[i] = true; queue.Enqueue(i); }
            while (queue.Count > 0)
            {
                int at = queue.Dequeue();
                foreach (int next in topology.GetVertexNeighbors(at))
                    if (!blocked[next] && !reached[next]) { reached[next] = true; queue.Enqueue(next); }
            }
            bool offGrid = true, clearance = true, rocks = true, heights = true;
            int courtyard = 0, outside = 0;
            foreach (DecorTree tree in decor.Trees)
            {
                int[] corners = topology.GetCorners(tree.Cell);
                bool inCourtyard = !reached[corners[0]];
                if (inCourtyard) courtyard++; else outside++;
                foreach (int corner in corners)
                {
                    offGrid &= Vector2.Distance(tree.Position, grid.Vertices[corner]) > 0.02f;
                    clearance &= distance[corner] >= (inCourtyard ? look.tree_courtyard_clearance : look.tree_clearance);
                }
                rocks &= !grid.IsRock(tree.Cell);
                heights &= Mathf.Approximately(tree.GroundHeight, grid.TerrainHeight(tree.Cell)) &&
                    tree.Height <= look.tree_max_height * grid.TerrainLevelHeight + 1e-4f;
            }
            Check("AC-6 trees stand inside cells, never on a grid point", decor.Trees.Count > 0 && offGrid);
            Check("AC-6 every tree cell has all corners clear of the castle (outside " + look.tree_clearance + ", courtyard " +
                look.tree_courtyard_clearance + ") and no rock", clearance && rocks);
            Check("AC-6 trees stand at their cell's terrain height and no taller than tree_max_height", heights);
            Check("AC-6 trees grow outside (" + outside + ") and in the courtyard (" + courtyard + ")", outside > 0 && courtyard > 0);

            // Place, undo, redo: the tree whose cell gets a block beside it goes, and returns.
            string start = Signature(decor);
            DecorTree first = decor.Trees[0];
            int corner0 = -1;
            foreach (int corner in topology.GetCorners(first.Cell)) if (!castle.Contains(new VertexAddress(corner, 0))) { corner0 = corner; break; }
            castle.TryPlace(new VertexAddress(corner0, 0), "building", 0);
            string placed = Signature(DecorRule.Compute(castle, grid, look));
            Check("AC-6 placing a block beside a tree removes it", placed != start && !Trees(DecorRule.Compute(castle, grid, look)).Contains(
                first.Cell + ":" + first.Position.x.ToString("F4", CultureInfo.InvariantCulture) + "," + first.Position.y.ToString("F4", CultureInfo.InvariantCulture)));
            castle.Undo();
            Check("AC-6 undo brings it back", Signature(DecorRule.Compute(castle, grid, look)) == start);
            castle.Redo();
            Check("AC-6 redo removes it again", Signature(DecorRule.Compute(castle, grid, look)) == placed);
            castle.Undo();
        }

        // ---- Siege: AC-7, AC-8, AC-9 ----

        private static void SiegeChecks(GridData grid, SiegeLookSettings.DecorLook look)
        {
            VertexCastleState castle = Castle(grid, out int gatehouse, out _);
            var phases = new PhaseMachine();
            var cutaway = new CutawayState();
            var root = new GameObject("Decor validation board");
            DecorView view = root.AddComponent<DecorView>();
            view.Bind(castle, grid, root.transform, look, new BuildSettings().BlockHeight, cutaway, phases, Matte, Glow);
            view.RefreshNow();
            Check("AC-7 Build: torches stand (" + view.TorchCount + ") and none is lit", view.TorchCount > 0 && view.LitTorchCount == 0);

            int callsBefore = view.DrawCalls;
            cutaway.Set(0);
            view.RefreshNow();
            Check("AC-9 the cutaway hides decor above the cut (" + callsBefore + " draw calls, " + view.DrawCalls + " with the cut at level 0)",
                view.DrawCalls < callsBefore && view.TreeCount > 0);
            cutaway.SetSuspended(true);
            view.RefreshNow();
            Check("AC-9 the cut is put aside during Test: all decor draws again", view.DrawCalls == callsBefore);
            cutaway.SetSuspended(false);
            cutaway.Toggle(0);
            view.RefreshNow();
            Check("AC-9 decor has no colliders", root.GetComponentsInChildren<Collider>().Length == 0);

            phases.TryTransition(GamePhase.Test);
            castle.BeginSiege();
            view.RefreshNow();
            int torches = view.TorchCount, pennants = view.PennantCount, banners = view.BannerCount;
            Check("AC-7 Test: every torch is lit (" + view.LitTorchCount + " of " + torches + ")", torches > 0 && view.LitTorchCount == torches);
            DecorSet frozen = view.Decor;
            castle.TryPlace(new VertexAddress(2 * Side + 2, 0), "building", 0);
            for (int level = 0; level < 3; level++) castle.TryPlace(new VertexAddress(2 * Side + 20, level), "building", 0);
            view.RefreshNow();
            Check("AC-8 decor freezes in Test: a new tower grows no pennant and the set is the same",
                ReferenceEquals(frozen, view.Decor) && view.PennantCount == pennants && view.TreeCount == frozen.Trees.Count);

            DecorPennant pennant = frozen.Pennants[0];
            castle.TryDemolish(new VertexAddress(pennant.Vertex, pennant.Level));
            view.RefreshNow();
            Check("AC-8 a pennant falls with its tower's top block", view.PennantCount == pennants - 1);

            VertexClassifier.TryGetGateWalls(castle, gatehouse, out int wallA, out _);
            int litBefore = view.LitTorchCount;
            for (int level = 3; level >= 0; level--) castle.TryDemolish(new VertexAddress(wallA, level));
            view.RefreshNow();
            int standing = frozen.Banners.FindAll(b => castle.Classify(new VertexAddress(b.Gate, 0)) == CellShape.Gatehouse).Count;
            Check("AC-8 the gatehouse banner falls when its frame is breached (" + banners + " to " + view.BannerCount + ")",
                castle.Classify(new VertexAddress(gatehouse, 0)) != CellShape.Gatehouse && standing < banners && view.BannerCount == standing);
            Check("AC-8 torches go out at the breached gate and fall with their block (lit " + litBefore + " to " + view.LitTorchCount + ")",
                view.LitTorchCount <= litBefore - 2);

            phases.TryTransition(GamePhase.Review);
            view.RefreshNow();
            Check("AC-7 Review: torches stand unlit", view.TorchCount > 0 && view.LitTorchCount == 0);
            castle.EndSiege();
            phases.TryTransition(GamePhase.Build);
            view.RefreshNow();
            Check("AC-8 Build returns: decor is computed again from the castle and nothing is lit",
                !ReferenceEquals(frozen, view.Decor) && view.PennantCount == DecorRule.Compute(castle, grid, look).Pennants.Count &&
                view.LitTorchCount == 0);
            view.Unbind();
            UnityEngine.Object.DestroyImmediate(root);
        }

        // ---- Timing: AC-10 ----

        private static void Timing(GridData grid, SiegeLookSettings.DecorLook look)
        {
            BlockPalette palette = AssetDatabase.LoadAssetAtPath<BlockPalette>("Assets/Scripts/Building/PreviewBlockPalette.asset");
            if (palette == null) throw new InvalidOperationException("Preview block palette is missing.");
            var control = new List<double>();
            var decorated = new List<double>();
            for (int repeat = 0; repeat < Runs + 1; repeat++)
                foreach (bool withDecor in new[] { false, true })
                {
                    var state = new VertexCastleState(grid, new QuadTopology(grid), new BuildSettings(), "keep", 0);
                    var parent = new GameObject("Decor performance board");
                    var view = new GameObject("Decor performance view").AddComponent<DualCastleView>();
                    view.Bind(grid, state, palette, new BuildSettings().BlockHeight, parent.transform);
                    DecorView decor = null;
                    if (withDecor)
                    {
                        decor = parent.AddComponent<DecorView>();
                        decor.Bind(state, grid, parent.transform, look, new BuildSettings().BlockHeight, view.Cutaway, new PhaseMachine(), Matte, Glow);
                    }
                    var edits = new List<VertexEdit>(100);
                    for (int y = 7; y < 17; y++)
                        for (int x = 7; x < 17; x++) edits.Add(VertexEdit.Place(new VertexAddress(y * Side + x, 0), "building", 0));
                    var watch = Stopwatch.StartNew();
                    state.ApplyEdits(edits);
                    if (decor != null) decor.RefreshNow(); // solve and redraw include the decor
                    watch.Stop();
                    if (repeat > 0) (withDecor ? decorated : control).Add(watch.Elapsed.TotalMilliseconds);
                    if (decor != null) decor.Unbind();
                    bool logging = UnityEngine.Debug.unityLogger.logEnabled;
                    UnityEngine.Debug.unityLogger.logEnabled = false;
                    typeof(DualCastleView).GetMethod("OnDestroy", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(view, null);
                    UnityEngine.Debug.unityLogger.logEnabled = logging;
                    UnityEngine.Object.DestroyImmediate(parent);
                }
            control.Sort();
            decorated.Sort();
            double without = control[control.Count / 2], with = decorated[decorated.Count / 2];
            Log.AppendLine($"AC-10 same warped {Side}x{Side} grid and 100-point filled stroke (ApplyEdits plus decor refresh), median of {Runs} strokes");
            Log.AppendLine($"Without decor: {without:F3} ms. With decor: {with:F3} ms. Change against the same revision: {(with / without - 1) * 100:F1}%");
            double baseline = BaselineMs();
            if (baseline > 0)
                Check($"AC-10 with decor {with:F3} ms against commit 66a99bd {baseline:F3} ms: {(with / baseline - 1) * 100:F1}% (limit +{AllowedChange * 100:F0}%)",
                    with <= baseline * (1 + AllowedChange));
            else
                Check("AC-10 compared with commit 66a99bd: no " + BaselineArgument + " given, so the comparison with commit 66a99bd is not made. Measure it with HouseRoofPerformanceValidation in a checkout of 66a99bd.", false);
            Log.AppendLine("Draw calls are measured in the player, over every pass: --decor-demo draws.");
        }

        private static double BaselineMs()
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == BaselineArgument && double.TryParse(args[i + 1], NumberStyles.Float,
                        CultureInfo.InvariantCulture, out double value)) return value;
            return 0d;
        }

        private static GridData Grid()
        {
            var vertices = new Vector2[Side * Side];
            for (int y = 0; y < Side; y++)
                for (int x = 0; x < Side; x++)
                    vertices[y * Side + x] = new Vector2(x + 0.2f * Mathf.Sin(x * 1.7f + y * 2.3f), y + 0.2f * Mathf.Sin(x * 2.9f - y * 1.3f));
            var quads = new int[(Side - 1) * (Side - 1)][];
            for (int y = 0; y < Side - 1; y++)
                for (int x = 0; x < Side - 1; x++)
                {
                    int at = y * Side + x;
                    quads[y * (Side - 1) + x] = new[] { at, at + 1, at + Side + 1, at + Side };
                }
            ConstructorInfo ctor = typeof(GridData).GetConstructor(BindingFlags.Instance | BindingFlags.NonPublic, null,
                new[] { typeof(Vector2[]), typeof(int[][]) }, null);
            return (GridData)ctor.Invoke(new object[] { vertices, quads });
        }
    }
}
