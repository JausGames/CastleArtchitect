using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using CastleArchitect.Building;
using CastleArchitect.DualGrid;
using CastleArchitect.Grid;
using NUnit.Framework;
using UnityEngine;

namespace CastleArchitect.Tests.Building
{
    /// <summary>
    /// Story 022: house roofs read from their meshes, on a regular and on a warped grid. Houses are painted as a filled mass: a
    /// House is a point whose neighbours are all built, so every footprint is ringed with Walls.
    /// </summary>
    public class HouseRoofTests
    {
        private const int Side = 15;
        private const int KeepVertex = 0;
        private const float LevelHeight = 0.36f;
        private const string KeepId = "keep", BlockId = "wall";
        private const int ChimneyTriangles = 10;

        private GameObject _parent;
        private Material _template;
        private readonly List<IDisposable> _open = new List<IDisposable>();

        [SetUp]
        public void SetUp()
        {
            _parent = new GameObject("House roof tests");
            _template = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        }

        [TearDown]
        public void TearDown()
        {
            foreach (IDisposable item in _open) item.Dispose();
            _open.Clear();
            UnityEngine.Object.DestroyImmediate(_parent);
            UnityEngine.Object.DestroyImmediate(_template);
        }

        private static int V(int x, int y) => y * Side + x;

        // The castle with a roof view that follows it the way DualCastleView drives it.
        private sealed class Board : IDisposable
        {
            public readonly GridData Grid;
            public readonly VertexCastleState Castle;
            public readonly DualHouseRoofView Roofs;
            public readonly Transform Root;
            public readonly DualHouseRoofTuning Tuning = new DualHouseRoofTuning();
            private readonly HashSet<int> _dirty = new HashSet<int>();

            public Board(Transform parent, Material template, bool warped, VertexCastleState castle = null, GridData grid = null,
                Func<int, int> terrainOfColumn = null)
            {
                Grid = grid ?? CreateGrid(warped, terrainOfColumn);
                Castle = castle ?? new VertexCastleState(Grid, new QuadTopology(Grid), new BuildSettings(), KeepId, KeepVertex);
                Root = new GameObject("Board").transform;
                Root.SetParent(parent, false);
                Roofs = new DualHouseRoofView(Grid, Castle, Root, template, Tuning, LevelHeight);
                Castle.ShapesAffected += OnShapes;
                Castle.CellsChanged += OnCells;
                Roofs.Rebuild(int.MaxValue, _dirty);
            }

            private void OnShapes(IReadOnlyList<int> points) => _dirty.UnionWith(points);

            private void OnCells(IReadOnlyList<DualCellAddress> cells)
            {
                foreach (DualCellAddress cell in cells) _dirty.UnionWith(Grid.Quads[cell.QuadIndex]);
                Roofs.UpdateRuins(_dirty);
                Roofs.Rebuild(int.MaxValue, _dirty);
                _dirty.Clear();
            }

            public void Dispose()
            {
                Castle.ShapesAffected -= OnShapes;
                Castle.CellsChanged -= OnCells;
                Roofs.Dispose();
            }

            public void Fill(params (int X, int Y)[] houses)
            {
                var points = new HashSet<int>();
                foreach ((int x, int y) in houses)
                {
                    points.Add(V(x, y));
                    points.UnionWith(Castle.Topology.GetVertexNeighbors(V(x, y)));
                }
                Castle.ApplyEdits(points.Select(point => VertexEdit.Place(new VertexAddress(point, 0), BlockId, 0)));
            }

            // The same footprint one storey up, on a filled ground storey. On the ground the Walls around an L also close in the
            // point at its inner corner, which makes it a House: only an upper storey has exactly the arms that were built.
            public void FillUpper(params (int X, int Y)[] houses)
            {
                Fill(houses);
                Castle.ApplyEdits(houses.Select(p => VertexEdit.Place(new VertexAddress(V(p.X, p.Y), 1), BlockId, 0)));
            }

