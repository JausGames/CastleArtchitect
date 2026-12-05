using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using CastleArchitect.Building;
using CastleArchitect.DualGrid;
using CastleArchitect.Grid;
using NUnit.Framework;
using UnityEngine;

// Lives in an Editor folder: the project has no assembly definitions, so this compiles into
// Assembly-CSharp-Editor (which references NUnit) and can see the game code in Assembly-CSharp.
namespace CastleArchitect.Tests.Building
{
    /// <summary>
    /// Story 038: line, box, fill, mirror, eyedropper and copy/paste on grid points (<see cref="VertexBuildTools"/>).
    /// Runs on a regular square grid so every layout is exact; one test squeezes a column to exercise the mirror snap rule.
    /// </summary>
    public class VertexBuildToolsTests
    {
        private const int Size = 13;
        private const int Side = Size + 1;
        private const int Centre = Size / 2 + 1;
        private const string KeepId = "keep";
        private const string BlockId = "wall";

        private static int V(int x, int y) => y * Side + x;

        // Vertex index = y * Side + x. squeezedColumn >= 0 moves that column right by squeezeShift (a skewed, irregular grid).
        private static GridData CreateGrid(int squeezedColumn = -1, float squeezeShift = 0f)
        {
            var vertices = new Vector2[Side * Side];
            for (int y = 0; y <= Size; y++)
                for (int x = 0; x <= Size; x++)
                    vertices[V(x, y)] = new Vector2(x + (x == squeezedColumn ? squeezeShift : 0f), y);

            var quads = new int[Size * Size][];
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    int v = V(x, y);
                    quads[y * Size + x] = new[] { v, v + 1, v + Side + 1, v + Side };
                }

            ConstructorInfo ctor = typeof(GridData).GetConstructor(
                BindingFlags.Instance | BindingFlags.NonPublic, null,
                new[] { typeof(Vector2[]), typeof(int[][]) }, null);
            return (GridData)ctor.Invoke(new object[] { vertices, quads });
        }

        private static VertexCastleState NewCastle(GridData grid, int keepVertex) =>
            new VertexCastleState(grid, new QuadTopology(grid), new BuildSettings(), KeepId, keepVertex);

        private static VertexBuildTools NewTools(GridData grid, VertexCastleState castle, string toolsJson = null) =>
            new VertexBuildTools(grid, castle, BuildToolSettings.Parse(toolsJson));

        private static void Place(VertexCastleState castle, int vertex, int colour = 0) =>
            Assert.IsTrue(castle.TryPlace(new VertexAddress(vertex, 0), BlockId, colour));

        // A square wall ring of radius 2 around (4, 4): 16 blocks enclosing a 3 x 3 interior.
        private static void PlaceRing(VertexCastleState castle)
        {
            for (int y = 2; y <= 6; y++)
                for (int x = 2; x <= 6; x++)
                    if (x == 2 || x == 6 || y == 2 || y == 6) Place(castle, V(x, y));
        }

        // Applies the edits, checks they changed something, then that a single Undo reverts all of it and Redo restores it.
        private static void AssertOneUndoStep(VertexCastleState castle, List<VertexEdit> edits)
        {
            int before = castle.Blocks.Count();
            Assert.Greater(castle.ApplyEdits(edits), 1, "the tool should change several points");
            Assert.AreNotEqual(before, castle.Blocks.Count());

            Assert.IsTrue(castle.Undo());
            Assert.AreEqual(before, castle.Blocks.Count(), "one Undo must revert the whole tool use");

            Assert.IsTrue(castle.Redo());
            Assert.AreNotEqual(before, castle.Blocks.Count());
        }

        // ---- AC-1: line ----

        [Test]
        public void Line_BetweenTwoVertices_EveryConsecutivePairSharesAnEdge()
        {
            GridData grid = CreateGrid();
            VertexCastleState castle = NewCastle(grid, V(Centre, Centre));
            VertexBuildTools tools = NewTools(grid, castle);

            List<int> line = tools.Line(V(2, 2), V(9, 5));

            Assert.AreEqual(V(2, 2), line.First());
            Assert.AreEqual(V(9, 5), line.Last());
            Assert.AreEqual(7 + 3 + 1, line.Count, "a shortest edge path is |dx| + |dy| steps");
            for (int i = 1; i < line.Count; i++)
                Assert.Contains(line[i], castle.Topology.GetVertexNeighbors(line[i - 1]),
                    $"points {i - 1} and {i} must share a grid edge");
        }

