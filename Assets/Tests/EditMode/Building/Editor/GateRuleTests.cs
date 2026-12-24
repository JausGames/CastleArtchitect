using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using CastleArchitect.Building;
using CastleArchitect.DualGrid;
using CastleArchitect.Grid;
using CastleArchitect.Pathfinding;
using NUnit.Framework;
using UnityEngine;

// Lives in an Editor folder: the project has no assembly definitions, so this compiles into
// Assembly-CSharp-Editor (which references NUnit) and can see the game code in Assembly-CSharp.
namespace CastleArchitect.Tests.Building
{
    /// <summary>
    /// Story 081: a closed wall needs a gate (<see cref="GateRule"/>). Square rings round the keep on a regular grid, so every
    /// layout is exact; the timing runs on the game's own generated board.
    /// </summary>
    public class GateRuleTests
    {
        // A regular square grid of Size x Size quads. Vertex index = y * Side + x.
        private const int Size = 14;
        private const int Side = Size + 1;
        private const int Centre = Size / 2;
        private const int Inner = 2; // ring half-widths, in grid steps from the keep
        private const int Outer = 4;
        private const string KeepId = "keep";
        private const string BlockId = "wall";

        // AC-4: the game's board (SiegePreview.unity, GridSettings radius 5) is the largest there is.
        private const int GameBoardRadius = 5;
        private const int BoardSeed = 173;
        private const int GeneratedRingDistance = 3; // grid steps from the keep to the generated board's ring
        private const int TimedRuns = 10; // per batch
        private const int TimedBatches = 5;
        private const double BudgetMs = 5.0;

        private static int V(int x, int y) => y * Side + x;

        private static GridData CreateSquareGrid()
        {
            var vertices = new Vector2[Side * Side];
            for (int y = 0; y <= Size; y++)
                for (int x = 0; x <= Size; x++)
                    vertices[V(x, y)] = new Vector2(x, y);
            var quads = new int[Size * Size][];
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    int v = V(x, y);
                    quads[y * Size + x] = new[] { v, v + 1, v + Side + 1, v + Side };
                }
            ConstructorInfo ctor = typeof(GridData).GetConstructor(BindingFlags.Instance | BindingFlags.NonPublic, null,
                new[] { typeof(Vector2[]), typeof(int[][]) }, null);
            return (GridData)ctor.Invoke(new object[] { vertices, quads });
        }

        private static VertexCastleState CreateCastle()
        {
            GridData grid = CreateSquareGrid();
            return new VertexCastleState(grid, new QuadTopology(grid), new BuildSettings(), KeepId, V(Centre, Centre));
        }

        /// <summary>The points of a one-point-thick square ring <paramref name="half"/> steps round (cx, cy).</summary>
        private static List<int> RingPoints(int cx, int cy, int half)
        {
            var points = new List<int>();
            for (int y = cy - half; y <= cy + half; y++)
                for (int x = cx - half; x <= cx + half; x++)
                    if (x == cx - half || x == cx + half || y == cy - half || y == cy + half) points.Add(V(x, y));
            points.Sort();
            return points;
        }

        // The middle of the ring's west side: leaving it empty between its two wall neighbours makes a gate (story 033).
        private static int GatePoint(int cx, int cy, int half) => V(cx - half, cy);

        private static void Build(VertexCastleState castle, IEnumerable<int> points, int? gate = null)
        {
            foreach (int point in points)
                if (point != gate)
                    Assert.IsTrue(castle.TryPlace(new VertexAddress(point, 0), BlockId), "could not place a block at " + point);
            if (gate.HasValue)
                Assert.AreEqual(CellShape.Gate, castle.Classify(new VertexAddress(gate.Value, 0)), "the gap is not a gate");
        }

        [Test]
        public void ClosedWall_KeepEnclosedWithNoGate_NeedsGateAndRingIsTheWall()
        {
            // Arrange
            VertexCastleState castle = CreateCastle();
            List<int> ring = RingPoints(Centre, Centre, Inner);
            Build(castle, ring);

            // Act
            ClosedWall result = GateRule.Compute(castle);

            // Assert
            Assert.IsTrue(result.NeedsGate);
            CollectionAssert.AreEqual(ring, result.Ring);
        }

        [Test]
        public void ClosedWall_GateInTheRing_DoesNotNeedGate()
        {
            // Arrange
            VertexCastleState castle = CreateCastle();
            Build(castle, RingPoints(Centre, Centre, Inner), GatePoint(Centre, Centre, Inner));

            // Act
            ClosedWall result = GateRule.Compute(castle);

            // Assert
            Assert.IsFalse(result.NeedsGate);
            Assert.AreEqual(0, result.Ring.Count);
        }

