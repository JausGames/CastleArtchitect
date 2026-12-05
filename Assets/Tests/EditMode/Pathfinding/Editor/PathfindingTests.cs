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
namespace CastleArchitect.Tests.Pathfinding
{
    /// <summary>Story 036: enemy pathfinding on the grid-point graph of the dual-grid castle. Story 028: terrain climbs, uphill cost and rocks.</summary>
    public class PathfindingTests
    {
        // A regular square grid of Size x Size quads keeps every layout exact.
        // Quad index = y * Size + x; vertex index = y * (Size + 1) + x.
        private const int Size = 9;
        private const int KeepXY = (Size + 1) / 2;
        private const int RingMin = KeepXY - 2;
        private const int RingMax = KeepXY + 2;
        private const int StepsToBorder = Size - KeepXY; // open points between the nearest border point and the keep, the border point included
        private const string KeepId = "keep";
        private const string BlockId = "wall";

        private static int Quad(int x, int y) => y * Size + x;

        private static int Vertex(int x, int y) => y * (Size + 1) + x;

        private static GridData CreateSquareGrid(int[] levels = null, bool[] rocks = null)
        {
            var vertices = new Vector2[(Size + 1) * (Size + 1)];
            for (int y = 0; y <= Size; y++)
                for (int x = 0; x <= Size; x++)
                    vertices[Vertex(x, y)] = new Vector2(x, y);

            var quads = new int[Size * Size][];
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    int v = Vertex(x, y);
                    quads[Quad(x, y)] = new[] { v, v + 1, v + Size + 2, v + Size + 1 };
                }

            if (levels == null && rocks == null)
            {
                ConstructorInfo flat = typeof(GridData).GetConstructor(
                    BindingFlags.Instance | BindingFlags.NonPublic, null,
                    new[] { typeof(Vector2[]), typeof(int[][]) }, null);
                return (GridData)flat.Invoke(new object[] { vertices, quads });
            }
            ConstructorInfo ctor = typeof(GridData).GetConstructor(
                BindingFlags.Instance | BindingFlags.NonPublic, null,
                new[] { typeof(Vector2[]), typeof(int[][]), typeof(int[]), typeof(bool[]), typeof(float) }, null);
            return (GridData)ctor.Invoke(new object[] { vertices, quads, levels, rocks, GridData.DefaultTerrainLevelHeight });
        }

        // Terrain fixture (story 028): every quad at level 0, then the square [min, max] x [min, max] of quads raised to `level`.
        private static int[] Plateau(int min, int max, int level)
        {
            var levels = new int[Size * Size];
            for (int y = min; y <= max; y++)
                for (int x = min; x <= max; x++)
                    levels[Quad(x, y)] = level;
            return levels;
        }

        private static VertexCastleState CreateCastle(GridData grid = null)
        {
            grid = grid ?? CreateSquareGrid();
            return new VertexCastleState(grid, new QuadTopology(grid), new BuildSettings(), KeepId, Vertex(KeepXY, KeepXY));
        }

        /// <summary>One-point-thick square ring two points out from the keep, optionally leaving one gap.</summary>
        private static void BuildRing(VertexCastleState castle, int? gapVertex = null)
        {
            for (int y = RingMin; y <= RingMax; y++)
                for (int x = RingMin; x <= RingMax; x++)
                {
                    bool onRing = x == RingMin || x == RingMax || y == RingMin || y == RingMax;
                    if (!onRing || Vertex(x, y) == gapVertex) continue;
                    Assert.IsTrue(castle.TryPlace(new VertexAddress(Vertex(x, y), 0), BlockId),
                        $"could not place ring block at ({x},{y})");
                }
        }

        private static void AssertRunsBorderToKeep(EnemyPath path, VertexCastleState castle)
        {
            Assert.IsTrue(castle.Topology.IsBorderVertex(path.Steps[0].VertexIndex), "path must start on the border");
            Assert.AreEqual(castle.KeepVertex.VertexIndex, path.Steps[path.Steps.Count - 1].VertexIndex);
            Assert.AreEqual(PathCellKind.Keep, path.Steps[path.Steps.Count - 1].Kind);
        }