            // Triangles whose material key is in [from, to], as corner triples.
            public List<Vector3[]> Triangles(int from, int to)
            {
                var result = new List<Vector3[]>();
                foreach (MeshFilter filter in Root.GetComponentsInChildren<MeshFilter>())
                {
                    Material[] materials = filter.GetComponent<MeshRenderer>().sharedMaterials;
                    Vector3[] vertices = filter.sharedMesh.vertices;
                    for (int i = 0; i < materials.Length; i++)
                    {
                        int key = int.Parse(materials[i].name.Substring(materials[i].name.LastIndexOf(' ') + 1));
                        if (key < from || key > to) continue;
                        int[] triangles = filter.sharedMesh.GetTriangles(i);
                        for (int t = 0; t < triangles.Length; t += 3)
                            result.Add(new[] { vertices[triangles[t]], vertices[triangles[t + 1]], vertices[triangles[t + 2]] });
                    }
                }
                return result;
            }

            public int RoofCount => Root.GetComponentsInChildren<MeshFilter>().Length;

            // Everything drawn, independent of the order it was built in.
            public string Signature() => string.Join("\n", Enumerable.Range(0, 15).SelectMany(key => Triangles(key, key)
                .Select(t => key + ":" + string.Join("|", t.Select(Key).OrderBy(k => k))))
                .OrderBy(line => line, StringComparer.Ordinal));
        }

        private static string Key(Vector3 p) =>
            Mathf.RoundToInt(p.x * 2000f) + "," + Mathf.RoundToInt(p.y * 2000f) + "," + Mathf.RoundToInt(p.z * 2000f);

        private static GridData CreateGrid(bool warped, Func<int, int> terrainOfColumn)
        {
            float warp = warped ? 0.2f : 0f;
            var vertices = new Vector2[Side * Side];
            for (int y = 0; y < Side; y++)
                for (int x = 0; x < Side; x++)
                    vertices[V(x, y)] = new Vector2(x + warp * Mathf.Sin(x * 1.7f + y * 2.3f), y + warp * Mathf.Sin(x * 2.9f - y * 1.3f));
            var quads = new int[(Side - 1) * (Side - 1)][];
            var levels = new int[quads.Length];
            for (int y = 0; y < Side - 1; y++)
                for (int x = 0; x < Side - 1; x++)
                {
                    quads[y * (Side - 1) + x] = new[] { V(x, y), V(x + 1, y), V(x + 1, y + 1), V(x, y + 1) };
                    levels[y * (Side - 1) + x] = terrainOfColumn == null ? 0 : terrainOfColumn(x);
                }
            ConstructorInfo ctor = typeof(GridData).GetConstructor(BindingFlags.Instance | BindingFlags.NonPublic, null,
                new[] { typeof(Vector2[]), typeof(int[][]), typeof(int[]), typeof(bool[]), typeof(float) }, null);
            return (GridData)ctor.Invoke(new object[] { vertices, quads, levels, null, LevelHeight });
        }

        private Board NewBoard(bool warped)
        {
            var board = new Board(_parent.transform, _template, warped);
            _open.Add(board);
            return board;
        }

        private static readonly Dictionary<string, (int, int)[]> Shapes = new Dictionary<string, (int, int)[]>
        {
            { "single", new[] { (6, 6) } },
            { "gable", Rectangle(4, 6, 4, 1) },
            { "l", Rectangle(5, 5, 3, 1).Concat(Rectangle(5, 6, 1, 2)).ToArray() },
            { "t", Rectangle(4, 5, 5, 1).Concat(Rectangle(6, 6, 1, 2)).ToArray() },
            { "hip", Rectangle(5, 5, 2, 2) },
            { "wide-hip", Rectangle(4, 4, 4, 3) },
            { "wide-l", Rectangle(4, 4, 5, 2).Concat(Rectangle(4, 6, 2, 3)).ToArray() },
            { "wide-t", Rectangle(3, 4, 6, 2).Concat(Rectangle(5, 6, 2, 3)).ToArray() },
        };

        private static (int, int)[] Rectangle(int x, int y, int width, int height) =>
            Enumerable.Range(0, width * height).Select(i => (x + i % width, y + i / width)).ToArray();

