using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text;
using CastleArchitect.Building;
using CastleArchitect.Grid;
using NUnit.Framework;
using UnityEngine;

// Lives in an Editor folder: the project has no assembly definitions, so this compiles into
// Assembly-CSharp-Editor (which references NUnit) and can see the game code in Assembly-CSharp.
namespace CastleArchitect.Tests.Building
{
    /// <summary>
    /// Story 027: save/load and blueprints (<see cref="CastleSaveFile"/>). Every test runs on an in-memory file store, so
    /// nothing touches the disk.
    /// </summary>
    public class SaveLoadTests
    {
        // A regular square grid keeps every layout exact. Quad index = y * Size + x.
        private const int Size = 13;
        private const int Centre = Size / 2;
        private const int RingMin = Centre - 2;
        private const int RingMax = Centre + 2;
        private const string KeepId = "keep";
        private const string BlockId = "wall";
        private const int Seed = 173;
        private const int OtherSeed = 174;
        private static readonly DateTime SavedAt = new DateTime(2026, 12, 2, 10, 30, 0, DateTimeKind.Utc);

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

        private static GridIdentity Board(GridData grid, int seed) =>
            GridIdentity.From(grid, new GridSettings { Seed = seed }, Vector2Int.zero);

        private static SaveLoadRules RulesFor(CastleState castle, GridIdentity board) =>
            SaveLoadRules.For(castle, board, id => id == BlockId);

        private static void Place(CastleState castle, int x, int y, int level, int colour = 0) =>
            Assert.IsTrue(castle.TryPlace(new CellAddress(Quad(x, y), level), BlockId, colour),
                $"could not place a block at ({x},{y}) level {level}");

        // ---- The three castles ----

        /// <summary>A ring wall with a one-cell gap (an implied gate), a corner tower and a few colours.</summary>
        private static CastleState WalledCourt(GridData grid)
        {
            var castle = new CastleState(grid, KeepId, Quad(Centre, Centre));
            for (int y = RingMin; y <= RingMax; y++)
                for (int x = RingMin; x <= RingMax; x++)
                {
                    bool onRing = x == RingMin || x == RingMax || y == RingMin || y == RingMax;
                    if (onRing && !(x == Centre && y == RingMin)) Place(castle, x, y, 0, (x + y) % 4);
                }
            for (int level = 1; level <= 3; level++) Place(castle, RingMax, RingMax, level, 2);
            Assert.IsTrue(castle.IsGate(new CellAddress(Quad(Centre, RingMin), 0)), "the ring gap should be a gate");
            return castle;
        }

        /// <summary>A two-level tower with a long arm in the air on level 1: the reach rule adds columns under it.</summary>
        private static CastleState LongOverhang(GridData grid)
        {
            var castle = new CastleState(grid, KeepId, Quad(1, 1));
            Place(castle, 2, 8, 0);
            for (int x = 2; x <= 9; x++) Place(castle, x, 8, 1, x % 4);
            Assert.IsNotEmpty(castle.Columns, "the long arm should need columns");
            return castle;
        }

        /// <summary>
        /// The 3-tier aqueduct (story 013): two towers up to the top level and decks on levels 1, 3 and 5 between them.
        /// Each deck's piers stand on the deck below, or on the ground for the lowest one.
        /// </summary>
        private static CastleState Aqueduct(GridData grid)
        {
            var castle = new CastleState(grid, KeepId, Quad(Centre, 1));
            int top = castle.MaximumHeightSteps - 1;
            const int left = 1, right = 11, row = 9;
            for (int level = 0; level <= top; level++)
            {
                Place(castle, left, row, level, 1);
                Place(castle, right, row, level, 1);
            }
            for (int deck = 1; deck <= top; deck += 2)
                for (int x = left + 1; x < right; x++) Place(castle, x, row, deck, deck % 4);
            Assert.IsNotEmpty(castle.Columns, "the aqueduct decks should need piers");
            Assert.IsTrue(castle.Columns.Any(column => column.HeightStep > 0), "upper piers should stand on a deck");
            return castle;
        }

        // ---- Comparison ----

