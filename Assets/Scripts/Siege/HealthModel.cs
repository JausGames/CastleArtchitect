using System;
using System.Collections.Generic;
using CastleArchitect.Building;

namespace CastleArchitect.Siege
{
    /// <summary>
    /// Health of every block and the keep (Brief MVP feature 6). Plain C#, driven by <see cref="Damage"/>.
    /// Health is stored as the remaining fraction, so a block that changes shape keeps its proportion of damage.
    /// A destroyed block, and any block stacked on it, is removed through the same <see cref="CastleState"/> edit path
    /// as a player edit but without entering the undo history; a destroyed gate is breached. Either way the castle events fire, so the tile solver and the
    /// enemy path re-resolve. Editing a cell (rebuilding it) restores it to full health and clears its breach, free of
    /// charge. Nothing else restores health: Review heals nothing.
    /// </summary>
    public sealed class HealthModel : IDisposable
    {
        private readonly CastleState _castle;
        private readonly HealthSettings _settings;
        private readonly Dictionary<CellAddress, float> _remaining = new Dictionary<CellAddress, float>();
        private readonly HashSet<CellAddress> _breaches = new HashSet<CellAddress>();
        private CellAddress _keepCell;
        private float _keepFraction = 1f;

        /// <summary>Raised when what a cell should look like changed: damaged, destroyed, repaired or cleared.</summary>
        public event Action<CellAddress> HealthChanged;

        /// <summary>Raised once when damage destroys a block or gate, after the castle was edited.</summary>
        public event Action<CellAddress> CellDestroyed;

        /// <summary>Raised once when the keep's health reaches zero.</summary>
        public event Action KeepDestroyed;

        /// <summary>Ground cells where a block or gate was destroyed and not yet rebuilt. These are the visible breaches.</summary>
        public IReadOnlyCollection<CellAddress> Breaches => _breaches;

        /// <summary>Every cell whose look differs from undamaged: damaged cells, breaches, and the keep cell.</summary>
        public IEnumerable<CellAddress> AffectedCells
        {
            get
            {
                foreach (CellAddress cell in _remaining.Keys) yield return cell;
                foreach (CellAddress cell in _breaches) yield return cell;
                yield return _castle.KeepCell;
            }
        }

        /// <summary>The keep's current health, zero to <see cref="KeepMaxHealth"/>.</summary>
        public float KeepHealth => _keepFraction * KeepMaxHealth;

        /// <summary>The keep's full health from data.</summary>
        public float KeepMaxHealth => _settings.HealthFor(CellShape.Keep);

        /// <summary>Follow <paramref name="castle"/> for edits that reset health.</summary>
        public HealthModel(CastleState castle, HealthSettings settings)
        {
            _castle = castle ?? throw new ArgumentNullException(nameof(castle));
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _keepCell = castle.KeepCell;
            _castle.CellsChanged += OnCellsChanged;
        }

        /// <summary>Stop following the castle.</summary>
        public void Dispose() => _castle.CellsChanged -= OnCellsChanged;

        /// <summary>Full health of whatever the cell holds now (shape-dependent, or a support column); zero for empty ground.</summary>
        public float MaxHealthOf(CellAddress cell)
        {
            CellShape shape = _castle.Classify(cell);
            if (shape == CellShape.Empty && _castle.IsColumn(cell)) return _settings.ColumnHealth;
            return _settings.HealthFor(shape);
        }

        /// <summary>Remaining health fraction of a cell, 1 when undamaged.</summary>
        public float FractionAt(CellAddress cell)
        {
            if (cell.Equals(_castle.KeepCell)) return _keepFraction;
            return _remaining.TryGetValue(cell, out float fraction) ? fraction : 1f;
        }

        /// <summary>Current health of whatever the cell holds.</summary>
        public float HealthOf(CellAddress cell) => FractionAt(cell) * MaxHealthOf(cell);

        /// <summary>The damage look of a cell: a breach if it was destroyed, otherwise by remaining health.</summary>
        public DamageTier TierAt(CellAddress cell) =>
            _breaches.Contains(cell) ? DamageTier.Breach : _settings.TierOf(FractionAt(cell));

        /// <summary>
        /// Hit the thing an enemy is attacking in grid quad <paramref name="quadIndex"/>: the keep if it stands there,
        /// otherwise the ground cell (a block, or a gate) on the quad's terrain. Returns whether it was destroyed.
        /// </summary>
        public bool DamageAt(int quadIndex, float amount) =>
            Damage(quadIndex == _castle.KeepCell.QuadIndex ? _castle.KeepCell
                : new CellAddress(quadIndex, _castle.GroundLevel(quadIndex)), amount);