        [Test]
        public void Surface_HasNoHolesOrFlippedFaces([ValueSource(nameof(ShapeNames))] string shape,
            [Values(false, true)] bool warped)
        {
            Board board = NewBoard(warped);
            board.FillUpper(Shapes[shape]);

            Assert.GreaterOrEqual(board.RoofCount, 1);
            AssertClosed(board);
            foreach (Vector3[] t in board.Triangles(0, 3))
                Assert.Greater(Vector3.Cross(t[1] - t[0], t[2] - t[0]).y, 0f, "a roof face looks down");
        }

        // One storey all over, on ground that steps up one level between columns 5 and 6: two roofs, one level apart.
        [Test]
        public void TerrainStep_SplitsTheRoofWithoutHoles([Values(false, true)] bool warped)
        {
            var board = new Board(_parent.transform, _template, warped, null, null, column => column < 6 ? 0 : 1);
            _open.Add(board);
            board.Fill(Rectangle(4, 4, 5, 3));

            Assert.AreEqual(2, board.RoofCount);
            AssertClosed(board);
            List<Vector3[]> roof = board.Triangles(0, 3);
            Assert.AreEqual(LevelHeight, roof.Min(t => t.Min(p => p.y)), 0.001f, "the lower roof starts on the lower storey");
            foreach (Vector3[] t in roof)
                Assert.Greater(Vector3.Cross(t[1] - t[0], t[2] - t[0]).y, 0f, "a roof face looks down");
        }

        private static IEnumerable<string> ShapeNames => Shapes.Keys;

        // Roof, gable plaster and exposed core together: an edge used once is only right where the roof meets the block top.
        // The loose pieces over a breach hang free by design and are left out by their timber underside.
        private static void AssertClosed(Board board)
        {
            var loose = new HashSet<string>(board.Triangles(13, 13).Select(Flat));
            var edges = new Dictionary<string, (int Uses, float Height)>();
            foreach (Vector3[] t in board.Triangles(0, 7).Concat(board.Triangles(14, 14)).Where(t => !loose.Contains(Flat(t))))
                for (int i = 0; i < 3; i++)
                {
                    Vector3 a = t[i], b = t[(i + 1) % 3];
                    if (Key(a) == Key(b)) continue;
                    string key = string.CompareOrdinal(Key(a), Key(b)) < 0 ? Key(a) + "/" + Key(b) : Key(b) + "/" + Key(a);
                    edges.TryGetValue(key, out var found);
                    edges[key] = (found.Uses + 1, Mathf.Max(a.y, b.y));
                }
            foreach (var edge in edges)
                if (edge.Value.Uses == 1)
                    Assert.AreEqual(Mathf.Round(edge.Value.Height / LevelHeight) * LevelHeight, edge.Value.Height, 0.001f,
                        "open edge above the eaves: " + edge.Key);
        }

        private static string Flat(Vector3[] t) => string.Join("|", t.Select(Key).OrderBy(k => k));

        [TestCase("single", 0)]
        [TestCase("gable", 0)]
        [TestCase("l", 1)]
        [TestCase("t", 2)]
        [TestCase("hip", 0)]
        [TestCase("wide-hip", 0)]
        [TestCase("wide-l", 1)]
        [TestCase("wide-t", 2)]
        public void Valleys_RunFromEachInnerCornerToItsElbow(string shape, int expected)
        {
            foreach (bool warped in new[] { false, true })
            {
                Board board = NewBoard(warped);
                board.FillUpper(Shapes[shape]);
                var starts = new HashSet<string>();
                List<Vector3[]> strips = board.Triangles(8, 11);
                var footprint = new HashSet<int>(Shapes[shape].Select(p => V(p.Item1, p.Item2)));
                foreach (int[] quad in board.Grid.Quads)
                {
                    if (quad.Count(footprint.Contains) != 3) continue;
                    Vector2 centre = quad.Aggregate(Vector2.zero, (sum, id) => sum + board.Grid.Vertices[id] * 0.25f);
                    int elbow = quad[(Array.FindIndex(quad, id => !footprint.Contains(id)) + 2) % 4];
                    bool atCorner = strips.Any(t => t.Any(p => Near(p, centre))), atElbow = strips.Any(t => t.Any(p => Near(p, board.Grid.Vertices[elbow])));
                    if (atCorner && atElbow) starts.Add(Key(new Vector3(centre.x, 0f, centre.y))); // a T has two at one elbow
                }
                Assert.AreEqual(expected, starts.Count, shape + (warped ? " warped" : " regular"));
                if (expected == 0) Assert.IsEmpty(strips);
            }
        }

