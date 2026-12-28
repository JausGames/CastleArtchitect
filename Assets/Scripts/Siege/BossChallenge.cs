using System;
using System.Collections.Generic;
using CastleArchitect.Building;
using CastleArchitect.DualGrid;

namespace CastleArchitect.Siege
{
    /// <summary>The challenges a boss wave can carry (story 085, <c>design/game-brief.md</c> item 41).</summary>
    public enum ChallengeKind
    {
        /// <summary>Kill every enemy of the wave within <c>kill_seconds</c> of Test starting.</summary>
        KillInTime,
        /// <summary>No tower block standing when Test starts is destroyed.</summary>
        LoseNoTower,
        /// <summary>No house block standing when Test starts is destroyed.</summary>
        LoseNoHouse
    }

    /// <summary>How the challenge of a survived boss wave ended: what the Review report says (story 085).</summary>
    public readonly struct ChallengeResult
    {
        /// <summary>The challenge.</summary>
        public ChallengeKind Kind { get; }

        /// <summary>Whether it was met.</summary>
        public bool Met { get; }

        /// <summary>Credits paid for it; 0 when missed.</summary>
        public int Bonus { get; }

        /// <summary>Make a result.</summary>
        public ChallengeResult(ChallengeKind kind, bool met, int bonus)
        {
            Kind = kind;
            Met = met;
            Bonus = bonus;
        }
    }

    /// <summary>
    /// The optional challenge of one boss wave (story 085), made when Test starts and settled once, when the wave is survived.
    /// A wave the keep does not survive is never settled, so it pays nothing. Plain C#.
    /// <para>Which challenge a boss wave carries (<see cref="Draw"/>): the run seed and wave number give an order of the three
    /// kinds, and the first one the castle can still fail wins. The order never changes, so editing the castle during Build does
    /// not re-roll it; it can only move the draw along the order when the last tower or house goes, or back when one is built.</para>
    /// </summary>
    public sealed class BossChallenge
    {
        private const uint DrawSalt = 0x0085C4A1u; // keeps the draw apart from the wave's side order, shuffled from the same seed

        private readonly List<VertexAddress> _guarded = new List<VertexAddress>(); // the towers or houses that must survive
        private readonly int _enemies;
        private int _kills;
        private float _seconds, _lastKillAt;

        /// <summary>The challenge.</summary>
        public ChallengeKind Kind { get; }

        /// <summary>Seconds <see cref="ChallengeKind.KillInTime"/> allows.</summary>
        public float KillSeconds { get; }

        /// <summary>Credits it pays when met.</summary>
        public int Bonus { get; }

        /// <summary>How it ended; null until <see cref="Settle"/>.</summary>
        public ChallengeResult? Result { get; private set; }

        /// <summary>
        /// Test starts: watch challenge <paramref name="kind"/> over a wave of <paramref name="enemies"/> units on
        /// <paramref name="castle"/> as it stands now.
        /// </summary>
        public BossChallenge(ChallengeKind kind, VertexCastleState castle, int enemies, float killSeconds, int bonus)
        {
            if (castle == null) throw new ArgumentNullException(nameof(castle));
            Kind = kind;
            _enemies = enemies;
            KillSeconds = killSeconds;
            Bonus = bonus;
            if (kind == ChallengeKind.KillInTime) return;
            CellShape shape = ShapeOf(kind);
            foreach (KeyValuePair<VertexAddress, BlockRecord> block in castle.Blocks)
                if (castle.Classify(block.Key) == shape) _guarded.Add(block.Key);
        }

        /// <summary>The order this run and wave prefer the challenges in: the same for the same two numbers, whatever the castle.</summary>
        public static IReadOnlyList<ChallengeKind> DrawOrder(int runSeed, int wave)
        {
            var order = new[] { ChallengeKind.KillInTime, ChallengeKind.LoseNoTower, ChallengeKind.LoseNoHouse };
            // A small fixed mix, so the order is the same on every platform and Unity version.
            uint z = unchecked((uint)WaveGenerator.StreamSeed(runSeed, wave) ^ DrawSalt);
            z = unchecked((z ^ (z >> 16)) * 0x85EBCA6Bu);
            z = unchecked((z ^ (z >> 13)) * 0xC2B2AE35u);
            z ^= z >> 16;
            for (int i = order.Length - 1; i > 0; i--)
            {
                int pick = (int)(z % (uint)(i + 1));
                (order[i], order[pick]) = (order[pick], order[i]);
                z /= (uint)(i + 1);
            }
            return order;
        }

        /// <summary>
        /// Whether <paramref name="kind"/> can be failed on <paramref name="castle"/>: the kill timer always; losing no tower or
        /// house only when the castle has one.
        /// </summary>
        public static bool CanFail(ChallengeKind kind, VertexCastleState castle)
        {
            if (castle == null) throw new ArgumentNullException(nameof(castle));
            if (kind == ChallengeKind.KillInTime) return true;
            CellShape shape = ShapeOf(kind);
            foreach (KeyValuePair<VertexAddress, BlockRecord> block in castle.Blocks)
                if (castle.Classify(block.Key) == shape) return true;
            return false;
        }

        /// <summary>The challenge of boss wave number <paramref name="wave"/> (from 1): the first of <see cref="DrawOrder"/> that can be failed.</summary>
        public static ChallengeKind Draw(int runSeed, int wave, VertexCastleState castle)
        {
            foreach (ChallengeKind kind in DrawOrder(runSeed, wave))
                if (CanFail(kind, castle)) return kind;
            return ChallengeKind.KillInTime; // not reached: the kill timer can always be failed
        }

        /// <summary>Let <paramref name="deltaTime"/> seconds of the wave pass.</summary>
        public void Tick(float deltaTime) => _seconds += deltaTime;

        /// <summary>A unit of the wave was killed. One that leaves the field another way is not a kill.</summary>
        public void EnemyKilled()
        {
            _kills++;
            _lastKillAt = _seconds;
        }

        /// <summary>
        /// The wave was survived: judge the challenge on <paramref name="castle"/> as the wave left it and, when met, pay
        /// <see cref="Bonus"/> into <paramref name="ledger"/>. Only the first call judges and pays; later calls return its result.
        /// </summary>
        public ChallengeResult Settle(VertexCastleState castle, CreditLedger ledger)
        {
            if (Result.HasValue) return Result.Value;
            if (castle == null) throw new ArgumentNullException(nameof(castle));
            if (ledger == null) throw new ArgumentNullException(nameof(ledger));
            bool met = IsMet(castle);
            int paid = met ? Bonus : 0;
            ledger.AddCredits(paid);
            var result = new ChallengeResult(Kind, met, paid);
            Result = result;
            return result;
        }

        private bool IsMet(VertexCastleState castle)
        {
            if (Kind == ChallengeKind.KillInTime) return _kills >= _enemies && _lastKillAt <= KillSeconds;
            // Destroyed is gone: a damaged block, or one that only changed shape when a neighbour fell, still stands.
            foreach (VertexAddress block in _guarded)
                if (!castle.Contains(block)) return false;
            return true;
        }

        private static CellShape ShapeOf(ChallengeKind kind) =>
            kind == ChallengeKind.LoseNoTower ? CellShape.Tower : CellShape.House;
    }
}
