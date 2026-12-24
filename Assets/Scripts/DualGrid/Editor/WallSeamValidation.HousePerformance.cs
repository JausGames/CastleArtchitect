using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using CastleArchitect.Building;
using CastleArchitect.Grid;
using UnityEditor;
using UnityEngine;

namespace CastleArchitect.DualGrid.Editor
{
    /// <summary>Story 047 before/after harness. Uses only APIs present at commit 3476f0f so this file can run there unchanged.</summary>
    public static partial class WallSeamValidation
    {
        private const int HousePerformanceRepeats = 10;

        private static CastleArchitect.Siege.SiegeLookSettings.DecorLook _houseDecorLook;
        private static void LoadHouseDecorLook()
        {
            if(_houseDecorLook==null)_houseDecorLook=CastleArchitect.Siege.SiegeLookSettings.Parse(File.ReadAllText("Assets/Data/Siege/SiegeLookData.json")).Decor;
        }
        // Reflection keeps this same fixture callable on the unmodified story-046 runtime.
        private static DualCastleView BindHouseView(Sample sample,DualWallModuleSet set)
        {
            LoadHouseDecorLook();var view=BindView(sample,set);
            typeof(DualCastleView).GetMethod("SetHouseLook")?.Invoke(view,new object[]{null,_houseDecorLook,null,false});
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-houseDisableOpenings")>=0)
            {
                var field=typeof(DualCastleView).GetField("_houseOpenings",BindingFlags.Instance|BindingFlags.NonPublic);
                var openings=field?.GetValue(view);openings?.GetType().GetMethod("Dispose").Invoke(openings,null);field?.SetValue(view,null);
            }
            return view;
        }

        // Four towers around a three-level house, shared unchanged with baseline 3476f0f.
        private static Sample HousePerformanceRing(int levels=3, bool warped=false)
        {
            GridData grid = SquareGrid(warped, null);
            var castle = new VertexCastleState(grid, new QuadTopology(grid), new BuildSettings(), KeepId, V(0, 10));
            var edits = new List<VertexEdit>();
            // Four-level 24-point ring, four taller corner towers; 16 three-level house points inside.
            for (int y = 2; y <= 8; y++)
                for (int x = 2; x <= 8; x++)
                    if (x == 2 || x == 8 || y == 2 || y == 8) edits.AddRange(Column(x, y, 0, 4));
            foreach ((int x, int y) in new[] { (2, 2), (8, 2), (2, 8), (8, 8) }) edits.AddRange(Column(x, y, 4, 5));
            for (int y = 3; y <= 7; y++)
                for (int x = 3; x <= 7; x++) edits.AddRange(Column(x, y, 0, x < 7 && y < 7 ? levels : 1));
            castle.ApplyEdits(edits);
            return new Sample { Name = "story047-ring-house", Grid = grid, Castle = castle };
        }

        private static void CountHousePerformance(DualCastleView view, out int triangles, out int draws, out string parts)
        {
            int totalTriangles = 0, totalDraws = 0;
            var counted = new List<string>();
            void Count(string kind, IEnumerable<Mesh> meshes)
            {
                int ownTriangles = 0, ownDraws = 0;
                foreach (Mesh mesh in meshes)
                    for (int sub = 0; sub < mesh.subMeshCount; sub++)
                    {
                        int indices = (int)mesh.GetIndexCount(sub);
                        ownTriangles += indices / 3;
                        if (indices > 0) ownDraws++;
                    }
                totalTriangles += ownTriangles;
                totalDraws += ownDraws;
                counted.Add($"{kind} {ownTriangles}t/{ownDraws}d");
            }
            Count("all-view-meshes", view.GetComponentsInChildren<MeshFilter>(true).Select(f => f.sharedMesh).Where(m => m != null));
            triangles = totalTriangles;
            draws = totalDraws;
            parts = string.Join(", ", counted);
        }

