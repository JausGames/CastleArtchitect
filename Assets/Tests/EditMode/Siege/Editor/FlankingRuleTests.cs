using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using CastleArchitect.Building;
using CastleArchitect.Grid;
using CastleArchitect.Siege;
using NUnit.Framework;
using UnityEngine;

// Lives in an Editor folder: the project has no assembly definitions, so this compiles into
// Assembly-CSharp-Editor (which references NUnit) and can see the game code in Assembly-CSharp.
namespace CastleArchitect.Tests.Siege
{
    /// <summary>Story 018: flanking towers cover the wall (<see cref="FlankingRule"/>).</summary>
    public class FlankingRuleTests
    {
        // A regular square grid keeps every layout exact. Quad index = y * Size + x; quad (x, y) is centred on (x + 0.5, y + 0.5).
        private const int Size = 9;
        private const string KeepId = "keep";
        private const string BlockId = "wall";
        // The keep sits in a far corner, away from every wall built here.
        private const int KeepX = 7, KeepY = 7;
        // The wall line along y = WallRow and the wall line along x = WallColumn, from WallMin to WallMax.
        private const int WallRow = 2, WallColumn = 2, WallMin = 2, WallMax = 6;
        // Large enough that reach never limits a test that is not about reach.
        private const float FarReach = 100f;
        // The shipped value in TowerData.json.
        private const float MinProjection = 0.75f;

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

        private sealed class Layout
        {
            public GridData Grid;
            public CastleState Castle;
            public int[] BorderDistance;
        }

        private static Layout CreateLayout()
        {
            GridData grid = CreateSquareGrid();
            var castle = new CastleState(grid, KeepId, Quad(KeepX, KeepY));
            return new Layout { Grid = grid, Castle = castle, BorderDistance = FlankingRule.BorderDistances(castle.Topology) };
        }

        private static void Place(CastleState castle, int x, int y, int level = 0) =>
            Assert.IsTrue(castle.TryPlace(new CellAddress(Quad(x, y), level), BlockId),
                $"could not place a block at ({x},{y}) level {level}");

        /// <summary>The wall along y = WallRow from x = fromX to toX (ground level).</summary>
        private static List<int> BuildRow(CastleState castle, int fromX, int toX)
        {
            var cells = new List<int>();
            for (int x = fromX; x <= toX; x++)
            {
                Place(castle, x, WallRow);
                cells.Add(Quad(x, WallRow));
            }
            return cells;
        }

        /// <summary>The wall along x = WallColumn from y = fromY to toY (ground level).</summary>
        private static List<int> BuildColumn(CastleState castle, int fromY, int toY)
        {
            var cells = new List<int>();
            for (int y = fromY; y <= toY; y++)
            {
                Place(castle, WallColumn, y);
                cells.Add(Quad(WallColumn, y));
            }
            return cells;
        }

        /// <summary>A tower column of <paramref name="height"/> blocks. Beside a wall it must top the wall to stay a tower.</summary>
        private static void BuildTower(CastleState castle, int x, int y, int height)
        {
            for (int level = 0; level < height; level++) Place(castle, x, y, level);
            Assert.AreEqual(CellShape.Tower, castle.Classify(new CellAddress(Quad(x, y), 0)),
                $"({x},{y}) should classify as a tower");
        }

        private static void AssertWalls(CastleState castle, IEnumerable<int> cells)
        {
            foreach (int quad in cells)
                Assert.AreEqual(CellShape.Wall, castle.Classify(new CellAddress(quad, 0)), $"quad {quad} should be a wall");
        }

        private static HashSet<int> Flanked(Layout layout, int towerX, int towerY, float reach = FarReach)
        {
            var flanked = new HashSet<int>();
            FlankingRule.FindFlankedWalls(layout.Castle, layout.Grid, layout.BorderDistance, Quad(towerX, towerY),
                reach, MinProjection, flanked);
            return flanked;
        }

        private static Vector2 CentreOf(int x, int y) => new Vector2(x + 0.5f, y + 0.5f);