        private static void AssertJoinedByGridEdges(EnemyPath path, VertexCastleState castle)
        {
            for (int i = 1; i < path.Steps.Count; i++)
                CollectionAssert.Contains(castle.Topology.GetVertexNeighbors(path.Steps[i - 1].VertexIndex),
                    path.Steps[i].VertexIndex, $"step {i} is not a grid edge from step {i - 1}");
        }

        private static void AssertNoClimbAboveOneLevel(EnemyPath path, VertexCastleState castle)
        {
            for (int i = 1; i < path.Steps.Count; i++)
            {
                int from = castle.GroundLevel(path.Steps[i - 1].VertexIndex);
                int to = castle.GroundLevel(path.Steps[i].VertexIndex);
                Assert.LessOrEqual(System.Math.Abs(to - from), EnemyPathfinder.MaximumClimb,
                    $"step {i} climbs from level {from} to level {to}");
            }
        }

        [Test]
        public void OpenBoard_WalksShortestGridEdgeRouteFromBorderToKeep()
        {
            // Arrange
            VertexCastleState castle = CreateCastle();
            var settings = new PathfindingSettings();

            // Act
            EnemyPath path = EnemyPathfinder.FindPath(castle, settings);

            // Assert
            AssertRunsBorderToKeep(path, castle);
            AssertJoinedByGridEdges(path, castle);
            Assert.IsFalse(path.TryGetFirstBreakStep(out _));
            Assert.AreEqual(StepsToBorder + 1, path.Steps.Count);
            Assert.AreEqual(StepsToBorder * settings.OpenCost, path.TotalCost, 1e-4f);
        }

        [Test]
        public void FullyWalledKeep_BreaksThroughOneWallInsteadOfFailing()
        {
            // Arrange
            VertexCastleState castle = CreateCastle();
            BuildRing(castle);

            // Act
            EnemyPath path = EnemyPathfinder.FindPath(castle, new PathfindingSettings());

            // Assert
            AssertRunsBorderToKeep(path, castle);
            PathStep[] breaks = path.Steps.Where(s => s.MustBreak).ToArray();
            Assert.AreEqual(1, breaks.Length, "exactly one block should be broken");
            Assert.AreEqual(PathCellKind.Wall, breaks[0].Kind);
        }

        [Test]
        public void GatePresent_BreaksTheGateRatherThanAWall()
        {
            // Arrange
            VertexCastleState castle = CreateCastle();
            int gate = Vertex(KeepXY, RingMin);
            BuildRing(castle, gate);
            Assert.AreEqual(CellShape.Gate, castle.Classify(new VertexAddress(gate, 0)),
                "the ring gap should classify as a gate");

            // Act
            EnemyPath path = EnemyPathfinder.FindPath(castle, new PathfindingSettings());

            // Assert
            AssertRunsBorderToKeep(path, castle);
            PathStep[] breaks = path.Steps.Where(s => s.MustBreak).ToArray();
            Assert.AreEqual(1, breaks.Length, "only the gate should be broken");
            Assert.AreEqual(PathCellKind.Gate, breaks[0].Kind);
            Assert.AreEqual(gate, breaks[0].VertexIndex);
        }

        [Test]
        public void SameCastle_GivesTheSamePathEveryRun()
        {
            // Arrange
            VertexCastleState castle = CreateCastle();
            BuildRing(castle);
            var settings = new PathfindingSettings();

            // Act
            EnemyPath first = EnemyPathfinder.FindPath(castle, settings);
            EnemyPath second = EnemyPathfinder.FindPath(castle, settings);

            // Assert
            CollectionAssert.AreEqual(first.Steps.Select(s => s.VertexIndex).ToArray(),
                second.Steps.Select(s => s.VertexIndex).ToArray());
        }

