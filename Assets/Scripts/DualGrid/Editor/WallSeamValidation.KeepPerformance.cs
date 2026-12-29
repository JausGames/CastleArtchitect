using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using CastleArchitect.Building;
using UnityEditor;
using UnityEngine;

namespace CastleArchitect.DualGrid.Editor
{
    /// <summary>
    /// Story 049 AC-13 before/after harness: the four-tower ring with its house (story 047 AC-12), the keep given 4 storeys. Uses only APIs present at
    /// commit 0be234e, plus the keep's layout by reflection where it exists, so this file runs unchanged on the baseline. Run with
    /// <c>-executeMethod CastleArchitect.DualGrid.Editor.WallSeamValidation.MeasureKeepOnly -measurePath &lt;file&gt;</c>.
    /// </summary>
    public static partial class WallSeamValidation
    {
        private const int KeepPerformanceRepeats = 15;

        /// <summary>Measure a full rebuild, two one-block edits (inside the ring, and beside the keep) and the drawn geometry.</summary>
        public static void MeasureKeepOnly()
        {
            string path = Argument("-measurePath");
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
            var set = AssetDatabase.LoadAssetAtPath<DualWallModuleSet>(SetPath);
            using (var output = new StreamWriter(path, false))
            {
                output.WriteLine("Story 049 keep performance (AC-13), " + DateTime.Now.ToString("yyyy-MM-dd HH:mm"));
                Sample sample = HousePerformanceRing();
                MethodInfo setLayout = typeof(DualCastleView).GetMethod("SetKeepLayout");
                object layout = null;
                if (setLayout != null)
                {
                    Type type = setLayout.GetParameters()[0].ParameterType;
                    layout = type.GetProperty("Default", BindingFlags.Static | BindingFlags.Public).GetValue(null);
                    type.GetField("Storeys").SetValue(layout, 4);
                }
                output.WriteLine(setLayout == null ? "KEEP-PERF runtime: no authored keep (baseline); storeys 2 to 4 are KeepStoreyView's prism, outside this view"
                    : "KEEP-PERF runtime: authored keep, 4 storeys");
                DualCastleView Bind()
                {
                    DualCastleView bound = BindHouseView(sample, set);
                    if (setLayout != null) setLayout.Invoke(bound, new[] { layout });
                    return bound;
                }
                var rebuild = new List<double>();
                for (int i = 0; i <= KeepPerformanceRepeats; i++)
                {
                    Stopwatch watch = Stopwatch.StartNew();
                    DualCastleView view = Bind();
                    watch.Stop();
                    if (i > 0) rebuild.Add(watch.Elapsed.TotalMilliseconds);
                    Release(view);
                }
                DualCastleView following = Bind();
                CountHousePerformance(following, out int triangles, out int draws, out string parts);
                foreach ((string name, VertexAddress address) in new[] { ("ring", new VertexAddress(V(3, 3), 3)), ("beside-keep", new VertexAddress(V(1, 10), 0)) })
                {
                    var edit = new List<double>();
                    var redraw = new List<double>();
                    for (int i = 0; i <= KeepPerformanceRepeats; i++)
                    {
                        Stopwatch watch = Stopwatch.StartNew();
                        sample.Castle.ApplyEdits(new[] { VertexEdit.Place(address, BlockId, 0) });
                        watch.Stop();
                        if (i > 0) { edit.Add(watch.Elapsed.TotalMilliseconds); redraw.Add(following.LastRedrawMilliseconds); }
                        sample.Castle.ApplyEdits(new[] { VertexEdit.Remove(address) });
                    }
                    output.WriteLine($"KEEP-PERF one-block-edit-{name}-ms median={Median(edit):F4} min={edit.Min():F4} max={edit.Max():F4} view-median={Median(redraw):F4} n={KeepPerformanceRepeats}");
                }
                Release(following);
                output.WriteLine($"KEEP-PERF full-rebuild-ms median={Median(rebuild):F4} min={rebuild.Min():F4} max={rebuild.Max():F4} n={KeepPerformanceRepeats}");
                output.WriteLine($"KEEP-PERF geometry triangles={triangles} draw-calls={draws}: {parts}");
            }
        }
    }
}