        [Test]
        public void ProjectingCornerTower_FlanksBothWalls()
        {
            // Arrange: an L of two walls meeting at (2,2), and a tower set out diagonally beyond the corner.
            Layout layout = CreateLayout();
            List<int> south = BuildRow(layout.Castle, WallMin, WallMax);
            List<int> west = BuildColumn(layout.Castle, WallMin + 1, WallMax);
            BuildTower(layout.Castle, WallColumn - 1, WallRow - 1, 1);
            AssertWalls(layout.Castle, south);
            AssertWalls(layout.Castle, west);

            // Act
            HashSet<int> flanked = Flanked(layout, WallColumn - 1, WallRow - 1);

            // Assert
            foreach (int quad in south) Assert.IsTrue(flanked.Contains(quad), $"south wall quad {quad} should be flanked");
            foreach (int quad in west) Assert.IsTrue(flanked.Contains(quad), $"west wall quad {quad} should be flanked");
        }

        [Test]
        public void TowerBesideWallEnd_FlanksThatWallButNotTheOneItIsInLineWith()
        {
            // Arrange: the same L; the tower stands west of the corner, in line with the south wall.
            Layout layout = CreateLayout();
            List<int> south = BuildRow(layout.Castle, WallMin, WallMax);
            List<int> west = BuildColumn(layout.Castle, WallMin + 1, WallMax);
            BuildTower(layout.Castle, WallColumn - 1, WallRow, 2);

            // Act
            HashSet<int> flanked = Flanked(layout, WallColumn - 1, WallRow);

            // Assert: the corner cell's west face and the whole west wall are flanked, the rest of the south wall is not.
            Assert.IsTrue(flanked.Contains(Quad(WallColumn, WallRow)), "the corner cell should be flanked");
            foreach (int quad in west) Assert.IsTrue(flanked.Contains(quad), $"west wall quad {quad} should be flanked");
            foreach (int quad in south)
                if (quad != Quad(WallColumn, WallRow))
                    Assert.IsFalse(flanked.Contains(quad), $"south wall quad {quad} is in line with the tower");
        }

        [Test]
        public void TowerOnOuterFace_FlanksTheWall()
        {
            // Arrange: a straight wall, and a tower against its outer (map-edge) side.
            Layout layout = CreateLayout();
            List<int> wall = BuildRow(layout.Castle, WallMin, WallMax);
            BuildTower(layout.Castle, (WallMin + WallMax) / 2, WallRow - 1, 2);
            AssertWalls(layout.Castle, wall);

            // Act
            HashSet<int> flanked = Flanked(layout, (WallMin + WallMax) / 2, WallRow - 1);

            // Assert
            CollectionAssert.AreEquivalent(wall, flanked);
        }

        [Test]
        public void InLineTower_FlanksNone()
        {
            // Arrange: a straight wall that ends in a tower continuing its line.
            Layout layout = CreateLayout();
            List<int> wall = BuildRow(layout.Castle, WallMin, WallMax - 1);
            BuildTower(layout.Castle, WallMax, WallRow, 2);
            AssertWalls(layout.Castle, wall);

            // Act
            HashSet<int> flanked = Flanked(layout, WallMax, WallRow);

            // Assert
            Assert.IsEmpty(flanked);
        }

        [Test]
        public void TowerOnInnerFace_FlanksNone()
        {
            // Arrange: a straight wall, and a tower against its inner side (away from the map edge).
            Layout layout = CreateLayout();
            List<int> wall = BuildRow(layout.Castle, WallMin, WallMax);
            BuildTower(layout.Castle, (WallMin + WallMax) / 2, WallRow + 1, 2);
            AssertWalls(layout.Castle, wall);

            // Act
            HashSet<int> flanked = Flanked(layout, (WallMin + WallMax) / 2, WallRow + 1);

            // Assert
            Assert.IsEmpty(flanked);
        }