        [Test]
        public void ClosedWall_Tracker_ClosingTheRingThenOpeningAGate_FlipsTheAnswer()
        {
            // Arrange: every block but the gate point, so the last placement closes the ring.
            VertexCastleState castle = CreateCastle();
            int gate = GatePoint(Centre, Centre, Inner);
            Build(castle, RingPoints(Centre, Centre, Inner), gate);
            using (var tracker = new EnemyPathTracker(castle, new PathfindingSettings()))
            {
                Assert.IsFalse(tracker.ClosedWall.NeedsGate, "a gated ring needs no gate");

                // Act
                Assert.IsTrue(castle.TryPlace(new VertexAddress(gate, 0), BlockId));
                bool closed = tracker.ClosedWall.NeedsGate;
                Assert.IsTrue(castle.TryRemove(new VertexAddress(gate, 0)));
                bool reopened = tracker.ClosedWall.NeedsGate;

                // Assert
                Assert.IsTrue(closed, "walling up the gate closes the ring");
                Assert.IsFalse(reopened, "opening the gate again allows Test");
            }
        }

        [Test]
        public void ClosedWall_NestedRings_OnlyOuterGated_NeedsGateAndMarksTheInnerRing()
        {
            // Arrange
            VertexCastleState castle = CreateCastle();
            List<int> inner = RingPoints(Centre, Centre, Inner);
            Build(castle, inner);
            Build(castle, RingPoints(Centre, Centre, Outer), GatePoint(Centre, Centre, Outer));

            // Act
            ClosedWall result = GateRule.Compute(castle);

            // Assert
            Assert.IsTrue(result.NeedsGate);
            CollectionAssert.AreEqual(inner, result.Ring);
        }

        [Test]
        public void ClosedWall_NestedRings_OnlyInnerGated_NeedsGateAndMarksTheOuterRing()
        {
            // Arrange
            VertexCastleState castle = CreateCastle();
            List<int> outer = RingPoints(Centre, Centre, Outer);
            Build(castle, RingPoints(Centre, Centre, Inner), GatePoint(Centre, Centre, Inner));
            Build(castle, outer);

            // Act
            ClosedWall result = GateRule.Compute(castle);

            // Assert
            Assert.IsTrue(result.NeedsGate);
            CollectionAssert.AreEqual(outer, result.Ring);
        }

        [Test]
        public void ClosedWall_NestedRings_NeitherGated_NeedsGateAndMarksTheInnerRing()
        {
            // Arrange: the ground between the rings is reached neither from the board edge nor from the keep.
            VertexCastleState castle = CreateCastle();
            List<int> inner = RingPoints(Centre, Centre, Inner);
            Build(castle, inner);
            Build(castle, RingPoints(Centre, Centre, Outer));

            // Act
            ClosedWall result = GateRule.Compute(castle);

            // Assert: the ring nearest the keep is marked first; once it has a gate, the outer one is.
            Assert.IsTrue(result.NeedsGate);
            CollectionAssert.AreEqual(inner, result.Ring);
        }

        [Test]
        public void ClosedWall_NestedRings_BothGated_DoesNotNeedGate()
        {
            // Arrange
            VertexCastleState castle = CreateCastle();
            Build(castle, RingPoints(Centre, Centre, Inner), GatePoint(Centre, Centre, Inner));
            Build(castle, RingPoints(Centre, Centre, Outer), GatePoint(Centre, Centre, Outer));

            // Act
            ClosedWall result = GateRule.Compute(castle);

            // Assert
            Assert.IsFalse(result.NeedsGate);
        }

        [Test]
        public void ClosedWall_NoClosedRing_IsNeverRefused()
        {
            // Arrange: an empty board, then a ring with a two-point breach in its south side. Neither gap has walls on two
            // opposite sides, so neither is a gate, yet a gap is still a way in. (A missing corner is not: walkers step along
            // grid edges, and both of a corner's inner neighbours are wall.)
            VertexCastleState empty = CreateCastle();
            VertexCastleState broken = CreateCastle();
            int[] breach = { V(Centre - 1, Centre - Inner), V(Centre, Centre - Inner) };
            Build(broken, RingPoints(Centre, Centre, Inner).Except(breach));

            // Act
            ClosedWall onEmpty = GateRule.Compute(empty);
            ClosedWall onBroken = GateRule.Compute(broken);

            // Assert
            Assert.IsFalse(onEmpty.NeedsGate);
            Assert.IsFalse(onBroken.NeedsGate);
        }

