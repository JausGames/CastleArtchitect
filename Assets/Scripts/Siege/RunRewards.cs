using System;
using System.Collections.Generic;
using CastleArchitect.Building;

namespace CastleArchitect.Siege
{
    /// <summary>
    /// What the active rewards add up to (story 083). Every field reads as "no reward" at its default, so the systems that
    /// consume it need no special case: factors are 1, additions 0, <see cref="ClimbLimit"/> is unlimited.
    /// </summary>
    public sealed class RewardModifiers
    {
        /// <summary>Tower damage factor: (1 + damage rewards) × (1 + volley).</summary>
        public float DamageFactor = 1f;
        /// <summary>Tower range factor.</summary>
        public float RangeFactor = 1f;
        /// <summary>Tower fire rate factor.</summary>
        public float FireRateFactor = 1f;
        /// <summary>Burn damage a second (0 without fire arrows).</summary>
        public float BurnPerSecond;
        /// <summary>Seconds a burn lasts.</summary>
        public float BurnSeconds;
        /// <summary>The share of a hit's damage splash deals to units near the target (0 without splash).</summary>
        public float SplashFraction;
        /// <summary>World units around the target that splash reaches.</summary>
        public float SplashRadius;
        /// <summary>Extra damage fraction against <see cref="PierceTypes"/>.</summary>
        public float PierceBonus;
        /// <summary>The unit types piercing applies to.</summary>
        public readonly HashSet<string> PierceTypes = new HashSet<string>();
        /// <summary>Towers of this many levels or more shoot two arrows (0: none do).</summary>
        public int DoubleShotFromLevel;
        /// <summary>Added to the flanking damage bonus.</summary>
        public float FlankBonusAdd;
        /// <summary>Wall health factor.</summary>
        public float WallHealthFactor = 1f;
        /// <summary>Gate and drawbridge health factor.</summary>
        public float GateHealthFactor = 1f;
        /// <summary>Added to a gatehouse's health.</summary>
        public float GatehouseHealthAdd;
        /// <summary>Added to the gatehouse fire bonus (a factor on a flanking tower's damage).</summary>
        public float GatehouseFireBonusAdd;
        /// <summary>Added to the battered-base health bonus.</summary>
        public float BatterBonusAdd;
        /// <summary>Added to the keep's health for each storey.</summary>
        public float KeepHealthPerStoreyAdd;
        /// <summary>The tallest wall, in levels, climbers go over; <see cref="int.MaxValue"/> for no limit.</summary>
        public int ClimbLimit = int.MaxValue;
        /// <summary>Credits added to each wave's income.</summary>
        public int WaveIncomeAdd;
        /// <summary>The share of unspent credits interest adds after a wave.</summary>
        public float InterestFraction;
        /// <summary>Factor on repair prices.</summary>
        public float RepairFactor = 1f;
        /// <summary>Factor on house prices.</summary>
        public float HouseCostFactor = 1f;
        /// <summary>Rerolls of each offer that are free.</summary>
        public int FreeRerolls;
        /// <summary>Share off the price of the rerolls that are not free.</summary>
        public float RerollDiscount;
        /// <summary>Factor on unit speed.</summary>
        public float UnitSpeedFactor = 1f;
        /// <summary>Whether everything damaged is repaired for free when the wave is cleared.</summary>
        public bool FreeRepair;

        /// <summary>The damage factor against a unit of <paramref name="unitType"/>: <see cref="DamageFactor"/>, plus piercing for its types.</summary>
        public float DamageFactorAgainst(string unitType) =>
            DamageFactor * (PierceBonus > 0f && PierceTypes.Contains(unitType) ? 1f + PierceBonus : 1f);
    }

    /// <summary>A reward the run holds: how many times it was taken and how many waves it has left.</summary>
    public readonly struct ActiveReward
    {
        /// <summary>The reward.</summary>
        public readonly RewardDef Def;
        /// <summary>Times taken, 1 to <see cref="RewardDef.MaxStacks"/>.</summary>
        public readonly int Stacks;
        /// <summary>Waves left; 0 for a reward that lasts the run.</summary>
        public readonly int WavesLeft;

        /// <summary>Make an active reward.</summary>
        public ActiveReward(RewardDef def, int stacks, int wavesLeft)
        {
            Def = def;
            Stacks = stacks;
            WavesLeft = wavesLeft;
        }
    }

    /// <summary>
    /// The rewards a run holds (story 083): picked ones stack up to their maximum, timed ones count down one wave at a time,
    /// and <see cref="Modifiers"/> adds them all up. Plain C#, one per run. Story 079's Sandbox switches rewards on and off
    /// through <see cref="Set"/> and <see cref="Clear"/>, with no offer and no credits.
    /// </summary>
    public sealed class RunRewards
    {
        private readonly RewardSettings _settings;
        private readonly List<ActiveReward> _active = new List<ActiveReward>();
        private RewardModifiers _modifiers = new RewardModifiers();