        private static void MeasureHouseRing(DualWallModuleSet set, TextWriter output)
        {
            Sample sample = HousePerformanceRing();
            var rebuild = new List<double>();
            for (int i = 0; i <= HousePerformanceRepeats; i++)
            {
                Stopwatch watch = Stopwatch.StartNew();
                DualCastleView view = BindHouseView(sample, set);
                watch.Stop();
                if (i > 0) rebuild.Add(watch.Elapsed.TotalMilliseconds);
                Release(view);
            }
            DualCastleView following = BindHouseView(sample, set);
            CountHousePerformance(following, out int triangles, out int draws, out string parts);
            var edit = new List<double>();
            var redraw = new List<double>();
            var openingParts=new List<string>();
            var address = new VertexAddress(V(3, 3), 3);
            for (int i = 0; i < HousePerformanceRepeats; i++)
            {
                Stopwatch watch = Stopwatch.StartNew();
                sample.Castle.ApplyEdits(new[] { VertexEdit.Place(address, BlockId, 0) });
                watch.Stop();
                edit.Add(watch.Elapsed.TotalMilliseconds);
                redraw.Add(following.LastRedrawMilliseconds);
                openingParts.Add((typeof(DualCastleView).GetProperty("HouseOpeningTimings")?.GetValue(following) as string)+" "+
                    (typeof(DualCastleView).GetProperty("HouseRedrawTimings")?.GetValue(following) as string));
                sample.Castle.ApplyEdits(new[] { VertexEdit.Remove(address) });
            }
            foreach(string stage in openingParts) if(stage!=null)output.WriteLine("HOUSE-OPENING-STAGES "+stage);
            int houses = sample.Castle.Blocks.Count(b => b.Key.Level == 1 && sample.Castle.Classify(b.Key) == CellShape.House);
            int towers = PointObjects(following, "_towers").Count();
            Release(following);
            output.WriteLine($"HOUSE-PERF houses-upper={houses} towers={towers}");
            output.WriteLine($"HOUSE-PERF full-rebuild-ms median={Median(rebuild):F4} min={rebuild.Min():F4} max={rebuild.Max():F4} n={HousePerformanceRepeats}");
            output.WriteLine($"HOUSE-PERF one-block-edit-ms median={Median(edit):F4} min={edit.Min():F4} max={edit.Max():F4} view-median={Median(redraw):F4} n={HousePerformanceRepeats}");
            output.WriteLine($"HOUSE-PERF geometry triangles={triangles} draw-calls={draws}: {parts}");
        }

        /// <summary>Measure the same ring and 100-point stroke on baseline and revised authored views.</summary>
        public static void MeasureHousesOnly()
        {
            LoadHouseDecorLook();
            string path = Argument("-measurePath");
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
            using (var output = new StreamWriter(path, false))
            {
                if(Array.IndexOf(Environment.GetCommandLineArgs(),"-houseDisableOpenings")>=0)output.WriteLine("DIAGNOSTIC ONLY: openings disabled, not an acceptance measurement");
                output.WriteLine("Story 047 house performance, " + DateTime.Now.ToString("yyyy-MM-dd HH:mm"));
                MeasureHouseRing(AssetDatabase.LoadAssetAtPath<DualWallModuleSet>(SetPath), output);
                MeasureHouseStroke(AssetDatabase.LoadAssetAtPath<DualWallModuleSet>(SetPath), output);
                MeasureHouseStyleChange(AssetDatabase.LoadAssetAtPath<DualWallModuleSet>(SetPath), output);
            }
        }

        // Story 048 AC-10, the rest: the edit that changes the style of the largest house. Two-level house of 16 points inside the ring (plaster); one
        // block on level 2 gives it a framed storey, so every point of the house at levels 0 and 1 turns to stone and the new storey is framed.
        private static void MeasureHouseStyleChange(DualWallModuleSet set, TextWriter output)
        {
            Sample sample = HousePerformanceRing(2);
            DualCastleView view = BindHouseView(sample, set);
            var address = new VertexAddress(V(3, 3), 2);
            var edit = new List<double>();
            var redraw = new List<double>();
            int restyled = 0, redrawn = 0;
            view.TrackRebuiltCells = true;
            for (int i = 0; i < HousePerformanceRepeats; i++)
            {
                var before = HouseStyleRule.Compute(sample.Castle).ToDictionary(pair => pair.Key, pair => pair.Value);
                view.ClearRebuiltCells();
                Stopwatch watch = Stopwatch.StartNew();
                sample.Castle.ApplyEdits(new[] { VertexEdit.Place(address, BlockId, 0) });
                watch.Stop();
                edit.Add(watch.Elapsed.TotalMilliseconds);
                redraw.Add(view.LastRedrawMilliseconds);
                var after = HouseStyleRule.Compute(sample.Castle);
                restyled = after.Count(pair => !before.TryGetValue(pair.Key, out HouseStyle old) || old != pair.Value);
                redrawn = view.RebuiltCells.Distinct().Count();
                sample.Castle.ApplyEdits(new[] { VertexEdit.Remove(address) });
            }
            Release(view);
            output.WriteLine($"HOUSE-PERF style-change-edit-ms median={Median(edit):F4} min={edit.Min():F4} max={edit.Max():F4} view-median={Median(redraw):F4} n={HousePerformanceRepeats} blocks-restyled={restyled} cells-redrawn={redrawn}");
        }

