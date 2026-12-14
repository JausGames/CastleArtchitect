using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using CastleArchitect.Building;
using CastleArchitect.Grid;
using UnityEditor;
using UnityEngine;

namespace CastleArchitect.DualGrid.Editor
{
    /// <summary>Measures the cost of a 100-point painted stroke with and without story 022 roof generation.</summary>
    public static class HouseRoofPerformanceValidation
    {
        private const int Side = 25;
        private const int Runs = 25;
        private const string Evidence = "production/qa/evidence/story-022-house-roof-variety/performance.txt";

        /// <summary>Run in the Unity Editor with -executeMethod and write the timing comparison.</summary>
        [MenuItem("Castle Architect/Building/Validate House Roof Timing")]
        public static void Run()
        {
            GridData grid = Grid();
            BlockPalette palette = AssetDatabase.LoadAssetAtPath<BlockPalette>(
                "Assets/Scripts/Building/PreviewBlockPalette.asset");
            if (palette == null) throw new InvalidOperationException("Preview block palette is missing.");
            var baseline = new List<double>();
            var revised = new List<double>();
            var baselineRedraw = new List<double>();
            var revisedRedraw = new List<double>();
            var roofTimes = new List<double>();
            // Alternate runs to reduce cache and editor warm-up bias. The first pair is warm-up only.
            for (int repeat = 0; repeat < Runs + 1; repeat++)
                foreach (bool roofs in new[] { false, true })
                {
                    var state = new VertexCastleState(grid, new QuadTopology(grid), new BuildSettings(), "keep", 0);
                    var parent = new GameObject("Roof performance board");
                    var view = new GameObject("Roof performance view").AddComponent<DualCastleView>();
                    view.Bind(grid, state, palette, new BuildSettings().BlockHeight, parent.transform);
                    if (!roofs)
                        typeof(DualCastleView).GetField("_houseRoofs", BindingFlags.Instance | BindingFlags.NonPublic)
                            .SetValue(view, null);
                    var edits = new List<VertexEdit>(100);
                    for (int y = 7; y < 17; y++)
                        for (int x = 7; x < 17; x++)
                            edits.Add(VertexEdit.Place(new VertexAddress(y * Side + x, 0), "building", 0));
                    var watch = Stopwatch.StartNew();
                    int changed = state.ApplyEdits(edits);
                    watch.Stop();
                    if (changed != 100) throw new InvalidOperationException("Expected 100 applied edits, got " + changed);
                    if (repeat > 0)
                    {
                        (roofs ? revised : baseline).Add(watch.Elapsed.TotalMilliseconds);
                        (roofs ? revisedRedraw : baselineRedraw).Add(view.LastRedrawMilliseconds);
                        if (roofs)
                            roofTimes.Add(((DualHouseRoofView)typeof(DualCastleView).GetField("_houseRoofs",
                                BindingFlags.Instance | BindingFlags.NonPublic).GetValue(view)).LastMilliseconds);
                    }
                    Release(view);
                }

            baseline.Sort(); revised.Sort(); baselineRedraw.Sort(); revisedRedraw.Sort();
            roofTimes.Sort();
            double before = baseline[baseline.Count / 2], after = revised[revised.Count / 2];
            double beforeRedraw = baselineRedraw[baselineRedraw.Count / 2];
            double afterRedraw = revisedRedraw[revisedRedraw.Count / 2];
            string report = "Story 022 AC-8, same warped 25x25 grid and 100-point filled stroke, median of " + Runs + " runs\n" +
                "Control: roof planner disabled in the current view (approximates the pre-022 path).\n" +
                $"ApplyEdits: control {before:F3} ms, roofs {after:F3} ms, change {(after / before - 1) * 100:F1}%\n" +
                $"Redraw: control {beforeRedraw:F3} ms, roofs {afterRedraw:F3} ms, change {(afterRedraw / beforeRedraw - 1) * 100:F1}%\n" +
                $"Roofs alone: {roofTimes[roofTimes.Count / 2]:F3} ms\n" +
                "Control is an approximation, not a checkout of the pre-022 revision.\n";
            Directory.CreateDirectory(Path.GetDirectoryName(Evidence));
            File.WriteAllText(Evidence, report);
            UnityEngine.Debug.Log(report);
        }

        private static GridData Grid()
        {
            var vertices = new Vector2[Side * Side];
            for (int y = 0; y < Side; y++)
                for (int x = 0; x < Side; x++)
                    vertices[y * Side + x] = new Vector2(x + 0.2f * Mathf.Sin(x * 1.7f + y * 2.3f),
                        y + 0.2f * Mathf.Sin(x * 2.9f - y * 1.3f));
            var quads = new int[(Side - 1) * (Side - 1)][];
            for (int y = 0; y < Side - 1; y++)
                for (int x = 0; x < Side - 1; x++)
                {
                    int at = y * Side + x;
                    quads[y * (Side - 1) + x] = new[] { at, at + 1, at + Side + 1, at + Side };
                }
            ConstructorInfo ctor = typeof(GridData).GetConstructor(BindingFlags.Instance | BindingFlags.NonPublic,
                null, new[] { typeof(Vector2[]), typeof(int[][]) }, null);
            return (GridData)ctor.Invoke(new object[] { vertices, quads });
        }

        private static void Release(DualCastleView view)
        {
            bool logging = UnityEngine.Debug.unityLogger.logEnabled;
            UnityEngine.Debug.unityLogger.logEnabled = false;
            typeof(DualCastleView).GetMethod("OnDestroy", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(view, null);
            UnityEngine.Debug.unityLogger.logEnabled = logging;
            UnityEngine.Object.DestroyImmediate(view.transform.parent.gameObject);
        }
    }
}