        [Test]
        public void Line_EqualLengthRoutes_TakesTheLowestVertexIndexFirst()
        {
            GridData grid = CreateGrid();
            VertexBuildTools tools = NewTools(grid, NewCastle(grid, V(Centre, Centre)));

            List<int> line = tools.Line(V(2, 2), V(3, 3));

            CollectionAssert.AreEqual(new[] { V(2, 2), V(3, 2), V(3, 3) }, line);
            CollectionAssert.AreEqual(line, tools.Line(V(2, 2), V(3, 3)), "the same drag gives the same line");
        }

        [Test]
        public void Line_SamePointTwice_IsJustThatPoint()
        {
            GridData grid = CreateGrid();
            VertexBuildTools tools = NewTools(grid, NewCastle(grid, V(Centre, Centre)));

            CollectionAssert.AreEqual(new[] { V(4, 4) }, tools.Line(V(4, 4), V(4, 4)));
        }

        // ---- AC-2: box and fill ----

        [Test]
        public void Box_Filled_CoversEveryPointInsideTheDraggedRegion()
        {
            GridData grid = CreateGrid();
            VertexBuildTools tools = NewTools(grid, NewCastle(grid, V(Centre, Centre)));

            List<int> box = tools.Box(VertexBuildTools.AlignedCorners(tools.Position(V(2, 2)), tools.Position(V(5, 4))),
                true);

            Assert.AreEqual(4 * 3, box.Count);
            foreach (int vertex in box)
            {
                Vector2 p = tools.Position(vertex);
                Assert.That(p.x, Is.InRange(2f, 5f));
                Assert.That(p.y, Is.InRange(2f, 4f));
            }
        }

        [Test]
        public void Box_Outline_LeavesTheInteriorOut()
        {
            GridData grid = CreateGrid();
            VertexBuildTools tools = NewTools(grid, NewCastle(grid, V(Centre, Centre)));

            List<int> outline = tools.Box(
                VertexBuildTools.AlignedCorners(tools.Position(V(2, 2)), tools.Position(V(5, 4))), false);

            Assert.AreEqual(12 - 2, outline.Count, "a 4 x 3 box has a 2 x 1 interior");
            CollectionAssert.DoesNotContain(outline, V(3, 3));
            CollectionAssert.DoesNotContain(outline, V(4, 3));
            CollectionAssert.Contains(outline, V(2, 2));
            CollectionAssert.Contains(outline, V(5, 4));
        }

        [Test]
        public void Box_LargerThanTheConfiguredLimit_IsRefused()
        {
            GridData grid = CreateGrid();
            VertexBuildTools tools = NewTools(grid, NewCastle(grid, V(Centre, Centre)), "{\"box_max_cells\":5}");

            List<int> box = tools.Box(VertexBuildTools.AlignedCorners(tools.Position(V(2, 2)), tools.Position(V(5, 4))),
                true);

            Assert.IsNull(box);
        }

        [Test]
        public void Box_WithAnyCornerOrder_GivesTheSamePoints()
        {
            GridData grid = CreateGrid();
            VertexBuildTools tools = NewTools(grid, NewCastle(grid, V(Centre, Centre)));
            Vector2[] counterClockwise =
                { new Vector2(2, 2), new Vector2(5, 2), new Vector2(5, 4), new Vector2(2, 4) };
            Vector2[] clockwise = counterClockwise.Reverse().ToArray();

            CollectionAssert.AreEqual(tools.Box(counterClockwise, true), tools.Box(clockwise, true));
        }

        [Test]
        public void Fill_InsideAWallRing_StopsAtTheWalls()
        {
            GridData grid = CreateGrid();
            VertexCastleState castle = NewCastle(grid, V(Centre, Centre));
            PlaceRing(castle);
            VertexBuildTools tools = NewTools(grid, castle);
            var region = new List<int>();

            bool enclosed = tools.TryFlood(new VertexAddress(V(4, 4), 0), region);

            Assert.IsTrue(enclosed);
            Assert.AreEqual(9, region.Count);
            foreach (int vertex in region)
                Assert.IsFalse(castle.Contains(new VertexAddress(vertex, 0)), "fill must not cross a wall");
        }

