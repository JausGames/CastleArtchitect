using System;
using System.Collections.Generic;
using CastleArchitect.DualGrid;

namespace CastleArchitect.Building
{
    /// <summary>
    /// The Siege credits (story 080, brief item 36): how many the player has, and what has faced a wave. Every player action
    /// on the castle (a stroke step, a tool, a dig, undo, redo, restore) goes through <see cref="TryApply"/>,
    /// <see cref="TryUndo"/> or <see cref="TryRedo"/>: the action is priced first, refused with
    /// <see cref="PlacementRefusal.NotEnoughCredits"/> when the player cannot pay, and otherwise applied and charged by the
    /// change in <see cref="CostRule.Value"/>. Siege damage never goes through the ledger and never moves credits. Repairs,
    /// which change no block, are paid with <see cref="TrySpend"/> (story 082).
    /// Plain C#, one per run; Sandbox has none.
    /// </summary>
    public sealed class CreditLedger : IWaveFacedMarks
    {
        private readonly HashSet<VertexAddress> _facedBlocks = new HashSet<VertexAddress>();
        private readonly HashSet<VertexAddress> _facedColumns = new HashSet<VertexAddress>();
        private readonly HashSet<int> _facedGatehouses = new HashSet<int>();
        private readonly HashSet<int> _facedWater = new HashSet<int>();

        /// <summary>The prices and starting values this ledger uses.</summary>
        public EconomySettings Economy { get; private set; }

        /// <summary>
        /// Story 083: swap the prices for ones a reward changed (<see cref="EconomySettings.WithRewards"/>). Credits and what has
        /// faced a wave stay; prices are a state function, so every later quote uses the new ones.
        /// </summary>
        public void SetEconomy(EconomySettings economy) =>
            Economy = economy ?? throw new ArgumentNullException(nameof(economy));

        /// <summary>Credits the player has now. Never below 0 through the ledger's own checks.</summary>
        public int Credits { get; private set; }

        /// <summary>Raised with the new balance after every spend, refund or income.</summary>
        public event Action<int> CreditsChanged;

        /// <summary>Start a run's ledger with <see cref="EconomySettings.StartingCredits"/> and nothing faced.</summary>
        public CreditLedger(EconomySettings economy)
        {
            Economy = economy ?? throw new ArgumentNullException(nameof(economy));
            Credits = economy.StartingCredits;
        }

        /// <summary>The castle's value under this ledger's prices and marks (<see cref="CostRule.Value"/>).</summary>
        public int Value(VertexCastleState castle) => CostRule.Value(castle, Economy, this);

        /// <summary>
        /// Price <paramref name="edit"/> without applying it: run it on a scratch copy of <paramref name="castle"/>
        /// (<see cref="VertexCastleState.CreateScratchCopy"/>) and compare values. <paramref name="edit"/> returns whether it
        /// changed the castle; it must do the same thing whichever castle it is given. The quote says what the click would do:
        /// the price (negative for a refund), whether it changes anything, whether it takes away something that faced a wave
        /// (that part refunds nothing), and whether the player can afford it.
        /// </summary>
        public EditQuote Quote(VertexCastleState castle, Func<VertexCastleState, bool> edit)
        {
            if (castle == null) throw new ArgumentNullException(nameof(castle));
            if (edit == null) throw new ArgumentNullException(nameof(edit));
            VertexCastleState copy = castle.CreateScratchCopy();
            if (!edit(copy)) return new EditQuote(0, false, false, Credits);
            copy.DeriveAccess();
            int price = Value(copy) - Value(castle);
            return new EditQuote(price, true, RemovesFaced(castle, copy), Credits);
        }

        /// <summary>
        /// Price <paramref name="edit"/> (<see cref="Quote"/>), then apply it to <paramref name="castle"/> and charge the change
        /// in value, unless it changes nothing or costs more than <see cref="Credits"/>. Returns true when the castle changed;
        /// <paramref name="quote"/> says why not (its <see cref="EditQuote.Refusal"/> is
        /// <see cref="PlacementRefusal.NotEnoughCredits"/> when the player could not pay).
        /// </summary>
        public bool TryApply(VertexCastleState castle, Func<VertexCastleState, bool> edit, out EditQuote quote)
        {
            quote = Quote(castle, edit);
            if (!quote.Changes || !quote.Affordable) return false;
            int before = Value(castle);
            bool changed = edit(castle);
            Charge(Value(castle) - before);
            return changed;
        }

