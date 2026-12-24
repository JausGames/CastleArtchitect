using System;
using System.Collections.Generic;
using CastleArchitect.Building;

namespace CastleArchitect.Siege
{
    /// <summary>
    /// One offer of rewards after a survived wave (story 083, brief item 39): <see cref="RewardSettings.OfferSize"/> different
    /// rewards the player can take, one pick, and rerolls for credits. Plain C#. The draw comes from a stream seeded by the run
    /// seed and the offer's number, so the same run offers the same rewards however earlier offers were rerolled, and a reroll
    /// draws the next cards of the same stream.
    /// </summary>
    public sealed class RewardOffer
    {
        private readonly RunRewards _rewards;
        private readonly Func<string, bool> _unitAppears;
        private readonly Stream _stream;
        private readonly List<RewardDef> _cards = new List<RewardDef>();

        /// <summary>
        /// Open offer number <paramref name="index"/> (the wave just survived) of the run seeded <paramref name="runSeed"/>.
        /// <paramref name="unitAppears"/> says whether a unit type has appeared in the waves so far (a reward that needs one is not
        /// offered before); null means every type has.
        /// </summary>
        public RewardOffer(RunRewards rewards, int runSeed, int index, Func<string, bool> unitAppears = null)
        {
            _rewards = rewards ?? throw new ArgumentNullException(nameof(rewards));
            _unitAppears = unitAppears ?? (_ => true);
            Index = index;
            _stream = new Stream(unchecked((uint)runSeed * 2654435761u + (uint)index * 40503u + 12345u));
            Draw(false);
        }

        /// <summary>The offer's number: waves survived when it opened.</summary>
        public int Index { get; }

        /// <summary>The rewards on offer now.</summary>
        public IReadOnlyList<RewardDef> Cards => _cards;

        /// <summary>Rerolls made in this offer.</summary>
        public int RerollsDone { get; private set; }

        /// <summary>Whether a card was taken (the offer is closed).</summary>
        public bool Picked { get; private set; }

        /// <summary>The card that was taken, or null.</summary>
        public RewardDef PickedReward { get; private set; }

        /// <summary>Raised when the cards change (a reroll) or a card is taken.</summary>
        public event Action Changed;

        /// <summary>
        /// What the next reroll costs: <c>reroll_cost + reroll_step × rerolls made</c>, free for the first rerolls a reward makes free,
        /// and less by the share a reward takes off the rest, rounded up.
        /// </summary>
        public int RerollPrice
        {
            get
            {
                RewardModifiers mods = _rewards.Modifiers;
                if (RerollsDone < mods.FreeRerolls) return 0;
                RewardSettings settings = _rewards.Settings;
                double raw = (settings.RerollCost + (double)settings.RerollStep * RerollsDone) * (1.0 - mods.RerollDiscount);
                return Math.Max(0, (int)Math.Ceiling(raw - 1e-6));
            }
        }

        /// <summary>Whether another draw could show a reward not on the cards now (a reroll that changes nothing is refused).</summary>
        public bool CanReroll => !Picked && Pool(true).Count > 0;

        /// <summary>
        /// Reroll: pay <see cref="RerollPrice"/> from <paramref name="ledger"/> (null: no credits in this run, so it is free) and
        /// draw new cards, none of the ones shown when enough others exist. Refused, changing nothing, when the offer is closed,
        /// nothing else could be shown or the credits do not cover the price. <paramref name="price"/> is the price either way.
        /// </summary>
        public bool TryReroll(CreditLedger ledger, out int price)
        {
            price = RerollPrice;
            if (!CanReroll) return false;
            if (ledger != null && !ledger.TrySpend(price)) return false;
            RerollsDone++;
            Draw(true);
            Changed?.Invoke();
            return true;
        }

        /// <summary>Take card number <paramref name="index"/> (0 to 2). False when the offer is closed or the index is out of range.</summary>
        public bool Pick(int index)
        {
            if (Picked || index < 0 || index >= _cards.Count) return false;
            RewardDef card = _cards[index];
            if (!_rewards.Take(card.Id)) return false;
            Picked = true;
            PickedReward = card;
            Changed?.Invoke();
            return true;
        }

        /// <summary>
        /// The rewards that can be offered now: not held at their maximum, and not waiting for a unit type that has not appeared.
        /// In the order of the data file.
        /// </summary>
        public static List<RewardDef> Eligible(RunRewards rewards, Func<string, bool> unitAppears = null)
        {
            var list = new List<RewardDef>();
            foreach (RewardDef def in rewards.Settings.Rewards)
            {
                if (rewards.StacksOf(def.Id) >= def.MaxStacks) continue;
                if (def.NeedsUnits.Count > 0 && unitAppears != null && !AnyAppears(def, unitAppears)) continue;
                list.Add(def);
            }
            return list;
        }

        private static bool AnyAppears(RewardDef def, Func<string, bool> unitAppears)
        {
            foreach (string type in def.NeedsUnits)
                if (unitAppears(type)) return true;
            return false;
        }

        private List<RewardDef> Pool(bool excludeShown)
        {
            List<RewardDef> pool = Eligible(_rewards, _unitAppears);
            if (excludeShown) pool.RemoveAll(def => _cards.Contains(def));
            return pool;
        }

        private void Draw(bool reroll)
        {
            int size = _rewards.Settings.OfferSize;
            List<RewardDef> pool = reroll ? Pool(true) : Pool(false);
            if (pool.Count < size) pool = Pool(false); // too few others: draw from everything that can be offered
            var drawn = new List<RewardDef>();
            while (drawn.Count < size && pool.Count > 0)
            {
                int pick = _stream.Next(pool.Count);
                drawn.Add(pool[pick]);
                pool.RemoveAt(pick);
            }
            _cards.Clear();
            _cards.AddRange(drawn);
        }

        // A small fixed generator, so an offer is the same on every platform and Unity version.
        private sealed class Stream
        {
            private uint _state;

            public Stream(uint seed) => _state = seed;

            public int Next(int bound)
            {
                _state += 0x9E3779B9u;
                uint z = _state;
                z = (z ^ (z >> 16)) * 0x85EBCA6Bu;
                z = (z ^ (z >> 13)) * 0xC2B2AE35u;
                z ^= z >> 16;
                return (int)(z % (uint)bound);
            }
        }
    }
}