        [Test]
        public void Fill_OutsideTheRing_StopsAtTheWallsAndTheBoardBorder()
        {
            GridData grid = CreateGrid();
            VertexCastleState castle = NewCastle(grid, V(Centre, Centre));
            PlaceRing(castle);
            VertexBuildTools tools = NewTools(grid, castle);
            var region = new List<int>();

            bool enclosed = tools.TryFlood(new VertexAddress(V(0, 0), 0), region);

            // 14 x 14 points, less the 16 ring blocks, the 9 interior points and the keep.
            Assert.IsTrue(enclosed);
            Assert.AreEqual(Side * Side - 16 - 9 - 1, region.Count);
            Assert.AreEqual(region.Count, region.Distinct().Count());
            CollectionAssert.DoesNotContain(region, V(4, 4));
            CollectionAssert.DoesNotContain(region, V(2, 2));
        }

        [Test]
        public void Fill_RegionBiggerThanTheLimit_IsRefused()
        {
            GridData grid = CreateGrid();
            VertexCastleState castle = NewCastle(grid, V(Centre, Centre));
            PlaceRing(castle);
            VertexBuildTools tools = NewTools(grid, castle, "{\"fill_max_cells\":50}");
            var region = new List<int>();

            Assert.IsFalse(tools.TryFlood(new VertexAddress(V(0, 0), 0), region));
            Assert.AreEqual(51, region.Count, "the refused region holds the limit plus one");
        }

        [Test]
        public void Fill_StartingOnABlock_FloodsOnlyTheConnectedBlocks()
        {
            GridData grid = CreateGrid();
            VertexCastleState castle = NewCastle(grid, V(Centre, Centre));
            PlaceRing(castle);
            VertexBuildTools tools = NewTools(grid, castle);
            var region = new List<int>();

            Assert.IsTrue(tools.TryFlood(new VertexAddress(V(2, 2), 0), region));

            Assert.AreEqual(16, region.Count);
        }

        // ---- AC-3: mirror ----

        [Test]
        public void Mirror_OnARegularGrid_ReflectsAcrossTheKeep()
        {
            GridData grid = CreateGrid();
            VertexBuildTools tools = NewTools(grid, NewCastle(grid, V(Centre, Centre)));

            Assert.AreEqual(V(12, 3), tools.MirrorVertex(V(2, 3), MirrorAxis.LeftRight));
            Assert.AreEqual(V(2, 11), tools.MirrorVertex(V(2, 3), MirrorAxis.FrontBack));
            Assert.AreEqual(-1, tools.MirrorVertex(V(2, 3), MirrorAxis.Off));
        }

        [Test]
        public void Mirror_PointOnTheAxis_IsSkipped()
        {
            GridData grid = CreateGrid();
            VertexBuildTools tools = NewTools(grid, NewCastle(grid, V(Centre, Centre)));

            Assert.AreEqual(-1, tools.MirrorVertex(V(Centre, 3), MirrorAxis.LeftRight));
        }

        [Test]
        public void Mirror_ReflectionOffTheBoard_IsSkipped()
        {
            GridData grid = CreateGrid();
            VertexBuildTools tools = NewTools(grid, NewCastle(grid, V(1, Centre)));

            Assert.AreEqual(-1, tools.MirrorVertex(V(9, 3), MirrorAxis.LeftRight));
        }

        [Test]
        public void Mirror_SnapFartherThanHalfTheShortestEdge_IsSkipped()
        {
            // Column 12 sits 0.45 to the right, so its edge to column 13 is 0.55 long (half: 0.275). The reflection of
            // (2, 3) lands on x = 12, 0.45 from the nearest corner of its quad.
            GridData grid = CreateGrid(12, 0.45f);
            VertexBuildTools tools = NewTools(grid, NewCastle(grid, V(Centre, Centre)));

            Assert.AreEqual(-1, tools.MirrorVertex(V(2, 3), MirrorAxis.LeftRight));
        }

        [Test]
        public void Mirror_LineAcrossTheAxis_EditsEveryPointOnce()
        {
            GridData grid = CreateGrid();
            VertexCastleState castle = NewCastle(grid, V(Centre, Centre));
            VertexBuildTools tools = NewTools(grid, castle);
            List<int> line = tools.Line(V(2, 3), V(12, 3));

            List<VertexEdit> edits = tools.PlaceEdits(line, 0, BlockId, 0, MirrorAxis.LeftRight);

            Assert.AreEqual(line.Count, edits.Count, "the mirrored points are the line's own points");
            Assert.AreEqual(edits.Count, edits.Select(e => e.Vertex).Distinct().Count(), "never two edits on one point");
            Assert.AreEqual(edits.Count, castle.ApplyEdits(edits));
            Assert.AreEqual(line.Count + 1, castle.Blocks.Count(), "the line plus the keep");
        }

