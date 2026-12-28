using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using CastleArchitect.Building;
using CastleArchitect.Siege;
using UnityEditor;
using UnityEngine;

namespace CastleArchitect.DualGrid.Editor
{
    /// <summary>
    /// Story 050 AC-9, before and after on one PC: on story 047's AC-12 scene (the four-tower ring with a 3-level house inside), the time the live
    /// damage view takes to draw one wall or house block's mark, at Chip and at Crack (each block redrawn <see cref="DamagePerformanceRepeats"/>
    /// times, median per block), and the renderers, materials and triangles of all marks together. Uses only rig APIs present before story 050,
    /// so this same file runs on the code with story 050 reverted. Run with <c>-executeMethod ...RunDamagePerformance -measurePath file</c>.
    /// </summary>
    public static partial class WallSeamValidation
    {
        private const int DamagePerformanceRepeats = 10;

        public static void RunDamagePerformance()
        {
            string path = Argument("-measurePath");
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
            bool logs = UnityEngine.Debug.unityLogger.logEnabled;
            UnityEngine.Debug.unityLogger.logEnabled = false; // outside Play mode Unity complains about every Destroy of the views
            try
            {
                using (var output = new StreamWriter(path, false))
                {
                    output.WriteLine("Story 050 damage performance, " + DateTime.Now.ToString("yyyy-MM-dd HH:mm"));
                    MeasureDamageMarks(AssetDatabase.LoadAssetAtPath<DualWallModuleSet>(SetPath), output);
                }
            }
            finally { UnityEngine.Debug.unityLogger.logEnabled = logs; }
        }

