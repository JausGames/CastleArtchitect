using System;
using System.Collections.Generic;
using CastleArchitect.Building;
using CastleArchitect.DualGrid;

namespace CastleArchitect.Siege
{
    /// <summary>
    /// What the player can do about damage between Siege waves (story 082, brief item 38). Plain C#, one per run. A damaged
    /// piece is repaired back to full health for <see cref="RepairRule.Cost"/>, paid from the <see cref="CreditLedger"/>;
    /// rubble is cleared for free. Rebuilding on rubble is an ordinary placement through the ledger at full price, because
    /// what the siege destroyed was forgotten when the wave ended (<see cref="CreditLedger.MarkWaveFaced"/>). Repairs change
    /// no block and are not on the castle's undo history. The caller decides when mending is allowed (never during a wave).
    /// Story 078: in Sandbox there is no ledger, and every repair is free.
    /// </summary>
    public sealed class BetweenWaves
    {
        private readonly HealthModel _health;
        private readonly CreditLedger _ledger;

        /// <summary>
        /// Mend the damage <paramref name="health"/> tracks, paying from <paramref name="ledger"/>; null makes every repair free
        /// (Sandbox, story 078).
        /// </summary>
        public BetweenWaves(HealthModel health, CreditLedger ledger)
        {
            _health = health ?? throw new ArgumentNullException(nameof(health));
            _ledger = ledger;
        }

        /// <summary>The ledger repairs are paid from; null when repairs are free (Sandbox).</summary>
        public CreditLedger Ledger => _ledger;

        /// <summary>Points that stand damaged now, keep included.</summary>
        public int DamagedCount
        {
            get
            {
                int count = 0;
                foreach (VertexAddress _ in _health.DamagedVertices) count++;
                return count;
            }
        }

        /// <summary>Rubble points: destroyed blocks and gates not yet cleared or rebuilt.</summary>
        public int RubbleCount => _health.Breaches.Count;

        /// <summary>Whether anything is damaged or left as rubble.</summary>
        public bool HasWork => DamagedCount > 0 || RubbleCount > 0;

        /// <summary>The repair price of <paramref name="vertex"/>: 0 when it is not damaged (or repairs free, like a gate).</summary>
        public int RepairPrice(VertexAddress vertex) => !_health.IsDamaged(vertex) || _ledger == null ? 0
            : RepairRule.Cost(_ledger.Economy, _health.ShapeAt(vertex), vertex.Level, _health.FractionAt(vertex));

        /// <summary>The price of repairing every damaged point at once.</summary>
        public int RepairAllPrice()
        {
            int total = 0;
            foreach (VertexAddress vertex in _health.DamagedVertices) total += RepairPrice(vertex);
            return total;
        }

        /// <summary>
        /// Repair <paramref name="vertex"/> to full health and pay its <see cref="RepairPrice"/>. Refused, changing nothing,
        /// when it is not damaged or the credits do not cover it; <paramref name="price"/> is the price either way.
        /// </summary>
        public bool TryRepair(VertexAddress vertex, out int price)
        {
            price = RepairPrice(vertex);
            if (!_health.IsDamaged(vertex) || (_ledger != null && !_ledger.TrySpend(price))) return false;
            _health.Repair(vertex);
            return true;
        }

        /// <summary>
        /// Repair every damaged point for <see cref="RepairAllPrice"/>, all or nothing: refused, changing nothing, when nothing
        /// is damaged or the credits do not cover the whole price. <paramref name="price"/> is that price either way.
        /// </summary>
        public bool TryRepairAll(out int price)
        {
            price = RepairAllPrice();
            var damaged = new List<VertexAddress>(_health.DamagedVertices);
            if (damaged.Count == 0 || (_ledger != null && !_ledger.TrySpend(price))) return false;
            foreach (VertexAddress vertex in damaged) _health.Repair(vertex);
            return true;
        }

        /// <summary>Clear the rubble at <paramref name="vertex"/>, for free. False when there is none.</summary>
        public bool ClearRubble(VertexAddress vertex) => _health.ClearRubble(vertex);

        /// <summary>
        /// What a click of the mend tool acts on, from what the pointer is over: the block a removal would take
        /// (<paramref name="solid"/>) and the free point a placement would fill (<paramref name="empty"/>), either may be null.
        /// The first damaged point or rubble among the block, the ground point under it, the free point and the ground point
        /// under that (damage and rubble live on the ground point of a stack; a gate has no block, so the pointer sees free
        /// ground there). The keep counts wherever it is hit. False when the pointer is over nothing to mend.
        /// </summary>
        public bool TryFindTarget(VertexAddress? solid, VertexAddress? empty, VertexAddress keep, out VertexAddress target)
        {
            foreach (VertexAddress? candidate in new[] { solid, Ground(solid), empty, Ground(empty) })
            {
                if (!candidate.HasValue) continue;
                VertexAddress vertex = candidate.Value.VertexIndex == keep.VertexIndex ? keep : candidate.Value;
                if (!_health.IsDamaged(vertex) && !_health.IsRubble(vertex)) continue;
                target = vertex;
                return true;
            }
            target = default;
            return false;
        }

        private static VertexAddress? Ground(VertexAddress? vertex) =>
            vertex.HasValue ? new VertexAddress(vertex.Value.VertexIndex, 0) : (VertexAddress?)null;
    }
}