        [Test]
        public void Mirror_OneSidedLine_PlacesTheMirrorImageToo()
        {
            GridData grid = CreateGrid();
            VertexCastleState castle = NewCastle(grid, V(Centre, Centre));
            VertexBuildTools tools = NewTools(grid, castle);

            List<VertexEdit> edits = tools.PlaceEdits(tools.Line(V(2, 3), V(5, 3)), 0, BlockId, 0, MirrorAxis.LeftRight);
            castle.ApplyEdits(edits);

            for (int x = 2; x <= 5; x++)
            {
                Assert.IsTrue(castle.Contains(new VertexAddress(V(x, 3), 0)));
                Assert.IsTrue(castle.Contains(new VertexAddress(V(14 - x, 3), 0)));
            }
        }

        // ---- AC-4: eyedropper and copy / paste ----

        [Test]
        public void Eyedropper_ReadsTypeAndColourOfTheBlock()
        {
            GridData grid = CreateGrid();
            VertexCastleState castle = NewCastle(grid, V(Centre, Centre));
            Place(castle, V(3, 3), 2);
            VertexBuildTools tools = NewTools(grid, castle);

            Assert.IsTrue(tools.TryEyedrop(new VertexAddress(V(3, 3), 0), out BlockRecord block));
            Assert.AreEqual(BlockId, block.TypeId);
            Assert.AreEqual(2, block.ColorIndex);
        }

        [Test]
        public void Eyedropper_OnTheKeepOrAnEmptyPoint_ReadsNothing()
        {
            GridData grid = CreateGrid();
            VertexCastleState castle = NewCastle(grid, V(Centre, Centre));
            VertexBuildTools tools = NewTools(grid, castle);

            Assert.IsFalse(tools.TryEyedrop(castle.KeepVertex, out _));
            Assert.IsFalse(tools.TryEyedrop(new VertexAddress(V(3, 3), 0), out _));
        }

        [Test]
        public void CopyPaste_CarriesTypeAndColourToTheTarget()
        {
            GridData grid = CreateGrid();
            VertexCastleState castle = NewCastle(grid, V(Centre, Centre));
            Place(castle, V(2, 2), 1);
            Place(castle, V(3, 2), 2);
            Place(castle, V(4, 2), 3);
            VertexBuildTools tools = NewTools(grid, castle);
            var clipboard = new BuildClipboard();

            int copied = clipboard.CopyVertices(castle, new[] { V(2, 2), V(3, 2), V(4, 2) }, 0, tools, 100);
            // The copy is anchored on the middle block, so pasting on (3, 9) puts that block there.
            castle.ApplyEdits(tools.PasteEdits(clipboard, new VertexAddress(V(3, 9), 0), MirrorAxis.Off));

            Assert.AreEqual(3, copied);
            for (int i = 0; i < 3; i++)
            {
                Assert.IsTrue(castle.TryGetBlock(new VertexAddress(V(2 + i, 9), 0), out BlockRecord block));
                Assert.AreEqual(BlockId, block.TypeId);
                Assert.AreEqual(i + 1, block.ColorIndex);
            }
        }

        [Test]
        public void Copy_LeavesTheKeepOut()
        {
            GridData grid = CreateGrid();
            VertexCastleState castle = NewCastle(grid, V(Centre, Centre));
            Place(castle, V(Centre + 1, Centre));
            VertexBuildTools tools = NewTools(grid, castle);
            var clipboard = new BuildClipboard();

            int copied = clipboard.CopyVertices(castle, new[] { V(Centre, Centre), V(Centre + 1, Centre) }, 0, tools, 100);

            Assert.AreEqual(1, copied);
            Assert.AreEqual(BlockId, clipboard.Entries[0].TypeId);
        }

