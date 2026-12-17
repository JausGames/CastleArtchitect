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
    /// <summary>Story 046 before/after harness. Uses only APIs present at commit 19f4e26 so this file can run there unchanged.</summary>
    public static partial class WallSeamValidation
    {
        private const int GatePerformanceRepeats = 10;

        // A 24-position, four-level outline. The two middle positions are empty: one gatehouse, one plain gate. Four level-5
        // towers include the gatehouse's two flanks. Thus both revisions measure exactly the same castle and edit.
        private static Sample GatePerformanceRing()
        {
            GridData grid = SquareGrid(false, null);
            var castle = new VertexCastleState(grid, new QuadTopology(grid), new BuildSettings(), KeepId, V(0, 10));
            int gatehouse = V(5, 2), plain = V(5, 8);
            var edits = new List<VertexEdit>();
            for (int y = 2; y <= 8; y++)
                for (int x = 2; x <= 8; x++)
                {
                    if (x != 2 && x != 8 && y != 2 && y != 8) continue;
                    int point = V(x, y);
                    if (point == gatehouse || point == plain) continue;
                    edits.AddRange(Column(x, y, 0, 4));
                }
            foreach ((int x, int y) in new[] { (4, 2), (6, 2), (2, 5), (8, 5) }) edits.AddRange(Column(x, y, 4, 5));
            castle.ApplyEdits(edits);
            return new Sample { Name = "story046-ring24", Grid = grid, Castle = castle };
        }

        private static void CountGatePerformance(DualCastleView view, out int triangles, out int draws, out string parts)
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
            Count("cells", CellMeshes(view).Select(entry => entry.Value));
            Count("details", PointObjects(view, "_accessObjects").Select(entry => entry.Mesh));
            Count("flares", PointObjects(view, "_batters").Select(entry => entry.Mesh));
            Count("towers", PointObjects(view, "_towers").Select(entry => entry.Mesh));
            Count("gateways", PointObjects(view, "_gatehouses").Select(entry => entry.Mesh));
            triangles = totalTriangles;
            draws = totalDraws;
            parts = string.Join(", ", counted);
        }

        private static void MeasureGateRing(DualWallModuleSet set, TextWriter output)
        {
            Sample sample = GatePerformanceRing();
            var rebuild = new List<double>();
            for (int i = 0; i <= GatePerformanceRepeats; i++)
            {
                Stopwatch watch = Stopwatch.StartNew();
                DualCastleView view = BindView(sample, set);
                watch.Stop();
                if (i > 0) rebuild.Add(watch.Elapsed.TotalMilliseconds);
                Release(view);
            }
            DualCastleView following = BindView(sample, set);
            CountGatePerformance(following, out int triangles, out int draws, out string parts);
            var edit = new List<double>();
            var redraw = new List<double>();
            var address = new VertexAddress(V(3, 2), 4);
            for (int i = 0; i < GatePerformanceRepeats; i++)
            {
                Stopwatch watch = Stopwatch.StartNew();
                sample.Castle.ApplyEdits(new[] { VertexEdit.Place(address, BlockId, 0) });
                watch.Stop();
                edit.Add(watch.Elapsed.TotalMilliseconds);
                redraw.Add(following.LastRedrawMilliseconds);
                sample.Castle.ApplyEdits(new[] { VertexEdit.Remove(address) });
            }
            int gateways = PointObjects(following, "_gatehouses").Count();
            int towers = PointObjects(following, "_towers").Count();
            Release(following);
            output.WriteLine($"GATE-PERF shape gatehouse={sample.Castle.Classify(new VertexAddress(V(5, 2), 0))} plain={sample.Castle.Classify(new VertexAddress(V(5, 8), 0))} gateways={gateways} towers={towers}");
            output.WriteLine($"GATE-PERF full-rebuild-ms median={Median(rebuild):F4} min={rebuild.Min():F4} max={rebuild.Max():F4} n={GatePerformanceRepeats}");
            output.WriteLine($"GATE-PERF one-block-edit-ms median={Median(edit):F4} min={edit.Min():F4} max={edit.Max():F4} view-median={Median(redraw):F4} n={GatePerformanceRepeats}");
            output.WriteLine($"GATE-PERF geometry triangles={triangles} draw-calls={draws}: {parts}");
        }

        public static void MeasureGatesOnly()
        {
            string path = Argument("-measurePath");
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
            using (var output = new StreamWriter(path, false))
            {
                output.WriteLine("Story 046 gate performance, " + DateTime.Now.ToString("yyyy-MM-dd HH:mm"));
                MeasureGateRing(AssetDatabase.LoadAssetAtPath<DualWallModuleSet>(SetPath), output);
            }
        }

        private static List<string> GateDumpLines(DualWallModuleSet set, bool awayOnly)
        {
            Sample sample = GatePerformanceRing();
            DualCastleView view = BindView(sample, set);
            int[] gates = { V(5, 2), V(5, 8) };
            var near = new HashSet<int>(gates);
            foreach (int gate in gates)
                foreach (int first in sample.Castle.Topology.GetVertexNeighbors(gate))
                {
                    near.Add(first);
                    foreach (int second in sample.Castle.Topology.GetVertexNeighbors(first)) near.Add(second);
                }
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
            Release(view);
            lines.Sort(StringComparer.Ordinal);
            return lines;
        }

        public static void DumpGateReference()
        {
            DualWallModuleSet set = AssetDatabase.LoadAssetAtPath<DualWallModuleSet>(SetPath);
            DualWallModuleSet off = Clone(set, (code, top, mesh) => mesh, false);
            var lines = new List<string> { "OFF" };
            lines.AddRange(GateDumpLines(off, false));
            lines.Add("ON-AWAY");
            lines.AddRange(GateDumpLines(set, true));
            UnityEngine.Object.DestroyImmediate(off);
            string path = Argument("-gateDumpPath");
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
            File.WriteAllLines(path, lines);
        }
    }
}
