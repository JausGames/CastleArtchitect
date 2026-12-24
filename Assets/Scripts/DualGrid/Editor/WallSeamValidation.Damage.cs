using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using CastleArchitect.Building;
using CastleArchitect.Grid;
using CastleArchitect.Siege;
using UnityEngine;

namespace CastleArchitect.DualGrid.Editor
{
    /// <summary>
    /// Story 045 check (<c>production/epics/castle-architect/story-045-bevelled-towers.md</c>, AC-5): damage marks sit on the octagon towers.
    /// It damages the towers of the sample castles through the real health model, lets <see cref="HealthDamageView"/> draw the marks, and
    /// measures them against the drawn meshes: patches cross a free side of the shaft, and every loose piece lies on something.
    /// </summary>
    public static partial class WallSeamValidation
    {
        private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;

        // The siege's own objects round a bound view, as far as the damage view reads them. They stay inactive: nothing runs by itself.
        private sealed class DamageRig
        {
            public HealthModel Health;
            public SiegeDirector Director;
            public GameObject Holder;
            public Sample Sample;
            private SiegeLookSettings _look;

            public static void Set(object target, string field, object value) => target.GetType().GetField(field, Hidden).SetValue(target, value);

            public DamageRig(Sample sample, DualCastleView view, SiegeLookSettings look)
            {
                Sample = sample;
                _look = look;
                Holder = new GameObject("Damage rig");
                Holder.SetActive(false);
                var grid = Holder.AddComponent<GridRenderer>();
                Set(grid, "_data", sample.Grid);
                var placement = Holder.AddComponent<BlockPlacementController>();
                Set(placement, "_vertexState", sample.Castle);
                Set(placement, "_castleView", view);
                Set(placement, "_gridRenderer", grid);
                Director = Holder.AddComponent<SiegeDirector>();
                Health = new HealthModel(sample.Castle, WaveSet.Parse(System.IO.File.ReadAllText(WaveDataPath)).Health);
                Set(Director, "_placement", placement);
                Set(Director, "_grid", grid);
                Set(Director, "_look", look);
                Set(Director, "_health", Health);
            }

            public void AttackFrom(int point, Vector2 side) =>
                ((Dictionary<int, Vector2>)typeof(SiegeDirector).GetField("_attackFrom", Hidden).GetValue(Director))[point] = side;

            // The marks of one block, drawn by a damage view of its own.
            public GameObject Draw(VertexAddress block, Action<HealthDamageView> then = null)
            {
                var root = new GameObject("Marks");
                var holder = new GameObject("Damage view");
                holder.SetActive(false);
                var view = holder.AddComponent<HealthDamageView>();
                view.Configure(Director, Holder.GetComponent<GridRenderer>());
                Set(view, "_health", Health);
                Set(view, "_look", _look.Damage);
                Set(view, "_cutaway", Director.Placement.Cutaway);
                Set(view, "_root", root.transform);
                typeof(HealthDamageView).GetMethod("OnHealthChanged", Hidden).Invoke(view, new object[] { block });
                then?.Invoke(view);
                UnityEngine.Object.DestroyImmediate(holder);
                return root;
            }

            public void Release()
            {
                Health.Dispose();
                UnityEngine.Object.DestroyImmediate(Holder);
            }
        }

        // The drawn castle near a place, as triangles, with the bare ground under it.
        private sealed class Surroundings
        {
            private readonly List<(Vector3 A, Vector3 B, Vector3 C)> _faces = new List<(Vector3, Vector3, Vector3)>();
            private readonly Sample _sample;
            private readonly float _waterDepth;

            public Surroundings(Sample sample, DualCastleView view, Vector2 near, float reach, float waterDepth)
            {
                _sample = sample;
                _waterDepth = waterDepth;
                IEnumerable<Mesh> meshes = CellMeshes(view).Select(cell => cell.Value).Concat(new[] { "_towers", "_batters", "_gatehouses" }
                    .SelectMany(table => PointObjects(view, table)).Select(entry => entry.Mesh)).Concat(HouseSideMeshes(view));
                foreach (Mesh mesh in meshes)
                {
                    if (Vector2.Distance(new Vector2(mesh.bounds.center.x, mesh.bounds.center.z), near) > reach + mesh.bounds.extents.magnitude) continue;
                    Vector3[] v = mesh.vertices;
                    int[] t = mesh.triangles;
                    for (int i = 0; i < t.Length; i += 3) _faces.Add((v[t[i]], v[t[i + 1]], v[t[i + 2]]));
                }
            }