        private static void AssertSameCastle(CastleState expected, CastleState actual, string label)
        {
            Dictionary<CellAddress, BlockRecord> want = expected.Blocks.ToDictionary(pair => pair.Key, pair => pair.Value);
            Dictionary<CellAddress, BlockRecord> got = actual.Blocks.ToDictionary(pair => pair.Key, pair => pair.Value);
            Assert.AreEqual(want.Count, got.Count, label + ": block count");
            foreach (KeyValuePair<CellAddress, BlockRecord> block in want)
            {
                Assert.IsTrue(got.TryGetValue(block.Key, out BlockRecord record),
                    $"{label}: missing block at {block.Key.QuadIndex}:{block.Key.HeightStep}");
                Assert.AreEqual(block.Value.TypeId, record.TypeId, label + ": block type");
                Assert.AreEqual(block.Value.ColorIndex, record.ColorIndex, label + ": block colour");
            }
            Assert.AreEqual(expected.KeepCell, actual.KeepCell, label + ": keep cell");

            // Derived state is not saved: it must come back identical from the blocks alone.
            CollectionAssert.AreEquivalent(expected.Columns.ToList(), actual.Columns.ToList(), label + ": columns");
            for (int quad = 0; quad < Size * Size; quad++)
            {
                var ground = new CellAddress(quad, 0);
                Assert.AreEqual(expected.IsGate(ground), actual.IsGate(ground), $"{label}: gate at quad {quad}");
            }
        }

        // Save through the in-memory store, then load onto a fresh castle (its keep elsewhere) and restore.
        private static CastleState RoundTrip(CastleState original, GridData grid, string name, out MemoryStore store)
        {
            store = new MemoryStore();
            string fileName = CastleSaveFile.SaveCastle(store, original, Board(grid, Seed), name, SavedAt, new byte[] { 1, 2, 3 });
            var loaded = new CastleState(grid, KeepId, Quad(0, 0));
            CastleLoadResult result = CastleSaveFile.LoadCastle(store, fileName, RulesFor(loaded, Board(grid, Seed)));
            Assert.IsTrue(result.Success, "load refused: " + result.Message);
            Assert.AreEqual(string.Empty, result.Message, "a clean file loads with no notes");
            Assert.AreEqual(0, result.SkippedBlocks);
            Assert.IsTrue(loaded.Restore(result.Snapshot), "restoring should change the fresh castle");
            return loaded;
        }

        [Test]
        public void RoundTrip_WalledCourtWithGate_KeepsEveryBlockColumnAndGate()
        {
            // Arrange
            GridData grid = CreateSquareGrid();
            CastleState original = WalledCourt(grid);

            // Act
            CastleState loaded = RoundTrip(original, grid, "Walled court", out _);

            // Assert
            AssertSameCastle(original, loaded, "walled court");
        }

        [Test]
        public void RoundTrip_LongOverhang_RederivesTheSameColumns()
        {
            // Arrange
            GridData grid = CreateSquareGrid();
            CastleState original = LongOverhang(grid);

            // Act
            CastleState loaded = RoundTrip(original, grid, "Long overhang", out _);

            // Assert
            AssertSameCastle(original, loaded, "long overhang");
        }

        [Test]
        public void RoundTrip_ThreeTierAqueduct_RederivesTheSamePiers()
        {
            // Arrange
            GridData grid = CreateSquareGrid();
            CastleState original = Aqueduct(grid);

            // Act
            CastleState loaded = RoundTrip(original, grid, "Aqueduct", out _);

            // Assert
            AssertSameCastle(original, loaded, "aqueduct");
        }

        [Test]
        public void Load_IsOneUndoStep()
        {
            // Arrange
            GridData grid = CreateSquareGrid();
            CastleState original = WalledCourt(grid);
            var store = new MemoryStore();
            string fileName = CastleSaveFile.SaveCastle(store, original, Board(grid, Seed), "Court", SavedAt, null);
            var target = new CastleState(grid, KeepId, Quad(0, 0));
            Place(target, 3, 3, 0);
            CastleSnapshot before = target.Capture();
            CastleLoadResult result = CastleSaveFile.LoadCastle(store, fileName, RulesFor(target, Board(grid, Seed)));

            // Act
            target.Restore(result.Snapshot);
            bool undone = target.Undo();

            // Assert
            Assert.IsTrue(undone);
            Assert.AreEqual(before.Count, target.Blocks.Count(), "one undo returns to the castle before the load");
            foreach (KeyValuePair<CellAddress, BlockRecord> block in before.Blocks)
                Assert.IsTrue(target.TryGetBlock(block.Key, out _), "block lost by undoing the load");
            Assert.AreEqual(new CellAddress(Quad(0, 0), 0), target.KeepCell);
        }

