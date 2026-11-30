using System.Linq;
using System.Reflection;
using CastleArchitect.Building;
using CastleArchitect.Grid;
using CastleArchitect.Pathfinding;
using NUnit.Framework;
using UnityEngine;

// Lives in an Editor folder: the project has no assembly definitions, so this compiles into
// Assembly-CSharp-Editor (which references NUnit) and can see the game code in Assembly-CSharp.
namespace CastleArchitect.Tests.Pathfinding
{
    /// <summary>Story 004: enemy pathfinding on the quad graph.</summary>
    public class PathfindingTests
    {
        // A regular square grid keeps every layout exact. Quad index = y * Size + x.
        private const int Size = 9;
        private const int Centre = Size / 2;
        private const int RingMin = Centre - 2;
        private const int RingMax = Centre + 2;
        private const string KeepId = "keep";
        private const string BlockId = "wall";

        private static int Quad(int x, int y) => y * Size + x;

        /// <summary>Square grid with canonical counter-clockwise quads starting at the lowest corner.</summary>
        private static GridData CreateSquareGrid()
        {
            var vertices = new Vector2[(Size + 1) * (Size + 1)];
            for (int y = 0; y <= Size; y++)
                for (int x = 0; x <= Size; x++)
                    vertices[y * (Size + 1) + x] = new Vector2(x, y);

            var quads = new int[Size * Size][];
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    int v = y * (Size + 1) + x;
                    quads[Quad(x, y)] = new[] { v, v + 1, v + Size + 2, v + Size + 1 };
                }

            ConstructorInfo ctor = typeof(GridData).GetConstructor(
                BindingFlags.Instance | BindingFlags.NonPublic, null,
                new[] { typeof(Vector2[]), typeof(int[][]) }, null);
            return (GridData)ctor.Invoke(new object[] { vertices, quads });
        }

        private static CastleState CreateCastleWithCentreKeep() =>
            new CastleState(CreateSquareGrid(), KeepId, Quad(Centre, Centre));

        /// <summary>One-cell-thick square ring two cells out from the keep, optionally leaving one gap.</summary>
        private static void BuildRing(CastleState castle, int? gapQuad = null)
        {
            for (int y = RingMin; y <= RingMax; y++)
                for (int x = RingMin; x <= RingMax; x++)
                {
                    bool onRing = x == RingMin || x == RingMax || y == RingMin || y == RingMax;
                    if (!onRing || Quad(x, y) == gapQuad) continue;
                    Assert.IsTrue(castle.TryPlace(new CellAddress(Quad(x, y), 0), BlockId),
                        $"could not place ring block at ({x},{y})");
                }
        }

        private static bool IsEdge(int quad) =>
            quad % Size == 0 || quad % Size == Size - 1 || quad / Size == 0 || quad / Size == Size - 1;

        private static void AssertRunsEdgeToKeep(EnemyPath path, CastleState castle)
        {
            Assert.IsTrue(IsEdge(path.Steps[0].QuadIndex), "path must start on the map edge");
            Assert.AreEqual(castle.KeepCell.QuadIndex, path.Steps[path.Steps.Count - 1].QuadIndex);
            Assert.AreEqual(PathCellKind.Keep, path.Steps[path.Steps.Count - 1].Kind);
        }

        [Test]
        public void OpenRoute_WalksFromEdgeToKeepWithoutBreaking()
        {
            // Arrange
            CastleState castle = CreateCastleWithCentreKeep();
            var settings = new PathfindingSettings();

            // Act
            EnemyPath path = EnemyPathfinder.FindPath(castle, settings);

            // Assert
            AssertRunsEdgeToKeep(path, castle);
            Assert.IsFalse(path.TryGetFirstBreakStep(out _));
            // Shortest walk from the edge to the centre of a 9x9 grid: 4 open cells, then the keep.
            Assert.AreEqual(Centre + 1, path.Steps.Count);
            Assert.AreEqual(Centre * settings.OpenCost, path.TotalCost, 1e-4f);
        }

        [Test]
        public void FullyWalledKeep_BreaksThroughOneWallInsteadOfFailing()
        {
            // Arrange
            CastleState castle = CreateCastleWithCentreKeep();
            BuildRing(castle);

            // Act
            EnemyPath path = EnemyPathfinder.FindPath(castle, new PathfindingSettings());

            // Assert
            AssertRunsEdgeToKeep(path, castle);
            PathStep[] breaks = path.Steps.Where(s => s.MustBreak).ToArray();
            Assert.AreEqual(1, breaks.Length, "exactly one block should be broken");
            Assert.AreEqual(PathCellKind.Wall, breaks[0].Kind);
        }

        [Test]
        public void GatePresent_BreaksTheGateRatherThanAWall()
        {
            // Arrange
            CastleState castle = CreateCastleWithCentreKeep();
            int gate = Quad(Centre, RingMin);
            BuildRing(castle, gate);
            Assert.AreEqual(CellShape.Gate, castle.Classify(new CellAddress(gate, 0)),
                "the ring gap should classify as a gate");

            // Act
            EnemyPath path = EnemyPathfinder.FindPath(castle, new PathfindingSettings());

            // Assert
            AssertRunsEdgeToKeep(path, castle);
            PathStep[] breaks = path.Steps.Where(s => s.MustBreak).ToArray();
            Assert.AreEqual(1, breaks.Length, "only the gate should be broken");
            Assert.AreEqual(PathCellKind.Gate, breaks[0].Kind);
            Assert.AreEqual(gate, breaks[0].QuadIndex);
        }

        [Test]
        public void CastleChange_TrackerRecomputesPath()
        {
            // Arrange
            CastleState castle = CreateCastleWithCentreKeep();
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
        public void ElevatedKeep_LastStepIsStillTheKeep()
        {
            // Arrange: keep moved onto a block, so its ground cell holds a block.
            CastleState castle = CreateCastleWithCentreKeep();
            int support = Quad(Centre + 1, Centre);
            Assert.IsTrue(castle.TryPlace(new CellAddress(support, 0), BlockId));
            Assert.IsTrue(castle.TryPlace(new CellAddress(support, 1), KeepId));

            // Act
            EnemyPath path = EnemyPathfinder.FindPath(castle, new PathfindingSettings());

            // Assert
            AssertRunsEdgeToKeep(path, castle);
            Assert.IsFalse(path.TryGetFirstBreakStep(out _), "the keep's own support is never a break step");
        }
    }
}
