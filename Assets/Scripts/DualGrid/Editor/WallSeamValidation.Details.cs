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
using CastleArchitect.Siege;
using UnityEditor;
using UnityEngine;

namespace CastleArchitect.DualGrid.Editor
{
    /// <summary>
    /// Story 044 checks (<c>production/epics/castle-architect/story-044-bevelled-wall-details.md</c>): what the view draws compared with
    /// dumps of commit c4f2b1b (AC-7), live updates of cells, details and flares against a full rebuild (AC-9), and timings on
    /// two 24-point rings with every mesh counted (AC-10), and the crenel pieces: none left procedural (AC-1), none overlapping and
    /// bevels at their modelled size on every cell (AC-2).
    /// </summary>
    public static partial class WallSeamValidation
    {
        private const string WaveDataPath = "Assets/Data/Waves/WaveData.json";
        private const string ReferenceOffName = "reference-c4f2b1b-walls-off.txt", ReferenceOnName = "reference-c4f2b1b-walls-on.txt";
        private const string GrooveReferencePath = "production/qa/evidence/story-048-house-styles/reference-048-groove-walls-on.txt";
        private static readonly string[] AccessParts = { "crenels", "doors", "stone" }; // the sub-meshes of a wall-walk access mesh

        private static BatterSettings GameBatter() => WaveSet.Parse(File.ReadAllText(WaveDataPath)).Health.Batter;

        // ---- Samples with every wall detail ----

        // Name, edits, dug points. The keep stands at (0, 10); colours vary, so the materials of crenels and flares are compared too.
        private static IEnumerable<(string Name, List<VertexEdit> Edits, int[] Water)> DetailLayouts()
        {
            List<VertexEdit> ring = SquareRing(3, 7, 4), none = new List<VertexEdit>();
            int[] dry = Array.Empty<int>();
            yield return ("batter-ring", ring, dry);
            yield return ("batter-ring-tower", All2(ring, Column(3, 5, 4, 6)), dry);
            yield return ("batter-ring-moat", ring, new[] { V(2, 4), V(2, 5), V(2, 6) });
            yield return ("batter-L", All2(Row(3, 7, 3, 0, 4), Row(7, 7, 4, 0, 4), Row(7, 7, 5, 0, 4), Row(7, 7, 6, 0, 4)), dry);
            yield return ("batter-T", All2(Row(3, 7, 3, 0, 4), Row(5, 5, 4, 0, 4), Row(5, 5, 5, 0, 4)), dry);
            yield return ("batter-gate", All2(Row(2, 4, 5, 0, 4), Row(6, 8, 5, 0, 4)), dry);
            yield return ("batter-gatehouse", All2(Row(3, 3, 5, 0, 4), Row(7, 7, 5, 0, 4), Row(4, 4, 5, 0, 6), Row(6, 6, 5, 0, 6)), dry);
            yield return ("batter-tower-wall", All2(Row(3, 7, 5, 0, 4), Column(5, 5, 4, 6)), dry);
            yield return ("batter-tower-moat", Column(5, 5, 0, 5), new[] { V(6, 5) });
            yield return ("small-ring", SquareRing(4, 6, 2), dry);
            yield return ("tall-ring", SquareRing(3, 7, 3), dry);
            yield return ("border-end", Row(3, 6, 0, 0, 2), dry);
            yield return ("border-corner", All2(Row(0, 3, 0, 0, 2), Column(0, 1, 0, 2), Column(0, 2, 0, 2)), dry);
            yield return ("border-corner-end", Row(0, 2, 0, 0, 2), dry);
            yield return ("border-across", All2(Column(5, 0, 0, 2), Column(5, 1, 0, 2), Column(5, 2, 0, 2)), dry);
            yield return ("colours", All2(none, Enumerable.Range(3, 5).Select(x => VertexEdit.Place(new VertexAddress(V(x, 5), 0), BlockId, x % 4)).ToList()), dry);
        }

        private static List<VertexEdit> SquareRing(int from, int to, int blocks) =>
            Enumerable.Range(from, to - from + 1).SelectMany(x => Enumerable.Range(from, to - from + 1)
                .Where(y => x == from || x == to || y == from || y == to).SelectMany(y => Column(x, y, 0, blocks))).ToList();

        private static IEnumerable<Sample> DetailSamples()
        {
            BatterSettings batter = GameBatter();
            foreach (bool warped in new[] { false, true })
                foreach ((string name, List<VertexEdit> edits, int[] water) in DetailLayouts())
                {
                    GridData grid = SquareGrid(warped, null);
                    var castle = new VertexCastleState(grid, new QuadTopology(grid), new BuildSettings(), KeepId, V(0, 10));
                    castle.ApplyEdits(edits);
                    castle.SetBatter(batter);
                    castle.ApplyWater(water, true);
                    yield return new Sample { Name = name + (warped ? "-warped" : "-regular"), Grid = grid, Castle = castle };
                }
            foreach (int seed in new[] { 5, 7 }) yield return GeneratedSample(seed, batter);
        }

        // Wandering walls on the game's own irregular, stepped board, from a fixed seed.
        private static Sample GeneratedSample(int seed, BatterSettings batter)
        {
            const int walls = 7, wallPoints = 11, maximumBlocks = 5;
            GridData grid = GridGenerator.Generate(new GridSettings { Seed = seed, TerrainEnabled = true }, Vector2Int.zero);
            int count = grid.Vertices.Count;
            var castle = new VertexCastleState(grid, new QuadTopology(grid), new BuildSettings(), KeepId, count / 2);
            var random = new System.Random(seed);
            for (int wall = 0; wall < walls; wall++)
            {
                int at = random.Next(count), height = random.Next(1, maximumBlocks + 1);
                for (int step = 0; step < wallPoints; step++)
                {
                    castle.ApplyEdits(Enumerable.Range(0, height).Select(level => VertexEdit.Place(new VertexAddress(at, level), BlockId, wall % 4)));
                    int[] around = castle.Topology.GetVertexNeighbors(at);
                    at = around[random.Next(around.Length)];
                }
            }
            castle.SetBatter(batter);
            return new Sample { Name = "generated-" + seed, Grid = grid, Castle = castle };
        }

        // ---- What a view draws ----

