using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CastleArchitect.Building;
using CastleArchitect.Siege;
using UnityEditor;
using UnityEngine;

namespace CastleArchitect.DualGrid.Editor
{
    public static partial class WallSeamValidation
    {
        private const string GateLogPath = "production/qa/evidence/story-046-bevelled-gates/validation.log";

        /// <summary>Validate the actual authored gateway meshes, their phase lifecycle and incremental redraws.</summary>
        public static void RunGates()
        {
            Log.Clear();
            _failures = 0;
            Directory.CreateDirectory(Path.GetDirectoryName(GateLogPath));
            File.WriteAllText(GateLogPath, "RESULT FAIL: run did not finish");
            Log.AppendLine("Story 046 gateway validation " + DateTime.Now.ToString("yyyy-MM-dd HH:mm"));
            bool logging = Debug.unityLogger.logEnabled;
            Debug.unityLogger.logEnabled = false; // Edit-mode view disposal uses Destroy; assertions remain in the retained log.
            try
            {
            DualWallModuleSet set = AssetDatabase.LoadAssetAtPath<DualWallModuleSet>(SetPath);
            Check("gate modules usable", true, set != null && set.Gates != null);
            if (set == null || set.Gates == null) throw new InvalidOperationException("Gate modules missing");
            GatePieceFaults(set.Gates);
            foreach (bool warped in new[] { false, true })
                foreach (string kind in new[] { "plain", "angle", "tower", "setback", "tall", "over", "step", "border", "narrow", "wide" })
                    GateSampleChecks(GateSample(warped, kind), set);
            GateGeneratedExtrema(set);
            GateLifecycle(set);
            GateDamageFit(set);
            GateNarrowRingDamage(set);
            GateBridgeClearance(set);
            }
            finally { Debug.unityLogger.logEnabled = logging; File.WriteAllText(GateLogPath, Log.ToString() + "\nINCOMPLETE: final result not yet written"); }
            Log.AppendLine(_failures == 0 ? "RESULT PASS" : "RESULT FAIL: " + _failures);
            File.WriteAllText(GateLogPath, Log.ToString());
            Debug.Log(Log.ToString());
            if (_failures != 0) throw new InvalidOperationException("Gateway validation failed: " + GateLogPath);
        }

        private static void GateGeneratedExtrema(DualWallModuleSet set)
        {
            // These are the saved SiegePreview board settings (flat seed 173, radius 5). Unlike the synthetic stress boards,
            // this checks actual generated topology and selects the smallest/largest rule-valid wall-opening chord on that board.
            var settings = new CastleArchitect.Grid.GridSettings();
            var grid = CastleArchitect.Grid.GridGenerator.Generate(settings, Vector2Int.zero);
            var topology = new QuadTopology(grid);
            var candidates = new List<(int Gate, int A, int B, float Width)>();
            for (int gate = 0; gate < topology.VertexCount; gate++)
            {
                int[] around = topology.GetVertexNeighbors(gate);
                for (int a = 0; a < around.Length; a++)
                    for (int b = a + 2; b < around.Length; b++)
                    {
                        if (!topology.IsBorderVertex(gate) && a == 0 && b == around.Length - 1) continue;
                        candidates.Add((gate, around[a], around[b], Vector2.Distance(grid.Vertices[around[a]], grid.Vertices[around[b]]) * 0.5f));
                    }
            }
            foreach (bool widest in new[] { false, true })
            {
                Sample? chosen = null;
                float measured = 0f;
                foreach (var candidate in widest ? candidates.OrderByDescending(c => c.Width) : candidates.OrderBy(c => c.Width))
                {
                    var gateNeighbours = new HashSet<int>(topology.GetVertexNeighbors(candidate.Gate));
                    int[] aEnds = topology.GetVertexNeighbors(candidate.A).Where(p => p != candidate.Gate && !gateNeighbours.Contains(p)).ToArray();
                    int[] bEnds = topology.GetVertexNeighbors(candidate.B).Where(p => p != candidate.Gate && !gateNeighbours.Contains(p)).ToArray();
                    foreach (int aEnd in aEnds)
                        foreach (int bEnd in bEnds)
                        {
                            var built = new HashSet<int> { candidate.A, candidate.B, aEnd, bEnd };
                            int keep = Enumerable.Range(0, topology.VertexCount).Where(p => p != candidate.Gate && !built.Contains(p) && !gateNeighbours.Contains(p))
                                .OrderByDescending(p => (grid.Vertices[p] - grid.Vertices[candidate.Gate]).sqrMagnitude).First();
                            var castle = new VertexCastleState(grid, topology, new BuildSettings(), KeepId, keep);
                            castle.ApplyEdits(built.Select(p => VertexEdit.Place(new VertexAddress(p, 0), BlockId, 0)).ToList());
                            if (castle.Classify(new VertexAddress(candidate.Gate, 0)) != CellShape.Gate) continue;
                            chosen = new Sample { Name = widest ? "gate-generated-widest" : "gate-generated-narrowest", Grid = grid, Castle = castle };
                            measured = candidate.Width;
                            break;
                        }
                    if (chosen.HasValue) break;
                }
                Check("generated board " + (widest ? "widest" : "narrowest") + " rule-valid opening found", true, chosen.HasValue);
                if (!chosen.HasValue) continue;
                Log.AppendLine($"INFO {chosen.Value.Name}: opening chord {measured:F6}, seed {settings.Seed}, radius {settings.Radius}; scanned {candidates.Count} topology chords");
                GateSampleChecks(chosen.Value, set);
                GateGeneratedDamage(chosen.Value, set);
            }
        }

