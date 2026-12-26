using System;
using System.Collections.Generic;
using UnityEngine;

namespace CastleArchitect.Siege
{
    /// <summary>
    /// Story 083: the reward rules of tower fire, pulled out of <see cref="TowerFireController"/> so the tests run the very code a
    /// wave runs. Pure and static: positions, stats and modifiers in, numbers and targets out. A null <see cref="RewardModifiers"/>
    /// means no reward (a scene without reward data).
    /// </summary>
    public static class RewardCombat
    {
        /// <summary>Seconds between a tower's shots: one over the fire rate, raised by the fire-rate rewards.</summary>
        public static float FireInterval(float fireRate, RewardModifiers mods) => 1f / (fireRate * (mods?.FireRateFactor ?? 1f));

        /// <summary>
        /// A shot's damage against a unit of <paramref name="unitType"/>: <paramref name="damage"/> (flank and gatehouse bonuses already in)
        /// times the damage rewards, and the piercing reward against the types it names. Armour comes off later, in the unit.
        /// </summary>
        public static float ShotDamage(float damage, RewardModifiers mods, string unitType) =>
            mods == null ? damage : damage * mods.DamageFactorAgainst(unitType);

        /// <summary>Whether a tower <paramref name="heightInBlocks"/> tall shoots a second arrow (the double-shot reward).</summary>
        public static bool ShootsTwice(int heightInBlocks, RewardModifiers mods) =>
            mods != null && mods.DoubleShotFromLevel > 0 && heightInBlocks >= mods.DoubleShotFromLevel;

        /// <summary>The gatehouse towers' damage multiplier: the wave data's bonus plus the gatehouse reward's.</summary>
        public static float GatehouseFireBonus(float baseBonus, RewardModifiers mods) => baseBonus + (mods?.GatehouseFireBonusAdd ?? 0f);

        /// <summary>
        /// The nearest unit within <paramref name="range"/> of <paramref name="from"/> (default when none) and, in
        /// <paramref name="second"/>, the next nearest (default when there is no other): a tower's target and its double shot's.
        /// </summary>
        public static T NearestTwo<T>(IReadOnlyList<T> units, Func<T, Vector3> position, Vector3 from, float range, out T second)
            where T : class
        {
            T nearest = null;
            second = null;
            float best = range * range, secondBest = best;
            foreach (T unit in units)
            {
                float distance = (position(unit) - from).sqrMagnitude;
                if (distance > secondBest) continue;
                if (distance <= best)
                {
                    second = nearest;
                    secondBest = best;
                    nearest = unit;
                    best = distance;
                }
                else
                {
                    second = unit;
                    secondBest = distance;
                }
            }
            return nearest;
        }

        /// <summary>
        /// The units a hit at <paramref name="hitAt"/> splashes (the splash reward): every unit but <paramref name="target"/> within
        /// the reward's radius. Empty without the reward. Each takes <see cref="SplashDamage"/>.
        /// </summary>
        public static List<T> SplashTargets<T>(IReadOnlyList<T> units, Func<T, Vector3> position, T target, Vector3 hitAt,
            RewardModifiers mods) where T : class
        {
            var near = new List<T>();
            if (mods == null || mods.SplashFraction <= 0f || mods.SplashRadius <= 0f) return near;
            float radius2 = mods.SplashRadius * mods.SplashRadius;
            foreach (T unit in units)
                if (!ReferenceEquals(unit, target) && (position(unit) - hitAt).sqrMagnitude <= radius2) near.Add(unit);
            return near;
        }

        /// <summary>What a splashed unit takes from a hit of <paramref name="damage"/>.</summary>
        public static float SplashDamage(float damage, RewardModifiers mods) => mods == null ? 0f : damage * mods.SplashFraction;

        /// <summary>
        /// The hit to deal so a unit with <paramref name="stats"/> loses exactly <paramref name="damage"/> after its armour (fire
        /// arrows ignore armour): <see cref="UnitStats.DamageAfterArmour"/> leaves a hit up to its minimum whole, so only a larger
        /// one gets the armour added back.
        /// </summary>
        public static float ArmourIgnoringHit(UnitStats stats, float damage) =>
            damage <= stats.MinDamageAfterArmour ? damage : damage + stats.Armour;
    }

    /// <summary>
    /// Story 083: the units set alight by fire arrows. A hit lights a unit, or starts its burn again (burns do not pile up); every
    /// tick each burning unit takes the burn for the time passed, until its seconds run out or it dies.
    /// </summary>
    public sealed class BurnTicker<T> where T : class
    {
        private sealed class Burn
        {
            public float PerSecond;
            public float SecondsLeft;
        }

        private readonly Dictionary<T, Burn> _burning = new Dictionary<T, Burn>();
        private readonly List<T> _done = new List<T>();
        private float _sinceTick;

        /// <summary>Units burning now.</summary>
        public int Count => _burning.Count;

        /// <summary>Whether <paramref name="unit"/> is burning.</summary>
        public bool IsBurning(T unit) => _burning.ContainsKey(unit);

        /// <summary>Set <paramref name="unit"/> alight with the fire-arrow reward of <paramref name="mods"/>; nothing without it.</summary>
        public void Ignite(T unit, RewardModifiers mods)
        {
            if (mods == null || mods.BurnPerSecond <= 0f || mods.BurnSeconds <= 0f) return;
            _burning[unit] = new Burn { PerSecond = mods.BurnPerSecond, SecondsLeft = mods.BurnSeconds };
        }

        /// <summary>
        /// Let <paramref name="deltaTime"/> pass. Once <paramref name="tickSeconds"/> have gathered, each burning unit that is
        /// <paramref name="alive"/> takes, through <paramref name="burn"/>, its burn for the time passed (never past its seconds).
        /// </summary>
        public void Tick(float deltaTime, float tickSeconds, Func<T, bool> alive, Action<T, float> burn)
        {
            if (_burning.Count == 0) return;
            _sinceTick += deltaTime;
            if (_sinceTick < tickSeconds) return;
            float elapsed = _sinceTick;
            _sinceTick = 0f;
            _done.Clear();
            foreach (KeyValuePair<T, Burn> entry in _burning)
            {
                if (entry.Key == null || !alive(entry.Key))
                {
                    _done.Add(entry.Key);
                    continue;
                }
                burn(entry.Key, entry.Value.PerSecond * Mathf.Min(elapsed, entry.Value.SecondsLeft));
                entry.Value.SecondsLeft -= elapsed;
                if (entry.Value.SecondsLeft <= 0f || !alive(entry.Key)) _done.Add(entry.Key);
            }
            foreach (T unit in _done) _burning.Remove(unit);
        }

        /// <summary>Put every fire out (the wave ended).</summary>
        public void Clear()
        {
            _burning.Clear();
            _sinceTick = 0f;
        }
    }
}