        [Test]
        public void ClosedWall_RingThatDoesNotEncloseTheKeep_IsNeverRefused()
        {
            // Arrange: a closed ring with no gate in the board's corner, away from the keep.
            VertexCastleState castle = CreateCastle();
            Build(castle, RingPoints(Inner + 1, Inner + 1, Inner));

            // Act
            ClosedWall result = GateRule.Compute(castle);

            // Assert
            Assert.IsFalse(result.NeedsGate);
        }

        [Test]
        public void ClosedWall_KeepCutOffByWaterAlone_IsLeftToTheWaterCheck()
        {
            // Arrange: a moat all round the keep and no block at all.
            VertexCastleState castle = CreateCastle();
            Assert.AreEqual(RingPoints(Centre, Centre, Inner).Count,
                castle.ApplyWater(RingPoints(Centre, Centre, Inner), true));

            // Act
            ClosedWall result = GateRule.Compute(castle);

            // Assert
            Assert.IsFalse(result.NeedsGate, "water alone is CutOffByWater, not a missing gate");
        }

        [Test]
        public void ClosedWall_RingClosedPartlyByWater_NeedsGateAndMarksOnlyTheBlocks()
        {
            // Arrange: the ring's west side is water, the other three sides are walls.
            VertexCastleState castle = CreateCastle();
            List<int> ring = RingPoints(Centre, Centre, Inner);
            List<int> water = ring.Where(point => point % Side == Centre - Inner).ToList();
            List<int> walls = ring.Except(water).ToList();
            Assert.AreEqual(water.Count, castle.ApplyWater(water, true));
            Build(castle, walls);

            // Act
            ClosedWall result = GateRule.Compute(castle);

            // Assert
            Assert.IsTrue(result.NeedsGate);
            CollectionAssert.AreEqual(walls, result.Ring);
        }

        [Test]
        public void ClosedWall_GameBoardWithClosedRing_RunsUnderBudget()
        {
            // Arrange: the game's generated board, closed in by a block on every point a fixed number of steps from the keep.
            GridData grid = GridGenerator.Generate(new GridSettings { Seed = BoardSeed, Radius = GameBoardRadius, TerrainEnabled = false }, Vector2Int.zero);
            var topology = new QuadTopology(grid);
            int keep = 0;
            for (int v = 1; v < grid.Vertices.Count; v++)
                if (grid.Vertices[v].sqrMagnitude < grid.Vertices[keep].sqrMagnitude) keep = v;
            var castle = new VertexCastleState(grid, topology, new BuildSettings(), KeepId, keep);
            foreach (int point in PointsAtSteps(topology, keep, GeneratedRingDistance))
                Assert.IsTrue(castle.TryPlace(new VertexAddress(point, 0), BlockId), "could not place a block at " + point);
            Assert.IsTrue(GateRule.Compute(castle).NeedsGate, "the fixture ring must close the keep in"); // compiled before timing

            // Act: the best of several batches, so other programs on the machine do not decide the result.
            double average = double.MaxValue;
            for (int batch = 0; batch < TimedBatches; batch++)
            {
                Stopwatch watch = Stopwatch.StartNew();
                for (int i = 0; i < TimedRuns; i++) GateRule.Compute(castle);
                watch.Stop();
                average = System.Math.Min(average, watch.Elapsed.TotalMilliseconds / TimedRuns);
            }
            var settings = new PathfindingSettings();
            EnemyPathfinder.FindPath(castle, settings);
            Stopwatch path = Stopwatch.StartNew();
            for (int i = 0; i < TimedRuns; i++) EnemyPathfinder.FindPath(castle, settings);
            path.Stop();

            // Assert
            TestContext.WriteLine("GateRule.Compute on the " + topology.VertexCount + "-point game board: " +
                average.ToString("F3") + " ms, best batch (EnemyPathfinder.FindPath on the same castle, for scale: " +
                (path.Elapsed.TotalMilliseconds / TimedRuns).ToString("F3") + " ms)");
            Assert.Less(average, BudgetMs);
        }

        // Every grid point exactly `steps` grid edges from `from`: any way out from `from` crosses one of them.
        private static List<int> PointsAtSteps(QuadTopology topology, int from, int steps)
        {
            var distance = new Dictionary<int, int> { [from] = 0 };
            var queue = new Queue<int>();
            queue.Enqueue(from);
            while (queue.Count > 0)
            {
                int vertex = queue.Dequeue();
                if (distance[vertex] == steps) continue;
                foreach (int next in topology.GetVertexNeighbors(vertex))
                    if (!distance.ContainsKey(next))
                    {
                        distance[next] = distance[vertex] + 1;
                        queue.Enqueue(next);
                    }
            }
            return distance.Where(entry => entry.Value == steps).Select(entry => entry.Key).ToList();
        }
    }
}