        private static void GateGeneratedDamage(Sample sample, DualWallModuleSet set)
        {
            int point = Enumerable.Range(0, sample.Castle.Topology.VertexCount)
                .First(p => sample.Castle.Classify(new VertexAddress(p, 0)) == CellShape.Gate);
            VertexClassifier.TryGetGateWalls(sample.Castle, point, out int a, out int b);
            sample.Castle.TryPlace(new VertexAddress(a, 1), BlockId, 0);
            sample.Castle.TryPlace(new VertexAddress(b, 1), BlockId, 0);
            DualCastleView view = BindView(sample, set);
            var holder = new GameObject("Generated gateway damage proof");
            holder.SetActive(false);
            var damage = holder.AddComponent<HealthDamageView>();
            DamageRig.Set(damage, "_look", SiegeLookSettings.Parse(File.ReadAllText(SiegeLookPath)).Damage);
            try
            {
                Check(sample.Name + " damage frame exists", true, view.TryGetGatewayFrame(point, out DualCastleView.GatewayFrame frame));
                Vector2 centre = sample.Grid.Vertices[point];
                float ground = sample.Castle.GroundLevel(point) * sample.Grid.TerrainLevelHeight;
                Mesh source = view.GatewaySurface(point);
                foreach (DamageTier tier in new[] { DamageTier.Chip, DamageTier.Crack })
                {
                    var parts = (List<TowerDamagePlan.Part>)typeof(HealthDamageView).GetMethod("GatewayPatches", Hidden)
                        .Invoke(damage, new object[] { frame, centre, tier, frame.Outward });
                    Check(sample.Name + " " + tier + " generated gatehouse has damage parts", true, parts.Count > 0);
                    foreach (TowerDamagePlan.Part part in parts.Where(p => p.Name == "Gateway ring scar"))
                    {
                        Mesh scar = HealthDamageView.GatewayScarMesh(source, new Vector3(centre.x, ground, centre.y), part);
                        Check(sample.Name + " " + tier + " ring scar has rendered facets", true, scar.vertexCount > 0);
                        if (scar.vertexCount > 0)
                        {
                            Quaternion inverse = Quaternion.Inverse(part.Rotation);
                            Vector3[] local = scar.vertices.Select(v => inverse * (v - part.Position)).ToArray();
                            float spanX = local.Max(v => v.x) - local.Min(v => v.x), spanY = local.Max(v => v.y) - local.Min(v => v.y);
                            Check(sample.Name + " scar retains modelled footprint", true, spanX >= part.Size.x - WeldDistance && spanY >= part.Size.y - WeldDistance);
                            Check(sample.Name + " scar conforms to raised ring depth", true, local.Max(v => v.z) - local.Min(v => v.z) > 0.001f);
                        }
                        var detached = new TowerDamagePlan.Part(part.Name, part.Position + Vector3.up * 20f, part.Size, part.Rotation, part.Stone);
                        Mesh absent = HealthDamageView.GatewayScarMesh(source, new Vector3(centre.x, ground, centre.y), detached);
                        Check(sample.Name + " planted detached scar produces no attachment", 0, absent.vertexCount);
                        UnityEngine.Object.DestroyImmediate(absent);
                        UnityEngine.Object.DestroyImmediate(scar);
                    }
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(holder); Release(view); }
        }

        private static void GateNarrowRingDamage(DualWallModuleSet set)
        {
            // Regression fixture measured from the real damaged-close gatehouse: reserving ring+outer bevel leaves no flat pier.
            var frame = new DualCastleView.GatewayFrame(Vector2.zero, Vector2.right, Vector2.up,
                0.2364f, 0.311f, 0.1182f, 0.3672f, 0.144f, set.Gates.RingWidth);
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var triangles = new List<int>();
            foreach (GateStonePiece piece in new[] { GateStonePiece.Block, GateStonePiece.Ring })
                set.Gates.GetPiece(piece).Append(frame.Centre, frame.Along, frame.Outward, frame.Reach, frame.Depth,
                    frame.Radius, frame.Spring, 0f, frame.Height, vertices, normals, triangles);
            var source = new Mesh { subMeshCount = 3 };
            source.SetVertices(vertices);
            source.SetTriangles(triangles, 2);
            var holder = new GameObject("Narrow ring damage fixture");
            holder.SetActive(false);
            var damage = holder.AddComponent<HealthDamageView>();
            DamageRig.Set(damage, "_look", SiegeLookSettings.Parse(File.ReadAllText(SiegeLookPath)).Damage);
            try
            {
                foreach (DamageTier tier in new[] { DamageTier.Chip, DamageTier.Crack })
                {
                    var parts = (List<TowerDamagePlan.Part>)typeof(HealthDamageView).GetMethod("GatewayPatches", Hidden)
                        .Invoke(damage, new object[] { frame, Vector2.zero, tier, frame.Outward });
                    Check(tier + " narrow-pier fallback covers both faces and legs", 4, parts.Count(p => p.Name == "Gateway ring scar"));
                    foreach (var part in parts)
                    {
                        Mesh scar = HealthDamageView.GatewayScarMesh(source, Vector3.zero, part);
                        Check(tier + " narrow-pier damage is actually renderable", true, scar.GetIndexCount(0) > 0);
                        Quaternion inverse = Quaternion.Inverse(part.Rotation);
                        var local = scar.vertices.Select(v => inverse * (v - part.Position)).ToArray();
                        Check(tier + " narrow-pier scar is at least 0.05 wide and tall", true, local.Length > 0 &&
                            local.Max(v => v.x) - local.Min(v => v.x) >= 0.05f - WeldDistance &&
                            local.Max(v => v.y) - local.Min(v => v.y) >= 0.05f - WeldDistance);
                        Check(tier + " narrow-pier scar follows ring facets rather than a floating plane", true,
                            local.Length > 0 && local.Max(v => v.z) - local.Min(v => v.z) > 0.001f);
                        var bad = new TowerDamagePlan.Part(part.Name, part.Position + Vector3.up * 20f, part.Size, part.Rotation, part.Stone);
                        Mesh absent = HealthDamageView.GatewayScarMesh(source, Vector3.zero, bad);
                        Check(tier + " planted detached narrow-pier scar rejected", 0, absent.vertexCount);
                        UnityEngine.Object.DestroyImmediate(absent);
                        UnityEngine.Object.DestroyImmediate(scar);
                    }
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(holder); UnityEngine.Object.DestroyImmediate(source); }
        }

        private static Sample GateSample(bool warped, string kind)
        {
            int y = kind == "border" ? 0 : 5;
            var grid = SquareGrid(warped, kind == "step" ? (Func<int, int>)(x => x >= 6 ? 1 : 0) : null);
            // Width extremes move the gate's two wall points without changing topology. The warped case also skews their chord.
            if (kind == "narrow" || kind == "wide" || kind == "angle")
            {
                float scale = kind == "narrow" ? 0.65f : kind == "wide" ? 1.4f : 1f;
                // GridData exposes a read-only list backed by the constructor's vertex array; construct a separate board instead.
                var points = grid.Vertices.Select(p => new Vector2((p.x - 5f) * scale + 5f, p.y)).ToArray();
                if (kind == "angle")
                {
                    // The gate is off the chord between its two wall openings: the directions from it are 136 degrees apart,
                    // rather than opposite. This exercises the chord-centred fitting even on the otherwise regular board.
                    points[V(4, y)] += new Vector2(0f, 0.4f);
                    points[V(6, y)] += new Vector2(0f, 0.4f);
                }
                var ctor = typeof(CastleArchitect.Grid.GridData).GetConstructors(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                    .Single(c => c.GetParameters().Length == 5);
                grid = (CastleArchitect.Grid.GridData)ctor.Invoke(new object[] { points, grid.Quads.Select(q => q.ToArray()).ToArray(),
                    new int[grid.Quads.Count], null, CastleArchitect.Grid.GridData.DefaultTerrainLevelHeight });
            }
            var castle = new VertexCastleState(grid, new QuadTopology(grid), new BuildSettings(), KeepId, V(0, 10));
            var edits = new List<VertexEdit>();
            int height = kind == "tall" || kind == "over" ? 3 : 1;
            foreach (int x in new[] { 2, 3, 4, 6, 7, 8 }) edits.AddRange(Column(x, y, 0, height));
            if (kind == "tower" || kind == "setback" || kind == "over")
            {
                int distance = kind == "setback" ? 2 : 1;
                edits.AddRange(Column(5 - distance, y, height, height + 1));
                edits.AddRange(Column(5 + distance, y, height, height + 1));
            }
            castle.ApplyEdits(edits);
            if (kind == "over") castle.TryPlace(new VertexAddress(V(5, y), 1), BlockId, 0);
            return new Sample { Name = "gate-" + kind + (warped ? "-warped" : "-regular"), Grid = grid, Castle = castle };
        }

        private static bool GateHasCoverage(DualCastleView view)
        {
            var count = view.CountGatewayGeometry();
            return count.Gateways > 0 && count.Procedural == 0;
        }

        private static void GateSampleChecks(Sample sample, DualWallModuleSet set)
        {
            DualCastleView view = BindView(sample, set);
            try
            {
                var count = view.CountGatewayGeometry();
                Check(sample.Name + " coverage, procedural leftovers=" + count.Procedural, true, GateHasCoverage(view));
                if (!PointObjects(view, "_gatehouses").Any()) return; // keep the failed coverage assertion and continue other samples
                var table = (System.Collections.IDictionary)typeof(DualCastleView).GetField("_gatehouses", Hidden).GetValue(view);
                int firstGateway = PointObjects(view, "_gatehouses").First().Point;
                object savedGateway = table[firstGateway];
                table.Remove(firstGateway);
                Check(sample.Name + " planted missing gateway detected", false, GateHasCoverage(view));
                table[firstGateway] = savedGateway;
                foreach (var gate in PointObjects(view, "_gatehouses"))
                {
                    Check(sample.Name + " fitted frame " + gate.Point, true, view.TryGetGatewayFrame(gate.Point, out DualCastleView.GatewayFrame frame));
                    view.TryGetGatewayGeometry(gate.Point, out int door, out Bounds db, out int iron, out Bounds ib);
                    Check(sample.Name + " closed timber door", true, door > 0 && db.size.y > 0.05f);
                    Check(sample.Name + " iron bands present", true, iron > 0);
                    float gateGround = sample.Castle.GroundLevel(gate.Point) * sample.Grid.TerrainLevelHeight;
                    Mesh[] cellMasonry = CellMeshes(view).Select(p => p.Value).ToArray();
                    Mesh[] towerMasonry = PointObjects(view, "_towers").Select(p => p.Mesh).ToArray();
                    // The cells form one joined shell, but each tower is an independent closed solid overlapping that shell.
                    // XOR across the complete collection would incorrectly classify their overlap as empty space.
                    bool ContainsMasonry(Vector3 p) => GateInside(cellMasonry, p) || towerMasonry.Any(mesh => GateInside(new[] { mesh }, p));
                    foreach (int side in new[] { -1, 1 })
                    {
                        Vector2 flat = frame.Centre + frame.Along * (side * (frame.Reach - 0.02f));
                        Vector3 contact = new Vector3(flat.x, gateGround + Mathf.Min(frame.Height * 0.45f, 0.12f), flat.y);
                        Check(sample.Name + " actual neighbouring masonry contains pier contact " + side, true, ContainsMasonry(contact));
                        Check(sample.Name + " planted detached contact detected " + side, false, ContainsMasonry(contact + Vector3.up * 20f));
                        Log.AppendLine($"INFO {sample.Name} contact {side}: cells={GateInside(cellMasonry, contact)} towers={string.Join(",", towerMasonry.Select(mesh => GateInside(new[] { mesh }, contact)))}");
                    }
                    // Measure overlap against the actual octagon's support plane; the old grid-shaped tower assumption cannot pass this.
                    if (VertexClassifier.TryGetGatehouse(sample.Castle, new VertexAddress(gate.Point, 0), out int wallA, out int wallB, out int a, out int b))
                    {
                        foreach (int tower in new[] { a, b })
                        {
                            if (tower != wallA && tower != wallB) continue; // a setback tower touches the intervening wall, not the gate block
                            TowerShaft shaft = TowerShaft.At(sample.Grid, sample.Castle.Topology, tower, new DualCastleLook().TowerSize);
                            float separation = Mathf.Abs(Vector2.Dot(shaft.Centre - frame.Centre, frame.Along));
                            float support = Enumerable.Range(0, TowerShaft.Sides).Max(side =>
                            {
                                float angle = shaft.Turn + (side + 0.5f) * 2f * Mathf.PI / TowerShaft.Sides;
                                Vector2 corner = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (shaft.Apothem / Mathf.Cos(Mathf.PI / TowerShaft.Sides));
                                return Vector2.Dot(corner, frame.Along);
                            });
                            float overlap = frame.Reach + support - separation;
                            Log.AppendLine($"INFO {sample.Name} tower {tower} chord overlap {overlap:F5}");
                            Check(sample.Name + " stone overlaps tower " + tower, true, overlap > 0f);
                            Check(sample.Name + " planted short pier detected " + tower, false, frame.Reach - (overlap + 0.02f) + support - separation > 0f);
                        }
                    }
                    Check(sample.Name + " finite fitted vertices", true, gate.Mesh.vertices.All(p => float.IsFinite(p.x) && float.IsFinite(p.y) && float.IsFinite(p.z)));
                }
                GateCompare(sample.Name + " initial", view, sample, set);
                view.Cutaway.Set(0);
                foreach (var gate in PointObjects(view, "_gatehouses"))
                {
                    Check(sample.Name + " cut roof has cap triangles", true, gate.Mesh.GetIndexCount(4) > 0);
                    Check(sample.Name + " cut roof cap material", true, gate.Object.GetComponent<Renderer>().sharedMaterials[4] == view.CutCapMaterial);
                    view.TryGetGatewayFrame(gate.Point, out DualCastleView.GatewayFrame frame);
                    float ground = sample.Castle.GroundLevel(gate.Point) * sample.Grid.TerrainLevelHeight;
                    var stone = gate.Mesh.GetTriangles(2).Select(i => gate.Mesh.vertices[i]);
                    Check(sample.Name + " cut hides all crenels", true, stone.All(p => p.y <= ground + frame.Height + WeldDistance));
                    Mesh planted = UnityEngine.Object.Instantiate(gate.Mesh);
                    planted.SetTriangles(Array.Empty<int>(), 4);
                    Check(sample.Name + " planted absent cut cap detected", false, planted.GetIndexCount(4) > 0);
                    int[] own = planted.GetTriangles(2);
                    Vector3[] moved = planted.vertices;
                    moved[own[0]] += Vector3.up * (frame.Height + 1f);
                    planted.vertices = moved;
                    Check(sample.Name + " planted above-cut crenel detected", false,
                        own.All(i => planted.vertices[i].y <= ground + frame.Height + WeldDistance));
                    UnityEngine.Object.DestroyImmediate(planted);
                }
                GateCompare(sample.Name + " cut", view, sample, set);
            }
            finally { Release(view); }
        }

        private static Dictionary<string, string> GateDrawn(DualCastleView view)
        {
            var result = Drawn(view);
            foreach (var gate in PointObjects(view, "_gatehouses")) result["gateway " + gate.Point] = HashOf(gate.Mesh) + Materials(gate.Object.GetComponent<Renderer>());
            return result;
        }

        // Odd/even ray crossings through the rendered neighbour surfaces, welded by hit distance. No runtime gate-frame fitting is
        // reused by this contact oracle: a point outside the neighbouring masonry has an even number of intersections.
        private static bool GateInside(IEnumerable<Mesh> meshes, Vector3 point)
        {
            Vector3 direction = new Vector3(0.923f, 0.237f, 0.303f).normalized;
            var hits = new List<float>();
            foreach (Mesh mesh in meshes)
            {
                Vector3[] vertices = mesh.vertices;
                int[] indices = mesh.triangles;
                for (int i = 0; i < indices.Length; i += 3)
                {
                    Vector3 a = vertices[indices[i]], edge1 = vertices[indices[i + 1]] - a, edge2 = vertices[indices[i + 2]] - a;
                    Vector3 p = Vector3.Cross(direction, edge2);
                    float determinant = Vector3.Dot(edge1, p);
                    if (Mathf.Abs(determinant) < 1e-7f) continue;
                    float inverse = 1f / determinant;
                    Vector3 delta = point - a;
                    float u = Vector3.Dot(delta, p) * inverse;
                    if (u < 0f || u > 1f) continue;
                    Vector3 q = Vector3.Cross(delta, edge1);
                    float v = Vector3.Dot(direction, q) * inverse;
                    if (v < 0f || u + v > 1f) continue;
                    float distance = Vector3.Dot(edge2, q) * inverse;
                    if (distance > 1e-5f && hits.All(hit => Mathf.Abs(hit - distance) > WeldDistance)) hits.Add(distance);
                }
            }
            return hits.Count % 2 == 1;
        }

        private static bool SameGateDrawn(Dictionary<string, string> a, Dictionary<string, string> b) =>
            a.Count == b.Count && a.All(pair => b.TryGetValue(pair.Key, out string value) && pair.Value == value);

        private static void GateCompare(string label, DualCastleView live, Sample sample, DualWallModuleSet set, bool raised = true)
        {
            DualCastleView fresh = BindFresh(sample, set, live.Cutaway.HiddenAbove);
            fresh.SetGateLook(raised, false);
            Dictionary<string, string> wanted = GateDrawn(fresh), actual = GateDrawn(live);
            Check(label + " live cells/details/towers/gates equal full rebuild", true, SameGateDrawn(wanted, actual));
            var broken = new Dictionary<string, string>(actual);
            broken[broken.Keys.First()] += " planted stale redraw";
            Check(label + " planted stale mesh caught by full-rebuild oracle", false, SameGateDrawn(wanted, broken));
            Release(fresh);
        }

        private static void GatePieceFaults(DualGatePieceSet gates)
        {
            foreach (GateStonePiece piece in Enum.GetValues(typeof(GateStonePiece)))
            {
                Mesh source = gates.RawMesh(piece);
                Check(piece + " canonical topology", null, DualGatePieceSet.Validate(source, piece));
                int[] original = source.triangles;
                foreach (string fault in new[] { "open", "flipped", "doubled" })
                {
                    Mesh planted = UnityEngine.Object.Instantiate(source);
                    int[] indices = original.ToArray();
                    if (fault == "open") indices = indices.Skip(3).ToArray();
                    else if (fault == "flipped") (indices[1], indices[2]) = (indices[2], indices[1]);
                    else indices = indices.Concat(indices.Take(3)).ToArray();
                    planted.triangles = indices;
                    Check(piece + " planted " + fault + " face detected", true, DualGatePieceSet.Validate(planted, piece) != null);
                    UnityEngine.Object.DestroyImmediate(planted);
                }
            }
        }

        private static void GateLifecycle(DualWallModuleSet set)
        {
            Sample sample = GateSample(true, "tower");
            DualCastleView view = BindView(sample, set);
            var snapshot = sample.Castle.Capture();
            int gate = V(5, 5);
            try
            {
                view.TryGetGatewayGeometry(gate, out _, out Bounds door, out _, out Bounds raisedIron);
                // Door bands also inhabit iron part0, so isolate bar vertices by the authored piece's ordering (bands precede bars).
                Mesh mesh = PointObjects(view, "_gatehouses").Single(p => p.Point == gate).Mesh;
                int bandIndices = set.Gates.RawMesh(GateStonePiece.DoorBands).triangles.Length;
                Vector3[] bars = mesh.GetTriangles(0).Skip(bandIndices).Select(i => mesh.vertices[i]).ToArray();
                Check("Build has raised bars", true, bars.Length > 0);
                Check("Build leaves lower half of door clear", true, bars.Min(v => v.y) >= door.min.y + door.size.y * 0.5f - WeldDistance);
                Check("Build bars cannot protrude through roof", true, bars.Max(v => v.y) <= new BuildSettings().BlockHeight + 0.02f);
                view.SetGateLook(false, true);
                sample.Castle.BeginSiege();
                view.TryGetGatewayGeometry(gate, out _, out _, out _, out Bounds downIron);
                Check("Test portcullis descends", true, downIron.min.y < raisedIron.min.y + 0.001f || downIron.size.y > raisedIron.size.y);
                // Remove a wall inside a second independent wall run. A new gateway may exist in the rules, never in the frozen view.
                sample.Castle.ApplyEdits(Row(2, 8, 8, 1));
                sample.Castle.TryDemolish(new VertexAddress(V(5, 8), 0));
                Check("new siege gap is a rule-derived gate", true, VertexClassifier.IsGateway(sample.Castle.Classify(new VertexAddress(V(5, 8), 0))));
                Check("new siege gap draws no arch", false, PointObjects(view, "_gatehouses").Any(p => p.Point == V(5, 8)));
                sample.Castle.EndSiege();
                view.SetGateLook(false, false);
                Check("Review derives new gate live", true, PointObjects(view, "_gatehouses").Any(p => p.Point == V(5, 8)));
                GateCompare("Review after siege", view, sample, set, false);
                sample.Castle.Restore(snapshot);
                GateCompare("Review snapshot restore", view, sample, set, false);
                // Use the production save-file wire format, board checks and load parser, rather than relabelling a snapshot.
                var board = GridIdentity.From(sample.Grid, null, Vector2Int.zero);
                DateTime savedAt = new DateTime(2026, 12, 17, 0, 0, 0, DateTimeKind.Utc);
                string json = CastleSaveFile.WriteCastleJson(sample.Castle, board, "gate validation", savedAt);
                CastleLoadResult loaded = CastleSaveFile.ReadCastleJson(json,
                    SaveLoadRules.For(sample.Castle, sample.Grid.Vertices.Count, board, id => id == BlockId));
                Check("production castle JSON loads without skipped blocks", true, loaded.Success && loaded.SkippedBlocks == 0);
                Check("planted damaged save file rejected", false,
                    CastleSaveFile.ReadCastleJson("not a castle JSON", SaveLoadRules.For(sample.Castle,
                        sample.Grid.Vertices.Count, board, id => id == BlockId)).Success);
                sample.Castle.TryPlace(new VertexAddress(V(3, 5), 1), BlockId, 0);
                if (!loaded.Success) throw new InvalidOperationException("Gate save round-trip refused: " + loaded.Message);
                sample.Castle.Restore(loaded.Snapshot);
                GateCompare("Review production JSON load", view, sample, set, false);
                Check("loaded castle reserializes identically", json,
                    CastleSaveFile.WriteCastleJson(sample.Castle, board, "gate validation", savedAt));
                view.SetGateLook(true, false);
                GateCompare("Build after restore", view, sample, set);
                sample.Castle.TryPlace(new VertexAddress(V(3, 5), 1), BlockId, 0);
                GateCompare("place", view, sample, set);
                sample.Castle.Undo(); GateCompare("undo", view, sample, set);
                sample.Castle.Redo(); GateCompare("redo", view, sample, set);
                sample.Castle.Restore(snapshot);
                using (var health = new HealthModel(sample.Castle, WaveSet.Parse(File.ReadAllText(WaveDataPath)).Health))
                {
                    view.SetGateLook(false, true);
                    sample.Castle.BeginSiege();
                    int destroyed = 0;
                    health.VertexDestroyed += _ => destroyed++;
                    Check("actual health strike breaches the gatehouse", true,
                        health.Damage(new VertexAddress(gate, 0), health.MaxHealthOf(new VertexAddress(gate, 0))));
                    Check("gate breach emitted destruction event", true, destroyed > 0);
                    Check("breached gatehouse has no floating gateway geometry", false,
                        PointObjects(view, "_gatehouses").Any(p => p.Point == gate));
                    GateCompareFrozen("actual siege gatehouse destruction", view, sample, set);
                    sample.Castle.EndSiege();
                    view.SetGateLook(false, false);
                    GateCompare("Review after actual gatehouse breach", view, sample, set, false);
                }
                sample.Castle.Restore(snapshot);
                view.SetGateLook(true, false);
                sample.Castle.TryPlace(new VertexAddress(gate, 0), BlockId, 0);
                Check("filled gate leaves no floating pieces", false, PointObjects(view, "_gatehouses").Any(p => p.Point == gate));
                GateCompare("filled gate", view, sample, set);
            }
            finally { Release(view); }
        }

        // Full geometry is rebuilt from the damaged state; only the wave-start eligibility metadata is copied from the live view.
        private static void GateCompareFrozen(string label, DualCastleView live, Sample sample, DualWallModuleSet set)
        {
            DualCastleView fresh = BindFresh(sample, set, live.Cutaway.HiddenAbove);
            try
            {
                fresh.SetGateLook(false, true);
                var field = typeof(DualCastleView).GetField("_siegeGateways", Hidden);
                var eligible = (HashSet<int>)field.GetValue(fresh);
                eligible.Clear();
                eligible.UnionWith((HashSet<int>)field.GetValue(live));
                var refresh = typeof(DualCastleView).GetMethod("RefreshGateway", Hidden);
                for (int vertex = 0; vertex < sample.Castle.Topology.VertexCount; vertex++) refresh.Invoke(fresh, new object[] { vertex });
                Check(label + " live cells/details/towers/gates equal full rebuild", true,
                    SameGateDrawn(GateDrawn(fresh), GateDrawn(live)));
            }
            finally { Release(fresh); }
        }

        private static void GateBridgeClearance(DualWallModuleSet set)
        {
            Sample sample = GateSample(true, "tower");
            DualCastleView view = BindView(sample, set);
            try
            {
                view.TryGetGatewayFrame(V(5, 5), out DualCastleView.GatewayFrame frame);
                // Check both faces and a skewed approach. The rear-most band corner must clear the stone plus raised ring.
                float thickness = (float)typeof(MoatView).GetField("Thickness", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic).GetRawConstantValue();
                float band = (float)typeof(MoatView).GetField("BandThickness", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic).GetRawConstantValue();
                foreach (int side in new[] { -1, 1 })
                    foreach (float skew in new[] { 0f, 0.3f })
                    {
                        Vector2 normal = frame.Outward * side;
                        Vector2 along = (normal + frame.Along * skew).normalized;
                        Vector2 across = new Vector2(-along.y, along.x);
                        const float width = 0.5f;
                        float Nearest(Vector2 hinge) => Vector2.Dot(hinge - frame.Centre, normal) -
                            Mathf.Abs(Vector2.Dot(across, normal)) * (width + 0.02f) * 0.5f - (thickness + band) * 0.5f;
                        Vector2 bad = frame.Centre + normal * (frame.Depth - 0.02f);
                        Vector2 fitted = MoatView.RaisedGatewayHinge(bad, along, width, frame);
                        Check($"raised bridge clears gate ring face {side}, skew {skew}", true, Nearest(fitted) >= frame.Depth + 0.03f - WeldDistance);
                        Check($"planted embedded bridge detected face {side}, skew {skew}", false, Nearest(bad) >= frame.Depth + 0.03f - WeldDistance);
                    }
            }
            finally { Release(view); }
        }

        private static bool GatePatchFits(TowerDamagePlan.Part part, DualCastleView.GatewayFrame frame, Vector2 point)
        {
            Vector2 flat = new Vector2(part.Position.x, part.Position.z) + point - frame.Centre;
            float normal = Vector2.Dot(flat, frame.Outward);
            // A patch box straddles the actual front/back stone plane. Its entire width and height lie on a solid pier.
            if (Mathf.Abs(Mathf.Abs(normal) - frame.Depth) > part.Size.z * 0.5f + WeldDistance) return false;
            for (int x = -1; x <= 1; x += 2)
                for (int y = -1; y <= 1; y += 2)
                {
                    Vector3 corner = part.Position + part.Rotation * new Vector3(x * part.Size.x * 0.5f, y * part.Size.y * 0.5f, 0f);
                    float along = Mathf.Abs(Vector2.Dot(new Vector2(corner.x, corner.z) + point - frame.Centre, frame.Along));
                    if (along < frame.Radius + 0.02f || along > frame.Reach - 0.02f || corner.y < 0.02f || corner.y > frame.Height - 0.02f) return false;
                }
            return true;
        }

        private static void GateDamageFit(DualWallModuleSet set)
        {
            SiegeLookSettings look = SiegeLookSettings.Parse(File.ReadAllText(SiegeLookPath));
            foreach (string kind in new[] { "plain", "angle", "tower", "setback", "narrow" })
            {
                Sample sample = GateSample(true, kind);
                DualCastleView view = BindView(sample, set);
                var holder = new GameObject("Gateway damage fit");
                holder.SetActive(false);
                var damage = holder.AddComponent<HealthDamageView>();
                DamageRig.Set(damage, "_look", look.Damage);
                try
                {
                    foreach (var gate in PointObjects(view, "_gatehouses"))
                    {
                        view.TryGetGatewayFrame(gate.Point, out DualCastleView.GatewayFrame frame);
                        Vector2 point = sample.Grid.Vertices[gate.Point];
                        foreach (DamageTier tier in new[] { DamageTier.Chip, DamageTier.Crack })
                        {
                            var parts = (List<TowerDamagePlan.Part>)typeof(HealthDamageView).GetMethod("GatewayPatches", Hidden)
                                .Invoke(damage, new object[] { frame, point, tier, frame.Outward });
                            Check(kind + " " + tier + " damage patches are present", true, parts.Count > 0);
                            Check(kind + " " + tier + " damage lies on solid rotated pier faces", true, parts.All(p => GatePatchFits(p, frame, point)));
                            foreach (TowerDamagePlan.Part part in parts)
                            {
                                Vector2 wrongFlat = frame.Centre - point + frame.Outward * frame.Depth;
                                var inArch = new TowerDamagePlan.Part(part.Name, new Vector3(wrongFlat.x, part.Position.y, wrongFlat.y), part.Size, part.Rotation, part.Stone);
                                Check(kind + " " + tier + " planted patch in arch detected", false, GatePatchFits(inArch, frame, point));
                                var floating = new TowerDamagePlan.Part(part.Name, part.Position + new Vector3(frame.Outward.x, 0f, frame.Outward.y), part.Size, part.Rotation, part.Stone);
                                Check(kind + " " + tier + " planted floating patch detected", false, GatePatchFits(floating, frame, point));
                            }
                        }
                    }
                }
                finally { UnityEngine.Object.DestroyImmediate(holder); Release(view); }
            }
        }
    }
}
