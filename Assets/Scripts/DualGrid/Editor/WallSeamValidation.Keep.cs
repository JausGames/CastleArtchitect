using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using CastleArchitect.Building;
using CastleArchitect.Grid;
using UnityEditor;
using UnityEngine;

namespace CastleArchitect.DualGrid.Editor
{
    /// <summary>
    /// Story 049 checks (<c>production/epics/castle-architect/story-049-bevelled-keep.md</c>): the authored keep at 1 to 4 storeys on square,
    /// warped and generated boards, alone and beside walls, houses, a gate, a terrain step and the board edge, at points with 3, 4 and 5
    /// neighbours. AC-1 coverage (no cell quarter of the keep's column draws anything), AC-3 seams (the keep's mesh is closed, no gap between
    /// the keep and a wall or house beside it), AC-5 blocks on top, AC-8 the door, AC-9 the triangle budget and AC-10 live updates. Each check
    /// is proven once against a planted fault. Run alone with <c>-executeMethod CastleArchitect.DualGrid.Editor.WallSeamValidation.RunKeepOnly</c>
    /// and an optional <c>-validationPath</c>; <see cref="Run"/> runs it too.
    /// </summary>
    public static partial class WallSeamValidation
    {
        private const string KeepFolder = "production/qa/evidence/story-049-bevelled-keep";
        private static readonly int[] KeepStoreys = { 1, 2, 3, 4 };
        private const float KeepProbeTolerance = 1e-3f;