        /// <summary>
        /// Undo the castle's latest step and charge (or refund) the change in value. Refused, leaving the castle and both
        /// histories as they were, when the player cannot pay for it: the step is undone, priced, and redone. Returns true
        /// when a step was undone; <paramref name="quote"/> carries the price.
        /// </summary>
        public bool TryUndo(VertexCastleState castle, out EditQuote quote) =>
            TryStep(castle, c => c.Undo(), c => c.Redo(), out quote);

        /// <summary>Redo the latest undone step, priced and refused exactly as <see cref="TryUndo"/>.</summary>
        public bool TryRedo(VertexCastleState castle, out EditQuote quote) =>
            TryStep(castle, c => c.Redo(), c => c.Undo(), out quote);

        private bool TryStep(VertexCastleState castle, Func<VertexCastleState, bool> step,
            Func<VertexCastleState, bool> revert, out EditQuote quote)
        {
            if (castle == null) throw new ArgumentNullException(nameof(castle));
            int before = Value(castle);
            VertexCastleSnapshot was = castle.Capture();
            if (!step(castle))
            {
                quote = new EditQuote(0, false, false, Credits);
                return false;
            }
            int price = Value(castle) - before;
            quote = new EditQuote(price, true, RemovesFaced(was, castle), Credits);
            if (!quote.Affordable)
            {
                revert(castle);
                return false;
            }
            Charge(price);
            return true;
        }

        /// <summary>Add <paramref name="amount"/> credits (wave income, story 082; challenge bonuses, story 085).</summary>
        public void AddCredits(int amount)
        {
            if (amount < 0) throw new ArgumentOutOfRangeException(nameof(amount), "Use a priced edit to spend credits.");
            if (amount == 0) return;
            Credits += amount;
            CreditsChanged?.Invoke(Credits);
        }

        /// <summary>
        /// Pay <paramref name="amount"/> credits for something that changes no block, so <see cref="TryApply"/> cannot price it:
        /// a repair (story 082), later a reroll (story 083). Refused, taking nothing, when it is more than <see cref="Credits"/>.
        /// </summary>
        public bool TrySpend(int amount)
        {
            if (amount < 0) throw new ArgumentOutOfRangeException(nameof(amount), "Use AddCredits to give credits.");
            if (amount > Credits) return false;
            Charge(amount);
            return true;
        }

        /// <summary>
        /// A wave starts or ends: everything standing now (blocks, support columns, gatehouses, water) has faced it, and
        /// anything marked before that no longer stands is forgotten, so rebuilding what the siege destroyed costs full
        /// price. Credits do not move. Call it after the castle's siege state is set (<see cref="VertexCastleState.BeginSiege"/>
        /// when a wave starts, <see cref="VertexCastleState.EndSiege"/> when it ends), so columns that appear or go with it
        /// are marked too.
        /// </summary>
        public void MarkWaveFaced(VertexCastleState castle)
        {
            if (castle == null) throw new ArgumentNullException(nameof(castle));
            _facedBlocks.Clear();
            foreach (KeyValuePair<VertexAddress, BlockRecord> block in castle.Blocks) _facedBlocks.Add(block.Key);
            _facedColumns.Clear();
            _facedColumns.UnionWith(castle.Columns);
            _facedGatehouses.Clear();
            _facedGatehouses.UnionWith(CostRule.Gatehouses(castle));
            _facedWater.Clear();
            _facedWater.UnionWith(castle.Water);
        }

        /// <summary>Story 086: the blocks marked as faced, for the run save.</summary>
        public IReadOnlyCollection<VertexAddress> FacedBlocks => _facedBlocks;

        /// <summary>Story 086: the support columns marked as faced, for the run save.</summary>
        public IReadOnlyCollection<VertexAddress> FacedColumns => _facedColumns;

        /// <summary>Story 086: the gatehouse points marked as faced, for the run save.</summary>
        public IReadOnlyCollection<int> FacedGatehouses => _facedGatehouses;

