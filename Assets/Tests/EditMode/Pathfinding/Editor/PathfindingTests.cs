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
    /// <summary>Story 004: enemy pathfinding on the quad graph. Story 028: terrain climbs, uphill cost and rocks.</summary>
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

        /// <summary>
        /// Square grid with canonical counter-clockwise quads starting at the lowest corner. With
        /// <paramref name="levels"/> or <paramref name="rocks"/> (one entry per quad, story 028) it carries terrain;
        /// without, it is built through the flat constructor earlier stories use.
        /// </summary>
        private static GridData CreateSquareGrid(int[] levels = null, bool[] rocks = null)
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

        // Terrain fixture (story 028): every quad at level 0, then the square [min, max] x [min, max] raised to `level`.
        private static int[] Plateau(int min, int max, int level)
        {
            var levels = new int[Size * Size];
            for (int y = min; y <= max; y++)
                for (int x = min; x <= max; x++)
                    levels[Quad(x, y)] = level;
            return levels;
        }

        private static void AssertNoClimbAboveOneLevel(EnemyPath path, CastleState castle)
        {
            for (int i = 1; i < path.Steps.Count; i++)
            {
                int from = castle.GroundLevel(path.Steps[i - 1].QuadIndex);
                int to = castle.GroundLevel(path.Steps[i].QuadIndex);
                Assert.LessOrEqual(System.Math.Abs(to - from), EnemyPathfinder.MaximumClimb,
                    $"step {i} climbs from level {from} to level {to}");
            }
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
            // Arrange: a one-level plateau three cells wide under the keep.
            var castle = new CastleState(CreateSquareGrid(Plateau(Centre - 1, Centre + 1, 1)), KeepId, Quad(Centre, Centre));
            var settings = new PathfindingSettings { UphillCost = 2.5f };

            // Act
            EnemyPath path = EnemyPathfinder.FindPath(castle, settings);

            // Assert
            Assert.AreEqual(1, castle.KeepCell.HeightStep, "the keep stands on the plateau's ground");
            AssertRunsEdgeToKeep(path, castle);
            Assert.IsFalse(path.TryGetFirstBreakStep(out _));
            Assert.AreEqual(Centre + 1, path.Steps.Count);
            Assert.AreEqual(Centre * settings.OpenCost + settings.UphillCost, path.TotalCost, 1e-4f);
        }

        [Test]
        public void UphillCost_IsData_RaisingItRaisesThePathCost()
        {
            // Arrange
            var castle = new CastleState(CreateSquareGrid(Plateau(Centre - 1, Centre + 1, 1)), KeepId, Quad(Centre, Centre));

            // Act
            float cheap = EnemyPathfinder.FindPath(castle, new PathfindingSettings { UphillCost = 0f }).TotalCost;
            float dear = EnemyPathfinder.FindPath(castle, new PathfindingSettings { UphillCost = 7f }).TotalCost;

            // Assert
            Assert.AreEqual(7f, dear - cheap, 1e-4f);
        }

        [Test]
        public void TwoLevelCliff_IsNotClimbed_WalkersTakeTheRamp()
        {
            // Arrange: a two-level plateau under the keep, ringed by a cliff, with a single one-level ramp cell south of it.
            int[] levels = Plateau(Centre - 1, Centre + 1, 2);
            int ramp = Quad(Centre, Centre - 2);
            levels[ramp] = 1;
            var castle = new CastleState(CreateSquareGrid(levels), KeepId, Quad(Centre, Centre));

            // Act
            EnemyPath path = EnemyPathfinder.FindPath(castle, new PathfindingSettings());

            // Assert
            AssertRunsEdgeToKeep(path, castle);
            AssertNoClimbAboveOneLevel(path, castle);
            Assert.IsTrue(path.Steps.Any(s => s.QuadIndex == ramp), "the only way up is the ramp");
            Assert.Less(path.TotalCost, EnemyPathfinder.ImpassableCost);
        }

        [Test]
        public void TwoLevelStep_IsNotClimbed_EvenWhenTheDetourIsLonger()
        {
            // Arrange: a two-level plateau whose ramp is on the far side from the keep's nearest edge.
            int[] levels = Plateau(Centre - 1, Centre + 1, 2);
            int ramp = Quad(Centre + 2, Centre);
            levels[ramp] = 1;
            var castle = new CastleState(CreateSquareGrid(levels), KeepId, Quad(Centre, Centre));
            var settings = new PathfindingSettings { UphillCost = 0f };

            // Act
            EnemyPath path = EnemyPathfinder.FindPath(castle, settings);

            // Assert: edge, one open cell, the ramp, the plateau rim, the keep: no shortcut up the cliff.
            AssertNoClimbAboveOneLevel(path, castle);
            Assert.AreEqual(ramp, path.Steps[path.Steps.Count - 3].QuadIndex);
            Assert.AreEqual(Centre * settings.OpenCost, path.TotalCost, 1e-4f);
        }

        [Test]
        public void Rocks_AreNeverEntered()
        {
            // Arrange: rocks on three sides of the keep; only the north side is open.
            var rocks = new bool[Size * Size];
            rocks[Quad(Centre, Centre - 1)] = true;
            rocks[Quad(Centre - 1, Centre)] = true;
            rocks[Quad(Centre + 1, Centre)] = true;
            var castle = new CastleState(CreateSquareGrid(rocks: rocks), KeepId, Quad(Centre, Centre));

            // Act
            EnemyPath path = EnemyPathfinder.FindPath(castle, new PathfindingSettings());

            // Assert
            AssertRunsEdgeToKeep(path, castle);
            Assert.IsFalse(path.Steps.Any(s => castle.IsRock(s.QuadIndex)), "no step may be on a rock");
            Assert.AreEqual(Quad(Centre, Centre + 1), path.Steps[path.Steps.Count - 2].QuadIndex);
            Assert.AreEqual(Centre * new PathfindingSettings().OpenCost, path.TotalCost, 1e-4f);
        }

        [Test]
        public void WallOnRaisedGround_IsBrokenLikeAWallOnTheBoard()
        {
            // Arrange: the keep on a one-level plateau, walled in by a ring built on the plateau's ground.
            var castle = new CastleState(CreateSquareGrid(Plateau(RingMin, RingMax, 1)), KeepId, Quad(Centre, Centre));
            for (int y = RingMin; y <= RingMax; y++)
                for (int x = RingMin; x <= RingMax; x++)
                {
                    bool onRing = x == RingMin || x == RingMax || y == RingMin || y == RingMax;
                    if (!onRing) continue;
                    Assert.AreEqual(PlacementRefusal.OutsideGrid, Refusal(castle, new CellAddress(Quad(x, y), 0)),
                        "level 0 is inside the plateau's terrain");
                    Assert.IsTrue(castle.TryPlace(new CellAddress(Quad(x, y), 1), BlockId));
                }

            // Act
            EnemyPath path = EnemyPathfinder.FindPath(castle, new PathfindingSettings());

            // Assert
            AssertRunsEdgeToKeep(path, castle);
            PathStep[] breaks = path.Steps.Where(s => s.MustBreak).ToArray();
            Assert.AreEqual(1, breaks.Length, "exactly one block should be broken");
            Assert.AreEqual(PathCellKind.Wall, breaks[0].Kind);
        }

        [Test]
        public void RockQuad_RefusesPlacementWithTheRockReason()
        {
            // Arrange
            var rocks = new bool[Size * Size];
            int rock = Quad(1, 1);
            rocks[rock] = true;
            var castle = new CastleState(CreateSquareGrid(rocks: rocks), KeepId, Quad(Centre, Centre));

            // Act
            PlacementRefusal reason = Refusal(castle, new CellAddress(rock, 0));

            // Assert
            Assert.AreEqual(PlacementRefusal.Rock, reason);
        }

        private static PlacementRefusal Refusal(CastleState castle, CellAddress cell)
        {
            castle.CanPlace(cell, BlockId, 0, out PlacementRefusal reason);
            return reason;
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