        /// <summary>Deal damage to a cell. Empty cells take none. Returns whether the cell was destroyed.</summary>
        public bool Damage(CellAddress cell, float amount)
        {
            if (cell.Equals(_castle.KeepCell)) return DamageKeep(amount);
            CellShape shape = _castle.Classify(cell);
            float maxHealth = MaxHealthOf(cell);
            if (maxHealth <= 0f) return false;

            float fraction = FractionAt(cell) - amount / maxHealth;
            if (fraction > 0f)
            {
                _remaining[cell] = fraction;
                HealthChanged?.Invoke(cell);
                return false;
            }
            Destroy(cell, shape);
            return true;
        }

        /// <summary>Give the keep full health again (after a lost wave, so the next wave is not lost at once).</summary>
        public void RestoreKeep()
        {
            _keepFraction = 1f;
            HealthChanged?.Invoke(_castle.KeepCell);
        }

        private bool DamageKeep(float amount)
        {
            if (_keepFraction <= 0f) return false;
            _keepFraction -= amount / KeepMaxHealth;
            if (_keepFraction > 0f)
            {
                HealthChanged?.Invoke(_keepCell);
                return false;
            }
            _keepFraction = 0f;
            HealthChanged?.Invoke(_keepCell);
            KeepDestroyed?.Invoke();
            return true;
        }

        private void Destroy(CellAddress cell, CellShape shape)
        {
            _remaining.Remove(cell);
            if (shape == CellShape.Empty) _castle.TryBreakColumn(cell); // a support column: what it held may fall
            else if (shape != CellShape.Gate) RemoveColumn(cell);
            // A wall removed from a line of walls leaves ground that the classifier reads as an implied gate at full
            // health; open it, so a destroyed block is a real breach.
            bool ground = _castle.IsGroundLevel(cell); // on the quad's terrain (story 028)
            if (ground && _castle.IsGate(cell)) _castle.TryBreachGate(cell);
            // The castle edit above cleared this cell's entries through OnCellsChanged; the breach is recorded after it.
            if (ground) _breaches.Add(cell);
            HealthChanged?.Invoke(cell);
            CellDestroyed?.Invoke(cell);
        }

        // A block cannot hold up what stands on it. During the Test phase (columns frozen) the block goes and the reach
        // rule decides what falls with it (story 013). Otherwise the whole stack comes down, top first. Neither touches the
        // player's undo history. The keep is protected by CastleState.TryDemolish and stays where it is.
        private void RemoveColumn(CellAddress cell)
        {
            if (_castle.ColumnsFrozen)
            {
                _castle.TryDemolish(cell);
                _castle.CollapseUnsupported();
                return;
            }
            int top = cell.HeightStep;
            while (top + 1 < _castle.MaximumHeightSteps &&
                   _castle.TryGetBlock(new CellAddress(cell.QuadIndex, top + 1), out _)) top++;
            for (int level = top; level >= cell.HeightStep; level--)
                _castle.TryDemolish(new CellAddress(cell.QuadIndex, level));
        }

        /// <summary>
        /// Forget all damage and breaches and give the keep full health. Used after the castle is restored to its
        /// pre-wave snapshot, which fixes the blocks but not the health of blocks that were only damaged.
        /// </summary>
        public void ResetAll()
        {
            var changed = new List<CellAddress>(_remaining.Keys);
            changed.AddRange(_breaches);
            changed.Add(_castle.KeepCell);
            _remaining.Clear();
            _breaches.Clear();
            _keepFraction = 1f;
            foreach (CellAddress cell in changed) HealthChanged?.Invoke(cell);
        }

        private void OnCellsChanged(IReadOnlyList<CellAddress> cells)
        {
            foreach (CellAddress cell in cells)
                if (_remaining.Remove(cell) | _breaches.Remove(cell)) HealthChanged?.Invoke(cell);
            if (_castle.KeepCell.Equals(_keepCell)) return;
            // The keep was moved: it is a fresh keep with full health.
            CellAddress previous = _keepCell;
            _keepCell = _castle.KeepCell;
            _keepFraction = 1f;
            HealthChanged?.Invoke(previous);
            HealthChanged?.Invoke(_keepCell);
        }
    }
}