        /// <summary>Story 086: the water points marked as faced, for the run save.</summary>
        public IReadOnlyCollection<int> FacedWater => _facedWater;

        /// <summary>
        /// Story 086: put a saved run's ledger back: its credits and exactly the marks it had, so a loaded block that faced a
        /// wave still refunds nothing and one bought since the last wave still refunds in full. Raises
        /// <see cref="CreditsChanged"/> when the credits move.
        /// </summary>
        public void Restore(int credits, IEnumerable<VertexAddress> blocks, IEnumerable<VertexAddress> columns,
            IEnumerable<int> gatehouses, IEnumerable<int> water)
        {
            if (credits < 0) throw new ArgumentOutOfRangeException(nameof(credits), "Credits are never below 0.");
            _facedBlocks.Clear();
            _facedBlocks.UnionWith(blocks ?? Array.Empty<VertexAddress>());
            _facedColumns.Clear();
            _facedColumns.UnionWith(columns ?? Array.Empty<VertexAddress>());
            _facedGatehouses.Clear();
            _facedGatehouses.UnionWith(gatehouses ?? Array.Empty<int>());
            _facedWater.Clear();
            _facedWater.UnionWith(water ?? Array.Empty<int>());
            if (credits == Credits) return;
            Credits = credits;
            CreditsChanged?.Invoke(Credits);
        }

        /// <inheritdoc/>
        public bool IsBlockFaced(VertexAddress block) => _facedBlocks.Contains(block);

        /// <inheritdoc/>
        public bool IsColumnFaced(VertexAddress column) => _facedColumns.Contains(column);

        /// <inheritdoc/>
        public bool IsGatehouseFaced(int point) => _facedGatehouses.Contains(point);

        /// <inheritdoc/>
        public bool IsWaterFaced(int point) => _facedWater.Contains(point);

        private void Charge(int price)
        {
            if (price == 0) return;
            Credits -= price;
            CreditsChanged?.Invoke(Credits);
        }

        // Whether a block or water point that faced a wave stands before the edit and not after it.
        private bool RemovesFaced(VertexCastleState before, VertexCastleState after)
        {
            foreach (VertexAddress block in _facedBlocks)
                if (before.Contains(block) && !after.Contains(block)) return true;
            foreach (int point in _facedWater)
                if (before.IsWater(point) && !after.IsWater(point)) return true;
            return false;
        }

        private bool RemovesFaced(VertexCastleSnapshot before, VertexCastleState after)
        {
            foreach (VertexAddress block in _facedBlocks)
                if (before.TryGet(block, out _) && !after.Contains(block)) return true;
            foreach (int point in _facedWater)
                if (before.Water.Contains(point) && !after.IsWater(point)) return true;
            return false;
        }
    }

    /// <summary>What an edit would do to the credits (<see cref="CreditLedger.Quote"/>).</summary>
    public readonly struct EditQuote
    {
        /// <summary>Credits the edit takes; negative when it gives credits back.</summary>
        public int Price { get; }

        /// <summary>Whether the edit changes the castle at all. An edit that changes nothing costs nothing.</summary>
        public bool Changes { get; }

        /// <summary>Whether the edit takes away a block or water that faced a wave: that part refunds nothing.</summary>
        public bool RemovesWaveFaced { get; }

        /// <summary>Credits the player had when the quote was made.</summary>
        public int CreditsLeft { get; }

        /// <summary>Whether the player can pay: the price is no more than the credits left.</summary>
        public bool Affordable => Price <= CreditsLeft;

        /// <summary><see cref="PlacementRefusal.NotEnoughCredits"/> when the edit changes the castle and is not affordable.</summary>
        public PlacementRefusal Refusal => Changes && !Affordable ? PlacementRefusal.NotEnoughCredits : PlacementRefusal.None;

        /// <summary>Make a quote.</summary>
        public EditQuote(int price, bool changes, bool removesWaveFaced, int creditsLeft)
        {
            Price = price;
            Changes = changes;
            RemovesWaveFaced = removesWaveFaced;
            CreditsLeft = creditsLeft;
        }
    }
}