        private static void MeasureDamageMarks(DualWallModuleSet set, TextWriter output)
        {
            SiegeLookSettings look = SiegeLookSettings.Parse(File.ReadAllText(SiegeLookPath));
            Sample sample = HousePerformanceRing();
            var siege = new LiveSiege(sample, set, look);
            try
            {
                LoadHouseDecorLook();
                typeof(DualCastleView).GetMethod("SetHouseLook")?.Invoke(siege.View, new object[] { null, _houseDecorLook, null, false });
                siege.Frame();
                VertexCastleState castle = sample.Castle;
                HealthModel health = siege.Rig.Health;
                List<VertexAddress> blocks = castle.Blocks.Select(entry => entry.Key)
                    .Where(block => castle.Classify(block) == CellShape.Wall || castle.Classify(block) == CellShape.House)
                    .OrderBy(block => block.VertexIndex).ThenBy(block => block.Level).ToList();
                foreach (int point in blocks.Select(block => block.VertexIndex).Distinct())
                {
                    float angle = point % 8 * 45f * Mathf.Deg2Rad;
                    siege.Rig.AttackFrom(point, new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)));
                }
                output.WriteLine($"DAMAGE-PERF blocks walls={blocks.Count(block => castle.Classify(block) == CellShape.Wall)} houses={blocks.Count(block => castle.Classify(block) == CellShape.House)}");
                object view = typeof(LiveSiege).GetField("_damage", Hidden).GetValue(siege);
                MethodInfo refresh = typeof(HealthDamageView).GetMethod("Refresh", Hidden, null, new[] { typeof(VertexAddress) }, null);
                var marks = (Dictionary<VertexAddress, GameObject>)typeof(HealthDamageView).GetField("_marks", Hidden).GetValue(view);
                var clock = new Stopwatch();
                foreach ((string tier, float dealt) in new[] { ("chip", 0.45f), ("crack", 0.8f) })
                {
                    foreach (VertexAddress block in blocks)
                        health.Damage(block, (dealt - (1f - health.FractionAt(block))) * health.MaxHealthOf(block));
                    siege.Frame();
                    var perBlock = new List<double>();
                    foreach (VertexAddress block in blocks)
                    {
                        refresh.Invoke(view, new object[] { block }); // warm-up
                        var times = new List<double>();
                        for (int i = 0; i < DamagePerformanceRepeats; i++)
                        {
                            clock.Restart();
                            refresh.Invoke(view, new object[] { block });
                            clock.Stop();
                            times.Add(clock.Elapsed.TotalMilliseconds);
                        }
                        perBlock.Add(Median(times));
                    }
                    List<Renderer> renderers = marks.Values.Where(mark => mark != null && mark.activeSelf)
                        .SelectMany(mark => mark.GetComponentsInChildren<Renderer>(false)).Where(renderer => renderer.enabled).ToList();
                    int triangles = renderers.Select(renderer => renderer.GetComponent<MeshFilter>()).Where(filter => filter != null && filter.sharedMesh != null)
                        .Sum(filter => filter.sharedMesh.triangles.Length / 3);
                    int materials = renderers.SelectMany(renderer => renderer.sharedMaterials).Where(material => material != null).Distinct().Count();
                    output.WriteLine(FormattableString.Invariant(
                        $"DAMAGE-PERF {tier} draw-one-mark-ms median={Median(perBlock):F4} mean={perBlock.Average():F4} max={perBlock.Max():F4} blocks={perBlock.Count} repeats={DamagePerformanceRepeats}"));
                    output.WriteLine($"DAMAGE-PERF {tier} marks={marks.Count} shown-renderers={renderers.Count} materials={materials} triangles={triangles}");
                }
            }
            finally { siege.Release(); }
        }

        /// <summary>
        /// Story 050 AC-9 profiling aid (new code only): where one wall or house mark's face search spends its time on the same scene, the steps of
        /// <c>HealthDamageView.FacesNow</c> timed apart at Crack: window panes, the block's own triangles, the castle's triangles near it, and the
        /// finder's rays. Run with <c>-executeMethod ...ProfileDamageFaces -measurePath file</c>.
        /// </summary>
        public static void ProfileDamageFaces()
        {
            string path = Argument("-measurePath");
            bool logs = UnityEngine.Debug.unityLogger.logEnabled;
            UnityEngine.Debug.unityLogger.logEnabled = false;
            try
            {
                var set = AssetDatabase.LoadAssetAtPath<DualWallModuleSet>(SetPath);
                SiegeLookSettings look = SiegeLookSettings.Parse(File.ReadAllText(SiegeLookPath));
                Sample sample = HousePerformanceRing();
                DualCastleView view = BindHouseView(sample, set);
                VertexCastleState castle = sample.Castle;
                float height = new BuildSettings().BlockHeight;
                var windows = new List<Vector3>();
                var own = new List<Vector3>();
                var nearby = new List<Vector3>();
                var faces = new List<BlockFaceFinder.Face>();
                var sizes = new List<BlockFaceFinder.PatchSize>();
                var skipped = new int[BlockFaceFinder.SkipCount];
                var clock = new Stopwatch();
                double tWindows = 0, tOwn = 0, tNear = 0, tWhich = 0;
                long nWindows = 0, nOwn = 0, nNear = 0;
                int blocks = 0;
                var slowest = new List<(double Ms, string Note)>(); // AC-9: the marks whose search is slowest
                foreach (VertexAddress block in castle.Blocks.Select(entry => entry.Key).Where(block => castle.Classify(block) == CellShape.Wall || castle.Classify(block) == CellShape.House))
                {
                    Vector2 point = sample.Grid.Vertices[block.VertexIndex];
                    float shortest = castle.Topology.GetVertexNeighbors(block.VertexIndex).Min(next => Vector2.Distance(point, sample.Grid.Vertices[next]));
                    float bottom = castle.GroundLevel(block.VertexIndex) * sample.Grid.TerrainLevelHeight + block.Level * height;
                    bool house = castle.Classify(block) == CellShape.House;
                    double before = tWhich;
                    for (int r = 0; r < DamagePerformanceRepeats; r++)
                    {
                        windows.Clear(); own.Clear(); nearby.Clear();
                        clock.Restart(); if (house) view.CollectWindowTriangles(windows); clock.Stop(); tWindows += clock.Elapsed.TotalMilliseconds;
                        clock.Restart(); view.CollectBlockTriangles(block, own); clock.Stop(); tOwn += clock.Elapsed.TotalMilliseconds;
                        clock.Restart(); view.CollectCastleTriangles(point, 2f * shortest, nearby); clock.Stop(); tNear += clock.Elapsed.TotalMilliseconds;
                        var finder = new BlockFaceFinder((origin, direction) => true, look.Damage.patch_stand_out, look.Damage.patch_depth - look.Damage.patch_stand_out, house ? windows : null);
                        HealthDamageView.PatchSizes(look.Damage, true, house, shortest, height, sizes);
                        faces.Clear();
                        Array.Clear(skipped, 0, skipped.Length);
                        clock.Restart();
                        finder.Which(own, nearby, point, bottom + height * look.Damage.crack_patch_lift, Vector2.right, true, shortest, sizes, faces, skipped);
                        clock.Stop(); tWhich += clock.Elapsed.TotalMilliseconds;
                    }
                    nWindows += windows.Count / 3; nOwn += own.Count / 3; nNear += nearby.Count / 3;
                    slowest.Add(((tWhich - before) / DamagePerformanceRepeats, FormattableString.Invariant(
                        $"{block.VertexIndex}@{block.Level} {(house ? "house" : "wall")}: sizes {sizes.Count}, own {own.Count / 3}, near {nearby.Count / 3}, faces {faces.Count}, skipped {string.Join(" ", skipped)}")));
                    blocks++;
                }
                int calls = blocks * DamagePerformanceRepeats;
                Mesh Field(object owner, string name) => owner?.GetType().GetField(name, Hidden)?.GetValue(owner) as Mesh ?? owner?.GetType().GetProperty(name)?.GetValue(owner) as Mesh;
                object openings = typeof(DualCastleView).GetField("_houseOpenings", Hidden)?.GetValue(view);
                int Tris(Mesh mesh) => mesh == null ? 0 : (int)Enumerable.Range(0, mesh.subMeshCount).Sum(sub => (long)mesh.GetIndexCount(sub)) / 3;
                File.WriteAllText(path, string.Join("\n",
                    "Story 050 face search profile, " + DateTime.Now.ToString("yyyy-MM-dd HH:mm") + $", {blocks} blocks x {DamagePerformanceRepeats}, crack",
                    FormattableString.Invariant($"PROFILE ms per mark: windows {tWindows / calls:F4}, own {tOwn / calls:F4}, castle near {tNear / calls:F4}, finder rays {tWhich / calls:F4}"),
                    $"PROFILE triangles per mark (mean): windows {nWindows / blocks}, own {nOwn / blocks}, castle near {nNear / blocks}",
                    string.Join("\n", slowest.OrderByDescending(entry => entry.Ms).Take(12).Select(entry => FormattableString.Invariant($"PROFILE slow mark {entry.Ms:F1} ms: {entry.Note}"))),
                    FormattableString.Invariant($"PROFILE finder ms per mark: median {Median(slowest.Select(entry => entry.Ms).ToList()):F2}, max {slowest.Max(entry => entry.Ms):F2}"),
                    $"PROFILE whole-castle meshes: house timber {Tris(Field(view, "_houseTimberMesh"))}, opening timber {Tris(Field(openings, "TimberMesh"))}, opening stone {Tris(Field(openings, "StoneMesh"))}, window panes {Tris(view.HouseWindowMesh)}") + "\n");
                UnityEngine.Object.DestroyImmediate(view.gameObject);
            }
            finally { UnityEngine.Debug.unityLogger.logEnabled = logs; }
        }
    }
}