        private static IEnumerable<(int Point, GameObject Object, Mesh Mesh)> PointObjects(DualCastleView view, string table)
        {
            var objects = (IDictionary)typeof(DualCastleView).GetField(table, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(view);
            foreach (DictionaryEntry entry in objects)
            {
                Type type = entry.Value.GetType();
                yield return ((int)entry.Key, (GameObject)type.GetField("Object").GetValue(entry.Value), (Mesh)type.GetField("Mesh").GetValue(entry.Value));
            }
        }

        private static string Materials(Renderer renderer) =>
            string.Join(",", renderer.sharedMaterials.Select(material => material.name)) + (renderer.enabled ? "" : " hidden");

        // Every cell, detail, flare and tower column of a view: its exact mesh, its materials and whether it shows.
        private static Dictionary<string, string> Drawn(DualCastleView view)
        {
            var drawn = new Dictionary<string, string>();
            var cells = (IDictionary)typeof(DualCastleView).GetField("_cells", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(view);
            foreach (DictionaryEntry entry in cells)
            {
                Type type = entry.Value.GetType();
                drawn.Add("cell " + entry.Key, HashOf((Mesh)type.GetField("Mesh").GetValue(entry.Value)) + " " +
                    Materials((Renderer)type.GetField("Renderer").GetValue(entry.Value)));
            }
            foreach ((int point, GameObject child, Mesh mesh) in PointObjects(view, "_accessObjects"))
                drawn.Add("detail " + point, HashOf(mesh) + " " + Materials(child.GetComponent<Renderer>()));
            foreach ((int point, GameObject child, Mesh mesh) in PointObjects(view, "_batters"))
                drawn.Add("flare " + point, HashOf(mesh) + " " + Materials(child.GetComponent<Renderer>()));
            foreach ((int point, GameObject child, Mesh mesh) in PointObjects(view, "_towers"))
                drawn.Add("tower " + point, HashOf(mesh) + " " + Materials(child.GetComponent<Renderer>()));
            // Story 049: the authored keep, one object.
            object keep = typeof(DualCastleView).GetField("_keepObject", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(view);
            if (keep != null)
            {
                var keepObject = (GameObject)keep.GetType().GetField("Object").GetValue(keep);
                drawn.Add("keep", HashOf((Mesh)keep.GetType().GetField("Mesh").GetValue(keep)) + " " + Materials(keepObject.GetComponent<Renderer>()));
            }
            return drawn;
        }

        // The names of everything the live view draws differently from a view bound now. A fresh view knows nothing of a siege, so it draws
        // crenels on a walkway under a roof the siege left standing (story 022): those points are left out, as in AccessValidation.
        private static List<string> DifferencesFromFresh(DualCastleView view, Sample sample, DualWallModuleSet set, out string counts)
        {
            DualCastleView rebuilt = BindFresh(sample, set, view.Cutaway.HiddenAbove);
            rebuilt.SetKeepLayout(view.CurrentKeepLayout); // story 049: the same storeys and looks
            Dictionary<string, string> live = Drawn(view), fresh = Drawn(rebuilt);
            Release(rebuilt);
            int Count(string kind) => fresh.Keys.Count(key => key.StartsWith(kind));
            counts = $"{Count("cell")} cells, {Count("detail")} details, {Count("flare")} flares, {Count("tower")} towers" + (fresh.ContainsKey("keep") ? ", the keep" : "");
            var roofs = (DualHouseRoofView)typeof(DualCastleView).GetField("_houseRoofs", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(view);
            // The same goes for the cap of a tower under such a roof (story 045), which CheckCapUnderRuin looks at.
            bool UnderRuin(string key) => (key.StartsWith("detail ") || key.StartsWith("tower ")) && Enumerable.Range(0, sample.Castle.LevelCap).Any(level =>
                roofs.IsUnderRuin(int.Parse(key.Substring(key.IndexOf(' ') + 1)), level));
            return live.Keys.Union(fresh.Keys).Where(key => !UnderRuin(key) &&
                (!live.TryGetValue(key, out string a) || !fresh.TryGetValue(key, out string b) || a != b))
                .OrderBy(key => key, StringComparer.Ordinal).ToList();
        }

        // ---- AC-7: the dumps of commit c4f2b1b ----

        // The triangles of one sub-mesh in drawing order, corner by corner, so the hash does not depend on what else the mesh holds.
        private static string PartLine(Mesh mesh, int part)
        {
            Vector3[] vertices = mesh.vertices, normals = mesh.normals;
            int[] triangles = mesh.GetTriangles(part);
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream))
            {
                foreach (int index in triangles)
                    foreach (Vector3 v in new[] { vertices[index], normals[index] }) { writer.Write(v.x); writer.Write(v.y); writer.Write(v.z); }
                writer.Flush();
                using (SHA256 sha = SHA256.Create())
                    return $"t={triangles.Length / 3} " + BitConverter.ToString(sha.ComputeHash(stream.ToArray())).Replace("-", "").Substring(0, 16);
            }
        }

        private static IEnumerable<Sample> ReferenceSamples() =>
            Samples().Concat(StackSamples()).Concat(AirSamples()).Concat(DetailSamples()).Concat(TowerSamples());

        // One line per cell, crenel part, door part, stone part (stairs and door frames) and flare of every sample castle.
        private static List<string> ReferenceLines(DualWallModuleSet set)
        {
            var lines = new List<string>();
            foreach (Sample sample in ReferenceSamples())
            {
                DualCastleView view = BindView(sample, set);
                foreach (KeyValuePair<string, Mesh> cell in CellMeshes(view))
                    lines.Add($"{sample.Name} cell {cell.Key} v={cell.Value.vertexCount} s={cell.Value.subMeshCount} {HashOf(cell.Value)}");
                foreach ((int point, GameObject _, Mesh mesh) in PointObjects(view, "_accessObjects").OrderBy(entry => entry.Point))
                    for (int part = 0; part < AccessParts.Length; part++)
                        if (mesh.GetIndexCount(part) > 0) lines.Add($"{sample.Name} {AccessParts[part]} {point} {PartLine(mesh, part)}");
                foreach ((int point, GameObject _, Mesh mesh) in PointObjects(view, "_batters").OrderBy(entry => entry.Point))
                    lines.Add($"{sample.Name} flare {point} {PartLine(mesh, 0)}");
                Release(view);
            }
            return lines;
        }

        private static string Argument(string name)
        {
            string value = OptionalArgument(name);
            if (value == null) throw new ArgumentException("Missing command-line argument " + name);
            return value;
        }

        private static string OptionalArgument(string name)
        {
            string[] args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, name);
            return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
        }

        /// <summary>
        /// Write the two reference dumps, authored walls off and on, to the folder after <c>-dumpFolder</c>. Run once, at commit c4f2b1b;
        /// the checks compare with those files.
        /// </summary>
        public static void DumpDetailReferences()
        {
            string folder = Argument("-dumpFolder");
            File.WriteAllLines(folder + "/" + ReferenceOffName, ReferenceLines(null));
            File.WriteAllLines(folder + "/" + ReferenceOnName, ReferenceLines(AssetDatabase.LoadAssetAtPath<DualWallModuleSet>(SetPath)));
        }

        private static void CompareReference(string label, string file, DualWallModuleSet set, Func<string, bool> compared, Func<string, bool> changedFamily = null)
        {
            string[] dumped = File.ReadAllLines(Folder + "/" + file);
            // Story 048 rework 4h gives every wall course groove one fixed world depth (0.006). The cells that draw a groove differ from the
            // dump of c4f2b1b by that depth only (checked by drawing them with the committed pieces and no correction: the dump is reproduced
            // exactly; and by comparing the corners of the old and new triangles: same count, same height, moves of at most one groove depth).
            // Their lines are replaced by the lines of the current drawing, kept in the story's evidence folder.
            if (file == ReferenceOnName && File.Exists(GrooveReferencePath))
            {
                string CellKey(string line) => string.Join(" ", line.Split(' ').Take(3));
                Dictionary<string, string> grooved = File.ReadAllLines(GrooveReferencePath).ToDictionary(CellKey, line => line);
                dumped = dumped.Select(line => grooved.TryGetValue(CellKey(line), out string replaced) ? replaced : line).ToArray();
            }
            // Layouts added after the dump was made have no reference.
            string SampleOf(string line) => line.Substring(0, line.IndexOf(' '));
            var known = new HashSet<string>(dumped.Select(SampleOf));
            List<string> reference = dumped.Where(compared).ToList(), drawn = ReferenceLines(set);
            List<string> now = drawn.Where(line => known.Contains(SampleOf(line)) && compared(line)).ToList();
            Log.AppendLine("INFO layouts newer than the dump, not compared: " + string.Join(", ", drawn.Select(SampleOf).Distinct().Where(name => !known.Contains(name))));
            List<string> different = now.Except(reference).Concat(reference.Except(now)).ToList();
            if (changedFamily != null)
            {
                // Preserve an audit of every changed historical line before applying the topology-derived scope filter.
                // A changed hash never determines the exemption: the castle's House addresses do.
                var acknowledged = different.Where(changedFamily).ToList();
                Log.AppendLine($"INFO historical house audit: {different.Count} differing lines before house filter; " +
                    $"{acknowledged.Count} touch a house or its vertical selector dependency; {different.Count - acknowledged.Count} outside house influence");
                foreach (string line in acknowledged) Log.AppendLine("  house change " + (now.Contains(line) ? "current: " : "reference: ") + line);
                reference = reference.Where(line => !changedFamily(line)).ToList();
                now = now.Where(line => !changedFamily(line)).ToList();
                different = now.Except(reference).Concat(reference.Except(now)).ToList();
                if (now.Count > 0)
                {
                    // A fault planted on a retained key must still be compared, including its mesh hash.
                    string planted = now[0] + " PLANTED-HASH-FAULT";
                    Check("AC-7 historical house filter retains an unrelated planted hash fault", true,
                        compared(planted) && !changedFamily(planted) && !reference.Contains(planted));
                }
            }
            {
                // Pair the differing lines by sample, cell and vertex and sub-mesh counts: a pair with only the hash different is a cell with
                // the same topology whose vertices moved; a line without a partner is a change of shape or of count.
                string KeyOf(string line) => line.Substring(0, line.LastIndexOf(' '));
                var referenceKeys = new HashSet<string>(different.Where(reference.Contains).Select(KeyOf));
                var nowKeys = new HashSet<string>(different.Where(now.Contains).Select(KeyOf));
                int movedOnly = nowKeys.Count(referenceKeys.Contains), other = different.Count - 2 * movedOnly;
                int nonCell = different.Count(line => !line.Contains(" cell "));
                Log.AppendLine($"INFO AC-7 {label}: {different.Count} differing lines, {movedOnly} cells with the same vertex count whose hash changed, {other} lines without such a partner, {nonCell} lines that are not cells");
                string differOut = OptionalArgument("-differOut");
                if (differOut != null && different.Count > 0 && changedFamily != null) File.WriteAllLines(differOut, different.Where(now.Contains));
            }
            foreach (string line in different.Take(4)) Log.AppendLine("  differs: " + line);
            string Count(string kind) => reference.Count(line => line.Contains(" " + kind + " ")) + " " + kind;
            Check($"AC-7 {label} equal the dump of c4f2b1b ({Count("cell")}, {Count("crenels")}, {Count("doors")}, {Count("stone")}, {Count("flare")} meshes)",
                "0 different, " + reference.Count + " lines", different.Count + " different, " + now.Count + " lines");
        }

        private static void CheckDetailReferences(DualWallModuleSet set)
        {
            DualWallModuleSet off = Clone(set, (code, top, mesh) => mesh, false);
            CompareReference("no module set: cells, crenels, doors, stairs and flares", ReferenceOffName, null, _ => true);
            CompareReference("authored walls off: cells, crenels, doors, stairs and flares", ReferenceOffName, off, _ => true);
            // Story 045 redraws the cells at towers, the doors in a tower's face, the feet of battered towers and the wall flares that end at
            // one; every other detail stays as it was.
            var atTowers = new HashSet<string>(ReferenceSamples().SelectMany(CellsAtTowers));
            // Story 046 removes the ground-strip marker in the four cells touching a plain gate and ends adjoining wall crenels.
            // Exclude only those keys from the older wall-detail dump, never the complete gate-bearing sample or authored-off path.
            var atGates = new HashSet<string>();
            if (set.Gates != null)
                foreach (Sample sample in ReferenceSamples())
                    for (int point = 0; point < sample.Castle.Topology.VertexCount; point++)
                        if (sample.Castle.Classify(new VertexAddress(point, 0)) == CellShape.Gate)
                        {
                            foreach (int quad in sample.Castle.Topology.GetVertexQuads(point))
                                atGates.Add($"{sample.Name} cell {new DualCellAddress(quad, 0)} ");
                            foreach (int next in sample.Castle.Topology.GetVertexNeighbors(point))
                                atGates.Add($"{sample.Name} crenels {next} ");
                        }
            // Story 047 changes only cells containing a House quarter, or the cells directly above/below it whose
            // wall-piece selector reads that House as a vertical neighbour. No decorative/access key is exempted.
            // Keep the historical hashes intact; the story-047 exact 3476f0f OFF / ON-AWAY dump covers its newer baseline.
            var atHouses = new HashSet<string>();
            if (set.Houses != null)
                foreach (Sample sample in ReferenceSamples())
                    foreach (var block in sample.Castle.Blocks)
                        if (sample.Castle.Classify(block.Key) == CellShape.House)
                            foreach (int quad in sample.Castle.Topology.GetVertexQuads(block.Key.VertexIndex))
                                for (int level = Math.Max(0, block.Key.Level - 1); level <= block.Key.Level + 1; level++)
                                    atHouses.Add($"{sample.Name} cell {new DualCellAddress(quad, level)} ");
            // Story 049 draws the keep from its own pieces: the cells round its point, on every level, lose its procedural quarter and take its necks.
            var atKeep = new HashSet<string>();
            if (set.Keep != null)
                foreach (Sample sample in ReferenceSamples())
                    foreach (int quad in sample.Castle.Topology.GetVertexQuads(sample.Castle.KeepVertex.VertexIndex))
                        for (int level = 0; level < sample.Castle.LevelCap; level++)
                            atKeep.Add($"{sample.Name} cell {new DualCellAddress(quad, level)} ");
            bool AtKeep(string line) => line.Contains(" cell ") && atKeep.Contains(line.Substring(0, line.IndexOf(" v=", StringComparison.Ordinal) + 1));
            bool AtHouse(string line) => line.Contains(" cell ") && atHouses.Contains(line.Substring(0, line.IndexOf(" v=", StringComparison.Ordinal) + 1));
            bool AtTower(string line) => atTowers.Contains(line.Substring(0, line.IndexOf(line.Contains(" cell ") ? " v=" : " t=", StringComparison.Ordinal) + 1));
            bool AtGate(string line) => atGates.Contains(line.Substring(0, line.IndexOf(line.Contains(" cell ") ? " v=" : " t=", StringComparison.Ordinal) + 1));
            CompareReference($"authored walls on: cells away from towers/gates/houses/the keep, unchanged crenels, stairs and flares ({atTowers.Count} tower keys, {atGates.Count} gate keys, {atKeep.Count} keep keys, {atHouses.Count} house dependency keys left out)",
                ReferenceOnName, set, line => !AtTower(line) && !AtGate(line) && !AtKeep(line), AtHouse);
        }

        // ---- AC-9: live updates of details and flares ----

        private static Sample LiveDetailSample(string name, List<VertexEdit> edits)
        {
            Sample sample = LiveSample(name, _ => edits);
            sample.Castle.SetBatter(GameBatter());
            return sample;
        }

        private static void CheckDetailLiveUpdates(DualWallModuleSet set)
        {
            Sample ring = LiveDetailSample("live-ring", SquareRing(3, 7, 2));
            VertexCastleState castle = ring.Castle;
            DualCastleView live = BindView(ring, set);
            void Compare(string label) => CompareLive(label, live, ring, set);
            void Place(int x, int y, int level, int colour = 0) =>
                castle.ApplyEdits(new[] { VertexEdit.Place(new VertexAddress(V(x, y), level), BlockId, colour) });
            void Remove(int x, int y, int level) => castle.ApplyEdits(new[] { VertexEdit.Remove(new VertexAddress(V(x, y), level)) });

            int stairPoint = castle.Stairs.Single().Point;
            Place(5, 3, 1, 2);
            Compare("ring: a wall block recoloured");
            Place(5, 3, 0, 1);
            Compare("ring: the block under it recoloured");
            castle.ApplyEdits(new[] { VertexEdit.Place(new VertexAddress(stairPoint, 0), BlockId, 0) });
            Compare("ring: a block on the stair's point, the stair moves");
            castle.Undo();
            Compare("ring: undo, the stair is back");
            castle.Redo();
            Compare("ring: redo");
            castle.Undo();
            Place(3, 5, 2);
            Place(3, 5, 3);
            Compare("ring: a tower with two doors instead of the stair");
            Remove(3, 5, 3);
            Remove(3, 5, 2);
            Compare("ring: the tower removed");
            foreach (int cut in new[] { 2, 1, 0, 1 })
            {
                live.Cutaway.Set(cut);
                Compare("ring: cutaway moved to level " + cut);
            }
            live.Cutaway.Toggle(1);
            Compare("ring: cutaway off");
            VertexCastleSnapshot before = castle.Capture();
            castle.BeginSiege();
            Check("ring: the stair broke", true, castle.BreakStair(castle.Stairs.Single().Point));
            Compare("ring: a broken stair");
            castle.TryDemolish(new VertexAddress(V(7, 5), 1));
            Compare("ring: a top block destroyed in the siege");
            castle.TryDemolish(new VertexAddress(V(7, 5), 0));
            Compare("ring: the whole stack destroyed, a breach");
            castle.EndSiege();
            Compare("ring: the siege ended");
            Check("ring: the snapshot changed the castle", true, castle.Restore(before));
            Compare("ring: loaded from the snapshot");
            Release(live);

            ring = LiveDetailSample("live-battered", SquareRing(3, 7, 4));
            castle = ring.Castle;
            live = BindView(ring, set);
            Remove(5, 3, 3);
            Compare("battered ring: a top block removed, its flare goes");
            castle.Undo();
            Compare("battered ring: undo, the flare is back");
            Place(5, 2, 0);
            Compare("battered ring: a block on a flare");
            castle.Undo();
            castle.ApplyWater(new[] { V(2, 4), V(2, 5) }, true);
            Compare("battered ring: a moat dug beside it");
            for (int level = 3; level >= 0; level--) Remove(5, 7, level);
            Compare("battered ring: a gate opened");
            castle.ApplyEdits(All2(Column(4, 7, 4, 7), Column(6, 7, 4, 7)));
            Compare("battered ring: towers make it a gatehouse");
            castle.ApplyEdits(Column(5, 7, 2, 3));
            Compare("battered ring: a walkway over the passage");
            castle.ApplyEdits(All2(Column(3, 5, 4, 6)));
            Compare("battered ring: a tower with doors");
            live.Cutaway.Set(4);
            Compare("battered ring: cutaway at the doors' level");
            live.Cutaway.Toggle(4);
            live.Cutaway.Set(0);
            Compare("battered ring: cutaway at level 0");
            live.Cutaway.Toggle(0);
            castle.SetBatter(null);
            Compare("battered ring: battered bases off");
            castle.SetBatter(GameBatter());
            Compare("battered ring: battered bases on");
            Release(live);

            // Story 044 slice 2: a three-level stair cut by the cutaway at each level, and broken in a siege.
            ring = LiveDetailSample("live-tall", SquareRing(3, 7, 3));
            castle = ring.Castle;
            live = BindView(ring, set);
            foreach (int cut in new[] { 1, 0, 2 })
            {
                live.Cutaway.Set(cut);
                Compare("tall ring: cutaway through the three-level stair at level " + cut);
            }
            live.Cutaway.Toggle(2);
            Compare("tall ring: cutaway off");
            castle.BeginSiege();
            Check("tall ring: the stair broke", true, castle.BreakStair(castle.Stairs.Single().Point));
            Compare("tall ring: a broken three-level stair");
            castle.EndSiege();
            Compare("tall ring: the siege ended");
            Release(live);

            CheckLiveWalk(set);
        }

        // One view follows many random edits of every kind on the game's own board, and is compared with a fresh one after each.
        private static void CheckLiveWalk(DualWallModuleSet set)
        {
            const int actions = 300, reach = 4, colours = 4, levels = 5; // edits stay near the keep, so they meet each other
            Sample sample = GeneratedSample(5, GameBatter());
            VertexCastleState castle = sample.Castle;
            var points = new List<int> { castle.KeepVertex.VertexIndex };
            for (int step = 0; step < reach; step++)
                points = points.Concat(points.SelectMany(point => castle.Topology.GetVertexNeighbors(point))).Distinct().ToList();
            var random = new System.Random(44);
            var wrong = new List<string>();
            var done = new SortedDictionary<string, int>();
            UnityEngine.Debug.unityLogger.logEnabled = false; // the view's Destroy calls complain outside Play mode
            DualCastleView live = BindView(sample, set);
            try
            {
            for (int i = 0; i < actions; i++)
            {
                int point = points[random.Next(points.Count)], height = random.Next(1, levels + 1), colour = random.Next(colours), action = random.Next(20);
                string name;
                if (action < 8)
                {
                    name = "place";
                    castle.ApplyEdits(Enumerable.Range(0, height).Select(level => VertexEdit.Place(new VertexAddress(point, level), BlockId, colour)));
                }
                else if (action < 11)
                {
                    name = "remove";
                    castle.ApplyEdits(Enumerable.Range(height - 1, levels).Select(level => VertexEdit.Remove(new VertexAddress(point, level))));
                }
                else if (action < 13) { name = "undo"; castle.Undo(); }
                else if (action < 14) { name = "redo"; castle.Redo(); }
                else if (action < 16) { name = "water"; castle.ApplyWater(new[] { point }, !castle.IsWater(point)); }
                else if (action < 18) { name = "cut"; if (random.Next(2) == 0) live.Cutaway.Set(random.Next(levels)); else live.Cutaway.Toggle(levels); }
                else
                {
                    name = "siege";
                    VertexCastleSnapshot before = castle.Capture();
                    castle.BeginSiege();
                    if (castle.Stairs.Count > 0) castle.BreakStair(castle.Stairs.First().Point);
                    castle.TryDemolish(new VertexAddress(point, 0));
                    castle.CollapseUnsupported();
                    if (DifferencesFromFresh(live, sample, set, out _).Count > 0) wrong.Add(i + " in the siege");
                    castle.EndSiege();
                    if (DifferencesFromFresh(live, sample, set, out _).Count > 0) wrong.Add(i + " after the siege");
                    castle.Restore(before);
                    castle.ReleaseDrawbridges();
                }
                done[name] = done.TryGetValue(name, out int times) ? times + 1 : 1;
                List<string> different = DifferencesFromFresh(live, sample, set, out _);
                if (different.Count > 0) wrong.Add(i + " " + name + " (" + string.Join(", ", different.Take(3)) + ")");
            }
            }
            finally
            {
                Release(live);
                UnityEngine.Debug.unityLogger.logEnabled = true;
            }
            Check($"AC-9 a view that followed {actions} random actions ({string.Join(", ", done.Select(entry => entry.Value + " " + entry.Key))}): times it differed from a full rebuild",
                0, wrong.Count);
            if (wrong.Count > 0) Log.AppendLine("  first: " + string.Join("; ", wrong.Take(5)));
        }

        private static void CheckDetails(DualWallModuleSet set)
        {
            CheckDetailReferences(set);
            CheckCrenels(set);
            CheckStairsAndDoors(set);
            CheckFlares(set);
            CheckFit(set);
            CheckDetailLiveUpdates(set);
        }

        // ---- AC-1 and AC-2: crenels ----

        // One separate solid of the crenel sub-meshes: its outline on the ground (the open edges of its foot), its top corners and height.
        private sealed class CrenelSolid
        {
            public readonly List<Vector3[]> Triangles = new List<Vector3[]>(), Normals = new List<Vector3[]>();
            public readonly List<Vector2> Outline = new List<Vector2>();
            public readonly List<bool> Flat = new List<bool>(); // whether the outline edge from each corner is a flat side, not an upright bevel
            public readonly List<Vector2> TopCorners = new List<Vector2>();
            public float Bottom = float.PositiveInfinity, Top = float.NegativeInfinity;
            public bool Open, Crossed; // an open edge above the foot; a face turned away from its normals
            public int Point;

            public Vector2 Centre => Outline.Aggregate(Vector2.zero, (sum, corner) => sum + corner) / Outline.Count;

            public bool Holds(Vector2 point)
            {
                bool inside = false;
                for (int i = 0, j = Outline.Count - 1; i < Outline.Count; j = i++)
                    if (Outline[i].y > point.y != Outline[j].y > point.y && point.x <
                        (Outline[j].x - Outline[i].x) * (point.y - Outline[i].y) / (Outline[j].y - Outline[i].y) + Outline[i].x) inside = !inside;
                return inside;
            }

            public bool Overlaps(CrenelSolid other)
            {
                if (Top <= other.Bottom || other.Top <= Bottom) return false;
                if (Outline.Any(other.Holds) || other.Outline.Any(Holds)) return true;
                for (int i = 0; i < Outline.Count; i++)
                    for (int j = 0; j < other.Outline.Count; j++)
                        if (Crosses(Outline[i], Outline[(i + 1) % Outline.Count], other.Outline[j], other.Outline[(j + 1) % other.Outline.Count])) return true;
                return false;
            }

            private static float Side(Vector2 a, Vector2 b, Vector2 p) => (b.x - a.x) * (p.y - a.y) - (b.y - a.y) * (p.x - a.x);

            private static bool Crosses(Vector2 a, Vector2 b, Vector2 c, Vector2 d) =>
                Side(a, b, c) * Side(a, b, d) < 0f && Side(c, d, a) * Side(c, d, b) < 0f;
        }

        private static Vector3Int WeldKey(Vector3 p) => Vector3Int.RoundToInt(p / WeldDistance);

        private static List<CrenelSolid> CrenelSolids(DualCastleView view)
        {
            var solids = new List<CrenelSolid>();
            foreach ((int point, GameObject _, Mesh mesh) in PointObjects(view, "_accessObjects").OrderBy(entry => entry.Point))
            {
                Vector3[] vertices = mesh.vertices, normals = mesh.normals;
                int[] triangles = mesh.GetTriangles(0);
                var parent = new Dictionary<Vector3Int, Vector3Int>();
                Vector3Int Root(Vector3Int key)
                {
                    while (parent[key] != key) key = parent[key];
                    return key;
                }
                foreach (int index in triangles) parent.TryAdd(WeldKey(vertices[index]), WeldKey(vertices[index]));
                for (int t = 0; t < triangles.Length; t += 3)
                    for (int e = 1; e < 3; e++) parent[Root(WeldKey(vertices[triangles[t]]))] = Root(WeldKey(vertices[triangles[t + e]]));
                var byRoot = new Dictionary<Vector3Int, CrenelSolid>();
                for (int t = 0; t < triangles.Length; t += 3)
                {
                    Vector3Int root = Root(WeldKey(vertices[triangles[t]]));
                    if (!byRoot.TryGetValue(root, out CrenelSolid solid)) byRoot.Add(root, solid = new CrenelSolid { Point = point });
                    Vector3[] corners = Enumerable.Range(0, 3).Select(e => vertices[triangles[t + e]]).ToArray();
                    solid.Triangles.Add(corners);
                    solid.Normals.Add(Enumerable.Range(0, 3).Select(e => normals[triangles[t + e]]).ToArray());
                    solid.Crossed |= Vector3.Dot(Vector3.Cross(corners[1] - corners[0], corners[2] - corners[0]),
                        normals[triangles[t]] + normals[triangles[t + 1]] + normals[triangles[t + 2]]) <= 0f;
                    solid.Bottom = Mathf.Min(solid.Bottom, corners.Min(corner => corner.y));
                    solid.Top = Mathf.Max(solid.Top, corners.Max(corner => corner.y));
                }
                solids.AddRange(byRoot.Values);
            }

            foreach (CrenelSolid solid in solids)
            {
                var next = new Dictionary<Vector3Int, (Vector3 To, bool Flat)>();
                var edges = new HashSet<(Vector3Int, Vector3Int)>();
                foreach (Vector3[] triangle in solid.Triangles)
                    for (int e = 0; e < 3; e++) edges.Add((WeldKey(triangle[e]), WeldKey(triangle[(e + 1) % 3])));
                for (int t = 0; t < solid.Triangles.Count; t++)
                    for (int e = 0; e < 3; e++)
                    {
                        Vector3[] triangle = solid.Triangles[t];
                        Vector3 from = triangle[e], to = triangle[(e + 1) % 3];
                        if (from.y > solid.Top - WeldDistance && !solid.TopCorners.Contains(new Vector2(from.x, from.z))) solid.TopCorners.Add(new Vector2(from.x, from.z));
                        if (edges.Contains((WeldKey(to), WeldKey(from)))) continue;
                        if (from.y > solid.Bottom + WeldDistance || to.y > solid.Bottom + WeldDistance) solid.Open = true;
                        else next[WeldKey(from)] = (to, Vector3.Dot(solid.Normals[t][e], solid.Normals[t][(e + 1) % 3]) > 0.9999f);
                    }
                Vector3Int start = next.Keys.First(), at = start;
                solid.Flat.Add(next[start].Flat);
                do
                {
                    Vector3 corner = next[at].To;
                    solid.Outline.Add(new Vector2(corner.x, corner.z));
                    at = WeldKey(corner);
                    solid.Flat.Add(next[at].Flat);
                }
                while (at != start && solid.Outline.Count <= next.Count);
                solid.Flat.RemoveAt(0); // the outline starts at the second corner
            }
            return solids;
        }

        private static List<string> Overlaps(List<CrenelSolid> solids)
        {
            var found = new List<string>();
            for (int i = 0; i < solids.Count; i++)
                for (int j = i + 1; j < solids.Count; j++)
                    if (solids[i].Overlaps(solids[j])) found.Add($"points {solids[i].Point} and {solids[j].Point} at {solids[i].Centre}");
            return found;
        }

        // The smallest and largest distance from the corners of the flat top to the side nearest to each: the size the bevels really have.
        // And the smallest share of a side that is left flat between the bevels at its ends. Sides are the outline edges with one normal
        // all along; an upright bevel turns its normal, and at a wide corner it can be as long as a side. Each side counts only beside
        // itself: a leg end of a skewed corner crenel, drawn on as a line, runs close past the other leg.
        private static (float Least, float Most, float FlatShare) BevelOf(CrenelSolid solid, float modelled)
        {
            int count = solid.Outline.Count;
            Vector2 Along(int i) => (solid.Outline[(i + 1) % count] - solid.Outline[i % count]).normalized;
            // A point one bevel in from two sides that meet at angle t stands beside a side up to bevel / tan(t / 2) past its end.
            float Beside(Vector2 a, Vector2 b) => modelled * (1f + Mathf.Abs(Vector2.Dot(a, b))) / Mathf.Abs(a.x * b.y - a.y * b.x) + WeldDistance;
            List<int> sides = Enumerable.Range(0, count).Where(i => solid.Flat[i]).ToList();
            float least = float.PositiveInfinity, most = 0f, flatShare = 1f;
            foreach (Vector2 corner in solid.TopCorners)
            {
                float nearest = float.PositiveInfinity;
                for (int k = 0; k < sides.Count; k++)
                {
                    int i = sides[k];
                    Vector2 a = solid.Outline[i], along = Along(i);
                    float at = Vector2.Dot(corner - a, along), length = (solid.Outline[(i + 1) % count] - a).magnitude;
                    if (at < -Beside(along, Along(sides[(k + sides.Count - 1) % sides.Count])) || at > length + Beside(along, Along(sides[(k + 1) % sides.Count]))) continue;
                    nearest = Mathf.Min(nearest, Mathf.Abs(along.x * (corner.y - a.y) - along.y * (corner.x - a.x)));
                }
                least = Mathf.Min(least, nearest);
                most = Mathf.Max(most, nearest);
            }
            for (int k = 0; k < sides.Count; k++)
            {
                int i = sides[k], before = sides[(k + sides.Count - 1) % sides.Count], after = sides[(k + 1) % sides.Count];
                float Taken(int other, bool bevelled) => bevelled ? least / Mathf.Abs(Along(i).x * Along(other).y - Along(i).y * Along(other).x) : 0f;
                float length = (solid.Outline[(i + 1) % count] - solid.Outline[i]).magnitude;
                float taken = Taken(before, !solid.Flat[(i + count - 1) % count]) + Taken(after, !solid.Flat[(i + 1) % count]);
                flatShare = Mathf.Min(flatShare, length / (length + taken));
            }
            return (least, most, flatShare);
        }

        private static List<CrenelSolid> SolidsOf(Sample sample, DualWallModuleSet set)
        {
            DualCastleView view = BindView(sample, set);
            List<CrenelSolid> solids = CrenelSolids(view);
            Release(view);
            return solids;
        }

        // The quarters of crenelled points with crenels on three sides, read from the castle and the grid: a wall end on the grid border. A
        // stair that lands on such an end takes one of the three sides away.
        private static int ThreeSidedQuarters(Sample sample)
        {
            VertexCastleState castle = sample.Castle;
            int found = 0;
            foreach (AccessRun run in castle.Access.Runs.Where(run => run.Reachable))
                foreach (int point in run.Walkways)
                    foreach (int[] quad in sample.Grid.Quads.Where(quad => quad.Contains(point)))
                    {
                        int at = Array.IndexOf(quad, point), sides = 0;
                        foreach (int other in new[] { quad[(at + 1) % 4], quad[(at + 3) % 4] })
                        {
                            var beside = new VertexAddress(other, run.Level);
                            if (sample.Grid.Quads.Count(each => each.Contains(point) && each.Contains(other)) == 1) sides++; // the grid border
                            if (!castle.Contains(beside) && !castle.IsColumn(beside) && castle.Classify(beside) != CellShape.Gatehouse &&
                                !castle.Stairs.Any(stair => stair.Point == other && stair.Wall == point)) sides++;
                        }
                        if (sides == 3) found++;
                    }
            return found;
        }

        private static void CheckCrenels(DualWallModuleSet set)
        {
            DualWallDetailSet details = set.Details;
            Check("the wall detail set is linked and its crenel pieces are usable", true, details != null && details.HasCrenels);
            if (details == null || !details.HasCrenels) return;
            int straight = details.GetPiece(WallDetail.Crenel).TriangleCount, corner = details.GetPiece(WallDetail.CrenelCorner).TriangleCount;
            Mesh modelledMesh = details.RawMesh(WallDetail.Crenel);
            float modelled = modelledMesh.vertices.Where(v => v.y > 1f - WeldDistance).Min(v => v.x); // the top's inset from plane 0
            var look = new DualCastleLook();
            float level = new BuildSettings().BlockHeight;
            int oldOverlaps = 0, corners = 0;
            foreach (Sample sample in ReferenceSamples())
            {
                List<CrenelSolid> now = SolidsOf(sample, set), before = SolidsOf(sample, null);
                if (before.Count == 0) { Check(sample.Name + ": crenels, as with procedural walls", 0, now.Count); continue; }
                oldOverlaps += Overlaps(before).Count;
                corners += now.Count(solid => solid.Triangles.Count == corner);

                Check(sample.Name + $": crenels left procedural (of {now.Count})", 0, now.Count(solid => solid.Triangles.Count != straight && solid.Triangles.Count != corner));
                List<string> overlaps = Overlaps(now);
                Check(sample.Name + ": crenels that overlap", 0, overlaps.Count);
                if (overlaps.Count > 0) Log.AppendLine("  " + string.Join("; ", overlaps.Take(4)));
                List<CrenelSolid> broken = now.Where(solid => solid.Open || solid.Crossed).ToList();
                Check(sample.Name + ": crenels with an open edge above the foot or a face turned inside out", 0, broken.Count);
                foreach (CrenelSolid solid in broken.Take(4))
                    Log.AppendLine($"  point {solid.Point}, {solid.Triangles.Count} triangles, outline {string.Join(" ", solid.Outline.Select(at => at.ToString("F3")))}");
                Check(sample.Name + ": crenels whose top is not at the crenel height over the walkway of their point", 0, now.Count(solid =>
                {
                    sample.Castle.Access.TryGetRun(solid.Point, out AccessRun run);
                    float walkway = sample.Castle.GroundLevel(solid.Point) * sample.Grid.TerrainLevelHeight + (run.Level + 1) * level;
                    return Mathf.Abs(solid.Top - walkway - look.CrenelHeight * level) > WeldDistance;
                }));
                // Every bevel has its modelled size, unless a side is so short that the bevels take their full share of it.
                int narrow = 0, wrongBevels = 0;
                float smallest = modelled;
                foreach (CrenelSolid solid in now)
                {
                    (float least, float most, float flatShare) = BevelOf(solid, modelled);
                    smallest = Mathf.Min(smallest, least);
                    if (Mathf.Abs(least - modelled) < WeldDistance * 2f && Mathf.Abs(most - modelled) < WeldDistance * 2f) continue;
                    if (most - least < WeldDistance * 2f && most < modelled && Mathf.Abs(flatShare - (1f - details.BevelShare)) < 0.01f) narrow++;
                    else if (wrongBevels++ < 3) Log.AppendLine($"  point {solid.Point}: bevels {least:F4} to {most:F4}, flat share {flatShare:F3}, {solid.Triangles.Count} triangles");
                }
                Check(sample.Name + $": crenels whose bevels are not {modelled:F3} units, or smaller only as far as a short side needs", 0, wrongBevels);
                if (narrow > 0) Log.AppendLine($"INFO {sample.Name}: {narrow} of {now.Count} crenels are too narrow for the full bevel; the smallest is {smallest:F4}");

                // The pieces stand where boxes stood, and every box has its piece, but for the middle one of three sides round one quarter.
                Check(sample.Name + ": crenels where the procedural look has none", 0, now.Count(solid => !before.Any(box => box.Point == solid.Point && solid.Holds(box.Centre))));
                int gone = before.Count(box => !now.Any(solid => solid.Point == box.Point && solid.Holds(box.Centre)));
                Check(sample.Name + ": boxes with no piece in their place, one for each quarter with three open sides", ThreeSidedQuarters(sample), gone);
            }
            Log.AppendLine($"INFO crenels: {corners} corner crenels in all samples; the procedural boxes overlap {oldOverlaps} times");
            Check("there are corner crenels in the samples", true, corners > 0);
            Check("the overlap check catches the overlapping boxes of the procedural look", true, oldOverlaps > 0);

            // With the corner piece missing, crenels go back to boxes: the check of leftovers and the check of overlaps both have to say so.
            DualWallModuleSet cornerless = Without(set, WallDetail.CrenelCorner);
            Sample ring = DetailSamples().First(sample => sample.Name == "tall-ring-warped");
            List<CrenelSolid> fallen = SolidsOf(ring, cornerless), boxes = SolidsOf(ring, null);
            Check("with the corner piece missing every crenel is drawn as today", boxes.Count, fallen.Count(solid => solid.Triangles.Count != straight && solid.Triangles.Count != corner));
            Check("and the overlap check catches them", true, Overlaps(fallen).Count > 0);
        }

        // A copy of the module set whose detail set has no mesh in the slot of `piece`.
        private static DualWallModuleSet Without(DualWallModuleSet set, WallDetail piece)
        {
            DualWallModuleSet copy = Clone(set, (code, top, mesh) => mesh);
            DualWallDetailSet holey = UnityEngine.Object.Instantiate(set.Details);
            var serialized = new SerializedObject(holey);
            SerializedProperty slots = serialized.FindProperty("_slots");
            for (int i = 0; i < slots.arraySize; i++)
                if (slots.GetArrayElementAtIndex(i).FindPropertyRelative("Piece").intValue == (int)piece)
                    slots.GetArrayElementAtIndex(i).FindPropertyRelative("Mesh").objectReferenceValue = null;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            holey.InvalidateCache();
            serialized = new SerializedObject(copy);
            serialized.FindProperty("_details").objectReferenceValue = holey;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return copy;
        }

        // ---- AC-1, AC-3 and AC-4: stairs and tower doors (slice 2) ----

        // A wall along the grid border that ends at a tower on the border, so a door stands where the face has one quad. Not in the
        // dumps of c4f2b1b, so kept apart from the reference samples.
        private static IEnumerable<Sample> BorderDoorSamples()
        {
            foreach (bool warped in new[] { false, true })
            {
                GridData grid = SquareGrid(warped, null);
                var castle = new VertexCastleState(grid, new QuadTopology(grid), new BuildSettings(), KeepId, V(0, 10));
                castle.ApplyEdits(All2(Row(3, 6, 0, 0, 2), Column(7, 0, 0, 4)));
                castle.SetBatter(GameBatter());
                yield return new Sample { Name = "border-door" + (warped ? "-warped" : "-regular"), Grid = grid, Castle = castle };
            }
        }

        // One piece of an access sub-mesh: its triangles and their normals.
        private sealed class DrawnPiece
        {
            public readonly List<Vector3[]> Triangles = new List<Vector3[]>(), Normals = new List<Vector3[]>();
            public IEnumerable<Vector3> Corners => Triangles.SelectMany(triangle => triangle);
            public float Bottom => Corners.Min(corner => corner.y);
            public float Top => Corners.Max(corner => corner.y);

            // Every edge has its reverse (open edges at the foot allowed if `openFoot`) and no face is turned away from its normals.
            public bool Sound(bool openFoot)
            {
                var edges = new HashSet<(Vector3Int, Vector3Int)>();
                foreach (Vector3[] t in Triangles)
                    for (int e = 0; e < 3; e++) edges.Add((WeldKey(t[e]), WeldKey(t[(e + 1) % 3])));
                float foot = Bottom + WeldDistance;
                for (int i = 0; i < Triangles.Count; i++)
                {
                    Vector3[] t = Triangles[i];
                    if (Vector3.Dot(Vector3.Cross(t[1] - t[0], t[2] - t[0]), Normals[i][0] + Normals[i][1] + Normals[i][2]) <= 0f) return false;
                    for (int e = 0; e < 3; e++)
                        if (!edges.Contains((WeldKey(t[(e + 1) % 3]), WeldKey(t[e]))) && !(openFoot && t[e].y < foot && t[(e + 1) % 3].y < foot)) return false;
                }
                return true;
            }
        }

        // The triangles of one sub-mesh in drawing order, cut into pieces of the given triangle counts.
        private static List<DrawnPiece> PiecesOf(Mesh mesh, int part, IEnumerable<int> sizes)
        {
            Vector3[] vertices = mesh.vertices, normals = mesh.normals;
            int[] triangles = mesh.GetTriangles(part);
            var pieces = new List<DrawnPiece>();
            int at = 0;
            foreach (int size in sizes)
            {
                var piece = new DrawnPiece();
                for (int t = 0; t < size; t++, at += 3)
                {
                    piece.Triangles.Add(new[] { vertices[triangles[at]], vertices[triangles[at + 1]], vertices[triangles[at + 2]] });
                    piece.Normals.Add(new[] { normals[triangles[at]], normals[triangles[at + 1]], normals[triangles[at + 2]] });
                }
                pieces.Add(piece);
            }
            return pieces;
        }

        private static Dictionary<int, Mesh> AccessMeshes(Sample sample, DualWallModuleSet set, int cut = int.MaxValue)
        {
            DualCastleView view = cut == int.MaxValue ? BindView(sample, set) : BindFresh(sample, set, cut);
            var meshes = PointObjects(view, "_accessObjects").ToDictionary(entry => entry.Point, entry => UnityEngine.Object.Instantiate(entry.Mesh));
            Release(view);
            return meshes;
        }

        private static int Triangles(Dictionary<int, Mesh> meshes, int point, int part) =>
            meshes.TryGetValue(point, out Mesh mesh) ? (int)mesh.GetIndexCount(part) / 3 : 0;

        // The middle of the box round a straight piece's feet.
        private static Vector2 FootMiddle(DrawnPiece piece) => Middle(piece.Corners.Where(corner => corner.y < piece.Bottom + WeldDistance));

        // The middle of points that lie evenly about it: the mean of their distinct places seen from above.
        private static Vector2 Middle(IEnumerable<Vector3> points)
        {
            var places = new List<Vector2>();
            foreach (Vector3 point in points)
            {
                var flat = new Vector2(point.x, point.z);
                if (!places.Exists(place => Vector2.Distance(place, flat) < WeldDistance)) places.Add(flat);
            }
            return places.Aggregate(Vector2.zero, (sum, place) => sum + place) / places.Count;
        }

        // Story 045: a door drawn as boxes stands on the walkway, in the middle of the octagon's side that faces it.
        private static void CheckBoxDoors(Sample sample, Dictionary<int, Mesh> meshes, List<int> points, WallDetail missing)
        {
            const int boxTriangles = 12;
            float height = new BuildSettings().BlockHeight;
            int doors = 0, misplaced = 0;
            foreach (int point in points)
            {
                sample.Castle.Access.TryGetRun(point, out AccessRun run);
                float walkway = sample.Castle.GroundLevel(point) * sample.Grid.TerrainLevelHeight + (run.Level + 1) * height;
                List<DrawnPiece> boxes = PiecesOf(meshes[point], 1, Enumerable.Repeat(boxTriangles, Triangles(meshes, point, 1) / boxTriangles));
                foreach (AccessDoor door in run.Doors.Where(each => each.Walkway == point))
                {
                    doors++;
                    TowerShaft shaft = TowerShaft.At(sample.Grid, sample.Castle.Topology, door.Tower, new DualCastleLook().TowerSize);
                    Vector2 side = shaft.Centre + shaft.NormalToward(sample.Grid.Vertices[point] - shaft.Centre) * shaft.Apothem;
                    if (!boxes.Any(box => Mathf.Abs(box.Bottom - walkway) < WeldDistance && Vector2.Distance(FootMiddle(box), side) < WeldDistance)) misplaced++;
                }
            }
            Check($"with the {missing} piece missing, box doors not on the octagon's side at walkway height (of {doors})", "0, any doors True", $"{misplaced}, any doors {doors > 0}");
        }

        private static float Cross2(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;

        private static void CheckStairsAndDoors(DualWallModuleSet set)
        {
            DualWallDetailSet details = set.Details;
            Check("the wall detail set has usable step, landing, door frame and door pieces", true, details != null && details.HasStairs && details.HasDoors);
            if (details == null || !details.HasStairs || !details.HasDoors) return;
            var look = new DualCastleLook();
            float level = new BuildSettings().BlockHeight, thinnest = float.PositiveInfinity;
            const int boxTriangles = 12;
            const float thinnestAllowed = 0.05f; // story 044 AC-3
            int step = details.GetPiece(WallDetail.Step).TriangleCount, landing = details.GetPiece(WallDetail.Landing).TriangleCount;
            int frame = details.GetPiece(WallDetail.DoorFrame).TriangleCount, timber = details.GetPiece(WallDetail.Door).TriangleCount;
            var rises = new SortedSet<int>();
            int borderDoors = 0, warpedDoors = 0, stairsChecked = 0, doorsChecked = 0;
            foreach (Sample sample in ReferenceSamples().Concat(BorderDoorSamples()))
            {
                VertexCastleState castle = sample.Castle;
                if (castle.Stairs.Count == 0 && castle.Access.Runs.All(run => run.Doors.Count == 0)) continue;
                Dictionary<int, Mesh> now = AccessMeshes(sample, set), before = AccessMeshes(sample, null);
                float Walkway(int point)
                {
                    castle.Access.TryGetRun(point, out AccessRun run);
                    return castle.GroundLevel(point) * sample.Grid.TerrainLevelHeight + (run.Level + 1) * level;
                }

                int stairsLeft = 0, unsound = 0, thin = 0, wrongTop = 0, gaps = 0;
                foreach (AccessStair stair in castle.Stairs)
                {
                    stairsChecked++;
                    rises.Add(stair.Rise);
                    int blocks = stair.Rise * (look.StairSteps + 1);
                    if (Triangles(before, stair.Point, 2) != blocks * boxTriangles || Triangles(now, stair.Point, 2) != stair.Rise * (look.StairSteps * step + landing))
                    {
                        stairsLeft++;
                        continue;
                    }
                    List<DrawnPiece> pieces = PiecesOf(now[stair.Point], 2, Enumerable.Range(0, blocks).Select(i => i % (look.StairSteps + 1) == look.StairSteps ? landing : step));
                    unsound += pieces.Count(piece => !piece.Sound(false));
                    thinnest = Mathf.Min(thinnest, pieces.Min(piece => piece.Top - piece.Bottom));
                    thin += pieces.Count(piece => piece.Top - piece.Bottom < thinnestAllowed);
                    // The top landing stands a little over the walkway, no more than the lift, and reaches past the wall face into the wall.
                    DrawnPiece top = pieces.Last();
                    float over = top.Top - Walkway(stair.Wall), lift = look.StairTopLift * level;
                    if (over < lift * 0.5f || over > lift + WeldDistance) wrongTop++;
                    Vector2 from = sample.Grid.Vertices[stair.Point], to = sample.Grid.Vertices[stair.Wall], face = (from + to) * 0.5f;
                    if (top.Corners.Max(corner => Vector2.Dot(new Vector2(corner.x, corner.z) - face, (to - from).normalized)) < WeldDistance) gaps++;
                }

                int doorsLeft = 0, doorsUnsound = 0, floating = 0, offFace = 0, offCentre = 0;
                foreach (int point in before.Keys.Where(point => Triangles(before, point, 1) > 0))
                {
                    int doors = Triangles(before, point, 1) / boxTriangles;
                    if (Triangles(now, point, 1) != doors * timber || Triangles(now, point, 2) != doors * frame)
                    {
                        doorsLeft++;
                        continue;
                    }
                    castle.Access.TryGetRun(point, out AccessRun run);
                    List<DrawnPiece> frames = PiecesOf(now[point], 2, Enumerable.Repeat(frame, doors));
                    List<DrawnPiece> leaves = PiecesOf(now[point], 1, Enumerable.Repeat(timber, doors));
                    doorsUnsound += frames.Concat(leaves).Count(piece => !piece.Sound(true));
                    floating += frames.Concat(leaves).Count(piece => Mathf.Abs(piece.Bottom - Walkway(point)) > WeldDistance);
                    foreach ((DrawnPiece piece, DrawnPiece leaf) in frames.Zip(leaves, (framed, hung) => (framed, hung)))
                    {
                        doorsChecked++;
                        // The door this frame belongs to, and the side of the tower's octagon it stands in (story 045).
                        List<Vector3> feet = piece.Corners.Where(corner => corner.y < piece.Bottom + WeldDistance).Distinct().ToList();
                        Vector2 centroid = feet.Aggregate(Vector2.zero, (sum, c) => sum + new Vector2(c.x, c.z)) / feet.Count;
                        AccessDoor door = run.Doors.Where(each => each.Walkway == point).OrderBy(each =>
                            Vector2.Distance((sample.Grid.Vertices[each.Tower] + sample.Grid.Vertices[point]) * 0.5f, centroid)).First();
                        Vector2 tower = sample.Grid.Vertices[door.Tower], walkway = sample.Grid.Vertices[point];
                        if (sample.Grid.Quads.Count(quad => quad.Contains(door.Tower) && quad.Contains(point)) == 1) borderDoors++;
                        if (sample.Name.EndsWith("warped") || sample.Name.StartsWith("generated")) warpedDoors++;
                        // Each jamb's feet reach from inside the tower to in front of its side, and stay within the length of that side.
                        TowerShaft shaft = TowerShaft.At(sample.Grid, castle.Topology, door.Tower, look.TowerSize);
                        Vector2 normal = shaft.NormalToward(walkway - tower), chord = new Vector2(-normal.y, normal.x);
                        // The door hangs in the middle of its frame, and both stand in the middle of the side.
                        float Along(DrawnPiece part)
                        {
                            List<float> along = part.Corners.Select(corner => Vector2.Dot(new Vector2(corner.x, corner.z) - tower, chord)).ToList();
                            return (along.Min() + along.Max()) * 0.5f;
                        }
                        if (Mathf.Abs(Along(piece)) > WeldDistance || Mathf.Abs(Along(leaf)) > WeldDistance) offCentre++;
                        foreach (bool right in new[] { false, true })
                        {
                            var signed = new List<float>();
                            float beyond = 0f;
                            foreach (Vector3 c in feet)
                            {
                                Vector2 p = new Vector2(c.x, c.z) - tower;
                                if (Vector2.Dot(p, chord) >= 0f != right) continue;
                                signed.Add(Vector2.Dot(p, normal) - shaft.Apothem);
                                beyond = Mathf.Max(beyond, Mathf.Abs(Vector2.Dot(p, chord)) - shaft.SideLength * 0.5f);
                            }
                            if (signed.Count > 0 && signed.Min() < -WeldDistance && signed.Max() > WeldDistance && beyond < WeldDistance) continue;
                            if (offFace++ < 2) Log.AppendLine($"  point {point}, tower {door.Tower}, {(right ? "right" : "left")} jamb: " +
                                $"{signed.Count} feet, from {(signed.Count > 0 ? signed.Min() : 0f):F4} to {(signed.Count > 0 ? signed.Max() : 0f):F4} off the face, {beyond:F4} beyond the end of the side");
                        }
                    }
                }
                bool anyDoor = before.Keys.Any(point => Triangles(before, point, 1) > 0);
                foreach (Mesh mesh in now.Values.Concat(before.Values)) UnityEngine.Object.DestroyImmediate(mesh);
                if (castle.Stairs.Count > 0)
                {
                    Check(sample.Name + $": AC-1 stairs not drawn wholly from pieces (of {castle.Stairs.Count})", 0, stairsLeft);
                    Check(sample.Name + ": AC-3 steps and landings with an open edge or a face turned inside out", 0, unsound);
                    Check(sample.Name + $": AC-3 steps thinner than {thinnestAllowed} units", 0, thin);
                    Check(sample.Name + ": AC-3 top landings not just over the walkway (a gap or a flickering surface)", 0, wrongTop);
                    Check(sample.Name + ": AC-3 top landings that stop short of the wall face", 0, gaps);
                }
                if (anyDoor)
                {
                    Check(sample.Name + ": AC-1 points whose doors are not drawn wholly from pieces", 0, doorsLeft);
                    Check(sample.Name + ": AC-4 door frames and doors with an open edge above the foot or a face turned inside out", 0, doorsUnsound);
                    Check(sample.Name + ": AC-4 door frames and doors not standing on the walkway", 0, floating);
                    Check(sample.Name + ": AC-4 door jambs that do not reach through the tower face, or run past the end of it", 0, offFace);
                    Check(sample.Name + ": AC-4 doors not in the middle of their frame and of the octagon's side", 0, offCentre);
                }
            }
            Log.AppendLine($"INFO stairs and doors: {stairsChecked} stairs (rises {string.Join(", ", rises)}), thinnest step {thinnest:F3}; {doorsChecked} doors, {warpedDoors} on warped cells, {borderDoors} at the grid border");
            Check("the samples hold stairs of 1, 2 and 3 levels", true, rises.IsSupersetOf(new[] { 1, 2, 3 }));
            Check("the samples hold doors on warped cells and at the grid border", true, warpedDoors > 0 && borderDoors > 0);

            // AC-1: with the cutaway through a stair, only the blocks it slices are boxes, as many as the procedural look slices.
            Sample tall = DetailSamples().First(sample => sample.Name == "tall-ring-warped");
            AccessStair high = tall.Castle.Stairs.Single();
            float foot = tall.Castle.GroundLevel(high.Point) * tall.Grid.TerrainLevelHeight;
            Dictionary<int, Mesh> whole = AccessMeshes(tall, null);
            List<DrawnPiece> boxes = PiecesOf(whole[high.Point], 2, Enumerable.Repeat(boxTriangles, Triangles(whole, high.Point, 2) / boxTriangles));
            foreach (int cut in new[] { 0, 1, 2 })
            {
                float cutY = foot + (cut + 1) * level;
                int expected = 0, sliced = 0;
                for (int i = 0; i < boxes.Count; i++)
                {
                    if (boxes[i].Bottom >= cutY - WeldDistance) continue;
                    bool slicedHere = boxes[i].Top > cutY + WeldDistance;
                    sliced += slicedHere ? 1 : 0;
                    expected += slicedHere ? boxTriangles : i % (look.StairSteps + 1) == look.StairSteps ? landing : step;
                }
                Dictionary<int, Mesh> cutView = AccessMeshes(tall, set, cut);
                Check($"AC-1 three-level stair, cutaway at level {cut}: stone triangles, pieces but for the {sliced} blocks the cut slices", expected, Triangles(cutView, high.Point, 2));
                foreach (Mesh mesh in cutView.Values) UnityEngine.Object.DestroyImmediate(mesh);
            }
            foreach (Mesh mesh in whole.Values) UnityEngine.Object.DestroyImmediate(mesh);

            // A missing piece: that kind of detail is drawn exactly as today, even with authored walls on. A door then is today's boxes, but
            // on the octagon's side (story 045): its triangles are counted and its place is checked against that side.
            foreach ((WallDetail piece, string name) in new[] { (WallDetail.Step, "tall-ring-warped"), (WallDetail.Landing, "tall-ring-warped"),
                (WallDetail.Door, "batter-ring-tower-warped"), (WallDetail.DoorFrame, "batter-ring-tower-warped") })
            {
                Sample sample = DetailSamples().First(each => each.Name == name);
                Dictionary<int, Mesh> procedural = AccessMeshes(sample, null), fallen = AccessMeshes(sample, Without(set, piece));
                bool stairs = piece == WallDetail.Step || piece == WallDetail.Landing;
                List<int> points = stairs ? sample.Castle.Stairs.Select(stair => stair.Point).ToList()
                    : procedural.Keys.Where(point => Triangles(procedural, point, 1) > 0).ToList();
                if (!stairs) CheckBoxDoors(sample, fallen, points, piece);
                int differ = points.Count(point => !fallen.TryGetValue(point, out Mesh mesh) || (stairs
                    ? PartLine(mesh, 1) != PartLine(procedural[point], 1) || PartLine(mesh, 2) != PartLine(procedural[point], 2)
                    : Triangles(fallen, point, 1) != Triangles(procedural, point, 1) || Triangles(fallen, point, 2) != Triangles(procedural, point, 2)));
                Check($"with the {piece} piece missing, {(stairs ? "stairs" : "doors")} are drawn as today ({name}: {points.Count} points, {differ} differ)",
                    true, points.Count > 0 && differ == 0);
                foreach (Mesh mesh in procedural.Values.Concat(fallen.Values)) UnityEngine.Object.DestroyImmediate(mesh);
            }
        }

        // ---- AC-1 and AC-5: battered bases (slice 3) ----

        private const float GrooveHalfWidth = 0.025f; // wall_modules.py --groove-width 0.05, centred on half the block height
        private const float JoinProbe = 0.001f;       // a gap wider than this at a join leaves the probe beyond it outside every flare
        // Where two flare pieces meet on a shared end line, the top of the flare is probed this far before and after that line. Where the
        // face bends at a quad edge, an unbroken surface is creased there and the two probes differ by its slope along the run (up to 1)
        // times this distance, well under JoinStep; a larger difference is a step.
        private const float JoinStepProbe = 0.0005f, JoinStep = 0.002f;
        private const float LedgeProbe = 0.01f; // from the face along the end line: on the flat ledge (wall_details.py --ledge 0.04 less --bevel 0.025)
        private static readonly float[] SlopeProbes = { 0.3f, 0.55f, 0.8f }; // shares of the end line, face to foot

        // The highest flare surface above `p` (XZ) in the meshes, or negative infinity where there is none.
        private static float TopOf(IEnumerable<(Vector3[] vertices, int[] triangles)> soups, Vector2 p)
        {
            float top = float.NegativeInfinity;
            foreach ((Vector3[] vertices, int[] triangles) in soups)
                for (int t = 0; t < triangles.Length; t += 3)
                {
                    Vector3 a = vertices[triangles[t]], b = vertices[triangles[t + 1]], c = vertices[triangles[t + 2]];
                    float area = (b.x - a.x) * (c.z - a.z) - (b.z - a.z) * (c.x - a.x);
                    if (Mathf.Abs(area) < 1e-10f) continue;
                    float u = ((b.x - p.x) * (c.z - p.y) - (b.z - p.y) * (c.x - p.x)) / area;
                    float v = ((c.x - p.x) * (a.z - p.y) - (c.z - p.y) * (a.x - p.x)) / area;
                    float w = 1f - u - v;
                    if (u >= 0f && v >= 0f && w >= 0f) top = Mathf.Max(top, u * a.y + v * b.y + w * c.y);
                }
            return top;
        }

        // The castle of the batterout and batterin demo views (WallWalkDemoStage): the four-block ring round the keep of the game's board.
        private static Sample DemoRingSample(BatterSettings batter)
        {
            GridData grid = GridGenerator.Generate(new GridSettings(), Vector2Int.zero);
            var topology = new QuadTopology(grid);
            int keep = Enumerable.Range(0, grid.Vertices.Count).OrderBy(vertex => grid.Vertices[vertex].sqrMagnitude).First();
            var castle = new VertexCastleState(grid, topology, new BuildSettings(), KeepId, keep);
            castle.ApplyEdits(WallWalkDemoStage.RingAround(topology, keep, 4).SelectMany(vertex =>
                Enumerable.Range(0, 4).Select(level => VertexEdit.Place(new VertexAddress(vertex, level), BlockId, 0))).ToList());
            castle.SetBatter(batter);
            return new Sample { Name = "demo-ring4", Grid = grid, Castle = castle };
        }

        private static Dictionary<int, Mesh> FlareMeshes(Sample sample, DualWallModuleSet set)
        {
            DualCastleView view = BindView(sample, set);
            var meshes = PointObjects(view, "_batters").ToDictionary(entry => entry.Point, entry => UnityEngine.Object.Instantiate(entry.Mesh));
            Release(view);
            return meshes;
        }

        // Whether an upward ray from `p` crosses the mesh an odd number of times: inside a flare, whose foot is open on the ground.
        private static bool Inside(Vector3[] vertices, int[] triangles, Vector3 p)
        {
            int crossings = 0;
            for (int t = 0; t < triangles.Length; t += 3)
            {
                Vector3 a = vertices[triangles[t]], b = vertices[triangles[t + 1]], c = vertices[triangles[t + 2]];
                float area = (b.x - a.x) * (c.z - a.z) - (b.z - a.z) * (c.x - a.x);
                if (Mathf.Abs(area) < 1e-10f) continue; // upright: the ray runs along it
                float u = ((b.x - p.x) * (c.z - p.z) - (b.z - p.z) * (c.x - p.x)) / area;
                float v = ((c.x - p.x) * (a.z - p.z) - (c.z - p.z) * (a.x - p.x)) / area;
                float w = 1f - u - v;
                if (u < 0f || v < 0f || w < 0f) continue;
                if (u * a.y + v * b.y + w * c.y > p.y) crossings++;
            }
            return crossings % 2 == 1;
        }

        private static void CheckFlares(DualWallModuleSet set)
        {
            DualWallDetailSet details = set.Details;
            Check("the wall detail set has usable flare side, end and corner pieces", true, details != null && details.HasFlares);
            if (details == null || !details.HasFlares) return;
            int side = details.GetPiece(WallDetail.FlareSide).TriangleCount, end = details.GetPiece(WallDetail.FlareEnd).TriangleCount;
            int cornerPiece = details.GetPiece(WallDetail.FlareCorner).TriangleCount;
            var look = new DualCastleLook();
            float flareTop = look.BatterFlareHeight * new BuildSettings().BlockHeight;
            int ends = 0, outerCorners = 0, innerCorners = 0, probes = 0, towers = 0, stepProbes = 0;
            foreach (Sample sample in DetailSamples().Append(DemoRingSample(GameBatter())))
            {
                VertexCastleState castle = sample.Castle;
                BatterSettings batter = castle.Batter;
                Dictionary<int, Mesh> now = FlareMeshes(sample, set), before = FlareMeshes(sample, null);
                if (before.Count == 0)
                {
                    Check(sample.Name + ": flares, as with procedural walls", 0, now.Count);
                    continue;
                }
                var soups = now.Values.Select(mesh => (mesh.vertices, mesh.triangles)).ToList();
                var oldSoups = before.Values.Select(mesh => (mesh.vertices, mesh.triangles)).ToList();
                bool InAnyFlare(Vector3 p) => soups.Any(soup => Inside(soup.vertices, soup.triangles, p));
                // A probe the procedural flares leave outside too (a step in the ground between two points) is no gap of the pieces.
                bool InOldFlare(Vector3 p) => oldSoups.Any(soup => Inside(soup.vertices, soup.triangles, p));
                int notPieces = 0, overGroove = 0, gaps = 0, steps = 0;
                // The flares of the point and of the point its run meets: the heights of the pieces on both sides of the shared end line.
                (Vector3[], int[])[] Soups(Dictionary<int, Mesh> meshes, int a, int b) => new[] { a, b }.Distinct()
                    .Where(meshes.ContainsKey).Select(point => (meshes[point].vertices, meshes[point].triangles)).ToArray();
                foreach (int point in before.Keys)
                {
                    bool Tower(int at) => castle.Classify(new VertexAddress(at, 0)) == CellShape.Tower;
                    if (Tower(point)) // its foot follows the octagon: see CheckTowerBases
                    {
                        towers++;
                        continue;
                    }
                    float ground = castle.GroundLevel(point) * sample.Grid.TerrainLevelHeight;
                    int sides = 0, outer = 0;
                    foreach (int[] quad in sample.Grid.Quads.Where(quad => quad.Contains(point)))
                    {
                        int at = Array.IndexOf(quad, point);
                        var unit = quad.Select(corner => sample.Grid.Vertices[corner]).ToArray();
                        int next = quad[(at + 1) % 4], previous = quad[(at + 3) % 4], opposite = quad[(at + 2) % 4];
                        bool toNext = BatterRule.FlaresToward(castle, point, next, batter), toPrevious = BatterRule.FlaresToward(castle, point, previous, batter);
                        sides += (toNext ? 1 : 0) + (toPrevious ? 1 : 0);
                        if (toNext && toPrevious) outer++;
                        Vector3 World(Vector2 u, float y)
                        {
                            Vector2 flat = QuadMath.Bilinear(unit, u);
                            return new Vector3(flat.x, y, flat.y);
                        }
                        float probeY = ground + 0.2f * flareTop;
                        foreach ((bool flares, int edgeCorner, int towardIndex, bool other, int beyond, int across) in new[]
                            { (toNext, at, (at + 1) % 4, toPrevious, previous, next), (toPrevious, (at + 3) % 4, (at + 3) % 4, toNext, next, previous) })
                        {
                            if (!flares) continue;
                            Vector2 mid = QuadMath.UnitEdgeMidpoint(edgeCorner), step = (QuadMath.UnitCorner(towardIndex) - QuadMath.UnitCorner(at)) * (batter.Width * 0.5f);
                            Vector3 atMid = World(mid + step * 0.3f, probeY), atCentre = World(QuadMath.UnitCentre + step * 0.3f, probeY), along = (atCentre - atMid).normalized;
                            // A run ends at a tower, whose foot is its own (story 045).
                            bool straight = !Tower(beyond) && BatterRule.FlaresToward(castle, beyond, opposite, batter);
                            if (!other && !straight && !Tower(opposite) && BatterRule.FlaresToward(castle, opposite, across, batter)) innerCorners++;
                            var join = new List<Vector3>();
                            if (other || straight) join.Add(atCentre + along * JoinProbe); // into the corner piece or the next point's flare
                            if (Array.IndexOf(quad, point) >= 0 && sample.Grid.Quads.Count(each => each.Contains(point) && each.Contains(quad[towardIndex])) == 2)
                                join.Add(atMid - along * JoinProbe); // into the same flare in the quad across the edge
                            probes += join.Count;
                            foreach (Vector3 p in join.Where(p => !InAnyFlare(p) && InOldFlare(p)))
                                if (gaps++ < 2) Log.AppendLine($"  {sample.Name}: probe at {p.ToString("F3")}, point {point} (ground {castle.GroundLevel(point)}), toward {quad[towardIndex]}");
                            // Ledge and slope where two pieces meet on one end line: into the same flare across the quad edge, the next point's
                            // flare at the centre, or the corner piece. Not at an inner corner, whose end is buried in the flare across it.
                            bool acrossEdge = sample.Grid.Quads.Count(each => each.Contains(point) && each.Contains(quad[towardIndex])) == 2;
                            foreach ((Vector2 joinEnd, Vector2 start, int partner, bool meets, string kind) in new[] {
                                (QuadMath.UnitCentre, mid, other ? point : beyond, other || straight, other ? "outer corner" : "straight run"),
                                (mid, QuadMath.UnitCentre, point, acrossEdge, "quad edge") })
                            {
                                if (!meets) continue;
                                Vector2 face = QuadMath.Bilinear(unit, joinEnd), foot = QuadMath.Bilinear(unit, joinEnd + step);
                                Vector2 inward = (QuadMath.Bilinear(unit, start) - face).normalized * JoinStepProbe;
                                // Beyond the line: along the run that continues there. Across a quad edge the face bends, so that is the run toward
                                // the centre of the quad across; going straight on would cross that run's steep slope and read the bend as a step.
                                int[] beyondQuad = kind == "quad edge"
                                    ? sample.Grid.Quads.First(each => each != quad && each.Contains(point) && each.Contains(quad[towardIndex])) : null;
                                Vector2 onward = beyondQuad == null ? -inward : (QuadMath.Bilinear(beyondQuad.Select(corner => sample.Grid.Vertices[corner]).ToArray(),
                                    QuadMath.UnitCentre) - face).normalized * JoinStepProbe;
                                (Vector3[], int[])[] soupsNow = Soups(now, point, partner), soupsBefore = Soups(before, point, partner);
                                foreach (float fromFace in SlopeProbes.Select(share => share * Vector2.Distance(face, foot)).Prepend(LedgeProbe))
                                {
                                    Vector2 probe = face + (foot - face).normalized * fromFace;
                                    float drawn = Mathf.Abs(TopOf(soupsNow, probe + inward) - TopOf(soupsNow, probe + onward));
                                    float wasDrawn = Mathf.Abs(TopOf(soupsBefore, probe + inward) - TopOf(soupsBefore, probe + onward));
                                    stepProbes++;
                                    if (drawn <= JoinStep || !(wasDrawn <= JoinStep)) continue; // NaN (no surface on one side) counts as a step
                                    if (steps++ < 3)
                                        Log.AppendLine($"  {sample.Name}: step of {drawn:F4} at a {kind} join, point {point} toward {quad[towardIndex]}, {fromFace:F3} from the face (procedural {wasDrawn:F4})");
                                }
                            }
                        }
                        if (toNext && toPrevious)
                        {
                            Vector2 diagonal = (QuadMath.UnitCorner((at + 1) % 4) + QuadMath.UnitCorner((at + 3) % 4) - 2f * QuadMath.UnitCorner(at)) * (batter.Width * 0.5f);
                            probes++;
                            Vector3 inCorner = World(QuadMath.UnitCentre + diagonal * 0.3f, ground + 0.1f * flareTop);
                            if (!InAnyFlare(inCorner) && InOldFlare(inCorner)) gaps++;
                        }
                    }
                    outerCorners += outer;
                    int triangles = now.TryGetValue(point, out Mesh mesh) ? mesh.triangles.Length / 3 : 0, rest = triangles - sides * side - outer * cornerPiece;
                    if (rest < 0 || rest % (end - side) != 0 || rest / (end - side) > sides) notPieces++;
                    else ends += rest / (end - side);
                    if (mesh != null && mesh.vertices.Max(v => v.y) > ground + flareTop - GrooveHalfWidth + WeldDistance) overGroove++;
                }
                foreach (Mesh mesh in now.Values.Concat(before.Values)) UnityEngine.Object.DestroyImmediate(mesh);
                Check(sample.Name + ": AC-1 wall flares not drawn wholly from pieces, one per side and outer corner", 0, notPieces);
                Check(sample.Name + $": AC-5 flares whose ledge reaches into the middle groove (over {flareTop - GrooveHalfWidth:F3} above the ground)", 0, overGroove);
                Check(sample.Name + $": AC-5 joins along runs and at outer corners with a gap wider than {JoinProbe} units where the procedural flares have none", 0, gaps);
                Check(sample.Name + $": AC-5 ledge and slope probes with a step over {JoinStep} units where two flare pieces meet (the procedural flares have none there)", 0, steps);
            }
            Log.AppendLine($"INFO flares: {probes} join probes, {stepProbes} ledge and slope step probes, {outerCorners} outer corners, {innerCorners} inner-corner ends, {ends} finished ends, {towers} battered tower points left to the tower checks");
            Check("the samples hold flare outer corners, inner corners and finished ends", true, outerCorners > 0 && innerCorners > 0 && ends > 0);

            // A missing flare piece: every flare is drawn as today.
            Sample ring = DetailSamples().First(sample => sample.Name == "batter-ring-warped");
            Dictionary<int, Mesh> procedural = FlareMeshes(ring, null), fallen = FlareMeshes(ring, Without(set, WallDetail.FlareCorner));
            Check($"with the flare corner piece missing, flares are drawn as today ({procedural.Count} points)", true,
                procedural.Count > 0 && procedural.All(entry => fallen.TryGetValue(entry.Key, out Mesh mesh) && PartLine(mesh, 0) == PartLine(entry.Value, 0)));
            foreach (Mesh mesh in procedural.Values.Concat(fallen.Values)) UnityEngine.Object.DestroyImmediate(mesh);
        }

        // ---- AC-11: what sits on the details ----

        private const string SiegeLookPath = "Assets/Data/Siege/SiegeLookData.json", TowerDataPath = "Assets/Data/Towers/TowerData.json";
        private const float FitInset = 0.01f;  // test points are pulled this share toward their item's middle, off the surface they stand on
        private const float RestingGap = 0.01f; // a foot this close above a detail's top rests on it

        // Every crenel, door, stair and flare a view draws, as triangle soups in the view's space.
        private static List<(Vector3[] vertices, int[] triangles)> DetailSoups(Sample sample, DualWallModuleSet set)
        {
            var meshes = AccessMeshes(sample, set).Values.Concat(FlareMeshes(sample, set).Values).ToList();
            var soups = meshes.Select(mesh => (mesh.vertices, mesh.triangles)).ToList();
            foreach (Mesh mesh in meshes) UnityEngine.Object.DestroyImmediate(mesh);
            return soups;
        }

        // The points of an item's mesh placed by `place`, each pulled FitInset toward the item's middle.
        private static IEnumerable<Vector3> FitPoints(Mesh mesh, Matrix4x4 place)
        {
            Vector3[] points = mesh.vertices.Select(vertex => place.MultiplyPoint3x4(vertex)).ToArray();
            if (points.Length == 0) yield break;
            Vector3 middle = points.Aggregate(Vector3.zero, (sum, p) => sum + p) / points.Length;
            foreach (Vector3 p in points) yield return Vector3.Lerp(p, middle, FitInset);
        }

        // The decor (pennants, banners, torches, flames, trees) a DecorView draws for the castle: its test points, and the feet of its
        // instanced items (torches stand on their foot).
        private static (List<Vector3> Points, List<Vector3> Feet) DecorPoints(Sample sample, SiegeLookSettings look)
        {
            var root = new GameObject("Fit decor");
            DecorView decor = root.AddComponent<DecorView>();
            decor.Bind(sample.Castle, sample.Grid, root.transform, look.Decor, new BuildSettings().BlockHeight, new CutawayState(), new PhaseMachine(),
                AssetDatabase.LoadAssetAtPath<Material>(CastleArchitect.Siege.Editor.SiegePreviewBuild.DecorMaterialPath), AssetDatabase.LoadAssetAtPath<Material>(CastleArchitect.Siege.Editor.SiegePreviewBuild.DecorGlowMaterialPath));
            decor.RefreshNow();
            var points = new List<Vector3>();
            var feet = new List<Vector3>();
            const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
            foreach (object batch in (IList)typeof(DecorView).GetField("_batches", Private).GetValue(decor))
            {
                var mesh = (Mesh)batch.GetType().GetField("Mesh").GetValue(batch);
                foreach (object item in (IList)batch.GetType().GetField("Items").GetValue(batch))
                {
                    Type type = item.GetType();
                    var foot = (Vector3)type.GetField("Foot").GetValue(item);
                    feet.Add(foot);
                    points.AddRange(FitPoints(mesh, Matrix4x4.TRS(foot, (Quaternion)type.GetField("Rotation").GetValue(item), (Vector3)type.GetField("Scale").GetValue(item))));
                }
            }
            foreach (object part in (IList)typeof(DecorView).GetField("_parts", Private).GetValue(decor))
                points.AddRange(FitPoints((Mesh)part.GetType().GetField("Mesh").GetValue(part), (Matrix4x4)part.GetType().GetField("Local").GetValue(part)));
            decor.Unbind();
            UnityEngine.Object.DestroyImmediate(root);
            return (points, feet);
        }

        // The vertices of every range ring (ShowAll, as with R held), in the grid's space: rings lie flat a little above the ground.
        private static List<Vector3> RingPoints(Sample sample, SiegeLookSettings look, TowerFireSettings fire)
        {
            var root = new GameObject("Fit rings");
            var rings = new TowerRangeView(root.transform, sample.Grid, sample.Castle, fire, look.Range, new BuildSettings().BlockHeight) { ShowAll = true };
            rings.Tick(true, true, null, -1);
            var points = root.GetComponentsInChildren<MeshFilter>().SelectMany(filter =>
                filter.sharedMesh.vertices.Select(vertex => root.transform.InverseTransformPoint(filter.transform.TransformPoint(vertex)))).ToList();
            rings.Dispose();
            UnityEngine.Object.DestroyImmediate(root);
            return points;
        }

        private static void CheckFit(DualWallModuleSet set)
        {
            SiegeLookSettings look = SiegeLookSettings.Parse(File.ReadAllText(SiegeLookPath));
            TowerFireSettings fire = TowerFireSettings.Parse(File.ReadAllText(TowerDataPath));
            int decorPoints = 0, feet = 0, ringPoints = 0, buriedDecor = 0, floating = 0, buriedRings = 0;
            foreach (Sample sample in DetailSamples().Append(DemoRingSample(GameBatter())))
            {
                List<(Vector3[] vertices, int[] triangles)> pieces = DetailSoups(sample, set), procedural = DetailSoups(sample, null);
                DualCastleView plain = BindView(sample, null);
                (Vector3[] vertices, int[] triangles) blocks = Soup(CellMeshes(plain).Select(cell => cell.Value));
                Release(plain);
                // Buried: inside a detail drawn from pieces, but not inside the procedural detail it replaces. The foot of a tower fills the tower
                // too (story 045), so neither is a point that the procedural castle has inside its blocks: the middle of a tower's own range disc.
                // That lies on the tower's axis, where faces share a corner and a ray crosses all or none, so it is probed just beside it.
                var beside = new Vector3(0.001f, 0f, 0.0017f);
                bool Buried(Vector3 p) => pieces.Any(soup => Inside(soup.vertices, soup.triangles, p)) &&
                    !procedural.Any(soup => Inside(soup.vertices, soup.triangles, p)) && !Inside(blocks.vertices, blocks.triangles, p + beside);
                (List<Vector3> points, List<Vector3> itemFeet) = DecorPoints(sample, look);
                List<Vector3> rings = RingPoints(sample, look, fire);
                decorPoints += points.Count;
                feet += itemFeet.Count;
                ringPoints += rings.Count;
                int decorHere = points.Count(Buried), ringsHere = rings.Count(Buried);
                // Floating: a foot that rested on a procedural detail's top and has no piece under it at that height.
                bool Rests(List<(Vector3[] vertices, int[] triangles)> soups, Vector3 foot)
                {
                    float top = TopOf(soups, new Vector2(foot.x, foot.z));
                    return top <= foot.y + RestingGap && top >= foot.y - RestingGap;
                }
                int floatingHere = itemFeet.Count(foot => Rests(procedural, foot) && !Rests(pieces, foot));
                foreach (Vector3 p in rings.Where(Buried).Take(4)) Log.AppendLine($"  {sample.Name}: ring point {p.ToString("F3")} in a detail");
                if (decorHere + ringsHere + floatingHere > 0)
                    Log.AppendLine($"  {sample.Name}: {decorHere} decor points and {ringsHere} ring points buried in pieces, {floatingHere} feet floating");
                buriedDecor += decorHere;
                buriedRings += ringsHere;
                floating += floatingHere;
            }
            Log.AppendLine($"INFO fit: {decorPoints} decor points ({feet} instanced items), {ringPoints} range-ring points");
            Check("the fit samples hold decor and range rings", true, decorPoints > 0 && feet > 0 && ringPoints > 0);
            Check("AC-11 pennant, banner, torch, flame and tree points buried in a detail drawn from pieces (not in the procedural one)", 0, buriedDecor);
            Check("AC-11 decor feet that rested on a procedural detail and float above the pieces", 0, floating);
            Check("AC-11 range-ring points buried in a detail drawn from pieces (not in the procedural one)", 0, buriedRings);
        }

        // ---- AC-10 ----

        private static void MeasureRings(DualWallModuleSet set)
        {
            // The 24-point ring of story 043 (7 x 7 outline); the edit is one block beside it. Four blocks high it has battered bases.
            foreach (int blocks in new[] { 3, 4 })
            {
                Sample ring = LiveDetailSample("ring24-" + blocks, SquareRing(2, 8, blocks));
                Measure(null, ring, $"24-point ring {blocks} blocks high, authored walls off");
                Measure(set, ring, $"24-point ring {blocks} blocks high, authored walls on");
            }
            Sample towers = TowerRing();
            int[] towerPoints = { V(2, 5), V(4, 4), V(8, 5), V(6, 6) };
            foreach ((DualWallModuleSet used, string walls) in new[] { ((DualWallModuleSet)null, "off"), (set, "on") })
            {
                Measure(used, towers, $"24-point ring 4 blocks high with four towers, authored walls {walls}");
                Measure(used, towers, $"the same ring, authored walls {walls}, each edit a block on top of a tower", i => new VertexAddress(towerPoints[i % 4], 5));
            }
        }

        private static double Median(List<double> times)
        {
            times.Sort();
            return times[times.Count / 2];
        }

        private static void Measure(DualWallModuleSet set, Sample sample, string what, Func<int, VertexAddress> editAt = null)
        {
            const int repeats = 10;
            editAt ??= i => new VertexAddress(V(1, 3 + i % 5), 0); // beside the ring
            var rebuild = new List<double>();
            for (int i = 0; i < repeats + 1; i++)
            {
                Stopwatch watch = Stopwatch.StartNew();
                DualCastleView view = BindView(sample, set);
                watch.Stop();
                if (i > 0) rebuild.Add(watch.Elapsed.TotalMilliseconds); // the first run compiles and warms up
                Release(view);
            }

            DualCastleView following = BindView(sample, set);
            var counted = new List<string>();
            int allTriangles = 0, allDraws = 0;
            void Count(string kind, IEnumerable<Mesh> meshes)
            {
                int triangles = 0, draws = 0;
                foreach (Mesh mesh in meshes)
                    for (int part = 0; part < mesh.subMeshCount; part++)
                    {
                        triangles += (int)mesh.GetIndexCount(part) / 3;
                        if (mesh.GetIndexCount(part) > 0) draws++;
                    }
                counted.Add($"{kind} {triangles} in {draws}");
                allTriangles += triangles;
                allDraws += draws;
            }
            Count("cells", CellMeshes(following).Select(cell => cell.Value));
            Count("details", PointObjects(following, "_accessObjects").Select(entry => entry.Mesh));
            Count("flares", PointObjects(following, "_batters").Select(entry => entry.Mesh));
            Count("towers", PointObjects(following, "_towers").Select(entry => entry.Mesh));

            var edit = new List<double>();
            var redraw = new List<double>();
            for (int i = 0; i < repeats; i++)
            {
                VertexAddress point = editAt(i);
                Stopwatch watch = Stopwatch.StartNew();
                sample.Castle.ApplyEdits(new[] { VertexEdit.Place(point, BlockId, 0) });
                watch.Stop();
                edit.Add(watch.Elapsed.TotalMilliseconds);
                redraw.Add(following.LastRedrawMilliseconds);
                sample.Castle.ApplyEdits(new[] { VertexEdit.Remove(point) });
            }
            Release(following);
            Log.AppendLine($"AC-10 {what}: full rebuild median {Median(rebuild):F2} ms (min {rebuild[0]:F2}, max {rebuild[rebuild.Count - 1]:F2}); " +
                $"one block placed (state + view) median {Median(edit):F2} ms (min {edit[0]:F2}, max {edit[edit.Count - 1]:F2}), of which the view {Median(redraw):F2} ms; " +
                $"triangles {allTriangles} in {allDraws} draw calls (one per non-empty sub-mesh, upper bound): {string.Join(", ", counted)}; {repeats} runs each");
        }

        /// <summary>Only the timings of AC-10, three times over, to the file after <c>-measurePath</c>.</summary>
        public static void MeasureOnly()
        {
            Log.Clear();
            var set = AssetDatabase.LoadAssetAtPath<DualWallModuleSet>(SetPath);
            for (int pass = 1; pass <= 3; pass++)
            {
                Log.AppendLine("Pass " + pass);
                MeasureRings(set);
            }
            File.WriteAllText(Argument("-measurePath"), Log.ToString());
        }
    }
}