        /// <summary>Start a run with no reward, drawing from <paramref name="settings"/>.</summary>
        public RunRewards(RewardSettings settings)
        {
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        }

        /// <summary>The list the rewards come from.</summary>
        public RewardSettings Settings => _settings;

        /// <summary>The rewards held now, in the order they were first taken.</summary>
        public IReadOnlyList<ActiveReward> Active => _active;

        /// <summary>What the active rewards add up to. A new object after every change, so a holder can compare it.</summary>
        public RewardModifiers Modifiers => _modifiers;

        /// <summary>Raised after the held rewards change (a pick, a switch, a wave that ended one).</summary>
        public event Action Changed;

        /// <summary>Times the reward <paramref name="id"/> is held; 0 when it is not.</summary>
        public int StacksOf(string id)
        {
            foreach (ActiveReward reward in _active)
                if (reward.Def.Id == id) return reward.Stacks;
            return 0;
        }

        /// <summary>Whether the reward <paramref name="id"/> can be taken once more (it exists and is below its maximum).</summary>
        public bool CanTake(string id)
        {
            RewardDef def = _settings.Find(id);
            return def != null && StacksOf(id) < def.MaxStacks;
        }

        /// <summary>
        /// Take the reward <paramref name="id"/> once: a new one starts at one stack, a held one gains a stack and a timed
        /// one lasts its full number of waves again. False, changing nothing, when it is unknown or at its maximum.
        /// </summary>
        public bool Take(string id)
        {
            RewardDef def = _settings.Find(id);
            if (def == null || StacksOf(id) >= def.MaxStacks) return false;
            return Hold(def, StacksOf(id) + 1);
        }

        /// <summary>
        /// Switch a reward from outside (Sandbox, story 079; checks): hold it at <paramref name="stacks"/> (clamped to its
        /// maximum), or drop it at 0 or less. A timed reward is held for its full number of waves.
        /// </summary>
        public void Set(string id, int stacks)
        {
            RewardDef def = _settings.Find(id) ?? throw new ArgumentException("No reward " + id, nameof(id));
            if (stacks <= 0) Drop(id);
            else Hold(def, Math.Min(stacks, def.MaxStacks));
        }

        /// <summary>
        /// Story 086: hold exactly <paramref name="rewards"/>, in that order, with their stacks and the waves they have left (a
        /// saved run). Unlike <see cref="Set"/>, a timed reward keeps the waves it had. Raises <see cref="Changed"/> once.
        /// </summary>
        public void Restore(IEnumerable<ActiveReward> rewards)
        {
            _active.Clear();
            if (rewards != null) _active.AddRange(rewards);
            Recompute();
        }

        /// <summary>Drop every reward.</summary>
        public void Clear()
        {
            if (_active.Count == 0) return;
            _active.Clear();
            Recompute();
        }

        /// <summary>
        /// What a cleared wave pays: <paramref name="baseIncome"/>, the income rewards, and interest on the <paramref name="unspentCredits"/>
        /// the player holds before the income lands (a share of them, rounded down, at most <see cref="RewardSettings.InterestCap"/>).
        /// </summary>
        public int WaveIncome(int baseIncome, int unspentCredits)
        {
            int interest = Math.Min(_settings.InterestCap, (int)Math.Floor(Math.Max(0, unspentCredits) * (double)_modifiers.InterestFraction + 1e-6));
            return baseIncome + _modifiers.WaveIncomeAdd + Math.Max(0, interest);
        }

        /// <summary>
        /// A wave was cleared: every timed reward has one wave fewer left, and the ones that reach 0 end. Returns the ids that ended.
        /// </summary>
        public List<string> WaveCleared()
        {
            var ended = new List<string>();
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                ActiveReward reward = _active[i];
                if (!reward.Def.Timed) continue;
                if (reward.WavesLeft <= 1)
                {
                    _active.RemoveAt(i);
                    ended.Add(reward.Def.Id);
                }
                else _active[i] = new ActiveReward(reward.Def, reward.Stacks, reward.WavesLeft - 1);
            }
            if (ended.Count > 0 || HasTimed()) Recompute();
            ended.Reverse();
            return ended;
        }

        private bool Hold(RewardDef def, int stacks)
        {
            var held = new ActiveReward(def, stacks, def.Waves);
            int at = _active.FindIndex(r => r.Def.Id == def.Id);
            if (at >= 0) _active[at] = held;
            else _active.Add(held);
            Recompute();
            return true;
        }

        private void Drop(string id)
        {
            if (_active.RemoveAll(r => r.Def.Id == id) > 0) Recompute();
        }