        private static bool Near(Vector3 p, Vector2 flat) => (new Vector2(p.x, p.z) - flat).sqrMagnitude < 1e-6f;

        [TestCase(1, 0)]
        [TestCase(2, 1)]
        [TestCase(4, 1)]
        [TestCase(7, 1)]
        [TestCase(8, 2)]
        public void ChimneyCount_FollowsHousePoints(int points, int expected)
        {
            foreach (bool warped in new[] { false, true })
            {
                Board board = NewBoard(warped);
                board.Fill(Rectangle(3, 6, points, 1));
                Assert.AreEqual(expected * ChimneyTriangles, board.Triangles(12, 12).Count);
            }
        }

        [Test]
        public void Chimneys_ReachBelowTheSurface([ValueSource(nameof(ShapeNames))] string shape)
        {
            Board board = NewBoard(true);
            board.Tuning.Pitch = 2f; // the steepest allowed
            board.FillUpper(Shapes[shape]);
            List<Vector3[]> roof = board.Triangles(0, 3);
            foreach (Vector3 corner in board.Triangles(12, 12).SelectMany(t => t))
            {
                float bottom = board.Triangles(12, 12).SelectMany(t => t).Where(p => Near(p, new Vector2(corner.x, corner.z))).Min(p => p.y);
                Assert.Less(bottom, SurfaceAt(roof, corner), "a chimney corner floats");
            }
        }

        private static float SurfaceAt(List<Vector3[]> roof, Vector3 at)
        {
            foreach (Vector3[] t in roof)
            {
                Vector2 a = new Vector2(t[0].x, t[0].z), b = new Vector2(t[1].x, t[1].z) - a, c = new Vector2(t[2].x, t[2].z) - a;
                Vector2 p = new Vector2(at.x, at.z) - a;
                float area = b.x * c.y - b.y * c.x, u = (p.x * c.y - p.y * c.x) / area, v = (b.x * p.y - b.y * p.x) / area;
                if (u >= -0.001f && v >= -0.001f && u + v <= 1.001f) return t[0].y + u * (t[1].y - t[0].y) + v * (t[2].y - t[0].y);
            }
            Assert.Fail("no roof at " + at);
            return 0f;
        }

        [Test]
        public void LiveUpdates_MatchAFreshBuildAfterEditsUndoRedoAndRestore()
        {
            Board board = NewBoard(true);
            board.Fill(Shapes["wide-t"]);
            VertexCastleSnapshot saved = board.Castle.Capture();
            AssertFresh(board, "filled");
            int step = 0;
            void Check(bool changed) { Assert.IsTrue(changed, "step " + step); AssertFresh(board, "step " + step++); }

            Check(board.Castle.TryRemove(new VertexAddress(V(5, 4), 0)));            // a hole in the bar
            Check(board.Castle.TryPlace(new VertexAddress(V(5, 6), 1), BlockId, 0)); // a second storey
            Check(board.Castle.TryPlace(new VertexAddress(V(6, 6), 1), BlockId, 0));
            Check(board.Castle.TryPlace(new VertexAddress(V(6, 7), 0), BlockId, 2)); // a new colour
            Check(board.Castle.TryRemove(new VertexAddress(V(4, 8), 0)));            // a wall whose house turns into a Wall
            for (int i = 0; i < 5; i++) Check(board.Castle.Undo());
            for (int i = 0; i < 5; i++) Check(board.Castle.Redo());
            Check(board.Castle.Restore(saved));
        }

        // A view bound now sees only the castle, as it would after loading it.
        private void AssertFresh(Board board, string when)
        {
            var fresh = new Board(_parent.transform, _template, true, board.Castle, board.Grid);
            string expected = fresh.Signature();
            fresh.Dispose();
            Assert.AreEqual(expected, board.Signature(), when);
        }