        [Test]
        public void Paste_PartlyOffTheBoard_RefusesWhatDoesNotLand()
        {
            GridData grid = CreateGrid();
            VertexCastleState castle = NewCastle(grid, V(Centre, Centre));
            for (int x = 2; x <= 6; x++) Place(castle, V(x, 2));
            VertexBuildTools tools = NewTools(grid, castle);
            var clipboard = new BuildClipboard();
            clipboard.CopyVertices(castle, new[] { V(2, 2), V(3, 2), V(4, 2), V(5, 2), V(6, 2) }, 0, tools, 100);

            // Anchor (the middle block) two points from the right border: the right two blocks fall off the board.
            List<VertexEdit> edits = tools.PasteEdits(clipboard, new VertexAddress(V(Size - 1, 9), 0), MirrorAxis.Off);

            Assert.AreEqual(4, edits.Count, "the entry two points beyond the border has no point to land on");
        }

        // ---- AC-5: one undo step per tool use ----

        [Test]
        public void Undo_Line_RevertsTheWholeLineAtOnce()
        {
            GridData grid = CreateGrid();
            VertexCastleState castle = NewCastle(grid, V(Centre, Centre));
            VertexBuildTools tools = NewTools(grid, castle);

            AssertOneUndoStep(castle, tools.PlaceEdits(tools.Line(V(2, 2), V(9, 5)), 0, BlockId, 0, MirrorAxis.Off));
        }

        [Test]
        public void Undo_Box_RevertsTheWholeBoxAtOnce()
        {
            GridData grid = CreateGrid();
            VertexCastleState castle = NewCastle(grid, V(Centre, Centre));
            VertexBuildTools tools = NewTools(grid, castle);
            List<int> box = tools.Box(
                VertexBuildTools.AlignedCorners(tools.Position(V(2, 2)), tools.Position(V(5, 4))), true);

            AssertOneUndoStep(castle, tools.PlaceEdits(box, 0, BlockId, 0, MirrorAxis.Off));
        }

        [Test]
        public void Undo_Fill_RevertsTheWholeFillAtOnce()
        {
            GridData grid = CreateGrid();
            VertexCastleState castle = NewCastle(grid, V(Centre, Centre));
            PlaceRing(castle);
            VertexBuildTools tools = NewTools(grid, castle);
            var region = new List<int>();
            tools.TryFlood(new VertexAddress(V(4, 4), 0), region);

            AssertOneUndoStep(castle, tools.PlaceEdits(region, 0, BlockId, 0, MirrorAxis.Off));
        }

        [Test]
        public void Undo_MirroredBox_RevertsBothSidesAtOnce()
        {
            GridData grid = CreateGrid();
            VertexCastleState castle = NewCastle(grid, V(Centre, Centre));
            VertexBuildTools tools = NewTools(grid, castle);
            List<int> box = tools.Box(
                VertexBuildTools.AlignedCorners(tools.Position(V(2, 2)), tools.Position(V(4, 3))), true);

            AssertOneUndoStep(castle, tools.PlaceEdits(box, 0, BlockId, 0, MirrorAxis.LeftRight));
        }

        [Test]
        public void Undo_Paste_RevertsTheWholePasteAtOnce()
        {
            GridData grid = CreateGrid();
            VertexCastleState castle = NewCastle(grid, V(Centre, Centre));
            VertexBuildTools tools = NewTools(grid, castle);
            var clipboard = new BuildClipboard();
            clipboard.Load(new[]
            {
                new BuildClipboard.Entry(new Vector2(-1f, 0f), 0, BlockId, 1),
                new BuildClipboard.Entry(new Vector2(0f, 0f), 0, BlockId, 2),
                new BuildClipboard.Entry(new Vector2(1f, 0f), 0, BlockId, 3)
            }, 100);

            AssertOneUndoStep(castle, tools.PasteEdits(clipboard, new VertexAddress(V(3, 9), 0), MirrorAxis.Off));
        }

        [Test]
        public void Undo_EraseLine_RestoresEveryRemovedBlockAtOnce()
        {
            GridData grid = CreateGrid();
            VertexCastleState castle = NewCastle(grid, V(Centre, Centre));
            VertexBuildTools tools = NewTools(grid, castle);
            List<int> line = tools.Line(V(2, 2), V(9, 2));
            castle.ApplyEdits(tools.PlaceEdits(line, 0, BlockId, 0, MirrorAxis.Off));
            int built = castle.Blocks.Count();

            int removed = castle.ApplyEdits(tools.RemoveEdits(line, 0, MirrorAxis.Off));
            Assert.AreEqual(line.Count, removed);
            Assert.AreEqual(1, castle.Blocks.Count(), "only the keep remains");

            Assert.IsTrue(castle.Undo());
            Assert.AreEqual(built, castle.Blocks.Count());
        }
    }
}
