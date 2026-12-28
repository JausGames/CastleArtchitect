using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using CastleArchitect.Building;
using CastleArchitect.Siege;
using UnityEngine;

namespace CastleArchitect.DualGrid.Editor
{
    /// <summary>
    /// Story 048 checks: AC-4 the timber framing (no beam crosses a window, shutter or door; none pokes through a corner or the roof) and AC-5 the
    /// damage fit of houses (no loose beam, ledge, quoin or stone window over a broken house; marks show on all three styles).
    /// </summary>
    public static partial class WallSeamValidation
    {
        private const float FramingTolerance = 0.002f;

        private static object HouseOpenings(DualCastleView view) => typeof(DualCastleView).GetField("_houseOpenings", Hidden).GetValue(view);

        // The meshes a house draws apart from its cells: merged timber and the opening timber and stone.
        private static List<Mesh> HouseSideMeshes(DualCastleView view)
        {
            var meshes = new List<Mesh>();
            if (view.HouseTimberMesh != null && view.HouseTimberMesh.vertexCount > 0) meshes.Add(view.HouseTimberMesh);
            if (view.HouseOpeningTimberMesh != null && view.HouseOpeningTimberMesh.vertexCount > 0) meshes.Add(view.HouseOpeningTimberMesh);
            object openings = HouseOpenings(view);
            var stone = openings?.GetType().GetProperty("StoneMesh")?.GetValue(openings) as Mesh;
            if (stone != null && stone.vertexCount > 0) meshes.Add(stone);
            return meshes;
        }

        private static bool TriangleHitsBox(Vector2 a, Vector2 b, Vector2 c, Vector2 low, Vector2 high)
        {
            if (Mathf.Max(a.x, Mathf.Max(b.x, c.x)) <= low.x || Mathf.Min(a.x, Mathf.Min(b.x, c.x)) >= high.x) return false;
            if (Mathf.Max(a.y, Mathf.Max(b.y, c.y)) <= low.y || Mathf.Min(a.y, Mathf.Min(b.y, c.y)) >= high.y) return false;
            Vector2[] triangle = { a, b, c };
            Vector2[] box = { low, new Vector2(high.x, low.y), high, new Vector2(low.x, high.y) };
            for (int i = 0; i < 3; i++)
            {
                Vector2 edge = triangle[(i + 1) % 3] - triangle[i], axis = new Vector2(-edge.y, edge.x);
                float t0 = Vector2.Dot(triangle[0], axis), t1 = Vector2.Dot(triangle[1], axis), t2 = Vector2.Dot(triangle[2], axis);
                float tMin = Mathf.Min(t0, Mathf.Min(t1, t2)), tMax = Mathf.Max(t0, Mathf.Max(t1, t2)), bMin = float.MaxValue, bMax = float.MinValue;
                foreach (Vector2 corner in box)
                {
                    float d = Vector2.Dot(corner, axis);
                    bMin = Mathf.Min(bMin, d);
                    bMax = Mathf.Max(bMax, d);
                }
                if (tMax <= bMin || bMax <= tMin) return false;
            }
            return true;
        }