        /// <summary>Run the story 049 keep checks alone and write their log (a .txt: *.log is not kept by git).</summary>
        [MenuItem("Castle Architect/Dual Grid/Validate Keep")]
        public static void RunKeepOnly()
        {
            Log.Clear();
            _failures = 0;
            string output = OptionalArgument("-validationPath") ?? KeepFolder + "/keep-validation.txt";
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output)));
            File.WriteAllText(output, "RESULT FAIL: the run stopped before its end");
            Log.AppendLine("Story 049 bevelled keep: WallSeamValidation.RunKeepOnly() " + DateTime.Now.ToString("yyyy-MM-dd HH:mm"));
            var set = AssetDatabase.LoadAssetAtPath<DualWallModuleSet>(SetPath);
            set.InvalidateCache();
            if (set.Keep != null) set.Keep.InvalidateCache();
            Check("the wall module set is complete, authored walls are on and the keep pieces are usable", true, set.IsUsable && set.Keep != null);
            bool logging = Debug.unityLogger.logEnabled;
            try { CheckKeep(set); }
            finally
            {
                Debug.unityLogger.logEnabled = logging;
                EditorUtility.UnloadUnusedAssetsImmediate();
            }
            Log.AppendLine(_failures == 0 ? "RESULT PASS" : "RESULT FAIL: " + _failures + " check(s)");
            File.WriteAllText(output, Log.ToString());
            Debug.Log(Log.ToString());
            if (_failures > 0) throw new InvalidOperationException("Keep validation failed, see " + output);
        }

        private static void CheckKeep(DualWallModuleSet set)
        {
            Log.AppendLine("Story 049 keep:");
            CheckKeepBoards(set);
            CheckKeepOnTop(set);
            CheckKeepBudget(set);
            CheckKeepLive(set);
            CheckKeepPlantedPieces(set);
            LogKeepQuads();
        }

        // AC-11: the quads round the keep's point in every sample of the reference dumps (DumpDetailReferences), so a comparison with the dumps of
        // story 048's commit can tell the cells beside the keep, which the authored keep changes, from all the others.
        private static void LogKeepQuads()
        {
            foreach (Sample sample in ReferenceSamples())
                Log.AppendLine($"KEEPQUADS {sample.Name} " + string.Join(",", sample.Castle.Topology.GetVertexQuads(sample.Castle.KeepVertex.VertexIndex)));
        }

        // ---- Boards ----

        // Square and warped boards, the keep at (5, 5) unless the layout says otherwise.
        private static IEnumerable<Sample> KeepSquareSamples()
        {
            Func<int, int> step = column => column >= 5 ? 1 : 0;
            var around = new List<VertexEdit>();
            for (int y = 4; y <= 6; y++)
                for (int x = 4; x <= 6; x++)
                    if (x != 5 || y != 5) around.AddRange(Column(x, y, 0, 1));
            var layouts = new List<(string Name, (int X, int Y) Keep, List<VertexEdit> Edits, Func<int, int> Terrain)>
            {
                ("keep-alone", (5, 5), new List<VertexEdit>(), null),
                ("keep-wall-low", (5, 5), Row(6, 8, 5, 1), null),
                ("keep-wall-mid", (5, 5), Row(6, 8, 5, 3), null),
                ("keep-wall-tall", (5, 5), Row(6, 8, 5, 5), null),
                ("keep-house", (5, 5), All2(Row(6, 8, 4, 1), Row(6, 8, 5, 1), Row(6, 8, 6, 1)), null),
                ("keep-gate", (5, 5), All2(Row(3, 4, 7, 1), Row(6, 7, 7, 1)), null),
                ("keep-surrounded", (5, 5), around, null),
                ("keep-step", (5, 5), Row(6, 8, 5, 1), step),
                ("keep-step-low", (6, 5), Row(3, 5, 5, 1), step),
                ("keep-border", (5, 0), Row(6, 8, 0, 1), null),
                ("keep-corner", (0, 10), Row(1, 3, 10, 1), null),
            };
            foreach (bool warped in new[] { false, true })
                foreach (var layout in layouts)
                {
                    GridData grid = SquareGrid(warped, layout.Terrain);
                    var castle = new VertexCastleState(grid, new QuadTopology(grid), new BuildSettings(), KeepId, V(layout.Keep.X, layout.Keep.Y));
                    castle.ApplyEdits(layout.Edits);
                    yield return new Sample { Name = layout.Name + (warped ? "-warped" : "-regular"), Grid = grid, Castle = castle };
                }
        }

        // The game's irregular board: the keep on a point with 3, 4 and 5 neighbours near the middle, alone, with a wall running off one
        // neighbour, and with a house beside it.
        private static IEnumerable<Sample> KeepGeneratedSamples()
        {
            GridData probe = GridGenerator.Generate(new GridSettings { Seed = 5, TerrainEnabled = false }, Vector2Int.zero);
            var topology = new QuadTopology(probe);
            Vector2 middle = probe.Vertices.Aggregate(Vector2.zero, (sum, v) => sum + v) / probe.Vertices.Count;
            foreach (int valence in new[] { 3, 4, 5 })
            {
                int point = Enumerable.Range(0, probe.Vertices.Count)
                    .Where(p => !topology.IsBorderVertex(p) && topology.GetVertexNeighbors(p).Length == valence &&
                        topology.GetVertexNeighbors(p).All(n => !topology.IsBorderVertex(n)))
                    .OrderBy(p => (probe.Vertices[p] - middle).sqrMagnitude).DefaultIfEmpty(-1).First();
                Check($"the generated board has a point with {valence} neighbours for the keep", true, point >= 0);
                if (point < 0) continue;
                foreach (string kind in new[] { "alone", "wall", "house" })
                {
                    GridData grid = GridGenerator.Generate(new GridSettings { Seed = 5, TerrainEnabled = false }, Vector2Int.zero);
                    var castle = new VertexCastleState(grid, new QuadTopology(grid), new BuildSettings(), KeepId, point);
                    int first = castle.Topology.GetVertexNeighbors(point)[0];
                    var edits = new List<VertexEdit>();
                    bool Free(int p) => p != point && !castle.IsRock(p) && !castle.IsWater(p);
                    if (kind == "wall")
                    {
                        int previous = point, at = first;
                        for (int k = 0; k < 3 && at >= 0 && Free(at); k++)
                        {
                            edits.Add(VertexEdit.Place(new VertexAddress(at, 0), BlockId, 0));
                            edits.Add(VertexEdit.Place(new VertexAddress(at, 1), BlockId, 0));
                            Vector2 heading = (grid.Vertices[at] - grid.Vertices[previous]).normalized;
                            int next = castle.Topology.GetVertexNeighbors(at).OrderByDescending(n => Vector2.Dot((grid.Vertices[n] - grid.Vertices[at]).normalized, heading)).First();
                            previous = at;
                            at = next;
                        }
                    }
                    else if (kind == "house")
                    {
                        foreach (int p in new[] { first }.Concat(castle.Topology.GetVertexNeighbors(first)).Distinct())
                            if (Free(p)) edits.Add(VertexEdit.Place(new VertexAddress(p, 0), BlockId, 0));
                    }
                    castle.ApplyEdits(edits);
                    yield return new Sample { Name = $"keep-generated-v{valence}-{kind}", Grid = grid, Castle = castle };
                }
            }
        }

        // A square board, its keep at (x, y), with the edits applied.
        private static Sample KeepSample(string name, int x, int y, List<VertexEdit> edits, Func<int, int> terrain = null)
        {
            GridData grid = SquareGrid(false, terrain);
            var castle = new VertexCastleState(grid, new QuadTopology(grid), new BuildSettings(), KeepId, V(x, y));
            castle.ApplyEdits(edits);
            return new Sample { Name = name, Grid = grid, Castle = castle };
        }

        private static IEnumerable<Sample> KeepSamples() => KeepSquareSamples().Concat(KeepGeneratedSamples());

        private static KeepLayout KeepLayoutOf(int storeys)
        {
            KeepLayout layout = KeepLayout.Default;
            layout.Storeys = storeys;
            return layout;
        }

        // The drawn keep: its mesh and the names of its materials, one per sub-mesh; null when none is drawn.
        private static (Mesh Mesh, string[] Materials)? KeepDrawn(DualCastleView view)
        {
            object keep = typeof(DualCastleView).GetField("_keepObject", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(view);
            if (keep == null) return null;
            var mesh = (Mesh)keep.GetType().GetField("Mesh").GetValue(keep);
            var child = (GameObject)keep.GetType().GetField("Object").GetValue(keep);
            return (mesh, child.GetComponent<Renderer>().sharedMaterials.Select(material => material.name).ToArray());
        }

        // Triangles of the drawn keep in the sub-meshes whose material is named `material` (e.g. "Dual Keep roof").
        private static int KeepPartTriangles((Mesh Mesh, string[] Materials)? keep, string material)
        {
            if (keep == null) return 0;
            int count = 0;
            for (int sub = 0; sub < keep.Value.Materials.Length; sub++)
                if (keep.Value.Materials[sub] == material) count += keep.Value.Mesh.GetTriangles(sub).Length / 3;
            return count;
        }

        // Height of the foot of storey `storey` of the keep (0 is its own block), as DualCastleView draws it.
        private static float KeepStoreyFoot(Sample sample, KeepLayout layout, int storey)
        {
            float height = new BuildSettings().BlockHeight;
            VertexAddress keep = sample.Castle.KeepVertex;
            float bottom = sample.Castle.GroundLevel(keep.VertexIndex) * sample.Grid.TerrainLevelHeight + keep.Level * height;
            return storey <= 0 ? bottom : bottom + height + (storey - 1) * layout.StoreyHeight * height;
        }

        // Whether a point lies in the keep's body (storeys only, no turrets or foot), with every apothem times `scale` (a planted fault shrinks it).
        // Whether a point lies strictly inside one of the foot's two ledges.
        private static bool InKeepFoot(Sample sample, KeepLayout layout, KeepPlan plan, Vector3 p)
        {
            float bottom = KeepStoreyFoot(sample, layout, 0);
            Vector2 d = new Vector2(p.x, p.z) - plan.Centre;
            float reach = Mathf.Max(Mathf.Abs(Vector2.Dot(d, plan.AxisU)), Mathf.Abs(Vector2.Dot(d, plan.AxisW)));
            bool upper = p.y < bottom + layout.FootUpperHeight - KeepProbeTolerance && reach < plan.Apothem + layout.FootUpperOut - KeepProbeTolerance;
            bool lower = p.y < bottom + layout.FootHeight - KeepProbeTolerance && reach < plan.Apothem + layout.FootOut - KeepProbeTolerance;
            return p.y > bottom + KeepProbeTolerance && (upper || lower);
        }

        // A negative tolerance asks for a point strictly inside, by more than its size.
        private static bool InKeepBody(Sample sample, KeepLayout layout, KeepPlan plan, Vector3 p, float scale, float tolerance = KeepProbeTolerance)
        {
            for (int storey = 0; storey < layout.Storeys; storey++)
            {
                if (p.y < KeepStoreyFoot(sample, layout, storey) - tolerance || p.y > KeepStoreyFoot(sample, layout, storey + 1) + tolerance) continue;
                float a = plan.Apothem * Mathf.Pow(1f - layout.StepInset, storey) * scale;
                Vector2 d = new Vector2(p.x, p.z) - plan.Centre;
                if (Mathf.Abs(Vector2.Dot(d, plan.AxisU)) <= a + tolerance && Mathf.Abs(Vector2.Dot(d, plan.AxisW)) <= a + tolerance) return true;
            }
            return false;
        }

        // The open edges of a mesh (welded at WeldDistance) that rest on no face of it other than their own and are not buried in it: a point at a
        // quarter, the middle and three quarters of the edge must each be buried or lie on a triangle that does not hold the edge.
        private static List<string> ExposedEdges(Mesh mesh, Func<Vector3, bool> buried)
        {
            Vector3[] vertices = mesh.vertices;
            int[] triangles = mesh.triangles;
            var ids = new Dictionary<Vector3Int, int>();
            var weld = new int[vertices.Length];
            for (int i = 0; i < vertices.Length; i++)
            {
                var key = Vector3Int.RoundToInt(vertices[i] / WeldDistance);
                if (!ids.TryGetValue(key, out int id)) ids.Add(key, id = ids.Count);
                weld[i] = id;
            }
            var directed = new HashSet<(int, int)>();
            for (int t = 0; t < triangles.Length; t += 3)
                for (int k = 0; k < 3; k++) directed.Add((weld[triangles[t + k]], weld[triangles[t + (k + 1) % 3]]));
            var exposed = new List<string>();
            for (int t = 0; t < triangles.Length; t += 3)
                for (int k = 0; k < 3; k++)
                {
                    int a = triangles[t + k], b = triangles[t + (k + 1) % 3];
                    if (directed.Contains((weld[b], weld[a]))) continue;
                    bool rests = true;
                    foreach (float s in new[] { 0.25f, 0.5f, 0.75f })
                    {
                        Vector3 p = Vector3.Lerp(vertices[a], vertices[b], s);
                        bool on = buried(p);
                        for (int u = 0; u < triangles.Length && !on; u += 3)
                        {
                            int[] corner = { weld[triangles[u]], weld[triangles[u + 1]], weld[triangles[u + 2]] };
                            if (Array.IndexOf(corner, weld[a]) >= 0 && Array.IndexOf(corner, weld[b]) >= 0) continue; // a face that holds the edge
                            on = DistanceToTriangle(p, vertices[triangles[u]], vertices[triangles[u + 1]], vertices[triangles[u + 2]]) < 2f * WeldDistance;
                        }
                        if (!on) { rests = false; break; }
                    }
                    if (!rests) exposed.Add($"{vertices[a].ToString("F4")} - {vertices[b].ToString("F4")}");
                }
            return exposed;
        }

        private static float DistanceToTriangle(Vector3 p, Vector3 a, Vector3 b, Vector3 c)
        {
            Vector3 normal = Vector3.Cross(b - a, c - a);
            if (normal.sqrMagnitude < 1e-14f) return float.PositiveInfinity;
            normal.Normalize();
            float height = Vector3.Dot(p - a, normal);
            Vector3 q = p - normal * height;
            bool inside = Vector3.Dot(Vector3.Cross(b - a, q - a), normal) >= -1e-6f && Vector3.Dot(Vector3.Cross(c - b, q - b), normal) >= -1e-6f &&
                Vector3.Dot(Vector3.Cross(a - c, q - c), normal) >= -1e-6f;
            if (inside) return Mathf.Abs(height);
            float Segment(Vector3 from, Vector3 to)
            {
                Vector3 along = to - from;
                return (from + along * Mathf.Clamp01(Vector3.Dot(p - from, along) / along.sqrMagnitude) - p).magnitude;
            }
            return Mathf.Min(Segment(a, b), Mathf.Min(Segment(b, c), Segment(c, a)));
        }

        // Diagnostic: the open edges of each sub-mesh of the keep welded alone, a few of them, with where they sit against the keep's body.
        private static void KeepSeamDiagnostic(string where, (Mesh Mesh, string[] Materials) keep, Sample sample, KeepLayout layout, KeepPlan plan)
        {
            Vector3[] vertices = keep.Mesh.vertices;
            for (int sub = 0; sub < keep.Materials.Length; sub++)
            {
                var part = new Mesh { vertices = vertices };
                part.SetTriangles(keep.Mesh.GetTriangles(sub), 0);
                SeamReport report = Weld(new List<KeyValuePair<string, Mesh>> { new KeyValuePair<string, Mesh>(keep.Materials[sub], part) });
                Log.AppendLine($"  {where}: sub-mesh {sub} ({keep.Materials[sub]}) {report.Triangles} triangles, open {report.Open}, doubled {report.SameDirection}, t-junctions {report.TJunctions}");
                foreach (string edge in report.OpenEdges.Take(6)) Log.AppendLine("    open " + edge);
                UnityEngine.Object.DestroyImmediate(part);
            }
            Log.AppendLine($"    keep centre {plan.Centre}, apothem {plan.Apothem:F3}, storey 0 from {KeepStoreyFoot(sample, layout, 0):F3} to {KeepStoreyFoot(sample, layout, 1):F3}");
        }

        // Every board at every storey count: coverage, the keep's own seams, the joints with walls and houses, and the door.
        private static void CheckKeepBoards(DualWallModuleSet set)
        {
            float height = new BuildSettings().BlockHeight;
            int rested = 0;
            int drawn = 0, missing = 0, leftovers = 0, cutLeftovers = 0, open = 0, doubled = 0, degenerate = 0;
            int joints = 0, points = 0, gaps = 0, plantedGaps = 0, stubs = 0, doors = 0, noDoor = 0, noDoorFree = 0, blockedDoors = 0, doorWithoutMesh = 0;
            int doorOffGround = 0, oracleBlocked = 0, oracleSides = 0, surroundedFree = 0, gateFaced = 0, gateBoards = 0;
            var valences = new HashSet<int>();
            foreach (Sample sample in KeepSamples())
            {
                VertexCastleState castle = sample.Castle;
                valences.Add(castle.Topology.GetVertexNeighbors(castle.KeepVertex.VertexIndex).Length);
                DualCastleView view = BindView(sample, set);
                foreach (int storeys in KeepStoreys)
                {
                    KeepLayout layout = KeepLayoutOf(storeys);
                    view.SetKeepLayout(layout);
                    string where = $"{sample.Name} at {storeys} storeys";
                    (Mesh Mesh, string[] Materials)? keep = KeepDrawn(view);
                    if (keep == null || keep.Value.Mesh.triangles.Length == 0 || !view.TryGetKeepPlan(out KeepPlan plan))
                    {
                        if (missing++ < 3) Log.AppendLine($"  {where}: no authored keep drawn");
                        continue;
                    }
                    drawn++;
                    int left = view.KeepCellLeftovers();
                    if (left != 0 && leftovers < 3) Log.AppendLine($"  {where}: {left} cell quarters of the keep's column still draw triangles");
                    leftovers += Mathf.Abs(left);

                    // AC-3: the keep's own mesh, welded alone, has no doubled or degenerate face, and every open edge rests on another face of the keep:
                    // the feet of the crenels sunk into the top storey (buried, or on its face below the bevel) and of the door sunk into the foot's ledge.
                    SeamReport report = Weld(new List<KeyValuePair<string, Mesh>> { new KeyValuePair<string, Mesh>("keep", keep.Value.Mesh) });
                    List<string> exposed = ExposedEdges(keep.Value.Mesh, p => InKeepBody(sample, layout, plan, p, 1f, -KeepProbeTolerance) || InKeepFoot(sample, layout, plan, p));
                    if ((exposed.Count > 0 || report.SameDirection > 0) && open + doubled == 0)
                    {
                        KeepSeamDiagnostic(where, keep.Value, sample, layout, plan);
                        foreach (string edge in exposed.Take(8)) Log.AppendLine("    exposed " + edge);
                    }
                    rested += report.Open - exposed.Count;
                    open += exposed.Count;
                    doubled += report.SameDirection;
                    degenerate += report.Degenerate;

                    // AC-3: the joints with walls and houses, as story 045 checks a tower's (CheckTowerGaps), against the keep's square body.
                    (Vector3[] vertices, int[] triangles) cells = Soup(CellMeshes(view).Select(cell => cell.Value));
                    float Ground(int point) => castle.GroundLevel(point) * sample.Grid.TerrainLevelHeight;
                    int keepPoint = castle.KeepVertex.VertexIndex;
                    Vector2 axis = sample.Grid.Vertices[keepPoint];
                    foreach (int quad in castle.Topology.GetVertexQuads(keepPoint))
                    {
                        int[] corners = sample.Grid.Quads[quad];
                        int at = Array.IndexOf(corners, keepPoint);
                        Vector2 centre = corners.Aggregate(Vector2.zero, (sum, corner) => sum + sample.Grid.Vertices[corner]) / 4f;
                        foreach (int beside in new[] { corners[(at + 1) % 4], corners[(at + 3) % 4] })
                            for (int level = 0; level < castle.LevelCap; level++)
                            {
                                var address = new VertexAddress(beside, level);
                                if (!castle.Contains(address)) continue;
                                CellShape shape = castle.Classify(address);
                                if (shape != CellShape.Wall && shape != CellShape.House) continue; // a tower or gate stands apart, as two towers do
                                int gapsHere = 0, plantedHere = 0;
                                bool counted = false;
                                foreach (float up in new[] { 0.11f, 0.5f, 0.82f })
                                {
                                    float y = Ground(beside) + (level + up) * height;
                                    bool keepHere = y > KeepStoreyFoot(sample, layout, 0) && y < KeepStoreyFoot(sample, layout, storeys);
                                    foreach (float along in new[] { 0.13f, 0.52f, 0.97f })
                                        foreach (float inward in new[] { 0.01f, 0.07f, 0.17f, 0.37f, 0.71f })
                                        {
                                            Vector2 end = Vector2.Lerp((axis + sample.Grid.Vertices[beside]) * 0.5f, centre, along), flat = Vector2.Lerp(end, axis, inward);
                                            var p = new Vector3(flat.x, y, flat.y);
                                            if (!keepHere)
                                            {
                                                // No keep storey at this height: no neck reaches into the keep's quarter (as for a tower, story 045).
                                                if (!Inside(cells.vertices, cells.triangles, p)) continue;
                                                if (stubs++ < 3) Log.AppendLine($"  {where}: a neck toward the keep from {beside} at level {level}, where no keep storey stands");
                                                continue;
                                            }
                                            if (!counted) { joints++; counted = true; }
                                            points++;
                                            bool inCells = Inside(cells.vertices, cells.triangles, p);
                                            if (!InKeepBody(sample, layout, plan, p, 1f) && !inCells) gapsHere++;
                                            if (!InKeepBody(sample, layout, plan, p, 1f)) plantedHere++; // planted fault: the neck removed
                                        }
                                }
                                if (plantedHere > 0) plantedGaps++;
                                if (gapsHere == 0) continue;
                                if (gaps++ < 3) Log.AppendLine($"  {where}: {gapsHere} points of the joint of the keep and {beside} at level {level} lie in the open");
                            }
                    }

                    // AC-8: the door, against an oracle that probes in front of each side for castle meshes and higher ground.
                    if (storeys == 1 || storeys == 3)
                    {
                        var solids = CellMeshes(view).Select(cell => cell.Value).Concat(PointObjects(view, "_accessObjects").Select(entry => entry.Mesh))
                            .Concat(PointObjects(view, "_towers").Select(entry => entry.Mesh)).Concat(PointObjects(view, "_gatehouses").Select(entry => entry.Mesh));
                        (Vector3[] vertices, int[] triangles) solid = Soup(solids);
                        float sill = KeepStoreyFoot(sample, layout, 0) + layout.FootUpperHeight, probeY = sill + layout.DoorHeight * 0.5f;
                        var why = new string[4];
                        bool SideFree(int side)
                        {
                            Vector2 normal = plan.Normal(side), along = new Vector2(-normal.y, normal.x);
                            foreach (float reach in new[] { 0.06f, 0.15f, 0.3f })
                                foreach (float lateral in new[] { 0.021f, -0.033f }) // off the line through the side's middle, which can lie on a quad edge
                                {
                                    Vector2 flat = plan.Centre + normal * (plan.Apothem + reach) + along * lateral;
                                    if (Inside(solid.vertices, solid.triangles, new Vector3(flat.x, probeY, flat.y))) { why[side] = $"a castle mesh {reach:F2} in front"; return false; }
                                    int nearest = Enumerable.Range(0, sample.Grid.Vertices.Count).OrderBy(p => (sample.Grid.Vertices[p] - flat).sqrMagnitude).First();
                                    if (Ground(nearest) > Ground(keepPoint) + KeepProbeTolerance) { why[side] = $"higher ground at point {nearest}, {reach:F2} in front"; return false; }
                                }
                            return true;
                        }
                        bool[] free = Enumerable.Range(0, 4).Select(SideFree).ToArray();
                        view.TryGetKeepDoorSide(out int door);
                        int doorTriangles = KeepPartTriangles(keep, "Dual Tower door");
                        if (door >= 0)
                        {
                            doors++;
                            if (doorTriangles == 0) doorWithoutMesh++;
                            if (!free[door]) { if (blockedDoors++ < 6) Log.AppendLine($"  {where}: the door is on side {door}, which the oracle finds blocked: {why[door]}; free sides {string.Join("", free.Select(f => f ? "1" : "0"))}"); }
                            // On the ground storey: the door's lowest point is the sill on the foot.
                            float lowest = float.PositiveInfinity;
                            Vector3[] v = keep.Value.Mesh.vertices;
                            for (int sub = 0; sub < keep.Value.Materials.Length; sub++)
                                if (keep.Value.Materials[sub] == "Dual Tower door") foreach (int index in keep.Value.Mesh.GetTriangles(sub)) lowest = Mathf.Min(lowest, v[index].y);
                            if (doorTriangles > 0 && (lowest > sill + 1e-4f || lowest < sill - 0.02f)) doorOffGround++; // its feet sunk at most 0.02 into the ledge
                            if (sample.Name.StartsWith("keep-gate"))
                            {
                                gateBoards++;
                                Vector2 gate = sample.Grid.Vertices[V(5, 7)];
                                if (door == plan.SideToward(gate - plan.Centre)) gateFaced++;
                            }
                        }
                        else
                        {
                            noDoor++;
                            if (doorTriangles != 0) doorWithoutMesh++;
                            if (free.Any(f => f)) noDoorFree++;
                        }
                        // The oracle itself: it must find blocked sides at all, and every side of the surrounded keep blocked.
                        oracleSides += 4;
                        oracleBlocked += free.Count(f => !f);
                        if (sample.Name.StartsWith("keep-surrounded")) surroundedFree += free.Count(f => f);
                        if (door < 0 && free.Any(f => f) && noDoorFree < 4) Log.AppendLine($"  {where}: no door, oracle free sides {string.Join("", free.Select(f => f ? "1" : "0"))}");
                    }

                    // AC-1 except what the cutaway slices: the cut through each level of the keep leaves no cell quarter drawing it.
                    if (storeys == 4 && (sample.Name.StartsWith("keep-alone") || sample.Name.StartsWith("keep-wall-mid")))
                    {
                        for (int cut = 0; cut < storeys; cut++)
                        {
                            view.Cutaway.Set(cut);
                            cutLeftovers += Mathf.Abs(view.KeepCellLeftovers());
                        }
                        view.Cutaway.Toggle(storeys);
                    }
                }
                Release(view);
            }
            Log.AppendLine($"INFO keep boards: {drawn} keeps drawn; joints {points} points in {joints} joints; doors {doors}, no door {noDoor} ({noDoorFree} of them with a side the oracle finds free: the door rule is stricter, 50 degrees)");
            Check("AC-1 keeps that are not drawn from pieces (every board, 1 to 4 storeys)", 0, missing);
            Check("AC-1 procedural leftovers: cell quarters of the keep's column that still draw triangles", 0, leftovers);
            Check("AC-1 procedural leftovers with the cut through each level of a 4-storey keep", 0, cutLeftovers);
            Check("the keep boards include points with 2, 3, 4 and 5 neighbours", "2,3,4,5", string.Join(",", valences.Where(v => v >= 2 && v <= 5).OrderBy(v => v)));
            Log.AppendLine($"INFO keep meshes: {rested} open edges resting on another face of the keep (crenel and door feet)");
            Check("AC-3 open edges in the keep's mesh that rest on no other face of it", 0, open);
            Check("AC-3 doubled (same-direction) edges in the keep's mesh", 0, doubled);
            Check("AC-3 degenerate triangles in the keep's mesh", 0, degenerate);
            Check($"AC-3 joints of the keep and a wall or house beside it with a gap (of {joints})", 0, gaps);
            Check("AC-3 points of a neck toward the keep where no keep storey stands", 0, stubs);
            Check("AC-3 the joint check catches a planted fault (the necks removed: joints with gaps found)", true, plantedGaps > 0);
            Check("AC-8 doors on a side the oracle finds blocked", 0, blockedDoors);
            Check("AC-8 doors drawn without a door side, or a door side without a door", 0, doorWithoutMesh);
            Check("AC-8 doors not standing on the ground storey's foot", 0, doorOffGround);
            Check("AC-8 the boards hold keeps with a door and keeps with no free side", true, doors > 0 && noDoor > 0);
            Log.AppendLine($"INFO door oracle: {oracleBlocked} of {oracleSides} sides blocked");
            Check("AC-8 the door oracle finds every side of the surrounded keep blocked (so it would catch a door there)", 0, surroundedFree);
            Check("AC-8 the door oracle finds blocked sides on the boards", true, oracleBlocked > 0);
            Check("AC-8 on the gate boards the door faces the gate", gateBoards, gateFaced);
        }

        // ---- AC-5: a block on the keep ----

        private static void CheckKeepOnTop(DualWallModuleSet set)
        {
            foreach (int storeys in new[] { 1, 2, 3 })
            {
                KeepLayout layout = KeepLayoutOf(storeys);
                Sample sample = KeepSample("keep-top" + storeys, 5, 5, Column(6, 5, 0, storeys + 1));
                var top = new VertexAddress(V(5, 5), storeys);
                sample.Castle.ApplyEdits(new[] { VertexEdit.Place(top, BlockId, 0) });
                DualCastleView view = BindView(sample, set);
                view.SetKeepLayout(layout);
                float bodyTop = KeepStoreyFoot(sample, layout, storeys);
                (Mesh Mesh, string[] Materials)? keep = KeepDrawn(view);
                bool covered = keep != null && KeepPartTriangles(keep, "Dual Keep roof") == 0 && keep.Value.Mesh.bounds.max.y <= bodyTop + KeepProbeTolerance;
                Check($"AC-5 {storeys} storeys with a block on top: no roof, no crenels, nothing above the top storey", true, covered);
                sample.Castle.ApplyEdits(new[] { VertexEdit.Remove(top) });
                keep = KeepDrawn(view);
                bool back = keep != null && KeepPartTriangles(keep, "Dual Keep roof") > 0 && keep.Value.Mesh.bounds.max.y > bodyTop + layout.CrenelHeight;
                Check($"AC-5 {storeys} storeys, the block removed: roof and crenels are back", true, back);
                // Planted fault: the same test on the keep with nothing on top must fail.
                Check($"AC-5 {storeys} storeys: the test catches a planted fault (the free keep fails it)", false,
                    keep != null && KeepPartTriangles(keep, "Dual Keep roof") == 0 && keep.Value.Mesh.bounds.max.y <= bodyTop + KeepProbeTolerance);
                CompareLive($"keep with {storeys} storeys, the block on top removed", view, sample, set);
                Release(view);
            }
        }

        // ---- AC-9: the triangle budget ----

        private static void CheckKeepBudget(DualWallModuleSet set)
        {
            int largest = 0;
            foreach (Sample sample in KeepSquareSamples().Where(each => each.Name.StartsWith("keep-alone") || each.Name.StartsWith("keep-gate")))
            {
                DualCastleView view = BindView(sample, set);
                view.SetKeepLayout(KeepLayoutOf(4));
                (Mesh Mesh, string[] Materials)? keep = KeepDrawn(view);
                largest = Mathf.Max(largest, keep == null ? 0 : keep.Value.Mesh.triangles.Length / 3);
                Release(view);
            }
            Log.AppendLine($"INFO a 4-storey keep has {largest} triangles");
            Check($"AC-9 a 4-storey keep has at most {set.Keep.KeepTriangleBudget} triangles", true, largest > 0 && largest <= set.Keep.KeepTriangleBudget);
        }

        // ---- AC-10: live updates ----

        private static void CheckKeepLive(DualWallModuleSet set)
        {
            Sample sample = KeepSample("keep-live", 5, 5, All2(Row(7, 9, 5, 2), Row(3, 4, 7, 1), Row(6, 7, 7, 1)));
            VertexCastleState castle = sample.Castle;
            castle.SetBatter(GameBatter());
            DualCastleView live = BindView(sample, set);
            live.SetKeepLayout(KeepLayoutOf(2));
            CompareLive("keep: bound with 2 storeys", live, sample, set);
            castle.ApplyEdits(Column(6, 5, 0, 2));
            CompareLive("keep: a wall placed against it", live, sample, set);
            castle.Undo();
            CompareLive("keep: undo", live, sample, set);
            castle.Redo();
            CompareLive("keep: redo", live, sample, set);
            castle.ApplyEdits(new[] { VertexEdit.Remove(new VertexAddress(V(6, 5), 1)) });
            CompareLive("keep: remove", live, sample, set);
            foreach (int storeys in new[] { 4, 1, 3 })
            {
                live.SetKeepLayout(KeepLayoutOf(storeys));
                CompareLive($"keep: grown or shrunk to {storeys} storeys", live, sample, set);
            }
            castle.ApplyEdits(new[] { VertexEdit.Remove(new VertexAddress(V(4, 7), 0)) });
            CompareLive("keep: the gate it faces removed", live, sample, set);
            castle.ApplyEdits(Column(4, 7, 0, 1));
            CompareLive("keep: the gate built again", live, sample, set);
            foreach (int cut in new[] { 3, 2, 1, 0, 2 })
            {
                live.Cutaway.Set(cut);
                CompareLive("keep: cut at level " + cut, live, sample, set);
            }
            castle.ApplyEdits(Column(5, 6, 0, 1));
            CompareLive("keep: an edit while the cut is at level 2", live, sample, set);
            live.Cutaway.Toggle(2);
            CompareLive("keep: cut removed", live, sample, set);
            VertexCastleSnapshot before = castle.Capture();
            castle.BeginSiege();
            castle.TryDemolish(new VertexAddress(V(6, 5), 0));
            castle.CollapseUnsupported();
            CompareLive("keep in a siege: the wall beside it destroyed", live, sample, set);
            castle.EndSiege();
            CompareLive("keep: the siege ended", live, sample, set);
            Check("keep: the snapshot changed the castle", true, castle.Restore(before));
            CompareLive("keep: loaded from the snapshot", live, sample, set);

            // The keep moved by a load: a save of the same board with the keep on another point, then undone.
            var moved = new VertexCastleState(sample.Grid, new QuadTopology(sample.Grid), new BuildSettings(), KeepId, V(2, 3));
            moved.ApplyEdits(All2(Row(1, 3, 2, 1), Row(7, 9, 5, 2)));
            Check("keep: the load changed the castle", true, castle.Restore(moved.Capture()));
            Check("keep: the load moved the keep", V(2, 3), castle.KeepVertex.VertexIndex);
            CompareLive("keep: moved to another point by a load", live, sample, set);
            castle.Undo();
            CompareLive("keep: the load undone, the keep back", live, sample, set);

            // Planted fault: a live view whose keep has another storey count than the rebuild must differ.
            live.SetKeepLayout(KeepLayoutOf(3));
            DualCastleView fresh = BindFresh(sample, set, live.Cutaway.HiddenAbove);
            fresh.SetKeepLayout(KeepLayoutOf(1));
            Dictionary<string, string> a = Drawn(live), b = Drawn(fresh);
            Release(fresh);
            Check("AC-10 the live check catches a planted fault (a keep of 3 storeys against one of 1)", true, a.TryGetValue("keep", out string x) && b.TryGetValue("keep", out string y) && x != y);
            Release(live);
        }

        // ---- Planted piece faults: a missing piece and a mismatched one ----

        private static void CheckKeepPlantedPieces(DualWallModuleSet set)
        {
            foreach (string fault in new[] { "missing", "narrow" })
            {
                DualWallModuleSet bad = Clone(set, (code, top, mesh) => mesh);
                DualKeepPieceSet pieces = UnityEngine.Object.Instantiate(set.Keep);
                var serialized = new SerializedObject(pieces);
                SerializedProperty slot = serialized.FindProperty("_slots").GetArrayElementAtIndex((int)KeepPiece.Ledge).FindPropertyRelative("Mesh");
                if (fault == "missing") slot.objectReferenceValue = null;
                else
                {
                    Mesh narrow = UnityEngine.Object.Instantiate((Mesh)slot.objectReferenceValue);
                    narrow.vertices = narrow.vertices.Select(v => v.y < 0.01f ? new Vector3(0.5f + (v.x - 0.5f) * (1f - MismatchPull), v.y, 0.5f + (v.z - 0.5f) * (1f - MismatchPull)) : v).ToArray();
                    slot.objectReferenceValue = narrow;
                }
                serialized.ApplyModifiedPropertiesWithoutUndo();
                pieces.InvalidateCache();
                var modules = new SerializedObject(bad);
                modules.FindProperty("_keep").objectReferenceValue = pieces;
                modules.ApplyModifiedPropertiesWithoutUndo();
                Sample sample = KeepSquareSamples().First(each => each.Name == "keep-wall-mid-regular");
                DualCastleView view = BindView(sample, bad);
                view.SetKeepLayout(KeepLayoutOf(2));
                if (fault == "missing")
                    Check("AC-1 the coverage check catches a planted fault (a keep piece missing: the keep falls back to its cells, leftovers found)", true,
                        view.KeepCellLeftovers() > 0 && KeepDrawn(view) == null);
                else
                {
                    (Mesh Mesh, string[] Materials)? keep = KeepDrawn(view);
                    int exposed = keep == null || !view.TryGetKeepPlan(out KeepPlan narrowPlan) ? 0 :
                        ExposedEdges(keep.Value.Mesh, p => InKeepBody(sample, KeepLayoutOf(2), narrowPlan, p, 1f, -KeepProbeTolerance)).Count;
                    Check("AC-3 the seam check catches a planted fault (the ledge narrowed at its foot: exposed open edges found)", true, exposed > 0);
                }
                Release(view);
            }
        }
    }
}
