using System;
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
    /// Story 080: Siege credits and block cost (<see cref="CostRule"/>, <see cref="CreditLedger"/>). Runs on a regular square
    /// grid so every shape is exact, plus one generated seed board. Prices are the balance review's starting values
    /// (<c>Assets/Data/Siege/EconomyData.json</c>), built by <see cref="Economy"/>.
    /// </summary>
    public class CreditCostTests
    {
        private const int Size = 13;
        private const int Side = Size + 1;
        private const int Centre = Size / 2 + 1;
        private const string KeepId = "keep";
        private const string BlockId = "wall";
        private const int SeedBoard = 173;

        private static int V(int x, int y) => y * Side + x;

        private static VertexAddress At(int x, int y, int level = 0) => new VertexAddress(V(x, y), level);

        // ---- Fixtures ----

        /// <summary>The balance review's starting values (section 2).</summary>
        private static EconomySettings Economy(int startingCredits = 250, float wallModifier = -6f) =>
            new EconomySettings(baseCost: 10f, heightFactor: 1.25f, towerModifier: 8f, wallModifier: wallModifier,
                houseModifier: -2f, columnCost: 5, gatehouseCost: 25, waterCost: 2, startingCredits: startingCredits,
                waveIncome: 60, repairFactor: 1f, keepRepairValue: 100);

        private const string EconomyJson =
            "{ \"base_cost\": 10, \"height_factor\": 1.25, \"role_modifier\": { \"tower\": 8, \"wall\": -6, \"house\": -2 }," +
            " \"column_cost\": 5, \"gatehouse_cost\": 25, \"water_cost\": 2, \"starting_credits\": 250, \"wave_income\": 60," +
            " \"repair_factor\": 1.0, \"keep_repair_value\": 100 }";

        // Vertex index = y * side + x on a size x size square grid.
        private static GridData CreateGrid(int size = Size)
        {
            int side = size + 1;
            var vertices = new Vector2[side * side];
            for (int y = 0; y <= size; y++)
                for (int x = 0; x <= size; x++)
                    vertices[y * side + x] = new Vector2(x, y);
            var quads = new int[size * size][];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    int v = y * side + x;
                    quads[y * size + x] = new[] { v, v + 1, v + side + 1, v + side };
                }
            ConstructorInfo ctor = typeof(GridData).GetConstructor(BindingFlags.Instance | BindingFlags.NonPublic, null,
                new[] { typeof(Vector2[]), typeof(int[][]) }, null);
            return (GridData)ctor.Invoke(new object[] { vertices, quads });
        }

        private static VertexCastleState NewCastle(GridData grid, int keepVertex) =>
            new VertexCastleState(grid, new QuadTopology(grid), new BuildSettings(), KeepId, keepVertex);

        private static VertexCastleState NewCastle() => NewCastle(CreateGrid(), V(Centre, Centre));

        private static VertexBuildTools NewTools(GridData grid, VertexCastleState castle) =>
            new VertexBuildTools(grid, castle, BuildToolSettings.Parse(null));

        private static Func<VertexCastleState, bool> PlaceAt(VertexAddress vertex) => c => c.TryPlace(vertex, BlockId);

        private static Func<VertexCastleState, bool> RemoveAt(VertexAddress vertex) => c => c.TryRemove(vertex);

        private static Func<VertexCastleState, bool> Edits(List<VertexEdit> edits) => c => c.ApplyEdits(edits) > 0;

        // Applies the edit through the ledger and checks the shown price is exactly what it took and the value change.
        private static EditQuote AssertPriceTaken(CreditLedger ledger, VertexCastleState castle,
            Func<VertexCastleState, bool> edit, string label)
        {
            int credits = ledger.Credits;
            int value = ledger.Value(castle);
            EditQuote shown = ledger.Quote(castle, edit);
            Assert.IsTrue(ledger.TryApply(castle, edit, out EditQuote quote), label + ": the edit should apply");
            Assert.AreEqual(shown.Price, quote.Price, label + ": the hover quote and the click quote");
            Assert.AreEqual(shown.Price, credits - ledger.Credits, label + ": shown price against credits taken");
            Assert.AreEqual(shown.Price, ledger.Value(castle) - value, label + ": price against the castle's value change");
            return shown;
        }

        private static void Pay(CreditLedger ledger, VertexCastleState castle, Func<VertexCastleState, bool> edit) =>
            Assert.IsTrue(ledger.TryApply(castle, edit, out _), "fixture edit should apply");

        // A two-high tower on (x, y): its isolated upper block makes the whole column tower masonry.
        private static void PlaceTallTower(CreditLedger ledger, VertexCastleState castle, int x, int y)
        {
            Pay(ledger, castle, PlaceAt(At(x, y)));
            Pay(ledger, castle, PlaceAt(At(x, y, 1)));
        }

        // A square wall ring of radius 2 around (4, 4): 16 blocks enclosing a 3 x 3 interior.
        private static void PlaceRing(CreditLedger ledger, VertexCastleState castle)
        {
            for (int y = 2; y <= 6; y++)
                for (int x = 2; x <= 6; x++)
                    if (x == 2 || x == 6 || y == 2 || y == 6) Pay(ledger, castle, PlaceAt(At(x, y)));
        }

        // ---- AC-1: the formulas, term by term ----

        [TestCase(CellShape.Tower, new[] { 18, 21, 24, 28, 32, 39 })]
        [TestCase(CellShape.Wall, new[] { 4, 7, 10, 14, 18 })]
        [TestCase(CellShape.House, new[] { 8, 11, 14, 18 })]
        public void BlockCost_EachRoleAndLevel_MatchesBalanceTable(CellShape role, int[] byLevel)
        {
            EconomySettings economy = Economy();
            for (int level = 0; level < byLevel.Length; level++)
                Assert.AreEqual(byLevel[level], CostRule.BlockCost(economy, level, role), role + " at level " + level);
        }

        [Test]
        public void BlockCost_HalfCredit_RoundsUp()
        {
            // 10 × 1.25 + 8 = 20.5 on level 1: banker's rounding would say 20, the balance table says 21.
            Assert.AreEqual(21, CostRule.BlockCost(Economy(), 1, CellShape.Tower));
        }

        [Test]
        public void BlockCost_Keep_IsFree()
        {
            Assert.AreEqual(0, CostRule.BlockCost(Economy(), 0, CellShape.Keep));
        }

        [Test]
        public void BlockCost_ModifierBelowBase_NeverGoesNegative()
        {
            Assert.AreEqual(0, CostRule.BlockCost(Economy(wallModifier: -20f), 0, CellShape.Wall));
        }

        [Test]
        public void Parse_EconomyJson_ReadsEveryValue()
        {
            EconomySettings economy = EconomySettings.Parse(EconomyJson);

            Assert.AreEqual(10f, economy.BaseCost);
            Assert.AreEqual(1.25f, economy.HeightFactor);
            Assert.AreEqual(8f, economy.TowerModifier);
            Assert.AreEqual(-6f, economy.WallModifier);
            Assert.AreEqual(-2f, economy.HouseModifier);
            Assert.AreEqual(5, economy.ColumnCost);
            Assert.AreEqual(25, economy.GatehouseCost);
            Assert.AreEqual(2, economy.WaterCost);
            Assert.AreEqual(250, economy.StartingCredits);
            Assert.AreEqual(60, economy.WaveIncome);
        }

        [Test]
        public void Parse_MissingKey_Throws()
        {
            string withoutWater = EconomyJson.Replace(" \"water_cost\": 2,", "");
            Assert.Throws<FormatException>(() => EconomySettings.Parse(withoutWater));
        }

        [Test]
        public void Breakdown_EmptyBoard_IsZeroBesidesTheFreeKeep()
        {
            Assert.AreEqual(0, CostRule.Value(NewCastle(), Economy()));
        }

        [Test]
        public void Breakdown_LoneBlock_IsOneGroundTower()
        {
            VertexCastleState castle = NewCastle();
            Assert.IsTrue(castle.TryPlace(At(3, 3), BlockId));

            CastleValue value = CostRule.Breakdown(castle, Economy());

            Assert.AreEqual(18, value.Blocks);
            Assert.AreEqual(0, value.Columns + value.Gatehouses + value.Water);
        }

        [Test]
        public void Breakdown_OverhangBeyondReach_CountsOneColumn()
        {
            // MaxOverhang 2: the fourth upper block from the stack needs a column under it.
            VertexCastleState castle = NewCastle();
            Assert.IsTrue(castle.TryPlace(At(2, 2), BlockId));
            for (int x = 2; x <= 5; x++) Assert.IsTrue(castle.TryPlace(At(x, 2, 1), BlockId), "upper block " + x);
            Assert.AreEqual(1, castle.Columns.Count, "fixture: one column");

            Assert.AreEqual(5, CostRule.Breakdown(castle, Economy()).Columns);
        }

        [Test]
        public void Breakdown_Gatehouse_CountsGatehouseCost()
        {
            VertexCastleState castle = NewCastle();
            var ledger = new CreditLedger(Economy());
            BuildGatehouse(ledger, castle);
            Assert.AreEqual(CellShape.Gatehouse, castle.Classify(At(4, 10)), "fixture: a gatehouse");

            Assert.AreEqual(25, CostRule.Breakdown(castle, Economy()).Gatehouses);
        }

        [Test]
        public void Breakdown_WaterOutsideAndInsideRing_CountsOnlyReachable()
        {
            VertexCastleState castle = NewCastle();
            var ledger = new CreditLedger(Economy());
            PlaceRing(ledger, castle);
            Assert.AreEqual(2, castle.ApplyWater(new[] { V(4, 4), V(4, 9) }, true), "fixture: dug inside and outside");

            Assert.AreEqual(2, CostRule.Breakdown(castle, Economy()).Water, "only the outer point is priced");
        }

        [Test]
        public void Breakdown_EverythingFacedAWave_IsZero()
        {
            VertexCastleState castle = NewCastle();
            var ledger = new CreditLedger(Economy());
            BuildGatehouse(ledger, castle);
            Assert.AreEqual(1, castle.ApplyWater(new[] { V(9, 4) }, true));
            Assert.Greater(ledger.Value(castle), 0, "fixture: something to mark");

            ledger.MarkWaveFaced(castle);

            Assert.AreEqual(0, ledger.Value(castle));
        }

        // ---- AC-2: the shown price is what the click takes ----

        [Test]
        public void Quote_SingleClickAndMirroredClick_EqualsCreditsTaken()
        {
            GridData grid = CreateGrid();
            VertexCastleState castle = NewCastle(grid, V(Centre, Centre));
            VertexBuildTools tools = NewTools(grid, castle);
            var ledger = new CreditLedger(Economy());

            EditQuote single = AssertPriceTaken(ledger, castle, PlaceAt(At(3, 3)), "single click");
            Assert.AreEqual(18, single.Price, "a lone ground tower");

            AssertPriceTaken(ledger, castle, Edits(tools.PlaceEdits(new[] { V(3, 4) }, 0, BlockId, 0, MirrorAxis.LeftRight)),
                "mirrored click");
            AssertPriceTaken(ledger, castle, RemoveAt(At(3, 3)), "single erase");
        }

        [Test]
        public void Quote_EveryTool_EqualsCreditsTaken()
        {
            GridData grid = CreateGrid();
            VertexCastleState castle = NewCastle(grid, V(Centre, Centre));
            VertexBuildTools tools = NewTools(grid, castle);
            var ledger = new CreditLedger(Economy(startingCredits: 2000));

            List<int> outline = tools.Box(VertexBuildTools.AlignedCorners(tools.Position(V(2, 2)), tools.Position(V(6, 6))), false);
            AssertPriceTaken(ledger, castle, Edits(tools.PlaceEdits(outline, 0, BlockId, 0, MirrorAxis.Off)), "box outline");

            var region = new List<int>();
            Assert.IsTrue(tools.TryFlood(new VertexAddress(V(4, 4), 0), region), "fixture: the ring encloses its interior");
            AssertPriceTaken(ledger, castle, Edits(tools.PlaceEdits(region, 0, BlockId, 0, MirrorAxis.Off)), "fill");

            List<int> line = tools.Line(V(2, 10), V(6, 10));
            AssertPriceTaken(ledger, castle, Edits(tools.PlaceEdits(line, 0, BlockId, 0, MirrorAxis.FrontBack)),
                "mirrored line (points already built are skipped)");
            AssertPriceTaken(ledger, castle, Edits(tools.PlaceEdits(line, 1, BlockId, 0, MirrorAxis.Off)), "line on top");

            List<int> filled = tools.Box(VertexBuildTools.AlignedCorners(tools.Position(V(9, 2)), tools.Position(V(11, 4))), true);
            AssertPriceTaken(ledger, castle, Edits(tools.PlaceEdits(filled, 0, BlockId, 0, MirrorAxis.Off)), "filled box");

            var clipboard = new BuildClipboard();
            Assert.Greater(clipboard.CopyVertices(castle, filled, 0, tools, 400), 0, "fixture: copied blocks");
            AssertPriceTaken(ledger, castle, Edits(tools.PasteEdits(clipboard, At(10, 10, 0), MirrorAxis.Off)), "paste");

            AssertPriceTaken(ledger, castle, Edits(tools.RemoveEdits(tools.Line(V(2, 2), V(6, 2)), 0, MirrorAxis.Off)),
                "erase line (opens the ring)");

            List<int> moat = tools.Line(V(1, 8), V(8, 8));
            AssertPriceTaken(ledger, castle, c => c.ApplyWater(tools.WithMirror(moat, MirrorAxis.Off), true) > 0, "dig line");
            AssertPriceTaken(ledger, castle, c => c.ApplyWater(new[] { V(3, 8) }, false) > 0, "fill in");
        }

        [Test]
        public void Quote_SeedBoard_EqualsCreditsTaken()
        {
            GridData grid = GridGenerator.Generate(new GridSettings { Seed = SeedBoard, TerrainEnabled = true }, Vector2Int.zero);
            int keep = grid.Vertices.Count / 2;
            VertexCastleState probe = NewCastle(grid, 0);
            while (probe.IsRock(keep)) keep++;
            VertexCastleState castle = NewCastle(grid, keep);
            VertexBuildTools tools = NewTools(grid, castle);
            var ledger = new CreditLedger(Economy(startingCredits: 100000));
            var random = new System.Random(SeedBoard);
            int[] around = castle.Topology.GetVertexNeighbors(keep);

            int checkedEdits = 0;
            for (int step = 0; step < 120; step++)
            {
                int vertex = around.Length > 0 && step < 6 ? around[step % around.Length] : random.Next(grid.Vertices.Count);
                Func<VertexCastleState, bool> edit;
                switch (step % 4)
                {
                    case 0: edit = PlaceAt(new VertexAddress(vertex, random.Next(2))); break;
                    case 1:
                        List<int> line = tools.Line(vertex, random.Next(grid.Vertices.Count));
                        if (line == null) continue;
                        edit = Edits(tools.PlaceEdits(line, 0, BlockId, 0, MirrorAxis.LeftRight));
                        break;
                    case 2: edit = c => c.ApplyWater(new[] { vertex }, true) > 0; break;
                    default: edit = RemoveAt(new VertexAddress(vertex, 0)); break;
                }
                if (!ledger.Quote(castle, edit).Changes) continue;
                AssertPriceTaken(ledger, castle, edit, "seed board step " + step);
                checkedEdits++;
            }
            Assert.Greater(checkedEdits, 20, "fixture: enough edits applied on the seed board");
        }

        [Test]
        public void TryApply_Unaffordable_RefusedAndNothingChanges()
        {
            VertexCastleState castle = NewCastle();
            var ledger = new CreditLedger(Economy(startingCredits: 17));

            bool applied = ledger.TryApply(castle, PlaceAt(At(3, 3)), out EditQuote quote);

            Assert.IsFalse(applied);
            Assert.AreEqual(PlacementRefusal.NotEnoughCredits, quote.Refusal);
            Assert.AreEqual(18, quote.Price);
            Assert.AreEqual(17, ledger.Credits);
            Assert.IsFalse(castle.Contains(At(3, 3)));
            Assert.IsFalse(castle.Undo(), "a refused edit leaves no undo step");
        }

        [Test]
        public void TryApply_ExactlyAffordable_IsAllowed()
        {
            VertexCastleState castle = NewCastle();
            var ledger = new CreditLedger(Economy(startingCredits: 18));

            Assert.IsTrue(ledger.TryApply(castle, PlaceAt(At(3, 3)), out _));
            Assert.AreEqual(0, ledger.Credits);
        }

        // ---- AC-3: neighbours that change role are part of the price ----

        [Test]
        public void Quote_BlockBesideLoneTower_PricesTheTowerBecomingAWall()
        {
            VertexCastleState castle = NewCastle();
            var ledger = new CreditLedger(Economy());
            Pay(ledger, castle, PlaceAt(At(3, 3)));

            // The new block is a wall (4) and the tower becomes one (18 → 4): 4 + 4 − 18.
            EditQuote quote = AssertPriceTaken(ledger, castle, PlaceAt(At(4, 3)), "beside a lone tower");

            Assert.AreEqual(-10, quote.Price);
            Assert.AreEqual(CellShape.Wall, castle.Classify(At(3, 3)));
        }

        [Test]
        public void Quote_RemovingMiddleOfThree_PricesTheEndsBecomingTowers()
        {
            VertexCastleState castle = NewCastle();
            var ledger = new CreditLedger(Economy());
            for (int x = 3; x <= 5; x++) Pay(ledger, castle, PlaceAt(At(x, 3)));

            // Three walls (12) become two lone towers (36): removing the middle costs 24.
            EditQuote quote = AssertPriceTaken(ledger, castle, RemoveAt(At(4, 3)), "middle of three");

            Assert.AreEqual(24, quote.Price);
        }

        // ---- AC-4: refunds, undo and redo ----

        [Test]
        public void UndoThenRedo_AnyEdit_LeavesCreditsAsBefore()
        {
            GridData grid = CreateGrid();
            VertexCastleState castle = NewCastle(grid, V(Centre, Centre));
            VertexBuildTools tools = NewTools(grid, castle);
            var ledger = new CreditLedger(Economy());
            var edits = new (string label, Func<VertexCastleState, bool> edit)[]
            {
                ("place", PlaceAt(At(3, 3))),
                ("place beside", PlaceAt(At(4, 3))),
                ("stack", PlaceAt(At(4, 3, 1))),
                ("line", Edits(tools.PlaceEdits(tools.Line(V(2, 9), V(6, 9)), 0, BlockId, 0, MirrorAxis.Off))),
                ("dig", c => c.ApplyWater(new[] { V(9, 4), V(9, 5) }, true) > 0),
                ("remove", RemoveAt(At(3, 3))),
            };
            foreach ((string label, Func<VertexCastleState, bool> edit) in edits)
            {
                Pay(ledger, castle, edit);
                int afterEdit = ledger.Credits;

                Assert.IsTrue(ledger.TryUndo(castle, out _), label + ": undo");
                Assert.IsTrue(ledger.TryRedo(castle, out _), label + ": redo");

                Assert.AreEqual(afterEdit, ledger.Credits, label + ": undo then redo moved credits");
            }
        }

        [Test]
        public void Undo_OfEdit_RefundsExactlyWhatItTook()
        {
            VertexCastleState castle = NewCastle();
            var ledger = new CreditLedger(Economy());
            Pay(ledger, castle, PlaceAt(At(3, 3)));
            Pay(ledger, castle, PlaceAt(At(3, 3, 1)));

            Assert.IsTrue(ledger.TryUndo(castle, out EditQuote quote));

            Assert.AreEqual(-21, quote.Price, "the upper tower block comes back");
            Assert.AreEqual(250 - 18, ledger.Credits);
        }

        [Test]
        public void PlaceThenRemove_BeforeWave_RefundsFully()
        {
            VertexCastleState castle = NewCastle();
            var ledger = new CreditLedger(Economy());
            Pay(ledger, castle, PlaceAt(At(3, 3)));
            Pay(ledger, castle, PlaceAt(At(3, 3, 1)));

            Pay(ledger, castle, RemoveAt(At(3, 3, 1)));
            Pay(ledger, castle, RemoveAt(At(3, 3)));

            Assert.AreEqual(250, ledger.Credits);
        }

        [Test]
        public void Remove_AfterWave_RefundsNothing()
        {
            VertexCastleState castle = NewCastle();
            var ledger = new CreditLedger(Economy());
            Pay(ledger, castle, PlaceAt(At(3, 3)));
            ledger.MarkWaveFaced(castle);

            EditQuote quote = AssertPriceTaken(ledger, castle, RemoveAt(At(3, 3)), "remove after a wave");

            Assert.AreEqual(0, quote.Price);
            Assert.IsTrue(quote.RemovesWaveFaced, "the hover can say: no refund (faced a wave)");
            Assert.AreEqual(250 - 18, ledger.Credits);
        }

        [Test]
        public void UndoOfPlacement_AfterWave_RefundsNothingAndRedoIsFree()
        {
            VertexCastleState castle = NewCastle();
            var ledger = new CreditLedger(Economy());
            Pay(ledger, castle, PlaceAt(At(3, 3)));
            ledger.MarkWaveFaced(castle);

            Assert.IsTrue(ledger.TryUndo(castle, out EditQuote undo));
            Assert.IsTrue(ledger.TryRedo(castle, out EditQuote redo));

            Assert.AreEqual(0, undo.Price);
            Assert.AreEqual(0, redo.Price);
            Assert.AreEqual(250 - 18, ledger.Credits);
        }

        [Test]
        public void Undo_UnaffordableAfterWaves_RefusedAndHistoryKept()
        {
            VertexCastleState castle = NewCastle();
            var ledger = new CreditLedger(Economy(startingCredits: 18));
            Pay(ledger, castle, PlaceAt(At(3, 3)));   // 0 left
            Pay(ledger, castle, RemoveAt(At(3, 3)));  // 18 back
            ledger.MarkWaveFaced(castle);
            Pay(ledger, castle, PlaceAt(At(9, 9)));   // 0 left
            ledger.MarkWaveFaced(castle);
            Assert.IsTrue(ledger.TryUndo(castle, out EditQuote free), "undo of a faced block refunds nothing");
            Assert.AreEqual(0, free.Price);

            bool undone = ledger.TryUndo(castle, out EditQuote quote); // brings back (3, 3): not faced, 18 credits

            Assert.IsFalse(undone);
            Assert.AreEqual(PlacementRefusal.NotEnoughCredits, quote.Refusal);
            Assert.IsFalse(castle.Contains(At(3, 3)), "the refused undo is reverted");
            Assert.AreEqual(0, ledger.Credits);
            Assert.IsTrue(ledger.TryRedo(castle, out _), "the redo history is kept");
            Assert.IsTrue(castle.Contains(At(9, 9)));
            Assert.IsTrue(ledger.TryUndo(castle, out _));
            ledger.AddCredits(18);
            Assert.IsTrue(ledger.TryUndo(castle, out _), "affordable now");
            Assert.IsTrue(castle.Contains(At(3, 3)));
            Assert.AreEqual(0, ledger.Credits);
        }

        [Test]
        public void Rebuild_OfBlockTheSiegeDestroyed_CostsFullPrice()
        {
            VertexCastleState castle = NewCastle();
            var ledger = new CreditLedger(Economy());
            Pay(ledger, castle, PlaceAt(At(3, 3)));
            ledger.MarkWaveFaced(castle);   // the wave starts
            Assert.IsTrue(castle.TryDemolish(At(3, 3)));
            ledger.MarkWaveFaced(castle);   // and ends

            EditQuote quote = AssertPriceTaken(ledger, castle, PlaceAt(At(3, 3)), "rebuild");

            Assert.AreEqual(18, quote.Price);
            Assert.AreEqual(250 - 36, ledger.Credits);
        }

        // ---- AC-5: no sequence gains credits ----

        [Test]
        public void RandomSequences_ThousandWithFixedSeed_NeverEndAboveStart()
        {
            const int sequences = 1000;
            const int steps = 14;
            const int small = 7;
            const int smallSide = small + 1;
            GridData grid = CreateGrid(small);
            int keep = 4 * smallSide + 4;
            var random = new System.Random(80);

            for (int sequence = 0; sequence < sequences; sequence++)
            {
                VertexCastleState castle = NewCastle(grid, keep);
                VertexBuildTools tools = NewTools(grid, castle);
                var ledger = new CreditLedger(Economy(startingCredits: 120));
                int start = ledger.Credits;
                bool marked = false;
                for (int step = 0; step < steps; step++)
                {
                    int a = 1 + random.Next(small - 1), b = 1 + random.Next(small - 1);
                    int vertex = b * smallSide + a;
                    int action = random.Next(11);
                    switch (action)
                    {
                        case 0:
                        case 1:
                        case 2:
                            ledger.TryApply(castle, PlaceAt(new VertexAddress(vertex, random.Next(3))), out _);
                            break;
                        case 3:
                        case 4:
                            List<VertexAddress> blocks = castle.Blocks.Select(pair => pair.Key).ToList();
                            ledger.TryApply(castle, RemoveAt(blocks[random.Next(blocks.Count)]), out _);
                            break;
                        case 5: ledger.TryUndo(castle, out _); break;
                        case 6: ledger.TryRedo(castle, out _); break;
                        case 7: ledger.TryApply(castle, c => c.ApplyWater(new[] { vertex }, random.Next(2) == 0) > 0, out _); break;
                        case 8:
                            int other = (1 + random.Next(small - 1)) * smallSide + 1 + random.Next(small - 1);
                            List<VertexEdit> edits = random.Next(2) == 0
                                ? tools.PlaceEdits(tools.Line(vertex, other), 0, BlockId, 0, MirrorAxis.LeftRight)
                                : tools.RemoveEdits(tools.Line(vertex, other), 0, MirrorAxis.Off);
                            ledger.TryApply(castle, Edits(edits), out _);
                            break;
                        case 9:
                            ledger.TryApply(castle, c => c.Restore(castle.Capture()), out _);
                            break;
                        default:
                            // A wave: everything standing faces it, the siege may knock a block down, then it ends.
                            ledger.MarkWaveFaced(castle);
                            List<VertexAddress> standing = castle.Blocks.Select(pair => pair.Key).ToList();
                            castle.TryDemolish(standing[random.Next(standing.Count)]);
                            ledger.MarkWaveFaced(castle);
                            marked = true;
                            break;
                    }
                    string where = "sequence " + sequence + ", step " + step + ", action " + action;
                    Assert.GreaterOrEqual(ledger.Credits, 0, where + ": credits below zero");
                    Assert.LessOrEqual(ledger.Credits, start, where + ": credits above the start");
                    if (!marked) Assert.AreEqual(start - ledger.Value(castle), ledger.Credits, where + ": credits = start − value");
                }
                Assert.LessOrEqual(ledger.Credits, start, "sequence " + sequence);
            }
        }

        // ---- AC-6: gatehouse once, columns in the block's price ----

        // Two-high towers on (2, 10) and (6, 10), walls on (3, 10) and (5, 10): the empty (4, 10) between them is a
        // gatehouse once the last wall is placed. The last wall is left to the caller when `complete` is false.
        private static void BuildGatehouse(CreditLedger ledger, VertexCastleState castle, bool complete = true)
        {
            PlaceTallTower(ledger, castle, 2, 10);
            PlaceTallTower(ledger, castle, 6, 10);
            Pay(ledger, castle, PlaceAt(At(3, 10)));
            if (complete) Pay(ledger, castle, PlaceAt(At(5, 10)));
        }

        [Test]
        public void Gatehouse_ChargedOnceWhenCompleted()
        {
            VertexCastleState castle = NewCastle();
            var ledger = new CreditLedger(Economy());
            BuildGatehouse(ledger, castle, complete: false);
            Assert.AreNotEqual(CellShape.Gatehouse, castle.Classify(At(4, 10)), "fixture: not complete yet");

            EditQuote last = AssertPriceTaken(ledger, castle, PlaceAt(At(5, 10)), "the last wall");
            EditQuote later = AssertPriceTaken(ledger, castle, PlaceAt(At(10, 2)), "a lone tower elsewhere");

            Assert.AreEqual(CellShape.Gatehouse, castle.Classify(At(4, 10)));
            Assert.AreEqual(CostRule.BlockCost(ledger.Economy, 0, CellShape.Wall) + 25, last.Price, "wall + gatehouse");
            Assert.AreEqual(18, later.Price, "the gatehouse is not charged again");
            Assert.AreEqual(25, CostRule.Breakdown(castle, ledger.Economy).Gatehouses);
        }

        [Test]
        public void Gate_IsFree()
        {
            VertexCastleState castle = NewCastle();
            var ledger = new CreditLedger(Economy());
            Pay(ledger, castle, PlaceAt(At(3, 10)));
            Pay(ledger, castle, PlaceAt(At(2, 10)));
            Pay(ledger, castle, PlaceAt(At(6, 10)));

            // A wall on (5, 10) makes (4, 10) a plain gate (no towers): the price is the blocks alone.
            EditQuote quote = AssertPriceTaken(ledger, castle, PlaceAt(At(5, 10)), "wall that makes a gate");

            Assert.AreEqual(CellShape.Gate, castle.Classify(At(4, 10)));
            Assert.AreEqual(4 + 4 - 18, quote.Price, "the new wall, and (6, 10) going from tower to wall");
        }

        [Test]
        public void Column_AppearsInThePriceOfTheBlockThatNeedsIt()
        {
            VertexCastleState castle = NewCastle();
            var ledger = new CreditLedger(Economy());
            Pay(ledger, castle, PlaceAt(At(2, 2)));
            for (int x = 2; x <= 4; x++) Pay(ledger, castle, PlaceAt(At(x, 2, 1)));
            Assert.AreEqual(0, castle.Columns.Count, "fixture: within reach, no column yet");

            EditQuote quote = AssertPriceTaken(ledger, castle, PlaceAt(At(5, 2, 1)), "the block out of reach");

            Assert.AreEqual(1, castle.Columns.Count);
            Assert.AreEqual(CostRule.BlockCost(ledger.Economy, 1, CellShape.Wall) + 5, quote.Price, "block + column");
        }

        // ---- AC-7: water reach ----

        [Test]
        public void Water_UnreachableIsFree_ThenPricedOnceAWallOpeningReachesIt()
        {
            VertexCastleState castle = NewCastle();
            var ledger = new CreditLedger(Economy());
            PlaceRing(ledger, castle);
            Func<VertexCastleState, bool> dig = c => c.ApplyWater(new[] { V(4, 4) }, true) > 0;

            EditQuote closed = ledger.Quote(castle, dig);
            Pay(ledger, castle, RemoveAt(At(2, 4)));   // one gap is a gate: still closed
            EditQuote gate = ledger.Quote(castle, dig);
            Pay(ledger, castle, RemoveAt(At(2, 5)));   // two gaps side by side: an opening
            EditQuote open = AssertPriceTaken(ledger, castle, dig, "dig through the opening");

            Assert.IsTrue(closed.Changes);
            Assert.AreEqual(0, closed.Price, "inside a closed ring");
            Assert.AreEqual(0, gate.Price, "a gate must be broken: still unreachable");
            Assert.AreEqual(2, open.Price, "reachable through the opening");
        }

        [Test]
        public void Water_PlacedInsideThenRingOpened_OpeningPaysForTheWater()
        {
            VertexCastleState castle = NewCastle();
            var ledger = new CreditLedger(Economy());
            PlaceRing(ledger, castle);
            Pay(ledger, castle, RemoveAt(At(2, 4)));
            EditQuote dug = AssertPriceTaken(ledger, castle, c => c.ApplyWater(new[] { V(4, 4) }, true) > 0, "dig inside");
            int blocksBefore = CostRule.Breakdown(castle, ledger.Economy).Blocks;

            EditQuote opening = AssertPriceTaken(ledger, castle, RemoveAt(At(2, 5)), "open the ring");

            int blocksChange = CostRule.Breakdown(castle, ledger.Economy).Blocks - blocksBefore;
            Assert.AreEqual(0, dug.Price);
            Assert.AreEqual(blocksChange + 2, opening.Price, "the opening's price includes the water it exposes");
        }
    }
}