        private static void MeasureHouseStroke(DualWallModuleSet set, TextWriter output)
        {
            var grid=(GridData)typeof(HouseRoofPerformanceValidation).GetMethod("Grid",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,null);
            var times=new List<double>();
            for(int run=0;run<=25;run++)
            {
                var castle=new VertexCastleState(grid,new QuadTopology(grid),new BuildSettings(),KeepId,0);
                var sample=new Sample { Name="house-stroke100", Grid=grid, Castle=castle };
                var view=BindHouseView(sample,set);
                var edits=new List<VertexEdit>();
                for(int y=7;y<17;y++) for(int x=7;x<17;x++) edits.Add(VertexEdit.Place(new VertexAddress(y*25+x,0),BlockId,0));
                var watch=Stopwatch.StartNew();castle.ApplyEdits(edits);watch.Stop();
                if(run>0)
                {
                    times.Add(watch.Elapsed.TotalMilliseconds);
                    output.WriteLine("HOUSE-STROKE-STAGES "+
                        typeof(DualCastleView).GetProperty("HouseRedrawTimings")?.GetValue(view)+" "+
                        typeof(DualCastleView).GetProperty("HouseOpeningTimings")?.GetValue(view));
                    if(run==1)
                    {
                        object roofs=typeof(DualCastleView).GetField("_houseRoofs",BindingFlags.Instance|BindingFlags.NonPublic)?.GetValue(view);
                        object Field(string name)=>roofs?.GetType().GetField(name,BindingFlags.Instance|BindingFlags.NonPublic)?.GetValue(roofs);
                        output.WriteLine("HOUSE-STROKE-FEATURES raw-vertices="+(Field("_featureTimber") as WallModule)?.Vertices.Length+
                            " rim-vertices="+(Field("_rimBox") as WallModule)?.Vertices.Length+
                            " rim-indices="+(Field("_rimBox") as WallModule)?.Triangles.Length+
                            " cached-rims="+(Field("_fittedRims") as System.Collections.IDictionary)?.Count);
                    }
                }
                Release(view);
            }
            output.WriteLine($"HOUSE-PERF stroke100-ms median={Median(times):F4} min={times.Min():F4} max={times.Max():F4} n=25");
        }
        private static List<string> HouseDumpLines(DualWallModuleSet set, bool awayOnly)
        {
            Sample sample = HousePerformanceRing();
            DualCastleView view = BindHouseView(sample, set);
            var near = new HashSet<int>(sample.Castle.Blocks.Select(b=>b.Key).Where(p=>sample.Castle.Classify(p)==CellShape.House).Select(p=>p.VertexIndex));
            foreach(int point in near.ToArray()) near.UnionWith(sample.Castle.Topology.GetVertexNeighbors(point));
            var lines = new List<string>();
            var cells = (IDictionary)typeof(DualCastleView).GetField("_cells", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(view);
            foreach (DictionaryEntry entry in cells)
            {
                var address = (DualCellAddress)entry.Key;
                if (awayOnly && sample.Grid.Quads[address.QuadIndex].Any(near.Contains)) continue;
                Type type = entry.Value.GetType();
                Mesh mesh = (Mesh)type.GetField("Mesh").GetValue(entry.Value);
                Renderer renderer = (Renderer)type.GetField("Renderer").GetValue(entry.Value);
                lines.Add($"cell {address} {HashOf(mesh)} {string.Join(",", renderer.sharedMaterials.Select(material => material.name))}");
            }
            foreach (string table in new[] { "_accessObjects", "_batters", "_towers", "_gatehouses" })
                foreach ((int point, GameObject child, Mesh mesh) in PointObjects(view, table))
                {
                    if (awayOnly && near.Contains(point)) continue;
                    lines.Add($"{table} {point} {HashOf(mesh)} {string.Join(",", child.GetComponent<Renderer>().sharedMaterials.Select(material => material.name))}");
                }
            if(!awayOnly)
                foreach(var filter in view.GetComponentsInChildren<MeshFilter>(true))
                    if(filter.sharedMesh != null && filter.sharedMesh.name.IndexOf("roof",StringComparison.OrdinalIgnoreCase)>=0) lines.Add("roof " + filter.name + " " + HashOf(filter.sharedMesh));
            Release(view);
            lines.Sort(StringComparer.Ordinal);
            return lines;
        }

        /// <summary>Dump exact authored-off geometry and authored-on geometry away from houses.</summary>
        public static void DumpHouseReference()
        {
            DualWallModuleSet set = AssetDatabase.LoadAssetAtPath<DualWallModuleSet>(SetPath);
            DualWallModuleSet off = Clone(set, (code, top, mesh) => mesh, false);
            var lines = new List<string> { "OFF" };
            lines.AddRange(HouseDumpLines(off, false));
            lines.Add("ON-AWAY");
            lines.AddRange(HouseDumpLines(set, true));
            UnityEngine.Object.DestroyImmediate(off);
            string path = Argument("-houseDumpPath");
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
            File.WriteAllLines(path, lines);
        }
    }
}