        [Test]
        public void CastleChange_TrackerRecomputesPath()
        {
            // Arrange
            VertexCastleState castle = CreateCastle();
            using var tracker = new EnemyPathTracker(castle, new PathfindingSettings());
            Assert.IsFalse(tracker.Current.TryGetFirstBreakStep(out _));
            int raised = 0;
            tracker.PathChanged += _ => raised++;

            // Act
            BuildRing(castle);

            // Assert
            Assert.Greater(raised, 0, "PathChanged should fire when the castle changes");
            Assert.IsTrue(tracker.Current.TryGetFirstBreakStep(out PathStep step));
            Assert.AreEqual(PathCellKind.Wall, step.Kind);
        }

        [Test]
        public void StepCost_FlatAndDownAreFree_UpCostsUphill_TwoLevelsImpassable()
        {
            // Arrange
            const float uphill = 2.5f;

            // Act and Assert
            Assert.AreEqual(0f, EnemyPathfinder.StepCost(1, 1, uphill));
            Assert.AreEqual(0f, EnemyPathfinder.StepCost(1, 0, uphill));
            Assert.AreEqual(uphill, EnemyPathfinder.StepCost(0, 1, uphill));
            Assert.AreEqual(EnemyPathfinder.ImpassableCost, EnemyPathfinder.StepCost(0, 2, uphill));
            Assert.AreEqual(EnemyPathfinder.ImpassableCost, EnemyPathfinder.StepCost(2, 0, uphill));
        }

        [Test]
        public void KeepOnPlateau_PathPaysUphillCostOnce()
        {
            // Arrange: a one-level plateau of quads under the keep point.
            VertexCastleState castle = CreateCastle(CreateSquareGrid(Plateau(KeepXY - 2, KeepXY, 1)));
            var settings = new PathfindingSettings { UphillCost = 2.5f };

            // Act
            EnemyPath path = EnemyPathfinder.FindPath(castle, settings);

            // Assert
            Assert.AreEqual(1, castle.GroundLevel(castle.KeepVertex.VertexIndex), "the keep stands on the plateau's ground");
            AssertRunsBorderToKeep(path, castle);
            Assert.IsFalse(path.TryGetFirstBreakStep(out _));
            Assert.AreEqual(StepsToBorder * settings.OpenCost + settings.UphillCost, path.TotalCost, 1e-4f);
        }

        [Test]
        public void TwoLevelCliff_IsNotClimbed_WalkersTakeTheRamp()
        {
            // Arrange: a two-level plateau under the keep, ringed by a cliff, with a one-level ramp two quads wide south of it.
            // A point takes the lowest level of its quads, so one ramp quad would leave no level-1 point; two side by side
            // give the point between them (the ramp point) level 1.
            int[] levels = Plateau(KeepXY - 2, KeepXY, 2);
            levels[Quad(KeepXY - 2, KeepXY - 3)] = 1;
            levels[Quad(KeepXY - 1, KeepXY - 3)] = 1;
            VertexCastleState castle = CreateCastle(CreateSquareGrid(levels));

            // Act
            EnemyPath path = EnemyPathfinder.FindPath(castle, new PathfindingSettings());

            // Assert
            AssertRunsBorderToKeep(path, castle);
            AssertNoClimbAboveOneLevel(path, castle);
            Assert.IsTrue(path.Steps.Any(s => s.VertexIndex == Vertex(KeepXY - 1, KeepXY - 2)), "the only way up is the ramp point");
            Assert.Less(path.TotalCost, EnemyPathfinder.ImpassableCost);
        }

        [Test]
        public void Rocks_AreNeverEntered()
        {
            // Arrange: rock quads beside the keep point, so only its south neighbour is open.
            var rocks = new bool[Size * Size];
            rocks[Quad(KeepXY, KeepXY)] = true;
            rocks[Quad(KeepXY - 1, KeepXY)] = true;
            VertexCastleState castle = CreateCastle(CreateSquareGrid(rocks: rocks));

            // Act
            EnemyPath path = EnemyPathfinder.FindPath(castle, new PathfindingSettings());

            // Assert
            AssertRunsBorderToKeep(path, castle);
            foreach (PathStep step in path.Steps.Take(path.Steps.Count - 1))
                Assert.IsFalse(castle.IsRock(step.VertexIndex), "no step before the keep may be on a rock");
            Assert.Less(path.TotalCost, EnemyPathfinder.ImpassableCost);
        }
    }
}