            private static bool HeightIn((Vector3 A, Vector3 B, Vector3 C) face, Vector2 p, out float height, out float facing)
            {
                height = 0f;
                var a = new Vector2(face.A.x, face.A.z);
                Vector2 ab = new Vector2(face.B.x, face.B.z) - a, ac = new Vector2(face.C.x, face.C.z) - a;
                facing = ab.x * ac.y - ab.y * ac.x;
                if (Mathf.Abs(facing) < 1e-9f) return false;
                float u = ((p - a).x * ac.y - (p - a).y * ac.x) / facing, v = (ab.x * (p - a).y - ab.y * (p - a).x) / facing;
                if (u < 0f || v < 0f || u + v > 1f) return false;
                height = face.A.y + u * (face.B.y - face.A.y) + v * (face.C.y - face.A.y);
                return true;
            }

            private bool Ground(Vector2 p, out float height)
            {
                height = 0f;
                int quad = Enumerable.Range(0, _sample.Grid.Quads.Count).Where(each => QuadMath.ContainsPoint(_sample.Grid, each, p)).DefaultIfEmpty(-1).First();
                if (quad < 0) return false;
                int region = MoatView.RegionAt(_sample.Grid, p);
                height = _sample.Grid.TerrainHeight(quad) - (_sample.Castle.IsWater(region) ? _waterDepth : 0f);
                return true;
            }

            // How far the highest surface at or below `foot` lies under it; infinite off the board.
            public float Drop(Vector3 foot)
            {
                var p = new Vector2(foot.x, foot.z);
                if (!Ground(p, out float highest)) return float.PositiveInfinity;
                if (highest > foot.y + 0.005f) return float.NegativeInfinity;
                foreach (var face in _faces)
                    if (HeightIn(face, p, out float height, out _) && height <= foot.y + 0.005f) highest = Mathf.Max(highest, height);
                return foot.y - highest;
            }

            // Whether a place lies inside the drawn castle: more faces above it look up than down.
            /// <summary>How far outward along <paramref name="direction"/> a place inside the drawn castle must move to leave it (0.2 at most).</summary>
            public float Sunk(Vector3 at, Vector2 direction)
            {
                for (float step = 0f; step <= 0.2f; step += 0.002f)
                    if (!Inside(new Vector3(at.x + direction.x * step, at.y, at.z + direction.y * step))) return step;
                return 0.2f;
            }

            public bool Inside(Vector3 at)
            {
                int solids = 0;
                foreach (var face in _faces)
                    if (HeightIn(face, new Vector2(at.x, at.z), out float height, out float facing) && height > at.y) solids += facing < 0f ? 1 : -1;
                return solids > 0;
            }
        }

        // AC-5 for damage: see the class comment.
        /// <summary>The deepest course groove a wall has had (story 048 rework 4h fixed it at half of this): how far past the front of a patch a wall may stand before the patch counts as buried.</summary>
        private const float WallGrooveReach = 0.012f;

