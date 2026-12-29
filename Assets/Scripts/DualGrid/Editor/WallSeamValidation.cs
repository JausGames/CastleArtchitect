using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using CastleArchitect.Building;
using CastleArchitect.Grid;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace CastleArchitect.DualGrid.Editor
{
    /// <summary>
    /// Story 042 checks, run from batch mode with <c>-executeMethod CastleArchitect.DualGrid.Editor.WallSeamValidation.Run</c>:
    /// AC-1 builds a straight run, an L, a T and a closed ring (and a ground step, a wall beside the keep, a stacked ring, a tower
    /// and a house) on regular and warped grids through the real <see cref="DualCastleView"/> and <see cref="DualCellMeshBuilder"/>
    /// path, welds every cell mesh in world space and fails on any open edge; AC-2 proves the check catches a deliberately
    /// mismatched piece; a missing piece is reported; AC-6 compares the procedural meshes with a dump of commit f0af10c.
    /// Writes <c>validation.log</c> in the evidence folder and throws if a check failed.
    /// An open edge is a welded edge used by one triangle that no other edge covers; an edge split by a collinear vertex of a
    /// neighbour (a T-junction) is sealed in space and counted separately, not exempted.
    /// The checks of story 044 (crenels, live updates of details and flares, the dumps of commit c4f2b1b, timings) are in
    /// <c>WallSeamValidation.Details.cs</c>, those of story 045 (tower shafts) in <c>WallSeamValidation.Towers.cs</c>.
    /// </summary>
    public static partial class WallSeamValidation
    {
        private const string Folder = "production/qa/evidence/story-045-bevelled-towers";
        private const string ReferencePath = "production/qa/evidence/story-042-bevelled-wall-proof/procedural-reference-f0af10c.txt";
        private const float WeldDistance = 1e-4f;
        private static readonly int[] StackHeights = { 2, 3, 6 };
        private const float MismatchPull = 0.15f; // how far a deliberately wrong piece is pulled in, module units

        private static readonly StringBuilder Log = new StringBuilder();
        private static int _failures;

        // BEGIN SHARED (compiles at commit f0af10c too: the reference dump is made from this block)
        private const int Side = 11;
        private const string KeepId = "keep", BlockId = "building";
        private const string PalettePath = "Assets/Scripts/Building/PreviewBlockPalette.asset";
        private const string SetPath = "Assets/Data/DualModules/WallModules.asset";

        private struct Sample
        {
            public string Name;
            public GridData Grid;
            public VertexCastleState Castle;
        }

        private static int V(int x, int y) => y * Side + x;

        private static GridData SquareGrid(bool warped, Func<int, int> terrainOfColumn)
        {
            var vertices = new Vector2[Side * Side];
            for (int y = 0; y < Side; y++)
                for (int x = 0; x < Side; x++)
                    vertices[V(x, y)] = new Vector2(x + (warped ? 0.22f * Mathf.Sin(x * 1.7f + y * 2.3f) : 0f),
                        y + (warped ? 0.22f * Mathf.Sin(x * 2.9f - y * 1.3f) : 0f));
            var quads = new int[(Side - 1) * (Side - 1)][];
            var levels = new int[quads.Length];
            for (int y = 0; y < Side - 1; y++)
                for (int x = 0; x < Side - 1; x++)
                {
                    quads[y * (Side - 1) + x] = new[] { V(x, y), V(x + 1, y), V(x + 1, y + 1), V(x, y + 1) };
                    levels[y * (Side - 1) + x] = terrainOfColumn == null ? 0 : terrainOfColumn(x);
                }
            ConstructorInfo ctor = typeof(GridData).GetConstructor(BindingFlags.Instance | BindingFlags.NonPublic, null,
                new[] { typeof(Vector2[]), typeof(int[][]), typeof(int[]), typeof(bool[]), typeof(float) }, null);
            return (GridData)ctor.Invoke(new object[] { vertices, quads, levels, null, GridData.DefaultTerrainLevelHeight });
        }

        // Each layout: name, keep point, wall points (x, y), blocks per point, terrain level of a quad column.
        private static IEnumerable<Sample> Samples()
        {
            var straight = Enumerable.Range(3, 5).Select(x => (x, 5)).ToList();
            var ell = Enumerable.Range(3, 5).Select(x => (x, 3)).Concat(Enumerable.Range(4, 4).Select(y => (7, y))).ToList();
            var tee = Enumerable.Range(3, 5).Select(x => (x, 3)).Concat(Enumerable.Range(4, 4).Select(y => (5, y))).ToList();
            var ring = new List<(int, int)>();
            for (int y = 3; y <= 7; y++)
                for (int x = 3; x <= 7; x++)
                    if (x == 3 || x == 7 || y == 3 || y == 7) ring.Add((x, y));
            var patch = new List<(int, int)> { (5, 5) };
            for (int y = 7; y <= 9; y++)
                for (int x = 1; x <= 3; x++) patch.Add((x, y));
            var layouts = new List<(string Name, (int X, int Y) Keep, List<(int, int)> Points, int Blocks, Func<int, int> Terrain)>
            {
                ("straight", (0, 10), straight, 1, null),
                ("L", (0, 10), ell, 1, null),
                ("T", (0, 10), tee, 1, null),
                ("ring", (0, 10), ring, 1, null),
                ("step", (0, 10), straight, 1, column => column >= 5 ? 1 : 0),
                ("keepbeside", (8, 5), straight, 1, null),
                ("ring2", (0, 10), ring, 2, null),
                ("towerhouse", (0, 10), patch, 4, null),
                ("mixed", (0, 10), straight, 1, null) // one block high up to x = 5, two blocks from x = 6
            };
            foreach (bool warped in new[] { false, true })
                foreach (var layout in layouts)
                {
                    GridData grid = SquareGrid(warped, layout.Terrain);
                    var castle = new VertexCastleState(grid, new QuadTopology(grid), new BuildSettings(), KeepId,
                        V(layout.Keep.X, layout.Keep.Y));
                    var edits = new List<VertexEdit>();
                    foreach ((int x, int y) in layout.Points)
                        for (int level = 0; level < (layout.Name == "towerhouse" && (x, y) != (5, 5) ? 1 : layout.Name == "mixed" && x >= 6 ? 2 : layout.Blocks); level++)
                            edits.Add(VertexEdit.Place(new VertexAddress(V(x, y), level), BlockId, 0));
                    castle.ApplyEdits(edits);
                    yield return new Sample { Name = layout.Name + (warped ? "-warped" : "-regular"), Grid = grid, Castle = castle };
                }
        }

        private static DualCastleView BindView(Sample sample, DualWallModuleSet set)
        {
            var parent = new GameObject("Wall seam board");
            var view = new GameObject("Wall seam view").AddComponent<DualCastleView>();
            var serialized = new SerializedObject(view);
            serialized.FindProperty("_wallModules").objectReferenceValue = set;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            view.Bind(sample.Grid, sample.Castle, AssetDatabase.LoadAssetAtPath<BlockPalette>(PalettePath),
                new BuildSettings().BlockHeight, parent.transform);
            return view;
        }

        // Unity does not call OnDestroy on this view outside Play mode, so it is called here to make the view let go of the castle.
        private static void Release(DualCastleView view)
        {
            bool logging = UnityEngine.Debug.unityLogger.logEnabled;
            UnityEngine.Debug.unityLogger.logEnabled = false;
            typeof(DualCastleView).GetMethod("OnDestroy", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(view, null);
            UnityEngine.Debug.unityLogger.logEnabled = logging;
            UnityEngine.Object.DestroyImmediate(view.transform.parent.gameObject);
        }

        // The cell meshes of a bound view, by cell name.
        private static List<KeyValuePair<string, Mesh>> CellMeshes(DualCastleView view)
        {
            var table = (IDictionary)typeof(DualCastleView).GetField("_cells", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(view);
            var cells = new List<KeyValuePair<string, Mesh>>();
            foreach (DictionaryEntry entry in table)
                cells.Add(new KeyValuePair<string, Mesh>(entry.Key.ToString(), (Mesh)entry.Value.GetType().GetField("Mesh").GetValue(entry.Value)));
            cells.Sort((a, b) => string.CompareOrdinal(a.Key, b.Key));
            return cells;
        }

        private static string HashOf(Mesh mesh)
        {
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream))
            {
                foreach (Vector3 v in mesh.vertices) { writer.Write(v.x); writer.Write(v.y); writer.Write(v.z); }
                foreach (Vector3 n in mesh.normals) { writer.Write(n.x); writer.Write(n.y); writer.Write(n.z); }
                writer.Write(mesh.subMeshCount);
                for (int i = 0; i < mesh.subMeshCount; i++) foreach (int index in mesh.GetTriangles(i)) writer.Write(index);
                writer.Flush();
                using (SHA256 sha = SHA256.Create())
                    return BitConverter.ToString(sha.ComputeHash(stream.ToArray())).Replace("-", "").Substring(0, 16);
            }
        }

        // One line per cell of every sample castle: name, cell, vertex and triangle counts, and a hash of the exact mesh data.
        private static List<string> DumpLines(DualWallModuleSet set)
        {
            var lines = new List<string>();
            foreach (Sample sample in Samples())
            {
                DualCastleView view = BindView(sample, set);
                foreach (KeyValuePair<string, Mesh> cell in CellMeshes(view))
                {
                    int triangles = 0;
                    for (int i = 0; i < cell.Value.subMeshCount; i++) triangles += (int)cell.Value.GetIndexCount(i) / 3;
                    lines.Add($"{sample.Name} {cell.Key} v={cell.Value.vertexCount} t={triangles} s={cell.Value.subMeshCount} {HashOf(cell.Value)}");
                }
                Release(view);
            }
            return lines;
        }

        /// <summary>Write <see cref="DumpLines"/> of the procedural path (no module set) to the file after <c>-dumpPath</c>.</summary>
        public static void DumpProcedural()
        {
            string[] args = Environment.GetCommandLineArgs();
            string path = args[Array.IndexOf(args, "-dumpPath") + 1];
            File.WriteAllLines(path, DumpLines(null));
        }
        // END SHARED

        /// <summary>Run every check, write <c>validation.log</c>, and throw if anything failed.</summary>
        [MenuItem("Castle Architect/Dual Grid/Validate Wall Seams")]
        public static void Run()
        {
            Log.Clear();
            _failures = 0;
            string output = OptionalArgument("-validationPath") ?? Folder + "/validation.log";
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output)));
            File.WriteAllText(output, "RESULT FAIL: the run stopped before its end");
            Log.AppendLine("Story 045 slice 1 tower shafts (with the wall checks of stories 042 to 044): WallSeamValidation.Run() " + DateTime.Now.ToString("yyyy-MM-dd HH:mm"));
            var set = AssetDatabase.LoadAssetAtPath<DualWallModuleSet>(SetPath);
            set.InvalidateCache(); // a re-import in an open editor keeps the references, so the cache could hold the old pieces
            Check("the wall module set is complete and authored walls are on", true, set.IsUsable);
            bool logging = UnityEngine.Debug.unityLogger.logEnabled;
            try
            {
                CheckSeams(set);
                CheckStackSeams(set);
                CheckLiveUpdates(set);
                CheckAirSeams(set);
                CheckUndersideMismatch(set);
                CheckAirLiveUpdates(set);
                CheckSiegeLiveUpdates(set);
                CheckJointMismatch(set);
                CheckMismatch(set);
                CheckMissingPiece(set);
                CheckProceduralReference(set);
                CheckDetails(set);
                CheckTowers(set);
                CheckKeep(set);
                CheckGrooveFit(set);
                ValidateHouseStyles(set);
                CheckHouseFraming(set);
                CheckHouseDamage(set);
                MeasureRings(set);
            }
            finally
            {
                UnityEngine.Debug.unityLogger.logEnabled = logging;
                EditorUtility.UnloadUnusedAssetsImmediate();
            }
            Log.AppendLine(_failures == 0 ? "RESULT PASS" : "RESULT FAIL: " + _failures + " check(s)");
            File.WriteAllText(output, Log.ToString());
            UnityEngine.Debug.Log(Log.ToString());
            if (_failures > 0) throw new InvalidOperationException("Wall seam validation failed, see " + output);
        }

        private static void Check(string what, object expected, object actual)
        {
            bool pass = Equals(expected, actual);
            if (!pass) _failures++;
            Log.AppendLine((pass ? "PASS " : "FAIL ") + what + ": expected " + expected + (pass ? "" : ", got " + actual));
        }

        // ---- Welding ----

        private sealed class SeamReport
        {
            public int Triangles, Degenerate, Open, TJunctions, SameDirection, NonManifold;
            public string FirstOpen = "", FirstSame = "";
            public readonly List<string> OpenEdges = new List<string>(); // story 048 diagnostic: every open edge, as its end points
            public readonly List<(Vector3 From, Vector3 To)> Doubled = new List<(Vector3, Vector3)>(); // same-direction and non-manifold edges

            // The doubled edges that do not lie on a doubled edge of `baseline`. Where two solids touch along a line the procedural faces
            // double one long edge and the pieces several short ones on the same line, so counting edges would compare unlike things.
            public List<(Vector3 From, Vector3 To)> DoubledBeyond(SeamReport baseline)
            {
                bool On(Vector3 p, (Vector3 From, Vector3 To) edge)
                {
                    Vector3 along = edge.To - edge.From;
                    return (edge.From + along * Mathf.Clamp01(Vector3.Dot(p - edge.From, along) / along.sqrMagnitude) - p).magnitude < WeldDistance * 2f;
                }
                return Doubled.Where(edge => !baseline.Doubled.Any(old => On(edge.From, old) && On(edge.To, old))).ToList();
            }

            public override string ToString() =>
                $"{Triangles} triangles, open edges {Open}, T-junction edges (sealed in space) {TJunctions}, same-direction edges {SameDirection}, non-manifold edges {NonManifold}, degenerate triangles {Degenerate}" +
                (Open > 0 ? "; first open: " + FirstOpen : "") + (FirstSame.Length > 0 ? "; first same-direction edge: " + FirstSame : "");
        }

        private static SeamReport Weld(List<KeyValuePair<string, Mesh>> cells)
        {
            var report = new SeamReport();
            var positions = new List<Vector3>();
            var buckets = new Dictionary<Vector3Int, List<int>>();
            int Id(Vector3 p)
            {
                var c = new Vector3Int(Mathf.FloorToInt(p.x / WeldDistance), Mathf.FloorToInt(p.y / WeldDistance), Mathf.FloorToInt(p.z / WeldDistance));
                for (int dx = -1; dx <= 1; dx++)
                    for (int dy = -1; dy <= 1; dy++)
                        for (int dz = -1; dz <= 1; dz++)
                            if (buckets.TryGetValue(c + new Vector3Int(dx, dy, dz), out List<int> list))
                                foreach (int id in list)
                                    if ((positions[id] - p).sqrMagnitude < WeldDistance * WeldDistance) return id;
                if (!buckets.TryGetValue(c, out List<int> own)) buckets.Add(c, own = new List<int>());
                own.Add(positions.Count);
                positions.Add(p);
                return positions.Count - 1;
            }

            var directed = new Dictionary<(int, int), int>();
            foreach (KeyValuePair<string, Mesh> cell in cells)
            {
                Vector3[] vertices = cell.Value.vertices;
                var ids = new int[vertices.Length];
                for (int i = 0; i < vertices.Length; i++) ids[i] = Id(vertices[i]);
                for (int sub = 0; sub < cell.Value.subMeshCount; sub++)
                {
                    int[] triangles = cell.Value.GetTriangles(sub);
                    for (int t = 0; t < triangles.Length; t += 3)
                    {
                        int a = ids[triangles[t]], b = ids[triangles[t + 1]], c = ids[triangles[t + 2]];
                        report.Triangles++;
                        if (a == b || b == c || a == c) { report.Degenerate++; continue; }
                        foreach ((int, int) edge in new[] { (a, b), (b, c), (c, a) })
                        {
                            directed.TryGetValue(edge, out int count);
                            directed[edge] = count + 1;
                        }
                    }
                }
            }

            var boundary = new List<(int From, int To)>();
            foreach (KeyValuePair<(int, int), int> edge in directed)
            {
                if (edge.Value > 1)
                {
                    report.SameDirection++;
                    if (report.FirstSame.Length == 0) report.FirstSame = positions[edge.Key.Item1] + " - " + positions[edge.Key.Item2] + " x" + edge.Value;
                }
                directed.TryGetValue((edge.Key.Item2, edge.Key.Item1), out int back);
                if (edge.Value + back > 2) report.NonManifold++;
                if (edge.Value > 1 || edge.Value + back > 2) report.Doubled.Add((positions[edge.Key.Item1], positions[edge.Key.Item2]));
                if (back == 0) boundary.Add((edge.Key.Item1, edge.Key.Item2));
            }

            // Boundary edges that a vertex of another edge splits (a T-junction) become chains of sub-edges; an edge is open when
            // some sub-edge has no opposite partner among the boundary sub-edges.
            var onBoundary = new HashSet<int>();
            foreach ((int from, int to) in boundary) { onBoundary.Add(from); onBoundary.Add(to); }
            var chains = new List<List<(int, int)>>();
            var useCount = new Dictionary<(int, int), int>();
            foreach ((int from, int to) in boundary)
            {
                Vector3 a = positions[from], b = positions[to], ab = b - a;
                var between = new List<(float T, int Id)>();
                foreach (int id in onBoundary)
                {
                    if (id == from || id == to) continue;
                    float t = Vector3.Dot(positions[id] - a, ab) / ab.sqrMagnitude;
                    if (t <= 0f || t >= 1f) continue;
                    if ((positions[id] - (a + ab * t)).magnitude < WeldDistance) between.Add((t, id));
                }
                between.Sort((x, y) => x.T.CompareTo(y.T));
                var chain = new List<(int, int)>();
                int previous = from;
                foreach ((float _, int id) in between) { chain.Add((previous, id)); previous = id; }
                chain.Add((previous, to));
                chains.Add(chain);
                foreach ((int, int) sub in chain) { useCount.TryGetValue(sub, out int n); useCount[sub] = n + 1; }
            }
            foreach (List<(int, int)> chain in chains)
            {
                bool sealedEdge = chain.All(sub => useCount.TryGetValue((sub.Item2, sub.Item1), out int n) && n > 0);
                if (!sealedEdge)
                {
                    report.Open++;
                    if (report.FirstOpen.Length == 0) report.FirstOpen = positions[chain[0].Item1] + " - " + positions[chain[chain.Count - 1].Item2];
                    if (report.OpenEdges.Count < 40) report.OpenEdges.Add(positions[chain[0].Item1].ToString("F4") + " - " + positions[chain[chain.Count - 1].Item2].ToString("F4"));
                }
                else if (chain.Count > 1) report.TJunctions++;
            }
            return report;
        }

        // The cell meshes without the gate markers: a marker is a slab with no underside that lies against the castle, so its open foot is
        // no seam of the castle. It hid behind the foot edges of the procedural walls beside it, which happen to have the same ends.
        // The tower columns of story 045 belong to the castle, without the crenels of their crowns: those stand with an open foot in the ring,
        // as the walls' crenels do, and CheckTowerCaps finds each foot inside it. The caller destroys `copies`.
        private static List<KeyValuePair<string, Mesh>> CastleMeshes(DualCastleView view, DualWallModuleSet set, out List<Mesh> copies)
        {
            copies = new List<Mesh>();
            var cells = new List<KeyValuePair<string, Mesh>>();
            foreach ((string name, Mesh mesh, string[] materials) in DrawnCells(view))
            {
                int marker = Array.IndexOf(materials, "Dual Gate marker");
                Mesh castle = mesh;
                if (marker >= 0)
                {
                    castle = UnityEngine.Object.Instantiate(mesh);
                    castle.SetTriangles(Array.Empty<int>(), marker);
                    copies.Add(castle);
                }
                cells.Add(new KeyValuePair<string, Mesh>(name, castle));
            }
            foreach ((int point, GameObject child, Mesh mesh) in PointObjects(view, "_towers"))
            {
                copies.Add(WithoutCaps(child, mesh, set, true));
                cells.Add(new KeyValuePair<string, Mesh>("tower " + point, copies[copies.Count - 1]));
            }
            return cells;
        }

        // The cells of a bound view with the names of their materials, one per sub-mesh.
        private static IEnumerable<(string Name, Mesh Mesh, string[] Materials)> DrawnCells(DualCastleView view)
        {
            var table = (IDictionary)typeof(DualCastleView).GetField("_cells", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(view);
            foreach (DictionaryEntry entry in table)
            {
                Type type = entry.Value.GetType();
                yield return (entry.Key.ToString(), (Mesh)type.GetField("Mesh").GetValue(entry.Value),
                    ((Renderer)type.GetField("Renderer").GetValue(entry.Value)).sharedMaterials.Select(material => material.name).ToArray());
            }
        }

        private static SeamReport SeamsOf(Sample sample, DualWallModuleSet set, out int authoredTriangles)
        {
            DualCastleView view = BindView(sample, set);
            SeamReport report = Weld(CastleMeshes(view, set, out List<Mesh> copies));
            foreach (Mesh copy in copies) UnityEngine.Object.DestroyImmediate(copy);
            authoredTriangles = report.Triangles;
            Release(view);
            return report;
        }

        // ---- AC-1 ----

        private static void CheckSeams(DualWallModuleSet set)
        {
            foreach (Sample sample in Samples())
            {
                SeamReport procedural = SeamsOf(sample, null, out int proceduralTriangles);
                SeamReport authored = SeamsOf(sample, set, out int authoredTriangles);
                Check(sample.Name + ": procedural baseline has no open edge", 0, procedural.Open);
                Check(sample.Name + ": authored walls have no open edge", 0, authored.Open);
                // The procedural step walls of f0af10c already double a face at a ground step (same-direction and non-manifold
                // edges in the baseline); authored walls must add none.
                int baseline = procedural.SameDirection + procedural.NonManifold;
                if (baseline > 0) Log.AppendLine($"FINDING {sample.Name}: the procedural baseline (f0af10c) has {baseline} same-direction or non-manifold edges at {procedural.FirstSame}");
                Check(sample.Name + ": authored walls add no flipped or doubled face beyond the procedural baseline", true,
                    authored.SameDirection + authored.NonManifold <= baseline);
                Log.AppendLine($"INFO {sample.Name}: procedural {procedural}; authored {authored}; triangles {proceduralTriangles} -> {authoredTriangles}");
            }
        }

        // ---- Story 043 slice 1: stacks on the ground (a separate list, so the stored 042 procedural dump still compares) ----

        // Each layout: name, wall points with their height in blocks, terrain level of a quad column.
        private static IEnumerable<Sample> StackSamples()
        {
            var straight = Enumerable.Range(3, 5).Select(x => (x, 5)).ToList();
            var ell = Enumerable.Range(3, 5).Select(x => (x, 3)).Concat(Enumerable.Range(4, 4).Select(y => (7, y))).ToList();
            var tee = Enumerable.Range(3, 5).Select(x => (x, 3)).Concat(Enumerable.Range(4, 4).Select(y => (5, y))).ToList();
            var ring = new List<(int, int)>();
            for (int y = 3; y <= 7; y++)
                for (int x = 3; x <= 7; x++)
                    if (x == 3 || x == 7 || y == 3 || y == 7) ring.Add((x, y));
            var layouts = new List<(string Name, List<((int X, int Y) Point, int Blocks)> Walls, Func<int, int> Terrain)>();
            foreach (int blocks in StackHeights)
            {
                layouts.Add(($"stack{blocks}-straight", straight.Select(p => (p, blocks)).ToList(), null));
                layouts.Add(($"stack{blocks}-L", ell.Select(p => (p, blocks)).ToList(), null));
                layouts.Add(($"stack{blocks}-T", tee.Select(p => (p, blocks)).ToList(), null));
                layouts.Add(($"stack{blocks}-ring", ring.Select(p => (p, blocks)).ToList(), null));
            }
            layouts.Add(("stairs123", new List<((int, int), int)> { ((3, 5), 1), ((4, 5), 2), ((5, 5), 3), ((6, 5), 2), ((7, 5), 1) }, null));
            layouts.Add(("stack3-step", straight.Select(p => (p, 3)).ToList(), column => column >= 5 ? 1 : 0));
            foreach (bool warped in new[] { false, true })
                foreach (var layout in layouts)
                {
                    GridData grid = SquareGrid(warped, layout.Terrain);
                    var castle = new VertexCastleState(grid, new QuadTopology(grid), new BuildSettings(), KeepId, V(0, 10));
                    var edits = new List<VertexEdit>();
                    foreach (((int x, int y), int blocks) in layout.Walls)
                        for (int level = 0; level < blocks; level++)
                            edits.Add(VertexEdit.Place(new VertexAddress(V(x, y), level), BlockId, 0));
                    castle.ApplyEdits(edits);
                    yield return new Sample { Name = layout.Name + (warped ? "-warped" : "-regular"), Grid = grid, Castle = castle };
                }
        }

        private static void CheckStackSeams(DualWallModuleSet set)
        {
            foreach (Sample sample in StackSamples()) CheckSampleSeams(sample, set);
        }

        // Seams, no doubled faces and the procedural-quarter count (AC-1) of one sample; returns the counts of quarters and quarters on air.
        private static (int Walls, int OnAir) CheckSampleSeams(Sample sample, DualWallModuleSet set)
        {
            SeamReport procedural = SeamsOf(sample, null, out int proceduralTriangles);
            SeamReport authored = SeamsOf(sample, set, out int authoredTriangles);
            // Authored walls add no open edge to those the procedural baseline may have.
            if (procedural.Open > 0) Log.AppendLine($"FINDING {sample.Name}: the procedural baseline has {procedural.Open} open edges, first {procedural.FirstOpen}; authored first {authored.FirstOpen}");
            if (authored.Open > procedural.Open) foreach (string edge in authored.OpenEdges) Log.AppendLine($"OPEN {sample.Name}: {edge}");
            Check(sample.Name + ": authored walls add no open edge beyond the procedural baseline (baseline " + procedural.Open + ")", true, authored.Open <= procedural.Open);
            List<(Vector3 From, Vector3 To)> doubled = authored.DoubledBeyond(procedural);
            Check($"{sample.Name}: flipped or doubled edges of authored walls that are not doubled in the procedural baseline (of {authored.Doubled.Count}, baseline {procedural.Doubled.Count})", 0, doubled.Count);
            if (doubled.Count > 0) Log.AppendLine("  first: " + doubled[0].From.ToString("F3") + " - " + doubled[0].To.ToString("F3"));
            // AC-1: the wall and pier quarters of the drawn cells that the real selection leaves procedural.
            DualCastleView counted = BindView(sample, set);
            (int walls, int fallback, int onAir) = counted.CountWallQuarters();
            (int towers, int towerFallback) = counted.CountTowerBlocks();
            Release(counted);
            Check($"{sample.Name}: wall and pier quarters that stayed procedural (of {walls}, {onAir} on air)", 0, fallback);
            if (towers > 0) Check($"{sample.Name}: tower blocks that stayed procedural (of {towers})", 0, towerFallback);
            Log.AppendLine($"INFO {sample.Name}: procedural {procedural}; authored {authored}; triangles {proceduralTriangles} -> {authoredTriangles}");
            return (walls, onAir);
        }

        // ---- Story 043 slice 2: walls and piers over air ----

        // Name, edits (the keep stands at (0, 10) unless the layout says otherwise).
        private static IEnumerable<(string Name, (int X, int Y) Keep, List<VertexEdit> Edits)> AirLayouts()
        {
            List<VertexEdit> All(params List<VertexEdit>[] lists) => lists.SelectMany(l => l).ToList();
            yield return ("bridge-short", (0, 10), All(Column(3, 5, 0, 3), Column(6, 5, 0, 3), Row(4, 5, 5, 2, 3)));
            yield return ("bridge-piers", (0, 10), All(Column(2, 5, 0, 3), Column(8, 5, 0, 3), Row(3, 7, 5, 2, 3)));
            yield return ("overhang-outer", (0, 10), All(Column(5, 5, 0, 2), Column(6, 5, 1, 2), Column(5, 6, 1, 2), Column(6, 6, 1, 2)));
            yield return ("overhang-inner", (0, 10), All(Column(5, 5, 0, 2), Column(6, 5, 0, 2), Column(5, 6, 0, 2), Column(6, 6, 1, 2)));
            yield return ("crossing", (0, 10), All(Row(3, 7, 5, 0, 1), Row(5, 5, 3, 0, 3), Row(5, 5, 4, 0, 3), Row(5, 5, 6, 0, 3), Row(5, 5, 7, 0, 3)));
            yield return ("stack-tower", (0, 10), All(Row(3, 7, 5, 0, 3), Column(5, 5, 3, 5)));
            yield return ("stack-house", (0, 10), All(Row(3, 7, 5, 0, 3), Row(3, 5, 6, 0, 1), Row(3, 5, 7, 0, 1), Row(3, 5, 8, 0, 1)));
            yield return ("stack-gatehouse", (0, 10), All(Row(3, 3, 5, 0, 3), Row(7, 7, 5, 0, 3), Row(4, 4, 5, 0, 4), Row(6, 6, 5, 0, 4)));
            yield return ("stack-keep", (8, 5), Row(3, 7, 5, 0, 3));
            yield return ("stack-border", (0, 10), Row(3, 7, 0, 0, 3));
        }

        private static IEnumerable<Sample> AirSamples()
        {
            foreach (bool warped in new[] { false, true })
                foreach (var layout in AirLayouts())
                {
                    GridData grid = SquareGrid(warped, null);
                    var castle = new VertexCastleState(grid, new QuadTopology(grid), new BuildSettings(), KeepId, V(layout.Keep.X, layout.Keep.Y));
                    castle.ApplyEdits(layout.Edits);
                    yield return new Sample { Name = layout.Name + (warped ? "-warped" : "-regular"), Grid = grid, Castle = castle };
                }
        }

        private static int CountShape(Sample sample, CellShape shape) =>
            sample.Castle.Blocks.Count(block => sample.Castle.Classify(block.Key) == shape);

        private static void CheckAirSeams(DualWallModuleSet set)
        {
            foreach (Sample sample in AirSamples())
            {
                (int walls, int onAir) = CheckSampleSeams(sample, set);
                int columns = sample.Castle.Columns.Count, towers = CountShape(sample, CellShape.Tower), houses = CountShape(sample, CellShape.House);
                bool gatehouse = VertexClassifier.TryGetGatehouse(sample.Castle, new VertexAddress(V(5, 5), 0), out int _, out int _, out int _, out int _);
                Log.AppendLine($"INFO {sample.Name} contents: {walls} wall quarters, {onAir} on air, {columns} pier columns, {towers} tower points, {houses} house points, gatehouse {gatehouse}");
                string name = sample.Name;
                if (name.StartsWith("bridge") || name.StartsWith("overhang")) Check(name + ": has wall quarters on air", true, onAir > 0);
                if (name.StartsWith("bridge-short")) Check(name + ": has no piers", 0, columns);
                if (name.StartsWith("bridge-piers")) Check(name + ": has piers", true, columns > 0);
                if (name.StartsWith("stack-tower")) Check(name + ": has a tower point", true, towers > 0);
                if (name.StartsWith("stack-house")) Check(name + ": has a house point", true, houses > 0);
                if (name.StartsWith("stack-gatehouse")) Check(name + ": has a gatehouse", true, gatehouse);
                if (name.StartsWith("stack-keep")) Check(name + ": has the keep", true, sample.Castle.Contains(sample.Castle.KeepVertex));
                if (name.StartsWith("crossing")) Check(name + ": has a high wall crossing a low one", true, sample.Castle.Contains(new VertexAddress(V(5, 3), 2)) && sample.Castle.Contains(new VertexAddress(V(5, 5), 0)) && !sample.Castle.Contains(new VertexAddress(V(5, 5), 1)));
            }
        }

        // AC-3 for undersides: a bevelled underside piece pulled inward must open an edge.
        private static void CheckUndersideMismatch(DualWallModuleSet set)
        {
            DualWallModuleSet bad = Clone(set, (code, top, mesh) =>
            {
                bool underside = !top && (code & DualWallModuleSet.CoveredBit) == 0 && (code & DualWallModuleSet.NextFeatureBit) != 0 &&
                    (code & DualWallModuleSet.PreviousBit) == 0;
                if (!underside) return mesh;
                Mesh copy = UnityEngine.Object.Instantiate(mesh);
                Vector3[] vertices = copy.vertices;
                for (int i = 0; i < vertices.Length; i++)
                    if (vertices[i].y < 0.01f) vertices[i].x = Mathf.Max(0f, vertices[i].x - MismatchPull);
                copy.vertices = vertices;
                return copy;
            });
            foreach (Sample sample in AirSamples())
            {
                if (!sample.Name.StartsWith("bridge-piers")) continue;
                SeamReport report = SeamsOf(sample, bad, out int _);
                Check(sample.Name + ": the seam check catches a mismatched underside piece (open edges found)", true, report.Open > 0);
            }
        }

        // AC-5 for a bridge and an overhang: place, undo, redo, remove, an edit while the cut is down, the cut moved.
        private static void CheckAirLiveUpdates(DualWallModuleSet set)
        {
            LiveCases("bridge", set, All2(Column(3, 5, 0, 3), Column(6, 5, 0, 3), Row(4, 5, 5, 2, 3)),
                Column(4, 6, 2, 3), new VertexAddress(V(5, 5), 2), Column(5, 6, 2, 3));
            LiveCases("overhang", set, All2(Column(5, 5, 0, 2), Column(6, 5, 0, 2), Column(5, 6, 0, 2), Column(6, 6, 1, 2)),
                Column(7, 6, 1, 2), new VertexAddress(V(6, 6), 1), Column(6, 7, 1, 2));
        }

        // AC-5 for a siege and a load: a stacked wall and a bridge on piers lose blocks the way the health model destroys them
        // (no undo history, unsupported blocks fall, a broken pier stays broken), then the castle is restored from its snapshot.
        private static void CheckSiegeLiveUpdates(DualWallModuleSet set)
        {
            Sample sample = LiveSample("live-siege", _ => All2(Row(2, 6, 2, 0, 3), Column(1, 5, 0, 3), Column(8, 5, 0, 3), Row(2, 7, 5, 2, 3)));
            DualCastleView live = BindView(sample, set);
            VertexCastleSnapshot before = sample.Castle.Capture();
            VertexAddress pier = sample.Castle.Columns.First(c => c.Level == 0);
            Log.AppendLine($"INFO live-siege: {sample.Castle.Blocks.Count()} blocks, {sample.Castle.Columns.Count} pier columns before the siege");
            sample.Castle.BeginSiege();
            CompareLive("siege: started", live, sample, set);
            sample.Castle.TryDemolish(new VertexAddress(V(4, 2), 2));
            CompareLive("siege: the top of a stack destroyed", live, sample, set);
            sample.Castle.TryDemolish(new VertexAddress(V(3, 2), 0));
            int fallen = sample.Castle.CollapseUnsupported();
            CompareLive("siege: the foot of a stack destroyed", live, sample, set);
            int blocks = sample.Castle.Blocks.Count();
            bool broken = sample.Castle.BreakColumn(pier.VertexIndex);
            Check("siege: a pier of the bridge broke", true, broken);
            CompareLive("siege: a pier broken", live, sample, set);
            Log.AppendLine($"INFO live-siege: {fallen} more blocks fell with the foot, {blocks - sample.Castle.Blocks.Count()} with the pier");
            sample.Castle.EndSiege();
            CompareLive("siege: ended", live, sample, set);
            Check("load: the snapshot changed the castle", true, sample.Castle.Restore(before));
            CompareLive("load: the castle restored from its snapshot", live, sample, set);
            Release(live);
        }

        private static List<VertexEdit> All2(params List<VertexEdit>[] lists) => lists.SelectMany(l => l).ToList();

        private static void LiveCases(string label, DualWallModuleSet set, List<VertexEdit> build, List<VertexEdit> place,
            VertexAddress remove, List<VertexEdit> whileCut, Func<int, int> terrain = null)
        {
            Sample sample = LiveSample("live-" + label, _ => build, terrain);
            sample.Castle.SetBatter(GameBatter());
            DualCastleView live = BindView(sample, set);
            sample.Castle.ApplyEdits(place);
            CompareLive(label + ": place", live, sample, set);
            sample.Castle.Undo();
            CompareLive(label + ": undo", live, sample, set);
            sample.Castle.Redo();
            CompareLive(label + ": redo", live, sample, set);
            sample.Castle.ApplyEdits(new[] { VertexEdit.Remove(remove) });
            CompareLive(label + ": remove", live, sample, set);
            live.Cutaway.Set(1);
            CompareLive(label + ": cut at level 1", live, sample, set);
            sample.Castle.ApplyEdits(whileCut);
            CompareLive(label + ": edit while the cut is at level 1", live, sample, set);
            live.Cutaway.Set(0);
            CompareLive(label + ": cut lowered to level 0", live, sample, set);
            live.Cutaway.Toggle(2);
            CompareLive(label + ": cut removed", live, sample, set);
            Release(live);
        }

        // AC-3 for the level joint: a covered top piece pulled inward must open an edge in a stack.
        private static void CheckJointMismatch(DualWallModuleSet set)
        {
            DualWallModuleSet bad = Clone(set, (code, top, mesh) =>
            {
                if ((code & (DualWallModuleSet.NextBit | DualWallModuleSet.PreviousBit)) != DualWallModuleSet.NextBit || !top || (code & DualWallModuleSet.CoveredBit) == 0) return mesh;
                Mesh copy = UnityEngine.Object.Instantiate(mesh);
                Vector3[] vertices = copy.vertices;
                for (int i = 0; i < vertices.Length; i++)
                    if (vertices[i].y > 0.99f) vertices[i].x = Mathf.Max(0f, vertices[i].x - MismatchPull);
                copy.vertices = vertices;
                return copy;
            });
            foreach (Sample sample in StackSamples())
            {
                if (!sample.Name.StartsWith("stack2-straight")) continue;
                SeamReport report = SeamsOf(sample, bad, out int _);
                Check(sample.Name + ": the seam check catches a mismatched piece in a level joint (open edges found)", true, report.Open > 0);
            }
        }

        // ---- AC-5: live updates equal a full rebuild (story 043) ----

        // A view bound after the cut is set, so every cell is drawn with the cut in place (a full rebuild).
        private static DualCastleView BindFresh(Sample sample, DualWallModuleSet set, int cut)
        {
            var parent = new GameObject("Wall seam board");
            var view = new GameObject("Wall seam view").AddComponent<DualCastleView>();
            var serialized = new SerializedObject(view);
            serialized.FindProperty("_wallModules").objectReferenceValue = set;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            if (cut != int.MaxValue) view.Cutaway.Set(cut);
            view.Bind(sample.Grid, sample.Castle, AssetDatabase.LoadAssetAtPath<BlockPalette>(PalettePath),
                new BuildSettings().BlockHeight, parent.transform);
            return view;
        }

        private static void CompareLive(string label, DualCastleView live, Sample sample, DualWallModuleSet set)
        {
            List<string> different = DifferencesFromFresh(live, sample, set, out string counts);
            Check($"AC-9 {label}: live cells, details and flares equal a full rebuild ({counts})", 0, different.Count);
            if (different.Count > 0) Log.AppendLine("  differing: " + string.Join(", ", different.Take(8)));
        }

        private static Sample LiveSample(string name, Func<VertexCastleState, List<VertexEdit>> build, Func<int, int> terrain = null)
        {
            GridData grid = SquareGrid(false, terrain);
            var castle = new VertexCastleState(grid, new QuadTopology(grid), new BuildSettings(), KeepId, V(0, 10));
            castle.ApplyEdits(build(castle));
            return new Sample { Name = name, Grid = grid, Castle = castle };
        }

        private static List<VertexEdit> Column(int x, int y, int from, int to) =>
            Enumerable.Range(from, to - from).Select(level => VertexEdit.Place(new VertexAddress(V(x, y), level), BlockId, 0)).ToList();

        private static List<VertexEdit> Row(int fromX, int toX, int y, int from, int to) =>
            Enumerable.Range(fromX, toX - fromX + 1).SelectMany(x => Column(x, y, from, to)).ToList();

        private static List<VertexEdit> Row(int fromX, int toX, int y, int blocks) =>
            Enumerable.Range(fromX, toX - fromX + 1).SelectMany(x => Column(x, y, 0, blocks)).ToList();

        private static void CheckLiveUpdates(DualWallModuleSet set)
        {
            // Place, remove, undo and redo in a stack.
            Sample stack = LiveSample("live-stack", _ => Row(3, 7, 5, 2));
            DualCastleView live = BindView(stack, set);
            stack.Castle.ApplyEdits(Column(5, 5, 2, 3));
            CompareLive("a block placed on a stack", live, stack, set);
            stack.Castle.ApplyEdits(new[] { VertexEdit.Remove(new VertexAddress(V(5, 5), 2)) });
            CompareLive("a block removed from a stack", live, stack, set);
            stack.Castle.ApplyEdits(Column(5, 6, 0, 2));
            CompareLive("a stack placed beside a stack", live, stack, set);
            stack.Castle.Undo();
            CompareLive("undo", live, stack, set);
            stack.Castle.Redo();
            CompareLive("redo", live, stack, set);
            Release(live);

            // The cut moves after an edit made while it was down (a cell above the cut was drawn with a procedural level below it).
            Sample cut = LiveSample("live-cut", _ => Row(3, 7, 5, 2));
            live = BindView(cut, set);
            live.Cutaway.Set(0);
            cut.Castle.ApplyEdits(Column(8, 5, 0, 2));
            CompareLive("a wall block placed beside a stack while the cut is at level 0", live, cut, set);
            live.Cutaway.Toggle(1);
            CompareLive("the cut removed after that edit", live, cut, set);
            live.Cutaway.Set(1);
            cut.Castle.ApplyEdits(new[] { VertexEdit.Remove(new VertexAddress(V(8, 5), 1)) });
            live.Cutaway.Set(0);
            CompareLive("the cut lowered after an edit", live, cut, set);
            Release(live);

            // A deck on a tower held up by a pier: removing the middle deck block changes the far one from Wall to Tower.
            Sample deck = LiveSample("live-pier", _ =>
            {
                List<VertexEdit> edits = Column(5, 5, 0, 4);
                for (int x = 6; x <= 8; x++) edits.AddRange(Column(x, 5, 3, 4));
                return edits;
            });
            Log.AppendLine($"INFO live-pier: {deck.Castle.Columns.Count} pier columns under the deck");
            live = BindView(deck, set);
            deck.Castle.ApplyEdits(new[] { VertexEdit.Remove(new VertexAddress(V(7, 5), 3)) });
            CompareLive("a deck block removed, the far one on a pier changes shape", live, deck, set);
            deck.Castle.ApplyEdits(Column(7, 5, 3, 4));
            CompareLive("that deck block placed again", live, deck, set);
            Release(live);

            // A pier standing on a block whose shape changes.
            Sample onBlock = LiveSample("live-pier-on-block", _ =>
            {
                List<VertexEdit> edits = Column(5, 5, 0, 3);
                edits.AddRange(Column(8, 5, 0, 1));
                for (int x = 6; x <= 8; x++) edits.AddRange(Column(x, 5, 2, 3));
                return edits;
            });
            Log.AppendLine($"INFO live-pier-on-block: {onBlock.Castle.Columns.Count} pier columns");
            live = BindView(onBlock, set);
            onBlock.Castle.ApplyEdits(Column(9, 5, 0, 1));
            CompareLive("a block beside the block under a pier", live, onBlock, set);
            onBlock.Castle.ApplyEdits(new[] { VertexEdit.Remove(new VertexAddress(V(9, 5), 0)) });
            CompareLive("that block removed again", live, onBlock, set);
            Release(live);
        }

        // ---- AC-2: a piece that does not match its neighbours must be caught ----

        private static DualWallModuleSet Clone(DualWallModuleSet set, Func<int, bool, Mesh, Mesh> replace, bool useAuthored = true)
        {
            DualWallModuleSet clone = UnityEngine.Object.Instantiate(set);
            var serialized = new SerializedObject(clone);
            SerializedProperty entries = serialized.FindProperty("_entries");
            for (int i = entries.arraySize - 1; i >= 0; i--)
            {
                SerializedProperty entry = entries.GetArrayElementAtIndex(i);
                int slot = entry.FindPropertyRelative("Slot").intValue;
                bool top = slot >= DualWallModuleSet.TopFlag;
                SerializedProperty meshProperty = entry.FindPropertyRelative("Mesh");
                var mesh = meshProperty.objectReferenceValue as Mesh;
                if (mesh != null) meshProperty.objectReferenceValue = replace(slot & (DualWallModuleSet.CodeCount - 1), top, mesh);
            }
            serialized.FindProperty("_useAuthoredWall").boolValue = useAuthored;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            clone.InvalidateCache();
            return clone;
        }

        private static void CheckMismatch(DualWallModuleSet set)
        {
            // The top ring of every uncovered top piece with a next wall is pulled inward: the piece is still closed on its own planes
            // (the importer would accept it) but no longer meets its neighbours.
            DualWallModuleSet bad = Clone(set, (code, top, mesh) =>
            {
                if ((code & (DualWallModuleSet.NextBit | DualWallModuleSet.PreviousBit)) != DualWallModuleSet.NextBit || !top || (code & DualWallModuleSet.CoveredBit) != 0) return mesh;
                Mesh copy = UnityEngine.Object.Instantiate(mesh);
                Vector3[] vertices = copy.vertices;
                for (int i = 0; i < vertices.Length; i++)
                    if (vertices[i].y > 0.99f) vertices[i].x = Mathf.Max(0f, vertices[i].x - MismatchPull);
                copy.vertices = vertices;
                return copy;
            });
            foreach (Sample sample in Samples())
            {
                if (sample.Name != "straight-regular" && sample.Name != "straight-warped") continue;
                SeamReport report = SeamsOf(sample, bad, out int _);
                Check(sample.Name + ": the seam check catches a mismatched piece (open edges found)", true, report.Open > 0);
                Log.AppendLine($"INFO {sample.Name} with the mismatched piece: {report}");
            }
        }

        // A set with a missing piece is unusable as a whole (every wall procedural, one warning), so no seam can open between cells.
        private static void CheckMissingPiece(DualWallModuleSet set)
        {
            DualWallModuleSet holey = Clone(set, (code, top, mesh) =>
                !top && (code & (DualWallModuleSet.NextBit | DualWallModuleSet.PreviousBit)) == DualWallModuleSet.NextBit ? null : mesh);
            Check("a set with a missing piece is reported unusable", false, holey.IsUsable);
            foreach (Sample sample in Samples())
            {
                if (sample.Name.StartsWith("ring2") || sample.Name.StartsWith("towerhouse") || sample.Name.StartsWith("keepbeside")) continue;
                SeamReport report = SeamsOf(sample, holey, out int triangles);
                SeamsOf(sample, null, out int proceduralTriangles);
                Check($"{sample.Name} with missing pieces: no open edge", 0, report.Open);
                Check($"{sample.Name} with missing pieces: drawn as the procedural castle", proceduralTriangles, triangles);
            }
        }

        // ---- AC-6 ----

        private static void CheckProceduralReference(DualWallModuleSet set)
        {
            if (!File.Exists(ReferencePath)) { Check("reference dump of f0af10c exists at " + ReferencePath, true, false); return; }
            string[] reference = File.ReadAllLines(ReferencePath);
            DualWallModuleSet off = Clone(set, (code, top, mesh) => mesh, false);
            foreach ((string label, DualWallModuleSet used) in new[] { ("no module set", (DualWallModuleSet)null), ("module set with authored walls off", off) })
            {
                List<string> now = DumpLines(used);
                int different = 0;
                for (int i = 0; i < Math.Max(now.Count, reference.Length); i++)
                    if (i >= now.Count || i >= reference.Length || now[i] != reference[i])
                    {
                        if (different++ < 3) Log.AppendLine($"  differs at line {i}: now '{(i < now.Count ? now[i] : "-")}' reference '{(i < reference.Length ? reference[i] : "-")}'");
                    }
                Check($"AC-6 {label}: cell meshes equal the f0af10c dump ({reference.Length} cells)", 0, different);
            }
        }

        /// <summary>
        /// Build the Siege preview scene as saved, without regenerating it as <c>SiegePreviewBuild.BuildPreviewPlayer</c> does, into
        /// <c>Builds/SiegePreview</c> for the story's screenshots.
        /// </summary>
        public static void BuildSiegePlayer() => BuildSiegePlayer("Builds/SiegePreview/SiegePreview.exe");

        /// <summary>As <see cref="BuildSiegePlayer()"/> with authored walls off, into <c>Builds/SiegePreviewWallsOff</c>, for the comparison screenshot.</summary>
        public static void BuildSiegePlayerWallsOff()
        {
            var serialized = new SerializedObject(AssetDatabase.LoadAssetAtPath<DualWallModuleSet>(SetPath));
            SerializedProperty authored = serialized.FindProperty("_useAuthoredWall");
            bool before = authored.boolValue;
            void Use(bool value)
            {
                authored.boolValue = value;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                AssetDatabase.SaveAssets();
            }
            try
            {
                Use(false);
                BuildSiegePlayer("Builds/SiegePreviewWallsOff/SiegePreview.exe");
            }
            finally { Use(before); }
        }

        private static void BuildSiegePlayer(string path)
        {
            var options = new BuildPlayerOptions
            {
                scenes = new[] { "Assets/Scripts/Siege/SiegePreview.unity" },
                locationPathName = path,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            };
            BuildReport report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result != BuildResult.Succeeded) throw new InvalidOperationException("Siege player build failed: " + report.summary.result);
        }
    }
}