        private bool HasTimed()
        {
            foreach (ActiveReward reward in _active)
                if (reward.Def.Timed) return true;
            return false;
        }

        private void Recompute()
        {
            var m = new RewardModifiers();
            float damage = 0f, volley = 0f, discount = 1f;
            foreach (ActiveReward reward in _active)
            {
                RewardDef d = reward.Def;
                float v = d.Value * reward.Stacks;
                switch (d.Effect)
                {
                    case RewardEffect.TowerDamage: damage += v; break;
                    case RewardEffect.TowerRange: m.RangeFactor += v; break;
                    case RewardEffect.FireRate: m.FireRateFactor += v; break;
                    case RewardEffect.FireArrows: m.BurnPerSecond += v; m.BurnSeconds = Math.Max(m.BurnSeconds, d.Value2); break;
                    case RewardEffect.Splash: m.SplashFraction += v; m.SplashRadius = Math.Max(m.SplashRadius, d.Value2); break;
                    case RewardEffect.Piercing:
                        m.PierceBonus += v;
                        foreach (string type in d.UnitTypes) m.PierceTypes.Add(type);
                        break;
                    case RewardEffect.DoubleShot:
                        int level = (int)d.Value;
                        m.DoubleShotFromLevel = m.DoubleShotFromLevel == 0 ? level : Math.Min(m.DoubleShotFromLevel, level);
                        break;
                    case RewardEffect.FlankBonus: m.FlankBonusAdd += v; break;
                    case RewardEffect.WallHealth: m.WallHealthFactor += v; break;
                    case RewardEffect.GateHealth: m.GateHealthFactor += v; break;
                    case RewardEffect.Gatehouse:
                        m.GatehouseHealthAdd += v;
                        m.GatehouseFireBonusAdd += d.Value2 * reward.Stacks;
                        break;
                    case RewardEffect.BatterBonus: m.BatterBonusAdd += v; break;
                    case RewardEffect.KeepHealth: m.KeepHealthPerStoreyAdd += v; break;
                    case RewardEffect.ClimbLimit: m.ClimbLimit = Math.Min(m.ClimbLimit, (int)d.Value); break;
                    case RewardEffect.WaveIncome: m.WaveIncomeAdd += (int)Math.Round(v); break;
                    case RewardEffect.Interest: m.InterestFraction += v; break;
                    case RewardEffect.RepairDiscount: discount = Math.Min(discount, 1f - Math.Min(1f, d.Value)); m.RepairFactor = discount; break;
                    case RewardEffect.HouseDiscount: m.HouseCostFactor = Math.Min(m.HouseCostFactor, 1f - Math.Min(1f, d.Value)); break;
                    case RewardEffect.RerollDiscount:
                        m.FreeRerolls += (int)Math.Round(v);
                        m.RerollDiscount = Math.Max(m.RerollDiscount, Math.Min(1f, d.Value2));
                        break;
                    case RewardEffect.SlowUnits: m.UnitSpeedFactor *= 1f - Math.Min(1f, d.Value); break;
                    case RewardEffect.DoubleDamage: volley += v; break;
                    case RewardEffect.FreeRepair: m.FreeRepair = true; break;
                }
            }
            m.DamageFactor = (1f + damage) * (1f + volley);
            _modifiers = m;
            Changed?.Invoke();
        }
    }

    /// <summary>
    /// Story 083: what a survived Siege wave pays, in the order <see cref="SiegeDirector"/> runs it before the timed rewards count
    /// down. The free-repair reward first mends everything damaged (rubble stays rubble); then a boss wave's challenge bonus lands
    /// (story 085), and last the wave income, with the income rewards and the interest on the credits held before it, the bonus
    /// included.
    /// </summary>
    public static class WaveRewardPay
    {
        /// <summary>
        /// Repair and pay for a survived wave; returns the income added (0 without a ledger). <paramref name="challenge"/> is the
        /// wave's, or null; it is settled on <paramref name="castle"/> (<see cref="BossChallenge.Settle"/>) and is not part of the
        /// returned income.
        /// </summary>
        public static int Pay(HealthModel health, CreditLedger ledger, RunRewards rewards, BossChallenge challenge = null,
            CastleArchitect.Building.VertexCastleState castle = null)
        {
            RewardModifiers mods = rewards?.Modifiers;
            if (mods != null && mods.FreeRepair && health != null)
                foreach (CastleArchitect.DualGrid.VertexAddress vertex in new List<CastleArchitect.DualGrid.VertexAddress>(health.DamagedVertices))
                    health.Repair(vertex);
            challenge?.Settle(castle, ledger);
            if (ledger == null) return 0;
            int income = rewards == null ? ledger.Economy.WaveIncome : rewards.WaveIncome(ledger.Economy.WaveIncome, ledger.Credits);
            ledger.AddCredits(income);
            return income;
        }
    }
}