        [Test]
        public void Save_WritesFormatVersionBoardKeepAndBlocksButNoDerivedState()
        {
            // Arrange
            GridData grid = CreateSquareGrid();
            CastleState castle = Aqueduct(grid);

            // Act
            string json = CastleSaveFile.WriteCastleJson(castle, Board(grid, Seed), "Aqueduct", SavedAt);

            // Assert
            StringAssert.Contains("\"format_major\"", json);
            StringAssert.Contains("\"format_minor\"", json);
            StringAssert.Contains("\"seed\"", json);
            StringAssert.Contains("\"keep_quad\"", json);
            StringAssert.Contains(grid.ComputeChecksum().ToString("X16", CultureInfo.InvariantCulture), json);
            StringAssert.DoesNotContain("column", json.ToLowerInvariant());
            StringAssert.DoesNotContain("gate", json.ToLowerInvariant());
        }

        [Test]
        public void Save_ListsTheCastleWithItsThumbnail()
        {
            // Arrange
            GridData grid = CreateSquareGrid();
            CastleState castle = WalledCourt(grid);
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

        // ---- Refusals and partial loads ----

        [Test]
        public void Load_DifferentGridSeed_IsRefused()
        {
            // Arrange
            GridData grid = CreateSquareGrid();
            CastleState castle = WalledCourt(grid);
            string json = CastleSaveFile.WriteCastleJson(castle, Board(grid, OtherSeed), "Court", SavedAt);
            var target = new CastleState(grid, KeepId, Quad(0, 0));

            // Act
            CastleLoadResult result = CastleSaveFile.ReadCastleJson(json, RulesFor(target, Board(grid, Seed)));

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
            var target = new CastleState(grid, KeepId, Quad(0, 0));
            string json = HandMadeCastle(1, 0, Seed, "0000000000000001", Size * Size, Quad(1, 1), 0, "");

            // Act
            CastleLoadResult result = CastleSaveFile.ReadCastleJson(json, RulesFor(target, Board(grid, Seed)));

            // Assert
            Assert.IsFalse(result.Success);
            StringAssert.Contains("shape", result.Message);
        }

        [Test]
        public void Load_UnknownMajorVersion_IsRefused()
        {
            // Arrange
            GridData grid = CreateSquareGrid();
            var target = new CastleState(grid, KeepId, Quad(0, 0));
            string json = HandMadeCastle(CastleSaveFile.FormatMajor + 1, 0, Seed, Checksum(grid), Size * Size,
                Quad(1, 1), 0, Block(Quad(2, 2), 0, BlockId, 0));

            // Act
            CastleLoadResult result = CastleSaveFile.ReadCastleJson(json, RulesFor(target, Board(grid, Seed)));

            // Assert
            Assert.IsFalse(result.Success);
            StringAssert.Contains("version", result.Message);
        }

        [Test]
        public void Load_NewerMinorVersion_LoadsWhatItCan()
        {
            // Arrange: a newer minor version with a field this version does not know.
            GridData grid = CreateSquareGrid();
            var target = new CastleState(grid, KeepId, Quad(0, 0));
            string json = HandMadeCastle(CastleSaveFile.FormatMajor, CastleSaveFile.FormatMinor + 1, Seed,
                Checksum(grid), Size * Size, Quad(1, 1), 0,
                Block(Quad(2, 2), 0, BlockId, 1) + "," + Block(Quad(3, 2), 0, BlockId, 2),
                ",\"weather\":\"rain\"");

            // Act
            CastleLoadResult result = CastleSaveFile.ReadCastleJson(json, RulesFor(target, Board(grid, Seed)));

            // Assert
            Assert.IsTrue(result.Success, result.Message);
            Assert.IsTrue(result.NewerVersion);
            Assert.IsNotEmpty(result.Message, "the player is told the file is newer");
            Assert.AreEqual(3, result.Snapshot.Count, "two blocks and the keep");
            Assert.AreEqual(new CellAddress(Quad(1, 1), 0), result.KeepCell);
        }

        [Test]
        public void Load_InvalidBlocks_AreLeftOutAndCounted()
        {
            // Arrange: off the board, above the level cap, unknown type, keep type, bad colour, duplicate, on the keep.
            GridData grid = CreateSquareGrid();
            var target = new CastleState(grid, KeepId, Quad(0, 0));
            string blocks = string.Join(",",
                Block(Quad(2, 2), 0, BlockId, 0),
                Block(Size * Size, 0, BlockId, 0),
                Block(Quad(3, 3), target.MaximumHeightSteps, BlockId, 0),
                Block(Quad(4, 4), 0, "catapult", 0),
                Block(Quad(5, 5), 0, KeepId, 0),
                Block(Quad(6, 6), 0, BlockId, 9),
                Block(Quad(2, 2), 0, BlockId, 1),
                Block(Quad(1, 1), 0, BlockId, 0),
                Block(-1, 0, BlockId, 0));
            string json = HandMadeCastle(1, 0, Seed, Checksum(grid), Size * Size, Quad(1, 1), 0, blocks);

            // Act
            CastleLoadResult result = CastleSaveFile.ReadCastleJson(json, RulesFor(target, Board(grid, Seed)));

            // Assert
            Assert.IsTrue(result.Success, result.Message);
            Assert.AreEqual(8, result.SkippedBlocks);
            Assert.AreEqual(2, result.Snapshot.Count, "the one valid block and the keep");
            Assert.IsTrue(result.Snapshot.TryGet(new CellAddress(Quad(2, 2), 0), out BlockRecord kept));
            Assert.AreEqual(0, kept.ColorIndex, "the first entry for a cell wins");
            StringAssert.Contains("8 blocks", result.Message);
        }

        [Test]
        public void Load_KeepOffTheBoard_IsRefused()
        {
            // Arrange
            GridData grid = CreateSquareGrid();
            var target = new CastleState(grid, KeepId, Quad(0, 0));
            string json = HandMadeCastle(1, 0, Seed, Checksum(grid), Size * Size, Size * Size + 5, 0, "");

            // Act
            CastleLoadResult result = CastleSaveFile.ReadCastleJson(json, RulesFor(target, Board(grid, Seed)));

            // Assert
            Assert.IsFalse(result.Success);
        }

        [Test]
        public void Load_DamagedOrForeignText_IsRefused()
        {
            // Arrange
            GridData grid = CreateSquareGrid();
            var target = new CastleState(grid, KeepId, Quad(0, 0));
            SaveLoadRules rules = RulesFor(target, Board(grid, Seed));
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
            var target = new CastleState(grid, KeepId, Quad(0, 0));
            int capacity = Size * Size * target.MaximumHeightSteps;
            var blocks = new StringBuilder();
            for (int i = 0; i <= capacity; i++)
            {
                if (i > 0) blocks.Append(',');
                blocks.Append(Block(i % (Size * Size), 0, BlockId, 0));
            }
            string json = HandMadeCastle(1, 0, Seed, Checksum(grid), Size * Size, Quad(1, 1), 0, blocks.ToString());

            // Act
            CastleLoadResult result = CastleSaveFile.ReadCastleJson(json, RulesFor(target, Board(grid, Seed)));

            // Assert
            Assert.IsFalse(result.Success);
        }

        [Test]
        public void Load_PathOutsideTheCastleFolder_IsRefused()
        {
            // Arrange
            GridData grid = CreateSquareGrid();
            var target = new CastleState(grid, KeepId, Quad(0, 0));
            var store = new MemoryStore();
            SaveLoadRules rules = RulesFor(target, Board(grid, Seed));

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

        // ---- Blueprints ----

        [Test]
        public void Blueprint_RoundTrip_KeepsEveryEntry()
        {
            // Arrange: copy the walled court's gate side as a blueprint.
            GridData grid = CreateSquareGrid();
            CastleState castle = WalledCourt(grid);
            var geometry = new BuildToolGeometry(grid, castle.Topology);
            var selection = new List<CellAddress>();
            for (int x = RingMin; x <= RingMax; x++) selection.Add(new CellAddress(Quad(x, RingMin), 0));
            var clipboard = new BuildClipboard();
            int copied = clipboard.Copy(castle, selection, geometry, BuildToolSettings.DefaultClipboardMaxCells);
            Assert.AreEqual(4, copied, "the gate side has four wall blocks");
            var store = new MemoryStore();

            // Act
            string fileName = CastleSaveFile.SaveBlueprint(store, "Gate side", clipboard.Entries, SavedAt);
            BlueprintLoadResult result = CastleSaveFile.LoadBlueprint(store, fileName, RulesFor(castle, null),
                BuildToolSettings.DefaultClipboardMaxCells);
            var pasted = new BuildClipboard();
            pasted.Load(result.Entries, BuildToolSettings.DefaultClipboardMaxCells);

            // Assert
            Assert.IsTrue(result.Success, result.Message);
            Assert.AreEqual("Gate side", result.Name);
            Assert.AreEqual(clipboard.Entries.Count, pasted.Entries.Count);
            // The clipboard's sort leaves equally near entries in any order, so compare in a fixed order.
            List<BuildClipboard.Entry> want = Ordered(clipboard.Entries), got = Ordered(pasted.Entries);
            for (int i = 0; i < want.Count; i++)
            {
                Assert.AreEqual(want[i].Offset.x, got[i].Offset.x, 1e-5f);
                Assert.AreEqual(want[i].Offset.y, got[i].Offset.y, 1e-5f);
                Assert.AreEqual(want[i].LevelOffset, got[i].LevelOffset);
                Assert.AreEqual(want[i].TypeId, got[i].TypeId);
                Assert.AreEqual(want[i].ColorIndex, got[i].ColorIndex);
            }
            IReadOnlyList<SavedFileInfo> listed = CastleSaveFile.ListBlueprints(store);
            Assert.AreEqual(1, listed.Count);
            Assert.AreEqual(4, listed[0].BlockCount);
        }

        [Test]
        public void Blueprint_LargerThanOnePaste_IsRefused()
        {
            // Arrange
            GridData grid = CreateSquareGrid();
            var castle = new CastleState(grid, KeepId, Quad(0, 0));
            var entries = new List<BuildClipboard.Entry>();
            for (int i = 0; i < 5; i++) entries.Add(new BuildClipboard.Entry(new Vector2(i, 0f), 0, BlockId, 0));
            string json = CastleSaveFile.WriteBlueprintJson("Row", entries, SavedAt);

            // Act
            BlueprintLoadResult result = CastleSaveFile.ReadBlueprintJson(json, RulesFor(castle, null), 4);

            // Assert
            Assert.IsFalse(result.Success);
        }

        [Test]
        public void Blueprint_CastleFile_IsRefused()
        {
            // Arrange
            GridData grid = CreateSquareGrid();
            CastleState castle = WalledCourt(grid);
            string json = CastleSaveFile.WriteCastleJson(castle, Board(grid, Seed), "Court", SavedAt);

            // Act
            BlueprintLoadResult result = CastleSaveFile.ReadBlueprintJson(json, RulesFor(castle, null), 400);

            // Assert
            Assert.IsFalse(result.Success);
        }

        // ---- Fixtures ----

        private static List<BuildClipboard.Entry> Ordered(IEnumerable<BuildClipboard.Entry> entries) =>
            entries.OrderBy(entry => entry.LevelOffset).ThenBy(entry => entry.Offset.x).ThenBy(entry => entry.Offset.y)
                .ToList();

        private static string Checksum(GridData grid) =>
            grid.ComputeChecksum().ToString("X16", CultureInfo.InvariantCulture);

        private static string Block(int quad, int level, string type, int colour) =>
            "{\"quad\":" + quad + ",\"level\":" + level + ",\"type\":\"" + type + "\",\"colour\":" + colour + "}";

        // A castle file written by hand, to reach versions and contents the writer never produces.
        private static string HandMadeCastle(int major, int minor, int seed, string checksum, int quadCount,
            int keepQuad, int keepLevel, string blocks, string extra = "") =>
            "{\"format_major\":" + major + ",\"format_minor\":" + minor + ",\"kind\":\"castle\",\"name\":\"Hand made\"," +
            "\"saved_utc\":\"2026-12-02T10:30:00.0000000Z\",\"block_count\":0," +
            "\"grid\":{\"has_settings\":true,\"seed\":" + seed + ",\"quad_count\":" + quadCount +
            ",\"checksum\":\"" + checksum + "\"}," +
            "\"keep_quad\":" + keepQuad + ",\"keep_level\":" + keepLevel + ",\"blocks\":[" + blocks + "]" + extra + "}";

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