        [Test]
        public void DestroyedWall_RemovesTheBonus()
        {
            // Arrange: the corner tower flanks the L, and a walker stands just outside the south wall.
            Layout layout = CreateLayout();
            BuildRow(layout.Castle, WallMin, WallMax);
            BuildColumn(layout.Castle, WallMin + 1, WallMax);
            BuildTower(layout.Castle, WallColumn - 1, WallRow - 1, 1);
            Vector2 walker = CentreOf(WallColumn + 1, WallRow - 1);
            var approach = new HashSet<int>();
            FlankingRule.CollectApproach(layout.Castle.Topology, Flanked(layout, WallColumn - 1, WallRow - 1), approach);
            Assert.IsTrue(FlankingRule.IsInAny(layout.Grid, approach, walker), "the walker should get the bonus first");

            // Act: the corner cell, the only wall cell the tower touches, is destroyed.
            Assert.IsTrue(layout.Castle.TryDemolish(new CellAddress(Quad(WallColumn, WallRow), 0)), "the siege removes a destroyed block this way");
            HashSet<int> flanked = Flanked(layout, WallColumn - 1, WallRow - 1);
            FlankingRule.CollectApproach(layout.Castle.Topology, flanked, approach);

            // Assert
            Assert.IsEmpty(flanked);
            Assert.IsFalse(FlankingRule.IsInAny(layout.Grid, approach, walker), "the bonus should be gone");
        }

        [Test]
        public void WalkerNextToFlankedWall_IsInTheApproachButOneFarAwayIsNot()
        {
            // Arrange
            Layout layout = CreateLayout();
            BuildRow(layout.Castle, WallMin, WallMax);
            BuildTower(layout.Castle, (WallMin + WallMax) / 2, WallRow - 1, 2);
            var approach = new HashSet<int>();
            FlankingRule.CollectApproach(layout.Castle.Topology, Flanked(layout, (WallMin + WallMax) / 2, WallRow - 1), approach);

            // Act
            bool beside = FlankingRule.IsInAny(layout.Grid, approach, CentreOf(WallMin, WallRow - 1));
            bool far = FlankingRule.IsInAny(layout.Grid, approach, CentreOf(WallMin, WallRow - 2));

            // Assert
            Assert.IsTrue(beside, "a walker at the foot of the flanked wall gets the bonus");
            Assert.IsFalse(far, "a walker two cells out does not");
        }

        [Test]
        public void Reach_LimitsTheFlankedCells()
        {
            // Arrange: the corner tower with a reach that covers only the corner cell (centres are 1 apart, the corner
            // cell sqrt(2) from the tower).
            Layout layout = CreateLayout();
            BuildRow(layout.Castle, WallMin, WallMax);
            BuildColumn(layout.Castle, WallMin + 1, WallMax);
            BuildTower(layout.Castle, WallColumn - 1, WallRow - 1, 1);
            const float shortReach = 1.5f;

            // Act
            HashSet<int> flanked = Flanked(layout, WallColumn - 1, WallRow - 1, shortReach);

            // Assert
            CollectionAssert.AreEquivalent(new[] { Quad(WallColumn, WallRow) }, flanked);
        }

        [Test]
        public void BorderDistances_CountQuadStepsToTheMapEdge()
        {
            // Arrange
            Layout layout = CreateLayout();

            // Act
            int[] distance = layout.BorderDistance;

            // Assert
            Assert.AreEqual(0, distance[Quad(0, 4)]);
            Assert.AreEqual(1, distance[Quad(1, 4)]);
            Assert.AreEqual(WallRow, distance[Quad(4, WallRow)]);
            Assert.AreEqual(Size / 2, distance[Quad(Size / 2, Size / 2)]);
        }

        [Test]
        public void FlankBonus_AddsItsFractionOfTheDamageOnlyWhenFlanked()
        {
            // Arrange
            const float damage = 8f, bonus = 0.5f;
            string json = string.Format(CultureInfo.InvariantCulture,
                "{{\"damage\": {0}, \"flank_damage_bonus\": {1}, \"flank_min_projection\": {2}}}", damage, bonus, MinProjection);
            TowerFireSettings settings = TowerFireSettings.Parse(json);

            // Act
            float plain = settings.DamageAgainst(false);
            float flanked = settings.DamageAgainst(true);

            // Assert
            Assert.AreEqual(damage, plain, 1e-5f);
            Assert.AreEqual(damage * (1f + bonus), flanked, 1e-5f);
        }
    }
}