        private static void CheckTowerDamage(DualWallModuleSet set)
        {
            const float chip = 0.45f, crack = 0.8f, reach = 2.5f, settled = 0.005f, crossing = 0.004f;
            SiegeLookSettings look = SiegeLookSettings.Parse(System.IO.File.ReadAllText(SiegeLookPath));
            BatterSettings batter = GameBatter();
            float height = new BuildSettings().BlockHeight;
            int blocks = 0, upper = 0, patches = 0, chunks = 0, shards = 0, aprons = 0, breaches = 0;
            int offSurface = 0, hiddenPatches = 0, onDoors = 0, bare = 0, loose = 0, buried = 0, looseShards = 0, moved = 0, looseApron = 0, buriedApron = 0, restless = 0, walled = 0, unmoved = 0;
            foreach (Sample sample in TowerSamples().Concat(DetailSamples()))
            {
                VertexCastleState castle = sample.Castle;
                castle.SetBatter(batter);
                DualCastleView view = BindView(sample, set);
                var rig = new DamageRig(sample, view, look);
                List<VertexAddress> towers = castle.Blocks.Select(entry => entry.Key).Where(block => castle.Classify(block) == CellShape.Tower)
                    .OrderBy(block => block.VertexIndex).ThenBy(block => block.Level).ToList();
                int turn = 0;
                foreach (VertexAddress block in towers)
                {
                    float angle = turn++ * 2.4f; // the golden angle: every direction in the end
                    rig.AttackFrom(block.VertexIndex, new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)));
                    TowerShaft shaft = TowerShaft.At(sample.Grid, castle.Topology, block.VertexIndex, new DualCastleLook().TowerSize);
                    var around = new Surroundings(sample, view, shaft.Centre, reach, look.Moat.water_depth);
                    float bottom = castle.GroundLevel(block.VertexIndex) * sample.Grid.TerrainLevelHeight + block.Level * height;
                    var doorSides = new HashSet<int>(castle.Access.Runs.SelectMany(run => run.Doors.Select(door => (door, run.Level))).Where(each =>
                        each.door.Tower == block.VertexIndex && castle.GroundLevel(each.door.Walkway) + each.Level + 1 == castle.GroundLevel(block.VertexIndex) + block.Level)
                        .Select(each => shaft.SideToward(sample.Grid.Vertices[each.door.Walkway] - shaft.Centre)));
                    blocks++;
                    if (block.Level > 0) upper++;
                    foreach (float dealt in new[] { chip, crack })
                    {
                        rig.Health.Damage(block, (dealt - (1f - rig.Health.FractionAt(block))) * rig.Health.MaxHealthOf(block));
                        GameObject root = rig.Draw(block), again = rig.Draw(block);
                        List<MeshFilter> parts = root.GetComponentsInChildren<MeshFilter>(true).ToList();
                        string Places(GameObject marks) => string.Join(";", marks.GetComponentsInChildren<MeshFilter>(true).Select(part => part.name + part.transform.localToWorldMatrix));
                        if (Places(root) != Places(again)) moved++;
                        int seen = 0;
                        foreach (MeshFilter part in parts)
                        {
                            List<Vector3> corners = part.sharedMesh.vertices.Select(part.transform.TransformPoint).ToList();
                            Vector3 middle = part.transform.position;
                            var foot = new Vector3(middle.x, corners.Min(v => v.y), middle.z);
                            if (part.name == "Kiln Core patch" || part.name == "Crack rim")
                            {
                                patches++;
                                int side = shaft.SideToward(new Vector2(middle.x, middle.z) - shaft.Centre);
                                (float inner, float outer) = Extent(corners, v => Vector2.Dot(new Vector2(v.x, v.z) - shaft.Centre, shaft.Normal(side)));
                                bool crosses = inner < shaft.Apothem - crossing && outer > shaft.Apothem + crossing;
                                if (!crosses) offSurface++;
                                Vector2 front = shaft.Centre + shaft.Normal(side) * outer;
                                // The patch is tested at the height of the course groove, whose void hid a front that touched a wall by a few millimetres (it did
                                // before story 048 rework 4h halved the groove). The front counts as buried only if the wall is still over it one groove further out.
                                Vector2 tested = shaft.Centre + shaft.Normal(side) * (outer + WallGrooveReach);
                                bool hidden = around.Inside(new Vector3(tested.x, middle.y, tested.y));
                                if (hidden) { hiddenPatches++; Log.AppendLine($"  hidden {sample.Name} {part.name} tower {block.VertexIndex}@{block.Level} side {side} tested {tested.x:F4},{middle.y:F4},{tested.y:F4} reach {outer:F4} apothem {shaft.Apothem:F4} sunk {around.Sunk(new Vector3(tested.x, middle.y, tested.y), shaft.Normal(side)):F3}"); }
                                if (doorSides.Contains(side)) onDoors++;
                                if (part.name == "Kiln Core patch" && crosses && !hidden) seen++;
                            }
                            else if (part.name == "Kiln Core chunk")
                            {
                                chunks++;
                                float drop = around.Drop(foot);
                                if (Mathf.Abs(drop) > settled) loose++;
                                if (around.Inside(middle)) buried++;
                            }
                            else if (part.name == "Kiln Core shard")
                            {
                                shards++;
                                view.TryGetTowerShape(block, out TowerShape shape);
                                float distance = Vector2.Distance(new Vector2(middle.x, middle.z), shaft.Centre), surface = bottom + height + shape.SurfaceAt(distance);
                                if (castle.Contains(new VertexAddress(block.VertexIndex, block.Level + 1)) || foot.y > surface || corners.Max(v => v.y) < surface + crossing) looseShards++;
                            }
                        }
                        if (seen == 0) bare++;
                        UnityEngine.Object.DestroyImmediate(root);
                        UnityEngine.Object.DestroyImmediate(again);
                    }
                }