        [Test]
        public void Breach_OpensTheRoofAndRebuildingClosesIt([Values(false, true)] bool warped)
        {
            Board board = NewBoard(warped);
            board.Fill(Shapes["wide-hip"]);
            string whole = board.Signature();
            VertexCastleSnapshot saved = board.Castle.Capture();
            var lost = new VertexAddress(V(5, 5), 0);
            Assert.IsTrue(board.Castle.TryDemolish(lost));

            Assert.AreEqual(1, board.RoofCount, "the roof stays one broken roof");
            Assert.IsNotEmpty(board.Triangles(14, 14), "Kiln Core shows under the torn edge");
            Vector2 gap = board.Grid.Vertices[lost.VertexIndex];
            Assert.IsFalse(board.Triangles(0, 3).Any(t => t.Any(p => Near(p, gap))), "roof over the lost block");
            AssertClosed(board);
            var beside = new VertexAddress(V(4, 5), 0);
            Assert.AreEqual(CellShape.Wall, board.Castle.Classify(beside), "classification is not changed by the roof");
            Assert.IsTrue(board.Roofs.IsUnderRuin(beside.VertexIndex, 0));
            Assert.IsTrue(board.Roofs.TryGetRise(beside, out float rise) && rise > 0f);

            Assert.IsTrue(board.Castle.TryPlace(lost, BlockId, 0));
            Assert.AreEqual(whole, board.Signature(), "rebuilt by hand");
            board.Castle.TryDemolish(lost);
            Assert.IsTrue(board.Castle.Restore(saved));
            Assert.AreEqual(whole, board.Signature(), "restored");
        }

        // What a wave does: the walkers break the outer Wall first, which makes the Houses behind it Walls before they are hit.
        [Test]
        public void Breach_FromTheWallInwardKeepsTheRoofUntilItIsHit()
        {
            Board board = NewBoard(true);
            board.Fill(Shapes["wide-hip"]);
            string whole = board.Signature();
            VertexCastleSnapshot saved = board.Castle.Capture();

            Assert.IsTrue(board.Castle.TryDemolish(new VertexAddress(V(3, 5), 0)));
            Assert.AreEqual(CellShape.Wall, board.Castle.Classify(new VertexAddress(V(4, 5), 0)));
            Assert.AreEqual(whole, board.Signature(), "the roof stands after the Wall beside it fell");

            Assert.IsTrue(board.Castle.TryDemolish(new VertexAddress(V(4, 5), 0)));
            Assert.AreEqual(1, board.RoofCount);
            Assert.IsNotEmpty(board.Triangles(14, 14), "torn once the block under it fell");
            AssertClosed(board);

            Assert.IsTrue(board.Castle.Restore(saved));
            Assert.AreEqual(whole, board.Signature(), "restored");
        }

        [Test]
        public void Breach_OfTheWallThenRebuiltLeavesAnOrdinaryRoof()
        {
            Board board = NewBoard(true);
            board.Fill(Shapes["wide-hip"]);
            var wall = new VertexAddress(V(3, 5), 0);
            board.Castle.TryDemolish(wall);
            Assert.IsTrue(board.Castle.TryPlace(wall, BlockId, 0));
            Assert.IsFalse(board.Roofs.IsUnderRuin(V(4, 5), 0));
            AssertFresh(board, "wall rebuilt");
        }

        [Test]
        public void Ruin_EndsWhenThePlayerEditsWhatCarriesIt()
        {
            Board board = NewBoard(true);
            board.Fill(Shapes["wide-hip"]);
            board.Castle.TryDemolish(new VertexAddress(V(5, 5), 0));
            Assert.IsTrue(board.Castle.TryRemove(new VertexAddress(V(7, 6), 0)));
            AssertFresh(board, "after the player removed a carrying block");
        }

        [Test]
        public void PlayerRemoval_LeavesNoRuin()
        {
            Board board = NewBoard(true);
            board.Fill(Shapes["wide-hip"]);
            Assert.IsTrue(board.Castle.TryRemove(new VertexAddress(V(5, 5), 0)));
            Assert.IsEmpty(board.Triangles(14, 14));
        }
    }
}