        // Beams of one framed face against its opening and its bounds. Crossing: triangles that enter the clear opening (the window or door with its
        // frame and shutters, shrunk by the tolerance). Outside: vertices beyond the ends of the face, below its floor, above the head of the storey
        // (the roof or the storey above stands there), or deeper or prouder than the authored beam.
        private static (int Crossing, int Outside, int Triangles) FrameProblems(DualHousePieceSet kit, float height,
            (Vector2 A, Vector2 B, float Floor, float Half, Vector2 Centre, int Flags) frame, WallModule beams)
        {
            Vector2 span = frame.B - frame.A;
            float width = span.magnitude;
            Vector2 along = span / width, outward = new Vector2(along.y, -along.x);
            float minOut = kit.Beam.Vertices.Min(v => v.z), maxOut = kit.Beam.Vertices.Max(v => v.z);
            Vector3 Local(Vector3 p) => new Vector3(Vector2.Dot(new Vector2(p.x, p.z) - frame.A, along), p.y - frame.Floor, Vector2.Dot(new Vector2(p.x, p.z) - frame.A, outward));
            int outside = 0, crossing = 0;
            bool opening = (frame.Flags & 2) != 0;
            float centre = Vector2.Dot(frame.Centre - frame.A, along);
            bool door = opening && Mathf.Abs(frame.Half - (kit.Openings.DoorSize.x * 0.5f + kit.Openings.Frame)) < 1e-4f;
            float low = door ? 0f : kit.Openings.WindowLift, high = door ? kit.Openings.DoorSize.y + kit.Openings.Frame : kit.Openings.WindowLift + kit.Openings.WindowHeight;
            Vector2 boxLow = new Vector2(centre - frame.Half + FramingTolerance, low + FramingTolerance), boxHigh = new Vector2(centre + frame.Half - FramingTolerance, high - FramingTolerance);
            foreach (Vector3 vertex in beams.Vertices)
            {
                Vector3 l = Local(vertex);
                if (l.x < -FramingTolerance || l.x > width + FramingTolerance || l.y < -FramingTolerance || l.y > height + FramingTolerance ||
                    l.z < minOut - FramingTolerance || l.z > maxOut + FramingTolerance) outside++;
            }
            for (int i = 0; i < beams.Triangles.Length; i += 3)
            {
                Vector3 a = Local(beams.Vertices[beams.Triangles[i]]), b = Local(beams.Vertices[beams.Triangles[i + 1]]), c = Local(beams.Vertices[beams.Triangles[i + 2]]);
                if (opening && TriangleHitsBox(new Vector2(a.x, a.y), new Vector2(b.x, b.y), new Vector2(c.x, c.y), boxLow, boxHigh)) crossing++;
            }
            return (crossing, outside, beams.Triangles.Length / 3);
        }

