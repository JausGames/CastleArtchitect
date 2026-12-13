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
    /// mismatched piece; a missing piece is reported; AC-6 compares the procedural meshes with a dump of commit f0af10c; AC-7
    /// records rebuild time and draw calls. Writes <c>validation.log</c> in the evidence folder and throws if a check failed.
    /// An open edge is a welded edge used by one triangle that no other edge covers; an edge split by a collinear vertex of a
    /// neighbour (a T-junction) is sealed in space and counted separately, not exempted.
    /// </summary>
    public static class WallSeamValidation
    {
        private const string Folder = "production/qa/evidence/story-042-bevelled-wall-proof";
        private const string ReferencePath = Folder + "/procedural-reference-f0af10c.txt";
        private const float WeldDistance = 1e-4f;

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
            Directory.CreateDirectory(Folder);
            File.WriteAllText(Folder + "/validation.log", "RESULT FAIL: the run stopped before its end");
            Log.AppendLine("Story 042 wall seams: WallSeamValidation.Run() " + DateTime.Now.ToString("yyyy-MM-dd HH:mm"));
            var set = AssetDatabase.LoadAssetAtPath<DualWallModuleSet>(SetPath);
            set.InvalidateCache(); // a re-import in an open editor keeps the references, so the cache could hold the old pieces
            Check("the wall module set is complete and authored walls are on", true, set.IsUsable);
            bool logging = UnityEngine.Debug.unityLogger.logEnabled;
            try
            {
                CheckSeams(set);
                CheckMismatch(set);
                CheckMissingPiece(set);
                CheckProceduralReference(set);
                Measure(set);
            }
            finally
            {
                UnityEngine.Debug.unityLogger.logEnabled = logging;
                EditorUtility.UnloadUnusedAssetsImmediate();
            }
            Log.AppendLine(_failures == 0 ? "RESULT PASS" : "RESULT FAIL: " + _failures + " check(s)");
            File.WriteAllText(Folder + "/validation.log", Log.ToString());
            UnityEngine.Debug.Log(Log.ToString());
            if (_failures > 0) throw new InvalidOperationException("Wall seam validation failed, see " + Folder + "/validation.log");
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
                }
                else if (chain.Count > 1) report.TJunctions++;
            }
            return report;
        }

        private static SeamReport SeamsOf(Sample sample, DualWallModuleSet set, out int authoredTriangles)
        {
            DualCastleView view = BindView(sample, set);
            List<KeyValuePair<string, Mesh>> cells = CellMeshes(view);
            SeamReport report = Weld(cells);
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

        // ---- AC-2: a piece that does not match its neighbours must be caught ----

        private static DualWallModuleSet Clone(DualWallModuleSet set, Func<int, bool, Mesh, Mesh> replace, bool useAuthored = true)
        {
            DualWallModuleSet clone = UnityEngine.Object.Instantiate(set);
            var serialized = new SerializedObject(clone);
            SerializedProperty slots = serialized.FindProperty("_pieces");
            for (int code = 0; code < DualWallModuleSet.CodeCount; code++)
                foreach (bool top in new[] { false, true })
                {
                    SerializedProperty slot = slots.GetArrayElementAtIndex(DualWallModuleSet.Slot(top, code));
                    var mesh = slot.objectReferenceValue as Mesh;
                    if (mesh != null) slot.objectReferenceValue = replace(code, top, mesh);
                }
            serialized.FindProperty("_useAuthoredWall").boolValue = useAuthored;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            clone.InvalidateCache();
            return clone;
        }

        private static void CheckMismatch(DualWallModuleSet set)
        {
            const int Straight = DualWallModuleSet.NextBit | DualWallModuleSet.NextEdgeBit | DualWallModuleSet.NextCentreBit;
            // The top ring of the straight next-wall piece is pulled inward: the piece is still closed on its own planes
            // (the importer would accept it) but no longer meets its neighbours.
            DualWallModuleSet bad = Clone(set, (code, top, mesh) =>
            {
                if (code != Straight || !top) return mesh;
                Mesh copy = UnityEngine.Object.Instantiate(mesh);
                Vector3[] vertices = copy.vertices;
                for (int i = 0; i < vertices.Length; i++)
                    if (vertices[i].y > 0.99f) vertices[i].x = Mathf.Max(0f, vertices[i].x - 0.15f);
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
                code == (DualWallModuleSet.NextBit | DualWallModuleSet.NextEdgeBit | DualWallModuleSet.NextCentreBit) ||
                code == (DualWallModuleSet.PreviousBit | DualWallModuleSet.PreviousEdgeBit | DualWallModuleSet.PreviousCentreBit) ? null : mesh);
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

        // ---- AC-7 ----

        private static void Measure(DualWallModuleSet set)
        {
            const int repeats = 10;
            foreach ((string label, DualWallModuleSet used) in new[] { ("procedural (before)", (DualWallModuleSet)null), ("authored (after)", set) })
            {
                Sample sample = Samples().First(s => s.Name == "ring-regular");
                // A fresh castle each repeat is not needed: Bind redraws every cell of the same castle.
                var times = new List<double>();
                int cellCount = 0, subMeshes = 0, vertices = 0, triangles = 0;
                for (int i = 0; i < repeats + 1; i++)
                {
                    Stopwatch watch = Stopwatch.StartNew();
                    DualCastleView view = BindView(sample, used);
                    watch.Stop();
                    if (i > 0) times.Add(watch.Elapsed.TotalMilliseconds); // the first run compiles and warms up
                    if (i == repeats)
                    {
                        List<KeyValuePair<string, Mesh>> cells = CellMeshes(view);
                        cellCount = cells.Count;
                        foreach (KeyValuePair<string, Mesh> cell in cells)
                        {
                            subMeshes += cell.Value.subMeshCount;
                            vertices += cell.Value.vertexCount;
                            for (int s = 0; s < cell.Value.subMeshCount; s++) triangles += (int)cell.Value.GetIndexCount(s) / 3;
                        }
                    }
                    Release(view);
                }
                // One edit: a wall point added and removed beside the ring while a view follows the castle.
                DualCastleView following = BindView(sample, used);
                var edit = new List<double>();
                for (int i = 0; i < repeats; i++)
                {
                    var point = new VertexAddress(V(1 + i % 5, 1), 0);
                    Stopwatch watch = Stopwatch.StartNew();
                    sample.Castle.ApplyEdits(new[] { VertexEdit.Place(point, BlockId, 0) });
                    watch.Stop();
                    edit.Add(watch.Elapsed.TotalMilliseconds);
                    sample.Castle.ApplyEdits(new[] { VertexEdit.Remove(point) });
                }
                Release(following);
                times.Sort();
                edit.Sort();
                Log.AppendLine($"AC-7 {label}, single-level ring on the regular 11x11 grid: full rebuild median {times[times.Count / 2]:F2} ms (min {times[0]:F2}, max {times[times.Count - 1]:F2}, {repeats} runs); " +
                    $"one block placed (state + view) median {edit[edit.Count / 2]:F2} ms; cell meshes {cellCount}, sub-meshes (one draw call each, upper bound) {subMeshes}, vertices {vertices}, triangles {triangles}");
            }
        }

        /// <summary>
        /// Build the Siege preview scene as saved, without regenerating it as <c>SiegePreviewBuild.BuildPreviewPlayer</c> does, into
        /// <c>Builds/SiegePreview</c> for the story's screenshots.
        /// </summary>
        public static void BuildSiegePlayer()
        {
            var options = new BuildPlayerOptions
            {
                scenes = new[] { "Assets/Scripts/Siege/SiegePreview.unity" },
                locationPathName = "Builds/SiegePreview/SiegePreview.exe",
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            };
            BuildReport report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result != BuildResult.Succeeded) throw new InvalidOperationException("Siege player build failed: " + report.summary.result);
        }
    }
}
