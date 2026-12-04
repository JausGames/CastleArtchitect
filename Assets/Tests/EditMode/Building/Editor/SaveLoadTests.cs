using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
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
    /// Stories 027 and 035: save/load of dual-grid castles and blueprints (<see cref="CastleSaveFile"/>, format 2). Every
    /// test runs on an in-memory file store or on JSON text, so nothing touches the disk.
    /// </summary>
    public class SaveLoadTests
    {
        // A regular square grid keeps every layout exact. Vertex index = y * Side + x, with Side = Size + 1.
        private const int Size = 13;
        private const int Side = Size + 1;
        private const int VertexCount = Side * Side;
        private const int Centre = Size / 2 + 1;
        private const string KeepId = "keep";
        private const string BlockId = "wall";
        private const int Seed = 173;
        private const int OtherSeed = 174;
        private static readonly DateTime SavedAt = new DateTime(2026, 12, 2, 10, 30, 0, DateTimeKind.Utc);

        // A castle file as the story 027 writer (format 1, cell grid) produced it: the previous major version. The board
        // checksum is filled in per test, so the version is the only reason for a refusal.
        private const string PreviousMajorCastle =
            "{\"format_major\":1,\"format_minor\":0,\"kind\":\"castle\",\"name\":\"Old court\"," +
            "\"saved_utc\":\"2026-12-02T10:30:00.0000000Z\",\"block_count\":2," +
            "\"grid\":{\"has_settings\":true,\"seed\":173,\"radius\":5,\"hex_spacing\":1.0,\"irregularity\":0.12," +
            "\"relaxation_strength\":0.35,\"relaxation_iterations\":5,\"region_x\":0,\"region_y\":0," +
            "\"quad_count\":169,\"checksum\":\"{CHECKSUM}\"}," +
            "\"keep_quad\":84,\"keep_level\":0,\"blocks\":[" +
            "{\"quad\":30,\"level\":0,\"type\":\"wall\",\"colour\":0}," +
            "{\"quad\":31,\"level\":0,\"type\":\"wall\",\"colour\":1}]}";

        // A blueprint as the story 027 writer produced it (format 1).
        private const string PreviousMajorBlueprint =
            "{\"format_major\":1,\"format_minor\":0,\"kind\":\"blueprint\",\"name\":\"Old gate\"," +
            "\"saved_utc\":\"2026-12-02T10:30:00.0000000Z\",\"block_count\":1," +
            "\"entries\":[{\"x\":0.0,\"z\":0.0,\"level\":0,\"type\":\"wall\",\"colour\":0}]}";

        private static int V(int x, int y) => y * Side + x;

        /// <summary>Square grid with canonical counter-clockwise quads starting at the lowest corner.</summary>
        private static GridData CreateSquareGrid()
        {
            var vertices = new Vector2[VertexCount];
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

            ConstructorInfo ctor = typeof(GridData).GetConstructor(
                BindingFlags.Instance | BindingFlags.NonPublic, null,
                new[] { typeof(Vector2[]), typeof(int[][]) }, null);
            return (GridData)ctor.Invoke(new object[] { vertices, quads });
        }

        // A generated irregular board with terrain and rocks (mixed valences, ground levels and rock vertices).
        private static GridSettings GeneratedSettings() => new GridSettings { Seed = Seed, TerrainEnabled = true };

        private static GridIdentity Board(GridData grid, int seed) =>
            GridIdentity.From(grid, new GridSettings { Seed = seed }, Vector2Int.zero);

        private static VertexCastleState NewCastle(GridData grid, int keepVertex) =>
            new VertexCastleState(grid, new QuadTopology(grid), new BuildSettings(), KeepId, keepVertex);

        private static SaveLoadRules RulesFor(VertexCastleState castle, GridData grid, GridIdentity board) =>
            SaveLoadRules.For(castle, grid.Vertices.Count, board, id => id == BlockId);

        private static void Place(VertexCastleState castle, int vertex, int level, int colour = 0) =>
            Assert.IsTrue(castle.TryPlace(new VertexAddress(vertex, level), BlockId, colour),
                $"could not place a block at vertex {vertex} level {level}");

        // ---- The story 031 layouts, on the square grid, the keep at the centre vertex ----

        private static VertexCastleState Fixture(GridData grid, string layout, bool reverseOrder = false)
        {
            VertexCastleState castle = NewCastle(grid, V(Centre, Centre));
            var placements = new List<(int vertex, int level, int colour)>();
            switch (layout)
            {
                case "wall-l":
                    for (int x = 2; x <= 6; x++) placements.Add((V(x, 3), 0, x % 4));
                    for (int y = 8; y <= 10; y++) placements.Add((V(10, y), 0, 1));
                    for (int x = 11; x <= 12; x++) placements.Add((V(x, 10), 0, 2));
                    break;
                case "courtyard":
                    for (int level = 0; level <= 1; level++)
                        for (int y = Centre - 2; y <= Centre + 2; y++)
                            for (int x = Centre - 2; x <= Centre + 2; x++)
                                if (Math.Max(Math.Abs(x - Centre), Math.Abs(y - Centre)) == 2)
                                    placements.Add((V(x, y), level, (x + y + level) % 4));
                    break;
                case "diagonal":
                    placements.Add((V(3, 9), 0, 0));
                    placements.Add((V(4, 10), 0, 3));
                    placements.Add((V(3, 9), 1, 1));
                    placements.Add((V(4, 10), 1, 2));
                    break;
                case "border":
                    placements.Add((V(0, 5), 0, 0));
                    placements.Add((V(0, 5), 1, 1));
                    placements.Add((V(0, 4), 0, 2));
                    placements.Add((V(0, 6), 0, 3));
                    break;
                case "stepped":
                    for (int level = 0; level < 3; level++) placements.Add((V(9, 3), level, 1));
                    for (int level = 0; level < 2; level++) placements.Add((V(10, 3), level, 2));
                    placements.Add((V(11, 3), 0, 3));
                    break;
                case "floating":
                    for (int level = 0; level < 3; level++) placements.Add((V(2, 11), level, level));
                    break;
                default:
                    throw new ArgumentException("Unknown layout " + layout, nameof(layout));
            }
            // Reverse the vertex order but keep levels rising, so every block still has its support when placed.
            IEnumerable<(int vertex, int level, int colour)> order = reverseOrder
                ? placements.OrderBy(p => p.level).ThenByDescending(p => p.vertex)
                : placements;
            foreach ((int vertex, int level, int colour) in order) Place(castle, vertex, level, colour);
            if (layout == "floating")
                Assert.IsTrue(castle.TryRemove(new VertexAddress(V(2, 11), 1)), "the middle of the stack should go");
            return castle;
        }

        /// <summary>Blocks on every fifth non-rock vertex of a generated board, one to three levels high.</summary>
        private static VertexCastleState GeneratedCastle(GridData grid)
        {
            int keep = FirstBuildableVertex(grid, grid.Vertices.Count / 2);
            VertexCastleState castle = NewCastle(grid, keep);
            for (int v = 0; v < grid.Vertices.Count; v += 5)
            {
                if (v == keep || castle.IsRock(v)) continue;
                for (int level = 0; level <= v % 3; level++) Place(castle, v, level, (v / 5 + level) % 4);
            }
            return castle;
        }

        private static int FirstBuildableVertex(GridData grid, int from)
        {
            VertexCastleState probe = NewCastle(grid, 0);
            for (int v = from; v < grid.Vertices.Count; v++)
                if (!probe.IsRock(v)) return v;
            throw new InvalidOperationException("The generated board has no buildable vertex.");
        }

        // ---- Comparison ----

        private static void AssertSameCastle(VertexCastleState expected, VertexCastleState actual, int vertexCount,
            string label)
        {
            Dictionary<VertexAddress, BlockRecord> want = expected.Blocks.ToDictionary(pair => pair.Key, pair => pair.Value);
            Dictionary<VertexAddress, BlockRecord> got = actual.Blocks.ToDictionary(pair => pair.Key, pair => pair.Value);
            Assert.AreEqual(want.Count, got.Count, label + ": block count");
            foreach (KeyValuePair<VertexAddress, BlockRecord> block in want)
            {
                Assert.IsTrue(got.TryGetValue(block.Key, out BlockRecord record), $"{label}: missing block at {block.Key}");
                Assert.AreEqual(block.Value.TypeId, record.TypeId, label + ": block type");
                Assert.AreEqual(block.Value.ColorIndex, record.ColorIndex, label + ": block colour");
            }
            Assert.AreEqual(expected.KeepVertex, actual.KeepVertex, label + ": keep vertex");

            // Shapes are not saved: they must come back identical from the blocks alone.
            for (int vertex = 0; vertex < vertexCount; vertex++)
                for (int level = 0; level < expected.LevelCap; level++)
                {
                    var address = new VertexAddress(vertex, level);
                    Assert.AreEqual(expected.Classify(address), actual.Classify(address), $"{label}: shape at {address}");
                }
        }

        // Save through the in-memory store, then load onto a fresh castle (its keep elsewhere) and restore.
        private static VertexCastleState RoundTrip(VertexCastleState original, GridData grid, GridIdentity board,
            int freshKeep, string name)
        {
            var store = new MemoryStore();
            string fileName = CastleSaveFile.SaveCastle(store, original, board, name, SavedAt, new byte[] { 1, 2, 3 });
            VertexCastleState loaded = NewCastle(grid, freshKeep);
            CastleLoadResult result = CastleSaveFile.LoadCastle(store, fileName, RulesFor(loaded, grid, board));
            Assert.IsTrue(result.Success, "load refused: " + result.Message);
            Assert.AreEqual(string.Empty, result.Message, "a clean file loads with no notes");
            Assert.AreEqual(0, result.SkippedBlocks);
            Assert.AreEqual(original.KeepVertex, result.KeepVertex);
            Assert.IsTrue(loaded.Restore(result.Snapshot), "restoring should change the fresh castle");
            return loaded;
        }

        // ---- AC-1: round trips ----

        [TestCase("wall-l")]
        [TestCase("courtyard")]
        [TestCase("diagonal")]
        [TestCase("border")]
        [TestCase("stepped")]
        [TestCase("floating")]
        public void RoundTrip_Story031Layout_KeepsBlocksKeepTypesAndColours(string layout)
        {
            // Arrange
            GridData grid = CreateSquareGrid();
            VertexCastleState original = Fixture(grid, layout);

            // Act
            VertexCastleState loaded = RoundTrip(original, grid, Board(grid, Seed), V(0, 0), layout);

            // Assert
            AssertSameCastle(original, loaded, VertexCount, layout);
        }

        [Test]
        public void RoundTrip_GeneratedBoard_KeepsBlocksKeepTypesAndColours()
        {
            // Arrange
            GridSettings settings = GeneratedSettings();
            GridData grid = GridGenerator.Generate(settings, Vector2Int.zero);
            VertexCastleState original = GeneratedCastle(grid);
            GridIdentity board = GridIdentity.From(grid, settings, Vector2Int.zero);

            // Act
            VertexCastleState loaded = RoundTrip(original, grid, board, FirstBuildableVertex(grid, 0), "Generated");

            // Assert
            AssertSameCastle(original, loaded, grid.Vertices.Count, "generated board");
        }

        [Test]
        public void Load_IsOneUndoStep()
        {
            // Arrange
            GridData grid = CreateSquareGrid();
            VertexCastleState original = Fixture(grid, "courtyard");
            var store = new MemoryStore();
            string fileName = CastleSaveFile.SaveCastle(store, original, Board(grid, Seed), "Court", SavedAt, null);
            VertexCastleState target = NewCastle(grid, V(0, 0));
            Place(target, V(3, 3), 0);
            VertexCastleSnapshot before = target.Capture();
            CastleLoadResult result = CastleSaveFile.LoadCastle(store, fileName, RulesFor(target, grid, Board(grid, Seed)));

            // Act
            target.Restore(result.Snapshot);
            bool undone = target.Undo();

            // Assert
            Assert.IsTrue(undone);
            Assert.AreEqual(before.Count, target.Blocks.Count(), "one undo returns to the castle before the load");
            foreach (KeyValuePair<VertexAddress, BlockRecord> block in before.Blocks)
                Assert.IsTrue(target.TryGetBlock(block.Key, out _), "block lost by undoing the load");
            Assert.AreEqual(new VertexAddress(V(0, 0), 0), target.KeepVertex);
        }

        // ---- AC-2: same castle, same bytes ----

        [Test]
        public void Save_SameCastleBuiltInAnotherOrder_WritesTheSameBytes()
        {
            // Arrange
            GridData grid = CreateSquareGrid();
            VertexCastleState forward = Fixture(grid, "courtyard");
            VertexCastleState backward = Fixture(grid, "courtyard", true);
            var first = new MemoryStore();
            var second = new MemoryStore();

            // Act
            string fileName = CastleSaveFile.SaveCastle(first, forward, Board(grid, Seed), "Court", SavedAt, null);
            CastleSaveFile.SaveCastle(second, backward, Board(grid, Seed), "Court", SavedAt, null);

            // Assert
            string path = CastleSaveFile.CastleFolder + "/" + fileName;
            CollectionAssert.AreEqual(first.ReadBytes(path), second.ReadBytes(path));
        }

        [Test]
        public void Save_WritesVersionBoardKeepVertexAndBlocksSortedByVertexThenLevel()
        {
            // Arrange
            GridData grid = CreateSquareGrid();
            VertexCastleState castle = Fixture(grid, "stepped", true);

            // Act
            string json = CastleSaveFile.WriteCastleJson(castle, Board(grid, Seed), "Stepped", SavedAt);

            // Assert
            StringAssert.IsMatch("\"format_major\":\\s*" +CastleSaveFile.FormatMajor + ",", json);
            StringAssert.Contains("\"seed\"", json);
            StringAssert.Contains("\"keep_vertex\"", json);
            StringAssert.DoesNotContain("\"keep_quad\"", json);
            StringAssert.DoesNotContain("\"quad\"", json);
            StringAssert.Contains(grid.ComputeChecksum().ToString("X16", CultureInfo.InvariantCulture), json);
            StringAssert.DoesNotContain("gate", json.ToLowerInvariant());
            List<(int vertex, int level)> written = Regex.Matches(json, "\"vertex\":\\s*(\\d+),\\s*\"level\":\\s*(\\d+)")
                .Cast<Match>()
                .Select(m => (int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture),
                    int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture)))
                .ToList();
            Assert.AreEqual(castle.Blocks.Count() - 1, written.Count, "every block but the keep");
            CollectionAssert.AreEqual(written.OrderBy(b => b.vertex).ThenBy(b => b.level).ToList(), written);
        }

        [Test]
        public void Save_ListsTheCastleWithItsThumbnail()
        {
            // Arrange
            GridData grid = CreateSquareGrid();
            VertexCastleState castle = Fixture(grid, "courtyard");
            var store = new MemoryStore();

            // Act
            CastleSaveFile.SaveCastle(store, castle, Board(grid, Seed), "Court", SavedAt, new byte[] { 9, 9 });
            IReadOnlyList<SavedFileInfo> listed = CastleSaveFile.ListCastles(store);

            // Assert
            Assert.AreEqual(1, listed.Count);
            Assert.AreEqual("Court", listed[0].Name);
            Assert.AreEqual(SavedAt, listed[0].SavedUtc);
            Assert.AreEqual(castle.Blocks.Count() - 1, listed[0].BlockCount, "the keep is not counted as a block");
            Assert.IsNotNull(listed[0].ThumbnailPath);
            CollectionAssert.AreEqual(new byte[] { 9, 9 }, CastleSaveFile.LoadThumbnail(store, listed[0]));
            Assert.IsTrue(store.Paths.All(path => path.StartsWith(CastleSaveFile.CastleFolder + "/", StringComparison.Ordinal)));
        }

        // ---- AC-3: previous major version ----

        [Test]
        public void Load_PreviousMajorVersion_IsRefusedWithTheDualGridMessage()
        {
            // Arrange
            GridData grid = CreateSquareGrid();
            VertexCastleState target = Fixture(grid, "wall-l");
            VertexCastleSnapshot before = target.Capture();
            var store = new MemoryStore();
            store.WriteText(CastleSaveFile.CastleFolder + "/Old court.json",
                PreviousMajorCastle.Replace("{CHECKSUM}", Checksum(grid)));

            // Act
            CastleLoadResult result = CastleSaveFile.LoadCastle(store, "Old court.json",
                RulesFor(target, grid, Board(grid, Seed)));

            // Assert
            Assert.IsFalse(result.Success);
            Assert.IsNull(result.Snapshot);
            Assert.AreEqual("This castle was saved before the dual-grid update and can't be opened.", result.Message);
            Assert.AreEqual(before.Count, target.Blocks.Count(), "a refused load changes nothing");
            foreach (KeyValuePair<VertexAddress, BlockRecord> block in before.Blocks)
                Assert.IsTrue(target.TryGetBlock(block.Key, out _));
        }

        [Test]
        public void Load_NewerMajorVersion_IsRefused()
        {
            // Arrange
            GridData grid = CreateSquareGrid();
            VertexCastleState target = NewCastle(grid, V(0, 0));
            string json = HandMadeCastle(CastleSaveFile.FormatMajor + 1, 0, Seed, Checksum(grid), Size * Size,
                V(1, 1), 0, Block(V(2, 2), 0, BlockId, 0));

            // Act
            CastleLoadResult result = CastleSaveFile.ReadCastleJson(json, RulesFor(target, grid, Board(grid, Seed)));

            // Assert
            Assert.IsFalse(result.Success);
            StringAssert.Contains("version", result.Message);
        }

        // ---- AC-4: another board ----

        [Test]
        public void Load_DifferentGridSeed_IsRefused()
        {
            // Arrange
            GridData grid = CreateSquareGrid();
            VertexCastleState castle = Fixture(grid, "courtyard");
            string json = CastleSaveFile.WriteCastleJson(castle, Board(grid, OtherSeed), "Court", SavedAt);
            VertexCastleState target = NewCastle(grid, V(0, 0));

            // Act
            CastleLoadResult result = CastleSaveFile.ReadCastleJson(json, RulesFor(target, grid, Board(grid, Seed)));

            // Assert
            Assert.IsFalse(result.Success);
            Assert.IsNull(result.Snapshot);
            StringAssert.Contains("seed", result.Message);
        }

        [Test]
        public void Load_DifferentBoardShape_IsRefused()
        {
            // Arrange
            GridData grid = CreateSquareGrid();
            VertexCastleState target = NewCastle(grid, V(0, 0));
            string json = HandMadeCastle(CastleSaveFile.FormatMajor, 0, Seed, "0000000000000001", Size * Size, V(1, 1),
                0, "");

            // Act
            CastleLoadResult result = CastleSaveFile.ReadCastleJson(json, RulesFor(target, grid, Board(grid, Seed)));

            // Assert
            Assert.IsFalse(result.Success);
            StringAssert.Contains("shape", result.Message);
        }

        // ---- AC-5: newer minor version ----

        [Test]
        public void Load_NewerMinorVersion_LoadsWhatItCan()
        {
            // Arrange: a newer minor version with a field this version does not know.
            GridData grid = CreateSquareGrid();
            VertexCastleState target = NewCastle(grid, V(0, 0));
            string json = HandMadeCastle(CastleSaveFile.FormatMajor, CastleSaveFile.FormatMinor + 1, Seed,
                Checksum(grid), Size * Size, V(1, 1), 0,
                Block(V(2, 2), 0, BlockId, 1) + "," + Block(V(3, 2), 0, BlockId, 2),
                ",\"weather\":\"rain\"");

            // Act
            CastleLoadResult result = CastleSaveFile.ReadCastleJson(json, RulesFor(target, grid, Board(grid, Seed)));

            // Assert
            Assert.IsTrue(result.Success, result.Message);
            Assert.IsTrue(result.NewerVersion);
            Assert.IsNotEmpty(result.Message, "the player is told the file is newer");
            Assert.AreEqual(3, result.Snapshot.Count, "two blocks and the keep");
            Assert.AreEqual(new VertexAddress(V(1, 1), 0), result.KeepVertex);
        }

        // ---- File input validation ----

        [Test]
        public void Load_InvalidBlocks_AreLeftOutAndCounted()
        {
            // Arrange: off the board, above the level cap, unknown type, keep type, bad colour, duplicate, on the keep.
            GridData grid = CreateSquareGrid();
            VertexCastleState target = NewCastle(grid, V(0, 0));
            string blocks = string.Join(",",
                Block(V(2, 2), 0, BlockId, 0),
                Block(VertexCount, 0, BlockId, 0),
                Block(V(3, 3), target.LevelCap, BlockId, 0),
                Block(V(4, 4), 0, "catapult", 0),
                Block(V(5, 5), 0, KeepId, 0),
                Block(V(6, 6), 0, BlockId, 9),
                Block(V(2, 2), 0, BlockId, 1),
                Block(V(1, 1), 0, BlockId, 0),
                Block(-1, 0, BlockId, 0));
            string json = HandMadeCastle(CastleSaveFile.FormatMajor, 0, Seed, Checksum(grid), Size * Size, V(1, 1), 0,
                blocks);

            // Act
            CastleLoadResult result = CastleSaveFile.ReadCastleJson(json, RulesFor(target, grid, Board(grid, Seed)));

            // Assert
            Assert.IsTrue(result.Success, result.Message);
            Assert.AreEqual(8, result.SkippedBlocks);
            Assert.AreEqual(2, result.Snapshot.Count, "the one valid block and the keep");
            Assert.IsTrue(result.Snapshot.TryGet(new VertexAddress(V(2, 2), 0), out BlockRecord kept));
            Assert.AreEqual(0, kept.ColorIndex, "the first entry for a vertex wins");
            StringAssert.Contains("8 blocks", result.Message);
        }

        [Test]
        public void Load_KeepOffTheBoard_IsRefused()
        {
            // Arrange
            GridData grid = CreateSquareGrid();
            VertexCastleState target = NewCastle(grid, V(0, 0));
            string json = HandMadeCastle(CastleSaveFile.FormatMajor, 0, Seed, Checksum(grid), Size * Size,
                VertexCount + 5, 0, "");

            // Act
            CastleLoadResult result = CastleSaveFile.ReadCastleJson(json, RulesFor(target, grid, Board(grid, Seed)));

            // Assert
            Assert.IsFalse(result.Success);
        }

        [Test]
        public void Load_DamagedOrForeignText_IsRefused()
        {
            // Arrange
            GridData grid = CreateSquareGrid();
            VertexCastleState target = NewCastle(grid, V(0, 0));
            SaveLoadRules rules = RulesFor(target, grid, Board(grid, Seed));
            string blueprint = CastleSaveFile.WriteBlueprintJson("Gate",
                new[] { new BuildClipboard.Entry(Vector2.zero, 0, BlockId, 0) }, SavedAt);

            // Act / Assert
            Assert.IsFalse(CastleSaveFile.ReadCastleJson("", rules).Success);
            Assert.IsFalse(CastleSaveFile.ReadCastleJson("{ this is not json", rules).Success);
            Assert.IsFalse(CastleSaveFile.ReadCastleJson("{\"kind\":\"recipe\"}", rules).Success);
            Assert.IsFalse(CastleSaveFile.ReadCastleJson(blueprint, rules).Success);
        }

        [Test]
        public void Load_MoreBlocksThanTheBoardHolds_IsRefused()
        {
            // Arrange
            GridData grid = CreateSquareGrid();
            VertexCastleState target = NewCastle(grid, V(0, 0));
            int capacity = VertexCount * target.LevelCap;
            var blocks = new StringBuilder();
            for (int i = 0; i <= capacity; i++)
            {
                if (i > 0) blocks.Append(',');
                blocks.Append(Block(i % VertexCount, 0, BlockId, 0));
            }
            string json = HandMadeCastle(CastleSaveFile.FormatMajor, 0, Seed, Checksum(grid), Size * Size, V(1, 1), 0,
                blocks.ToString());

            // Act
            CastleLoadResult result = CastleSaveFile.ReadCastleJson(json, RulesFor(target, grid, Board(grid, Seed)));

            // Assert
            Assert.IsFalse(result.Success);
        }

        [Test]
        public void Load_PathOutsideTheCastleFolder_IsRefused()
        {
            // Arrange
            GridData grid = CreateSquareGrid();
            VertexCastleState target = NewCastle(grid, V(0, 0));
            var store = new MemoryStore();
            SaveLoadRules rules = RulesFor(target, grid, Board(grid, Seed));

            // Act / Assert
            Assert.IsFalse(CastleSaveFile.LoadCastle(store, "../secrets.json", rules).Success);
            Assert.IsFalse(CastleSaveFile.LoadCastle(store, "C:\\Windows\\win.json", rules).Success);
            Assert.IsFalse(CastleSaveFile.LoadCastle(store, "missing.json", rules).Success);
            Assert.AreEqual(0, store.Reads, "nothing outside the castle folder is read");
        }

        [Test]
        public void SanitizeName_KeepsOnlySafeCharactersAndLength()
        {
            Assert.AreEqual("My castle", CastleSaveFile.SanitizeName("  My   castle  "));
            Assert.AreEqual("etcpasswd", CastleSaveFile.SanitizeName("../etc/passwd"));
            Assert.AreEqual("Castle", CastleSaveFile.SanitizeName("///"));
            Assert.AreEqual("CON_", CastleSaveFile.SanitizeName("CON"));
            Assert.AreEqual(CastleSaveFile.MaxNameLength, CastleSaveFile.SanitizeName(new string('a', 200)).Length);
        }

        // ---- Blueprints (clipboard form until story 038) ----

        [Test]
        public void Blueprint_RoundTrip_KeepsEveryEntry()
        {
            // Arrange
            GridData grid = CreateSquareGrid();
            VertexCastleState castle = NewCastle(grid, V(0, 0));
            var entries = new List<BuildClipboard.Entry>
            {
                new BuildClipboard.Entry(new Vector2(-1.5f, 0f), 0, BlockId, 0),
                new BuildClipboard.Entry(new Vector2(-0.5f, 0f), 0, BlockId, 1),
                new BuildClipboard.Entry(new Vector2(0.5f, 0f), 1, BlockId, 2),
                new BuildClipboard.Entry(new Vector2(1.5f, 0.25f), 2, BlockId, 3)
            };
            var store = new MemoryStore();

            // Act
            string fileName = CastleSaveFile.SaveBlueprint(store, "Gate side", entries, SavedAt);
            BlueprintLoadResult result = CastleSaveFile.LoadBlueprint(store, fileName, RulesFor(castle, grid, null),
                BuildToolSettings.DefaultClipboardMaxCells);

            // Assert
            Assert.IsTrue(result.Success, result.Message);
            Assert.AreEqual("Gate side", result.Name);
            Assert.AreEqual(entries.Count, result.Entries.Count);
            for (int i = 0; i < entries.Count; i++)
            {
                Assert.AreEqual(entries[i].Offset.x, result.Entries[i].Offset.x, 1e-5f);
                Assert.AreEqual(entries[i].Offset.y, result.Entries[i].Offset.y, 1e-5f);
                Assert.AreEqual(entries[i].LevelOffset, result.Entries[i].LevelOffset);
                Assert.AreEqual(entries[i].TypeId, result.Entries[i].TypeId);
                Assert.AreEqual(entries[i].ColorIndex, result.Entries[i].ColorIndex);
            }
            IReadOnlyList<SavedFileInfo> listed = CastleSaveFile.ListBlueprints(store);
            Assert.AreEqual(1, listed.Count);
            Assert.AreEqual(4, listed[0].BlockCount);
        }

        [Test]
        public void Blueprint_PreviousMajorVersion_IsRefused()
        {
            // Arrange
            GridData grid = CreateSquareGrid();
            VertexCastleState castle = NewCastle(grid, V(0, 0));

            // Act
            BlueprintLoadResult result = CastleSaveFile.ReadBlueprintJson(PreviousMajorBlueprint,
                RulesFor(castle, grid, null), 400);

            // Assert
            Assert.IsFalse(result.Success);
            Assert.AreEqual(CastleSaveFile.OlderBlueprintMessage, result.Message);
        }

        [Test]
        public void Blueprint_LargerThanOnePaste_IsRefused()
        {
            // Arrange
            GridData grid = CreateSquareGrid();
            VertexCastleState castle = NewCastle(grid, V(0, 0));
            var entries = new List<BuildClipboard.Entry>();
            for (int i = 0; i < 5; i++) entries.Add(new BuildClipboard.Entry(new Vector2(i, 0f), 0, BlockId, 0));
            string json = CastleSaveFile.WriteBlueprintJson("Row", entries, SavedAt);

            // Act
            BlueprintLoadResult result = CastleSaveFile.ReadBlueprintJson(json, RulesFor(castle, grid, null), 4);

            // Assert
            Assert.IsFalse(result.Success);
        }

        [Test]
        public void Blueprint_CastleFile_IsRefused()
        {
            // Arrange
            GridData grid = CreateSquareGrid();
            VertexCastleState castle = Fixture(grid, "courtyard");
            string json = CastleSaveFile.WriteCastleJson(castle, Board(grid, Seed), "Court", SavedAt);

            // Act
            BlueprintLoadResult result = CastleSaveFile.ReadBlueprintJson(json, RulesFor(castle, grid, null), 400);

            // Assert
            Assert.IsFalse(result.Success);
        }

        // ---- Fixtures ----

        private static string Checksum(GridData grid) =>
            grid.ComputeChecksum().ToString("X16", CultureInfo.InvariantCulture);

        private static string Block(int vertex, int level, string type, int colour) =>
            "{\"vertex\":" + vertex + ",\"level\":" + level + ",\"type\":\"" + type + "\",\"colour\":" + colour + "}";

        // A castle file written by hand, to reach versions and contents the writer never produces.
        private static string HandMadeCastle(int major, int minor, int seed, string checksum, int quadCount,
            int keepVertex, int keepLevel, string blocks, string extra = "") =>
            "{\"format_major\":" + major + ",\"format_minor\":" + minor + ",\"kind\":\"castle\",\"name\":\"Hand made\"," +
            "\"saved_utc\":\"2026-12-02T10:30:00.0000000Z\",\"block_count\":0," +
            "\"grid\":{\"has_settings\":true,\"seed\":" + seed + ",\"quad_count\":" + quadCount +
            ",\"checksum\":\"" + checksum + "\"}," +
            "\"keep_vertex\":" + keepVertex + ",\"keep_level\":" + keepLevel + ",\"blocks\":[" + blocks + "]" + extra + "}";

        /// <summary>An in-memory <see cref="ISaveFileStore"/>: no test touches the disk.</summary>
        private sealed class MemoryStore : ISaveFileStore
        {
            private readonly Dictionary<string, byte[]> _files = new Dictionary<string, byte[]>(StringComparer.Ordinal);

            public int Reads { get; private set; }

            public IEnumerable<string> Paths => _files.Keys;

            public IReadOnlyList<string> List(string folder, string extension)
            {
                string prefix = folder + "/";
                return _files.Keys
                    .Where(path => path.StartsWith(prefix, StringComparison.Ordinal) &&
                        path.EndsWith(extension, StringComparison.OrdinalIgnoreCase) &&
                        path.IndexOf('/', prefix.Length) < 0)
                    .Select(path => path.Substring(prefix.Length))
                    .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
                    .ToList();
            }

            public bool Exists(string path) => _files.ContainsKey(path);

            public long Length(string path) => _files.TryGetValue(path, out byte[] bytes) ? bytes.Length : -1;

            public string ReadText(string path) => Encoding.UTF8.GetString(ReadBytes(path));

            public void WriteText(string path, string text) => WriteBytes(path, Encoding.UTF8.GetBytes(text));

            public byte[] ReadBytes(string path)
            {
                Reads++;
                if (!_files.TryGetValue(path, out byte[] bytes)) throw new System.IO.FileNotFoundException(path);
                return (byte[])bytes.Clone();
            }

            public void WriteBytes(string path, byte[] bytes) => _files[path] = (byte[])bytes.Clone();
        }
    }
}