        private static void CheckHouseFraming(DualWallModuleSet set)
        {
            DualHousePieceSet kit = set.Houses;
            float height = new BuildSettings().BlockHeight;
            int faces = 0, triangles = 0, crossing = 0, outside = 0;
            foreach (bool warped in new[] { false, true })
                foreach (string kind in new[] { "beside", "onwalls", "tower" })
                {
                    Sample sample = StyleSample(kind, warped);
                    DualCastleView view = BindHouseView(sample, set);
                    try
                    {
                        object openings = HouseOpenings(view);
                        var solids = ((IEnumerable)openings.GetType().GetMethod("FrameSolids", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(openings, null)).Cast<object>().ToList();
                        foreach (object solid in solids)
                        {
                            var frame = ((Vector2, Vector2, float, float, Vector2, int))solid.GetType().GetField("Item1").GetValue(solid);
                            var geometry = (WallModule)solid.GetType().GetField("Item2").GetValue(solid);
                            var problems = FrameProblems(kit, height, (frame.Item1, frame.Item2, frame.Item3, frame.Item4, frame.Item5, frame.Item6), geometry);
                            faces++;
                            triangles += problems.Triangles;
                            crossing += problems.Crossing;
                            outside += problems.Outside;
                            if (problems.Crossing > 0) Log.AppendLine($"  crossing: {sample.Name} A {frame.Item1} B {frame.Item2} floor {frame.Item3:F3} half {frame.Item4:F3} centre {frame.Item5} flags {frame.Item6}: {problems.Crossing} triangles");
                        }
                    }
                    finally { Release(view); }
                }

            // Synthetic faces of every width, with and without a window or a door, through the real framing code: braces show where the real grid has none.
            DualCastleView host = BindHouseView(StyleSample("beside", false), set);
            try
            {
                object openings = HouseOpenings(host);
                MethodInfo append = openings.GetType().GetMethod("AppendFrame", BindingFlags.Instance | BindingFlags.NonPublic);
                float doorHalf = kit.Openings.DoorSize.x * 0.5f + kit.Openings.Frame;
                int syntheticFaces = 0, syntheticBraces = 0;
                foreach (float width in new[] { 0.3f, 0.45f, 0.6f, 0.9f, 1.2f, 1.6f, 2.4f })
                    foreach (int flags in new[] { 1, 0, 3, 2 })
                        foreach (float half in new[] { 0f, 0.08f, doorHalf })
                        {
                            if ((flags & 2) == 0 && half > 0f || (flags & 2) != 0 && half == 0f) continue;
                            // Only openings the facade rule would allow: clear of both ends of the face by the set's end clearance.
                            if ((flags & 2) != 0 && (width * 0.4f - half < kit.Openings.EndClearance || width * 0.6f - half < kit.Openings.EndClearance)) continue;
                            Vector2 a = new Vector2(2f, 3f), b = a + new Vector2(0.8f, 0.6f) * width, centre = Vector2.Lerp(a, b, 0.4f);
                            var frame = (A: a, B: b, Floor: 0.72f, Half: half, Centre: centre, Flags: flags);
                            var vertices = new List<Vector3>();
                            var normals = new List<Vector3>();
                            var tris = new List<int>();
                            append.Invoke(openings, new object[] { kit, frame, vertices, normals, tris });
                            var geometry = new WallModule(vertices.ToArray(), normals.ToArray(), tris.ToArray());
                            var problems = FrameProblems(kit, height, frame, geometry);
                            faces++;
                            syntheticFaces++;
                            triangles += problems.Triangles;
                            crossing += problems.Crossing;
                            outside += problems.Outside;
                            syntheticBraces += problems.Triangles > 0 ? 1 : 0;
                        }
                Log.AppendLine($"INFO AC-4 framing: {faces} framed faces ({syntheticFaces} synthetic widths), {triangles} beam triangles");
                Check("AC-4 beams that enter a window, shutter or door", 0, crossing);
                Check("AC-4 beam vertices beyond a corner, under the floor, over the head of the storey or off the authored proud/depth", 0, outside);
                Check("AC-4 the faces hold beams to check", true, faces > 10 && triangles > 0 && syntheticBraces > 0);

                // Planted faults: a post through the middle of a window and a beam that runs past the corner must be caught.
                Vector2 pa = new Vector2(2f, 3f), pb = pa + new Vector2(1.2f, 0f);
                var window = (A: pa, B: pb, Floor: 0.72f, Half: 0.1f, Centre: pa + new Vector2(0.6f, 0f), Flags: 3);
                float lift = kit.Openings.WindowLift;
                var planted = new List<Vector3>();
                var plantedNormals = new List<Vector3>();
                var plantedTriangles = new List<int>();
                DualCellMeshBuilder.AppendBeam(kit.Beam, kit.BeamEndBevel, new Vector3(2.6f, 0.72f, 3f), new Vector3(2.6f, 0.72f + lift + 0.05f, 3f), new Vector2(0f, -1f), planted, plantedTriangles, plantedNormals);
                var through = FrameProblems(kit, height, window, new WallModule(planted.ToArray(), plantedNormals.ToArray(), plantedTriangles.ToArray()));
                Check("AC-4 planted post through a window is caught", true, through.Crossing > 0);
                planted.Clear(); plantedNormals.Clear(); plantedTriangles.Clear();
                DualCellMeshBuilder.AppendBeam(kit.Beam, kit.BeamEndBevel, new Vector3(1.9f, 0.72f + 0.1f, 3f), new Vector3(2.4f, 0.72f + 0.1f, 3f), new Vector2(0f, -1f), planted, plantedTriangles, plantedNormals);
                var poking = FrameProblems(kit, height, window, new WallModule(planted.ToArray(), plantedNormals.ToArray(), plantedTriangles.ToArray()));
                Check("AC-4 planted beam through a corner is caught", true, poking.Outside > 0);
                planted.Clear(); plantedNormals.Clear(); plantedTriangles.Clear();
                DualCellMeshBuilder.AppendBeam(kit.Beam, kit.BeamEndBevel, new Vector3(2.1f, 0.72f, 3f), new Vector3(2.1f, 0.72f + height + 0.05f, 3f), new Vector2(0f, -1f), planted, plantedTriangles, plantedNormals);
                var roof = FrameProblems(kit, height, window, new WallModule(planted.ToArray(), plantedNormals.ToArray(), plantedTriangles.ToArray()));
                Check("AC-4 planted post through the roof is caught", true, roof.Outside > 0);
            }
            finally { Release(host); }
        }

        // ---- AC-5: damage over houses ----

        // The distance of a point to the nearest drawn cell triangle, by a coarse hash of the triangles.
        private sealed class SurfaceIndex
        {
            private const float Bin = 0.15f;
            private readonly Dictionary<(int, int, int), List<(Vector3 A, Vector3 B, Vector3 C)>> _bins = new Dictionary<(int, int, int), List<(Vector3, Vector3, Vector3)>>();

            public SurfaceIndex(IEnumerable<Mesh> meshes)
            {
                foreach (Mesh mesh in meshes)
                {
                    Vector3[] v = mesh.vertices;
                    int[] t = mesh.triangles;
                    for (int i = 0; i < t.Length; i += 3)
                    {
                        Vector3 a = v[t[i]], b = v[t[i + 1]], c = v[t[i + 2]];
                        Vector3 low = Vector3.Min(a, Vector3.Min(b, c)), high = Vector3.Max(a, Vector3.Max(b, c));
                        for (int x = Mathf.FloorToInt(low.x / Bin); x <= Mathf.FloorToInt(high.x / Bin); x++)
                            for (int y = Mathf.FloorToInt(low.y / Bin); y <= Mathf.FloorToInt(high.y / Bin); y++)
                                for (int z = Mathf.FloorToInt(low.z / Bin); z <= Mathf.FloorToInt(high.z / Bin); z++)
                                {
                                    if (!_bins.TryGetValue((x, y, z), out var list)) _bins[(x, y, z)] = list = new List<(Vector3, Vector3, Vector3)>();
                                    list.Add((a, b, c));
                                }
                    }
                }
            }

            public float Distance(Vector3 p, float reach)
            {
                float best = float.MaxValue;
                int r = Mathf.CeilToInt(reach / Bin);
                int cx = Mathf.FloorToInt(p.x / Bin), cy = Mathf.FloorToInt(p.y / Bin), cz = Mathf.FloorToInt(p.z / Bin);
                for (int x = cx - r; x <= cx + r; x++)
                    for (int y = cy - r; y <= cy + r; y++)
                        for (int z = cz - r; z <= cz + r; z++)
                            if (_bins.TryGetValue((x, y, z), out var list))
                                foreach (var tri in list) best = Mathf.Min(best, PointToTriangle(p, tri.A, tri.B, tri.C));
                return best;
            }

            private static float PointToTriangle(Vector3 p, Vector3 a, Vector3 b, Vector3 c)
            {
                Vector3 ab = b - a, ac = c - a, ap = p - a;
                float d1 = Vector3.Dot(ab, ap), d2 = Vector3.Dot(ac, ap);
                if (d1 <= 0f && d2 <= 0f) return (p - a).magnitude;
                Vector3 bp = p - b;
                float d3 = Vector3.Dot(ab, bp), d4 = Vector3.Dot(ac, bp);
                if (d3 >= 0f && d4 <= d3) return (p - b).magnitude;
                float vc = d1 * d4 - d3 * d2;
                if (vc <= 0f && d1 >= 0f && d3 <= 0f) return (p - (a + ab * (d1 / (d1 - d3)))).magnitude;
                Vector3 cp = p - c;
                float d5 = Vector3.Dot(ab, cp), d6 = Vector3.Dot(ac, cp);
                if (d6 >= 0f && d5 <= d6) return (p - c).magnitude;
                float vb = d5 * d2 - d1 * d6;
                if (vb <= 0f && d2 >= 0f && d6 <= 0f) return (p - (a + ac * (d2 / (d2 - d6)))).magnitude;
                float va = d3 * d6 - d5 * d4;
                if (va <= 0f && d4 - d3 >= 0f && d5 - d6 >= 0f) return (p - (b + (c - b) * ((d4 - d3) / ((d4 - d3) + (d5 - d6))))).magnitude;
                float denom = 1f / (va + vb + vc);
                return (p - (a + ab * (vb * denom) + ac * (vc * denom))).magnitude;
            }
        }

        // How many vertices of the pieces a house draws apart from its cells (timber, ledges, quoin-free stone, stone windows) stand more than `reach` from every drawn cell.
        private static int LooseHousePieces(DualCastleView view, float reach, bool plantFault, out int vertices)
        {
            var index = new SurfaceIndex(CellMeshes(view).Select(cell => cell.Value));
            int loose = 0;
            vertices = 0;
            foreach (Mesh mesh in HouseSideMeshes(view))
            {
                Vector3[] v = mesh.vertices;
                for (int i = 0; i < v.Length; i++)
                {
                    Vector3 p = plantFault && i == 0 ? v[i] + Vector3.up * 0.5f : v[i];
                    vertices++;
                    float distance = index.Distance(p, reach * 6f);
                    if (distance > reach) { loose++; if (!plantFault && loose <= 3) Log.AppendLine($"  loose vertex of {mesh.name}: {p.x:F3},{p.y:F3},{p.z:F3} nearest cell surface {distance:F3}"); }
                }
            }
            return loose;
        }

        private static Sample PlainHouseSample()
        {
            var edits = Join(Slab(3, 7, 3, 7), Upper(2, 4, 6, 4, 6));
            return LiveSample("plain-house", _ => edits);
        }

        private static void CheckHouseDamage(DualWallModuleSet set)
        {
            SiegeLookSettings look = SiegeLookSettings.Parse(System.IO.File.ReadAllText(SiegeLookPath));
            const float reach = 0.1f;
            int loose = 0, vertices = 0, patches = 0, patchesOnAir = 0, buried = 0, floating = 0, stages = 0;

            // Floating pieces: break the house and the wall beside it block by block, as a wave does, and look at what the view still draws.
            Sample sample = StyleSample("beside", false);
            DualCastleView view = BindHouseView(sample, set);
            var rig = new DamageRig(sample, view, look);
            try
            {
                sample.Castle.BeginSiege();
                int before = LooseHousePieces(view, reach, false, out int drawn);
                Log.AppendLine($"INFO AC-5 house damage: {drawn} house-piece vertices drawn before any damage");
                Check("AC-5 house pieces away from every wall before any damage", 0, before);
                var order = new[] { At(4, 5, 2), At(5, 5, 2), At(6, 5, 2), At(7, 5, 3), At(7, 5, 2), At(4, 4, 1), At(4, 5, 1), At(7, 5, 1), At(5, 5, 1), At(6, 5, 1), At(6, 6, 1), At(4, 6, 1) };
                foreach (VertexAddress block in order)
                {
                    if (!sample.Castle.Contains(block)) continue;
                    Quiet(() => rig.Health.Damage(block, rig.Health.MaxHealthOf(block)));
                    stages++;
                    int now = LooseHousePieces(view, reach, false, out int count);
                    vertices += count;
                    loose += now;
                    if (now > 0) Log.AppendLine($"  loose house pieces after {block.VertexIndex}@{block.Level} fell: {now}");
                }
                Check("AC-5 planted floating house piece is caught", true, LooseHousePieces(view, reach, true, out _) > 0);
            }
            finally { rig.Release(); Release(view); }
            Check("AC-5 beams, ledges, quoins and stone windows left floating by broken houses", 0, loose);
            var faults = HouseMarkFaults(set, look, true);
            patches += faults.Patches; patchesOnAir += faults.OnAir; buried += faults.Buried; floating += faults.Floating;
            Check("AC-5 damage marks: styles and tiers with no patch that crosses the face and shows", 0, faults.Unseen);
            Log.AppendLine($"INFO AC-5 house damage: {stages} blocks broken in turn, {vertices} house-piece vertices tested, {patches} patches and rims on three styles, {patchesOnAir} of them on a face with air beside it");
            Check("AC-5 damage patches and rims buried in what stands on a house face", 0, buried);
            Check("AC-5 damage patches and rims that do not reach into their house", 0, floating);

            // Planted faults: marks sunk into the house, and marks held off it, must both be caught. Story 050 slice 2: wall and house patches stand on
            // their faces by patch_stand_out, so patch_centre no longer moves them. The held fault is planted in the stand-out. The sunk one cannot be:
            // with a negative stand-out the face finder finds no room and draws nothing, so nothing is buried (story 050 slice 3). Instead the marks are
            // drawn at the real stand-out and each patch and rim is then moved back along its own normal by its own depth, which puts its front behind the face.
            SiegeLookSettings held = SiegeLookSettings.Parse(System.IO.File.ReadAllText(SiegeLookPath));
            held.Damage.patch_stand_out = PlantedHeldStandOut;
            MarkFaults sunkFaults = HouseMarkFaults(set, look, false, true), heldFaults = HouseMarkFaults(set, held, false);
            Log.AppendLine($"INFO AC-5 planted marks: sunk by their own depth: {sunkFaults.Patches} patches and rims, buried {sunkFaults.Buried}, unseen {sunkFaults.Unseen}; held stand-out {PlantedHeldStandOut}: floating {heldFaults.Floating}");
            Check("AC-5 planted sunk marks were drawn before they were moved", true, sunkFaults.Patches > 0);
            Check("AC-5 planted stand-out that sinks the marks is caught", true, sunkFaults.Buried > 0 && sunkFaults.Unseen > 0);
            Check("AC-5 planted stand-out that holds the marks off the house is caught", true, heldFaults.Floating > 0);
        }

        /// <summary>The stand-out, in shortest edges, that plants a fault in the damage mark check (the real one is in the look data, 0.02 to 0.03): it holds
        /// the patch's back off the house (story 050 slice 2; it was patch centre 0.80 before). The sunk fault moves the drawn marks instead (slice 3).</summary>
        private const float PlantedHeldStandOut = 0.30f;

        /// <summary>What the damage marks of each house style get wrong: the patches and rims tested, those on a face with air beside it, and the counts that are buried, floating, and the style-and-tier cases with no patch that shows.</summary>
        private struct MarkFaults { public int Patches, OnAir, Buried, Floating, Unseen; }

        /// <param name="sink">Planted fault: move every drawn patch and rim back along its own normal by its own depth before it is measured.</param>
        private static MarkFaults HouseMarkFaults(DualWallModuleSet set, SiegeLookSettings look, bool log, bool sink = false)
        {
            const float chip = 0.45f, crack = 0.8f;
            var faults = new MarkFaults();
            foreach (var each in new[] { ("plaster", PlainHouseSample(), At(4, 5, 1)), ("stone", StyleSample("beside", false), At(4, 5, 1)), ("framed", StyleSample("beside", false), At(4, 5, 2)) })
            {
                Sample marked = each.Item2;
                DualCastleView markedView = BindHouseView(marked, set);
                var markRig = new DamageRig(marked, markedView, look);
                try
                {
                    VertexAddress block = each.Item3;
                    HouseStyle style = ViewStyles(markedView)[block];
                    if (log) Check($"AC-5 damage marks: the {each.Item1} block is drawn in that style", each.Item1, style.ToString().ToLowerInvariant());
                    Vector2 point = marked.Grid.Vertices[block.VertexIndex];
                    markRig.AttackFrom(block.VertexIndex, new Vector2(-1f, 0f));
                    var around = new Surroundings(marked, markedView, point, 2.5f, look.Moat.water_depth);
                    if (log) Log.AppendLine("  profile " + each.Item1 + ": " + string.Join("", Enumerable.Range(0, 14).Select(step => around.Inside(new Vector3(point.x - step * 0.05f, block.Level * 0.36f + 0.18f, point.y)) ? "#" : ".")) + " (0.05 steps west of the point)");
                    foreach (float dealt in new[] { chip, crack })
                    {
                        Quiet(() => markRig.Health.Damage(block, (dealt - (1f - markRig.Health.FractionAt(block))) * markRig.Health.MaxHealthOf(block)));
                        GameObject root = markRig.Draw(block);
                        // A patch and a rim are unit boxes scaled to their size and turned so their forward axis is the face normal.
                        if (sink)
                            foreach (MeshFilter part in root.GetComponentsInChildren<MeshFilter>(true).Where(p => p.name == "Kiln Core patch" || p.name == "Crack rim"))
                                part.transform.position -= part.transform.forward * part.transform.lossyScale.z;
                        int seen = 0;
                        foreach (MeshFilter part in root.GetComponentsInChildren<MeshFilter>(true).Where(p => p.name == "Kiln Core patch" || p.name == "Crack rim"))
                        {
                            faults.Patches++;
                            List<Vector3> corners = part.sharedMesh.vertices.Select(part.transform.TransformPoint).ToList();
                            Vector3 middle = part.transform.position;
                            Vector2 direction = Mathf.Abs(middle.x - point.x) > Mathf.Abs(middle.z - point.y) ? new Vector2(Mathf.Sign(middle.x - point.x), 0f) : new Vector2(0f, Mathf.Sign(middle.z - point.y));
                            (float inner, float outer) = Extent(corners, v => Vector2.Dot(new Vector2(v.x, v.z) - point, direction));
                            // A face with a block beside it is inside the house: its patch is meant to be under that block, so only faces on air are tested.
                            bool beside = marked.Castle.Topology.GetVertexNeighbors(block.VertexIndex).Any(next => Vector2.Dot((marked.Grid.Vertices[next] - point).normalized, direction) > 0.7f && marked.Castle.Contains(new VertexAddress(next, block.Level)));
                            if (beside) continue;
                            faults.OnAir++;
                            Vector2 front = point + direction * (outer + HouseDamageMargin), back = point + direction * (inner + crackBackstop);
                            // The face is tested at several heights of the patch: a thin course can stand over a strip of it, and the patch still shows between the courses.
                            float low = corners.Min(v => v.y), high = corners.Max(v => v.y);
                            bool visible = Enumerable.Range(0, HeightsTested).Any(step => !around.Inside(new Vector3(front.x, Mathf.Lerp(low, high, (step + 0.5f) / HeightsTested), front.y)));
                            // A rim stands out less than the core patch (0.8 of its depth), so on a framed face it sits behind the timber, which stands 0.02 out: only the core patch must show there.
                            bool hiddenByTimber = !visible && part.name == "Crack rim" && each.Item1 == "framed";
                            bool embedded = around.Inside(new Vector3(back.x, middle.y, back.y));
                            if (!visible && !hiddenByTimber) faults.Buried++;
                            if (!embedded) faults.Floating++;
                            if (part.name == "Kiln Core patch" && visible && embedded) seen++;
                            if (log && ((!visible && !hiddenByTimber) || !embedded)) Log.AppendLine($"  mark {each.Item1} {part.name} {dealt:F2}: inner {inner:F4} outer {outer:F4} visible {visible} embedded {embedded}");
                        }
                        if (seen == 0) faults.Unseen++;
                        UnityEngine.Object.DestroyImmediate(root);
                    }
                }
                finally { markRig.Release(); Release(markedView); }
            }
            return faults;
        }

        /// <summary>Heights across a damage patch at which the check looks for what stands over its front.</summary>
        private const int HeightsTested = 9;

        private const float crackBackstop = 0.004f;

        /// <summary>How far past the front of a patch the house damage check looks for what stands over it (story 048: the patch front is about 0.03 past the face, and the timber stands 0.02 out).</summary>
        private const float HouseDamageMargin = 0.004f;
    }
}
namespace CastleArchitect.DualGrid.Editor
{
    public static partial class WallSeamValidation
    {
        /// <summary>The story 048 framing and house damage checks alone, to the file after <c>-validationPath</c>.</summary>
        public static void RunHouseFitOnly()
        {
            Log.Clear(); _failures = 0;
            var set = UnityEditor.AssetDatabase.LoadAssetAtPath<DualWallModuleSet>(SetPath);
            CheckWallsOffOpenings(set);
            CheckHouseFraming(set);
            CheckHouseDamage(set);
            Log.AppendLine(_failures == 0 ? "RESULT PASS" : "RESULT FAIL " + _failures);
            System.IO.File.WriteAllText(Argument("-validationPath"), Log.ToString());
        }
    }
}
namespace CastleArchitect.DualGrid.Editor
{
    public static partial class WallSeamValidation
    {
        // Story 048 AC-8 observation: what the opening view draws with the authored walls off (log only).
        private static void CheckWallsOffOpenings(DualWallModuleSet set)
        {
            DualWallModuleSet off = Clone(set, (code, top, mesh) => mesh, false);
            try
            {
                foreach (string kind in new[] { "beside", "tower" })
                {
                    Sample sample = StyleSample(kind, false);
                    DualCastleView on = BindHouseView(sample, set), without = BindHouseView(sample, off);
                    try
                    {
                        // Observation only (no check): with the authored walls off the opening view draws no facades. DualCastleView passes _wallModules?.Houses to the opening view in the same way at commit 4f7f4d8, so this is not a story 048 change.
                        Log.AppendLine($"INFO walls off ({kind}): facades {without.HouseFacades.Count}, window vertices {(without.HouseWindowMesh != null ? without.HouseWindowMesh.vertexCount : 0)} (walls on: {on.HouseWindowMesh?.vertexCount})");
                    }
                    finally { Release(on); Release(without); }
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(off); }
        }
    }
}
