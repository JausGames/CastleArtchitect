using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Text;
using CastleArchitect.DualGrid;
using CastleArchitect.Grid;
using UnityEditor;
using UnityEngine;

namespace CastleArchitect.Building.Editor
{
    /// <summary>
    /// Story 040 AC-11 (advisory, no budget): times placing a connected 100-point level-1 stroke through
    /// <see cref="VertexCastleState.ApplyEdits"/> and solving support for it with <see cref="SupportRule.ComputeColumns"/>,
    /// and writes both numbers and the column count to the story's evidence folder. Asserts nothing beyond running.
    /// </summary>
    public static class OverhangValidation
    {
        private const string LogPath = "production/qa/evidence/story-040-overhangs-on-points/validation.log";
        private const int Side = 25, StrokePoints = 100;
        private const string KeepId = "keep", BlockId = "wall";

        /// <summary>Run the timing and write <c>validation.log</c>. Usable as <c>-executeMethod CastleArchitect.Building.Editor.OverhangValidation.Run</c>.</summary>
        [MenuItem("Castle Architect/Building/Validate Overhang Timing")]
        public static void Run()
        {
            var vertices = new Vector2[Side * Side];
            for (int y = 0; y < Side; y++)
                for (int x = 0; x < Side; x++) vertices[y * Side + x] = new Vector2(x, y);
            var quads = new int[(Side - 1) * (Side - 1)][];
            for (int y = 0; y < Side - 1; y++)
                for (int x = 0; x < Side - 1; x++)
                {
                    int v = y * Side + x;
                    quads[y * (Side - 1) + x] = new[] { v, v + 1, v + Side + 1, v + Side };
                }
            ConstructorInfo ctor = typeof(GridData).GetConstructor(BindingFlags.Instance | BindingFlags.NonPublic, null,
                new[] { typeof(Vector2[]), typeof(int[][]) }, null);
            var grid = (GridData)ctor.Invoke(new object[] { vertices, quads });
            var castle = new VertexCastleState(grid, new QuadTopology(grid), new BuildSettings(), KeepId, 0);

            // A snake through the board (rows of 20, joined at alternating ends): one connected level-1 stroke of 100 points.
            // The first point stands on a level-0 block, the rest hang off it one after another.
            var edits = new List<VertexEdit> { VertexEdit.Place(new VertexAddress(Side + 1, 0), BlockId, 0),
                VertexEdit.Place(new VertexAddress(Side + 1, 1), BlockId, 0) };
            for (int i = 0; i < StrokePoints; i++)
            {
                int row = i / 20, column = i % 20;
                int x = 2 + (row % 2 == 0 ? column : 19 - column), y = 1 + row * 2;
                edits.Add(VertexEdit.Place(new VertexAddress(y * Side + x, 1), BlockId, 0));
                if (column == 19 && row < 4) edits.Add(VertexEdit.Place(new VertexAddress((y + 1) * Side + x, 1), BlockId, 0));
            }
            var place = Stopwatch.StartNew();
            int changed = castle.ApplyEdits(edits);
            place.Stop();

            var blocks = new List<VertexAddress>();
            foreach (KeyValuePair<VertexAddress, BlockRecord> block in castle.Blocks) blocks.Add(block.Key);
            var solve = Stopwatch.StartNew();
            HashSet<VertexAddress> columns = SupportRule.ComputeColumns(castle.Topology, blocks, new BuildSettings().MaxOverhang);
            solve.Stop();

            var log = new StringBuilder();
            log.AppendLine("Story 040 AC-11 overhang timing (advisory, no budget), " + DateTime.Now.ToString("yyyy-MM-dd HH:mm"));
            log.AppendLine("Grid " + Side + " x " + Side + " points, snake stroke of " + StrokePoints + " level-1 points");
            log.AppendLine("Edits applied: " + changed + ", blocks after: " + blocks.Count);
            log.AppendLine("Placing (ApplyEdits, support re-solved after every point): " + place.Elapsed.TotalMilliseconds.ToString("F3") + " ms");
            log.AppendLine("Solving support (SupportRule.ComputeColumns, once): " + solve.Elapsed.TotalMilliseconds.ToString("F3") + " ms");
            log.AppendLine("Columns: " + columns.Count + " (castle holds " + castle.Columns.Count + ")");
            Directory.CreateDirectory(Path.GetDirectoryName(LogPath));
            File.WriteAllText(LogPath, log.ToString());
            UnityEngine.Debug.Log(log.ToString());
        }
    }
}