                // Last, as it changes the castle. A wall beside a damaged tower moves its marks, and only then; a wave breaks the tower down.
                VertexAddress fallen = towers.FirstOrDefault(block => block.Level == 0);
                if (towers.Contains(fallen) && castle.TryGetBlock(fallen, out BlockRecord record))
                {
                    UnityEngine.Object.DestroyImmediate(rig.Draw(fallen, marks =>
                    {
                        bool Moved() => (bool)typeof(HealthDamageView).GetMethod("PlanMoved", Hidden).Invoke(marks, new object[] { fallen });
                        if (Moved()) restless++;
                        VertexCastleSnapshot before = castle.Capture();
                        int Walls() => castle.Topology.GetVertexNeighbors(fallen.VertexIndex).Count(point => castle.Contains(new VertexAddress(point, 0)));
                        int few = Walls();
                        foreach (int point in castle.Topology.GetVertexNeighbors(fallen.VertexIndex)) castle.TryPlace(new VertexAddress(point, 0), record.TypeId, record.ColorIndex);
                        if (Walls() > few)
                        {
                            walled++;
                            if (!Moved()) unmoved++;
                        }
                        castle.Restore(before);
                        rig.Health.ResetAll();
                    }));
                }
                if (towers.Contains(fallen))
                {
                    castle.BeginSiege();
                    rig.Health.Damage(fallen, rig.Health.MaxHealthOf(fallen));
                    breaches++;
                    Vector2 point = sample.Grid.Vertices[fallen.VertexIndex];
                    var around = new Surroundings(sample, view, point, reach, look.Moat.water_depth);
                    GameObject root = rig.Draw(fallen);
                    foreach (MeshFilter part in root.GetComponentsInChildren<MeshFilter>(true).Where(part => part.name == "Rubble apron"))
                    {
                        aprons++;
                        Vector3 middle = part.transform.position;
                        float drop = around.Drop(new Vector3(middle.x, part.sharedMesh.vertices.Min(v => part.transform.TransformPoint(v).y), middle.z));
                        if (Mathf.Abs(drop) > settled) looseApron++;
                        if (around.Inside(middle)) buriedApron++;
                    }
                    UnityEngine.Object.DestroyImmediate(root);
                }
                rig.Release();
                Release(view);
            }
            Log.AppendLine($"INFO damage on {blocks} tower blocks ({upper} on upper levels), chipped and cracked: {patches} patches and rims, {chunks} chunks, {shards} shards; {breaches} fallen towers, {aprons} pieces of rubble; {bare} marks without a patch that shows");
            Check("AC-5 damage patches and rims that do not cross the surface of their tower", 0, offSurface);
            Check("AC-5 damage patches and rims buried in what stands beside their tower", 0, hiddenPatches);
            Check("AC-5 damage patches and rims on a door's side", 0, onDoors);
            Check("AC-5 damaged tower blocks with no patch that shows", 0, bare);
            Check("AC-5 chunks of damaged towers with nothing right under them", 0, loose);
            Check("AC-5 chunks of damaged towers buried in the castle", 0, buried);
            Check("AC-5 shards that do not stand out of the top of their tower", 0, looseShards);
            Check("AC-5 damage marks that move when they are drawn again", 0, moved);
            Check("AC-5 damage marks redrawn though nothing beside their tower changed", 0, restless);
            Check("AC-5 damage marks that stay when walls go up round their tower", 0, unmoved);
            Check("walls went up round damaged towers", true, walled > 0);
            Check("AC-5 rubble of fallen towers with nothing right under it", 0, looseApron);
            Check("AC-5 rubble of fallen towers buried in the castle", 0, buriedApron);
            Check("the samples hold damaged towers on upper levels, and fallen ones", true, upper > 0 && breaches > 0 && aprons > 0 && chunks > 0 && shards > 0);
        }
    }
}
