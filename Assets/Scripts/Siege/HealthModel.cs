using System;
using System.Collections.Generic;
using CastleArchitect.Building;
using CastleArchitect.DualGrid;

namespace CastleArchitect.Siege
{
    /// <summary>
    /// Health of every block and the keep on the dual grid (story 037, <c>design/game-brief.md</c> MVP feature 6). Plain C#,
    /// driven by <see cref="Damage"/>. Health is stored as the remaining fraction, so a block that changes shape keeps its
    /// proportion of damage. A destroyed block, and any block stacked on it, is removed through the same
    /// <see cref="VertexCastleState"/> edit path as a siege demolition (<see cref="VertexCastleState.TryDemolish"/>, no undo
    /// entry). A gate is not a block but an inferred shape, so a destroyed gate takes the walls that frame it with it,
    /// which dissolves the gate. Either way the castle events fire, so the enemy path re-resolves. Rebuilding a block
    /// (a different record at its vertex) restores it to full health and clears its breach. Nothing else restores health:
    /// Review heals nothing, except <see cref="ResetAll"/> after a restore and the player's own <see cref="Repair"/> and
    /// <see cref="ClearRubble"/> between waves (story 082), which raise <see cref="HealthChanged"/> so the damage marks go.
    /// </summary>
    public sealed class HealthModel : IDisposable
    {
        private readonly VertexCastleState _castle;
        private readonly HealthSettings _settings;
        // The record a damaged block had when it was hurt: a different record later means it was rebuilt. A stair (story 020)
        // or drawbridge (story 029) has no record, so its shape is kept: a gate or column that takes its point later does not inherit
        // its damage, nor it theirs. Empty for everything else.
        private readonly Dictionary<VertexAddress, (float Fraction, BlockRecord Record, CellShape Derived)> _remaining =
            new Dictionary<VertexAddress, (float, BlockRecord, CellShape)>();
        private readonly Dictionary<VertexAddress, CellShape> _breaches = new Dictionary<VertexAddress, CellShape>(); // with what stood there
        private VertexAddress _keepVertex;
        private float _keepFraction = 1f;
        private int _keepStoreys = 1;

        /// <summary>Raised when what a vertex should look like changed: damaged, destroyed, repaired or cleared.</summary>
        public event Action<VertexAddress> HealthChanged;

        /// <summary>Raised once when damage destroys a block or gate, after the castle was edited.</summary>
        public event Action<VertexAddress> VertexDestroyed;

        /// <summary>Raised once when the keep's health reaches zero.</summary>
        public event Action KeepDestroyed;

        /// <summary>Ground-level vertices where a block or gate was destroyed and not yet rebuilt. These are the visible breaches.</summary>
        public IReadOnlyCollection<VertexAddress> Breaches => _breaches.Keys;

        /// <summary>Whether a vertex is the breach of a fallen tower (story 045).</summary>
        public bool IsFallenTower(VertexAddress vertex) => _breaches.TryGetValue(vertex, out CellShape shape) && shape == CellShape.Tower;

        /// <summary>Story 077: whether a vertex is the rubble of a broken house, over which smoke rises during the wave.</summary>
        public bool IsFallenHouse(VertexAddress vertex) => _breaches.TryGetValue(vertex, out CellShape shape) && shape == CellShape.House;

        /// <summary>Every vertex whose look differs from undamaged: damaged blocks, breaches, and the keep.</summary>
        public IEnumerable<VertexAddress> AffectedVertices
        {
            get
            {
                foreach (VertexAddress vertex in _remaining.Keys) yield return vertex;
                foreach (VertexAddress vertex in _breaches.Keys) yield return vertex;
                yield return _castle.KeepVertex;
            }
        }

        /// <summary>The keep's current health, zero to <see cref="KeepMaxHealth"/>.</summary>
        public float KeepHealth => _keepFraction * KeepMaxHealth;

        /// <summary>The keep's full health now: <c>health.keep</c> plus <c>keep_health_per_storey</c> for each storey above the first (story 023).</summary>
        public float KeepMaxHealth => _settings.Keep.MaxHealthFor(_settings.HealthFor(CellShape.Keep), _keepStoreys) +
            (Rewards?.KeepHealthPerStoreyAdd ?? 0f) * Math.Max(0, _keepStoreys - 1); // story 083: a reward adds per storey above the first

        /// <summary>
        /// The keep's storeys, derived from the castle (<see cref="KeepSettings.StoreysOf"/>) each time its blocks change, so undo,
        /// redo and loading follow without history. Already current when <see cref="VertexCastleState.StateChanged"/> is raised.
        /// </summary>
        public int KeepStoreys => _keepStoreys;

        /// <summary>The growth rule and its data (<c>keep_storey_blocks</c>, <c>keep_max_storeys</c>, <c>keep_health_per_storey</c>).</summary>
        public KeepSettings KeepRules => _settings.Keep;

        /// <summary>Follow <paramref name="castle"/> for edits that reset health.</summary>
        public HealthModel(VertexCastleState castle, HealthSettings settings)
        {
            _castle = castle ?? throw new ArgumentNullException(nameof(castle));
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _keepVertex = castle.KeepVertex;
            _keepStoreys = _settings.Keep.StoreysOf(castle);
            _castle.CellsChanged += OnCellsChanged;
            _castle.SetBatter(_settings.Batter); // story 019: the castle owns the rule's data, so the view and this model agree
        }

        /// <summary>Stop following the castle.</summary>
        public void Dispose() => _castle.CellsChanged -= OnCellsChanged;

        /// <summary>
        /// Full health of whatever the vertex holds now (shape-dependent); zero for empty ground. A battered ground-level block
        /// has <c>batter_health_bonus</c> more (story 019). The remaining health is a fraction, so it keeps its damage when the
        /// batter comes or goes.
        /// </summary>
        public float MaxHealthOf(VertexAddress vertex) =>
            vertex.Equals(_castle.KeepVertex) ? KeepMaxHealth : MaxHealthFor(vertex, _castle.Classify(vertex));

        private float MaxHealthFor(VertexAddress vertex, CellShape shape)
        {
            RewardModifiers rewards = Rewards;
            float health = _settings.HealthFor(shape);
            if (rewards != null)
            {
                if (shape == CellShape.Wall) health *= rewards.WallHealthFactor;
                else if (shape == CellShape.Gate || shape == CellShape.Drawbridge) health *= rewards.GateHealthFactor;
                else if (shape == CellShape.Gatehouse) health += rewards.GatehouseHealthAdd;
            }
            float batter = vertex.Level == 0 && _castle.IsBattered(vertex.VertexIndex)
                ? 1f + _settings.Batter.HealthBonus + (rewards?.BatterBonusAdd ?? 0f) : 1f;
            return health * batter;
        }

        /// <summary>
        /// Story 083: what the active rewards add to full health (walls, gates, gatehouses, the battered base, the keep's storeys); null
        /// for none. Remaining health is a fraction, so a piece keeps its damage when its full health changes.
        /// </summary>
        public RewardModifiers Rewards { get; set; }

        /// <summary>Remaining health fraction of a vertex, 1 when undamaged.</summary>
        public float FractionAt(VertexAddress vertex)
        {
            if (vertex.Equals(_castle.KeepVertex)) return _keepFraction;
            return _remaining.TryGetValue(vertex, out var entry) ? entry.Fraction : 1f;
        }

        /// <summary>Current health of whatever the vertex holds.</summary>
        public float HealthOf(VertexAddress vertex) => FractionAt(vertex) * MaxHealthOf(vertex);

        /// <summary>The damage look of a vertex: a breach if it was destroyed, otherwise by remaining health.</summary>
        public DamageTier TierAt(VertexAddress vertex) =>
            _breaches.ContainsKey(vertex) ? DamageTier.Breach : _settings.TierOf(FractionAt(vertex));

        /// <summary>
        /// Hit the thing an enemy is attacking at grid vertex <paramref name="vertexIndex"/>: the keep if it stands there,
        /// otherwise the ground-level block (or gate) of the vertex. Returns whether it was destroyed.
        /// </summary>
        public bool DamageAt(int vertexIndex, float amount) =>
            Damage(vertexIndex == _castle.KeepVertex.VertexIndex ? _castle.KeepVertex
                : new VertexAddress(vertexIndex, 0), amount);

        /// <summary>Deal damage to a vertex. Empty vertices take none. Returns whether it was destroyed.</summary>
        public bool Damage(VertexAddress vertex, float amount)
        {
            if (vertex.Equals(_castle.KeepVertex)) return DamageKeep(amount);
            CellShape shape = _castle.Classify(vertex);
            float maxHealth = MaxHealthFor(vertex, shape);
            if (maxHealth <= 0f) return false;

            float fraction = FractionAt(vertex) - amount / maxHealth;
            if (fraction > 0f)
            {
                _castle.TryGetBlock(vertex, out BlockRecord record);
                _remaining[vertex] = (fraction, record, shape == CellShape.Stair || shape == CellShape.Drawbridge ? shape : CellShape.Empty);
                HealthChanged?.Invoke(vertex);
                return false;
            }
            Destroy(vertex, shape);
            return true;
        }

        /// <summary>
        /// Story 082: every point that stands damaged now, keep included: what <see cref="Repair"/> can mend. Breaches are not
        /// here: they are rubble (<see cref="Breaches"/>).
        /// </summary>
        public IEnumerable<VertexAddress> DamagedVertices
        {
            get
            {
                foreach (VertexAddress vertex in _remaining.Keys) yield return vertex;
                if (_keepFraction > 0f && _keepFraction < 1f) yield return _castle.KeepVertex;
            }
        }

        /// <summary>Story 082: whether <paramref name="vertex"/> stands with less than full health (and is not destroyed).</summary>
        public bool IsDamaged(VertexAddress vertex) =>
            vertex.Equals(_castle.KeepVertex) ? _keepFraction > 0f && _keepFraction < 1f : _remaining.ContainsKey(vertex);

        /// <summary>Story 082: whether <paramref name="vertex"/> is rubble: a ground point whose block or gate was destroyed.</summary>
        public bool IsRubble(VertexAddress vertex) => _breaches.ContainsKey(vertex);

        /// <summary>
        /// Story 082: what the damaged thing at <paramref name="vertex"/> is now, for its repair price: the keep, or the shape
        /// the castle infers there (a stair or drawbridge keeps the shape it was hurt as).
        /// </summary>
        public CellShape ShapeAt(VertexAddress vertex)
        {
            if (vertex.Equals(_castle.KeepVertex)) return CellShape.Keep;
            if (_remaining.TryGetValue(vertex, out var entry) && entry.Derived != CellShape.Empty) return entry.Derived;
            return _castle.Classify(vertex);
        }

        /// <summary>
        /// Story 082: put the damaged thing at <paramref name="vertex"/> back to full health. The castle does not change and
        /// nothing is paid here (the caller pays). Returns false when it was not damaged.
        /// </summary>
        public bool Repair(VertexAddress vertex)
        {
            if (!IsDamaged(vertex)) return false;
            if (vertex.Equals(_castle.KeepVertex))
            {
                RestoreKeep();
                return true;
            }
            _remaining.Remove(vertex);
            HealthChanged?.Invoke(vertex);
            return true;
        }

        /// <summary>
        /// Story 082: clear the rubble of a destroyed block or gate at <paramref name="vertex"/>, for free: the breach and its
        /// marks go and the point is bare ground. Returns false when there was no rubble.
        /// </summary>
        public bool ClearRubble(VertexAddress vertex)
        {
            if (!_breaches.Remove(vertex)) return false;
            HealthChanged?.Invoke(vertex);
            return true;
        }

        /// <summary>Give the keep full health again (after a lost wave, so the next wave is not lost at once).</summary>
        public void RestoreKeep()
        {
            _keepFraction = 1f;
            HealthChanged?.Invoke(_castle.KeepVertex);
        }

        private bool DamageKeep(float amount)
        {
            if (_keepFraction <= 0f) return false;
            _keepFraction -= amount / KeepMaxHealth;
            if (_keepFraction > 0f)
            {
                HealthChanged?.Invoke(_keepVertex);
                return false;
            }
            _keepFraction = 0f;
            HealthChanged?.Invoke(_keepVertex);
            KeepDestroyed?.Invoke();
            return true;
        }

        private void Destroy(VertexAddress vertex, CellShape shape)
        {
            _remaining.Remove(vertex);
            if (shape == CellShape.Column)
            {
                // A column is broken for the rest of the siege, and what it held beyond reach falls (story 040 AC-9).
                _castle.BreakColumn(vertex.VertexIndex);
            }
            else if (shape == CellShape.Stair) _castle.BreakStair(vertex.VertexIndex); // story 020: broken for the rest of the siege
            else if (shape == CellShape.Drawbridge) _castle.BreakDrawbridge(vertex.VertexIndex); // story 029: it falls across the water
            else if (shape == CellShape.Gatehouse)
            {
                // A gatehouse's frame is its two wall points, whatever the shape of their stacks (a tower stack is part of it).
                VertexClassifier.TryGetGatehouse(_castle, vertex, out int wallA, out int wallB, out _, out _);
                RemoveStack(new VertexAddress(wallA, 0));
                RemoveStack(new VertexAddress(wallB, 0));
            }
            else if (shape == CellShape.Gate)
            {
                // A gate is the gap between two walls, not a block: its frame falls and the gap opens.
                var frame = new List<int>();
                foreach (int neighbor in _castle.Topology.GetVertexNeighbors(vertex.VertexIndex))
                    if (_castle.Classify(new VertexAddress(neighbor, 0)) == CellShape.Wall) frame.Add(neighbor);
                foreach (int wall in frame) RemoveStack(new VertexAddress(wall, 0));
            }
            else RemoveStack(vertex);
            _castle.CollapseUnsupported(); // blocks that lost what held them up fall too, repeating until stable
            // The castle edits above cleared entries through OnCellsChanged; the breach is recorded after them.
            // A fallen drawbridge is no breach: it lies on the water, and nothing can be rebuilt there.
            if (vertex.Level == 0 && shape != CellShape.Drawbridge) _breaches[vertex] = shape;
            HealthChanged?.Invoke(vertex);
            VertexDestroyed?.Invoke(vertex);
        }

        // A block cannot hold up what stands on it: the whole stack above comes down, top first, without touching the
        // player's undo history. The keep is protected by VertexCastleState.TryDemolish and stays where it is.
        private void RemoveStack(VertexAddress vertex)
        {
            int top = vertex.Level;
            while (top + 1 < _castle.LevelCap && _castle.Contains(new VertexAddress(vertex.VertexIndex, top + 1))) top++;
            for (int level = top; level >= vertex.Level; level--)
                _castle.TryDemolish(new VertexAddress(vertex.VertexIndex, level));
        }

        /// <summary>
        /// Forget all damage and breaches and give the keep full health. Used after the castle is restored to its
        /// pre-wave snapshot, which fixes the blocks but not the health of blocks that were only damaged.
        /// </summary>
        public void ResetAll()
        {
            var changed = new List<VertexAddress>(_remaining.Keys);
            changed.AddRange(_breaches.Keys);
            changed.Add(_castle.KeepVertex);
            _remaining.Clear();
            _breaches.Clear();
            _keepFraction = 1f;
            foreach (VertexAddress vertex in changed) HealthChanged?.Invoke(vertex);
        }

        /// <summary>The keep's remaining health as a fraction of its full health (story 086 saves it).</summary>
        public float KeepFraction => _keepFraction;

        /// <summary>
        /// Story 086: every damaged block, gate or column still standing, with its remaining fraction and, for a stair or
        /// drawbridge, the shape it was hurt as (<see cref="CellShape.Empty"/> for everything else).
        /// </summary>
        public IEnumerable<(VertexAddress Vertex, float Fraction, CellShape Derived)> DamageEntries
        {
            get
            {
                foreach (KeyValuePair<VertexAddress, (float Fraction, BlockRecord Record, CellShape Derived)> entry in _remaining)
                    yield return (entry.Key, entry.Value.Fraction, entry.Value.Derived);
            }
        }

        /// <summary>Story 086: every rubble point (<see cref="Breaches"/>) with what stood there.</summary>
        public IEnumerable<KeyValuePair<VertexAddress, CellShape>> RubbleEntries => _breaches;

        /// <summary>
        /// Story 086: put a saved run's damage back on the castle as it stands now (restore the castle first): the damaged
        /// pieces, the rubble and the keep's health. Everything held before is forgotten. Raises <see cref="HealthChanged"/>
        /// for every point whose look may differ, so the damage marks follow.
        /// </summary>
        public void RestoreState(IEnumerable<(VertexAddress Vertex, float Fraction, CellShape Derived)> damage,
            IEnumerable<KeyValuePair<VertexAddress, CellShape>> rubble, float keepFraction)
        {
            var changed = new HashSet<VertexAddress>(_remaining.Keys);
            changed.UnionWith(_breaches.Keys);
            _remaining.Clear();
            _breaches.Clear();
            foreach ((VertexAddress vertex, float fraction, CellShape derived) in damage ?? Array.Empty<(VertexAddress, float, CellShape)>())
            {
                // The record is the block standing now, as Damage takes it: a column or gate has none.
                _castle.TryGetBlock(vertex, out BlockRecord record);
                _remaining[vertex] = (fraction, record, derived);
                changed.Add(vertex);
            }
            foreach (KeyValuePair<VertexAddress, CellShape> breach in rubble ?? Array.Empty<KeyValuePair<VertexAddress, CellShape>>())
            {
                _breaches[breach.Key] = breach.Value;
                changed.Add(breach.Key);
            }
            _keepVertex = _castle.KeepVertex;
            _keepFraction = Math.Min(1f, Math.Max(0f, keepFraction));
            changed.Add(_keepVertex);
            foreach (VertexAddress vertex in changed) HealthChanged?.Invoke(vertex);
        }

        private CellShape DerivedAt(VertexAddress vertex) => _castle.IsStair(vertex) ? CellShape.Stair
            : _castle.IsDrawbridge(vertex) ? CellShape.Drawbridge : CellShape.Empty;

        // Follows the castle through the vertices the changed cells touch: a damaged block whose record changed or went was
        // rebuilt or removed; a breach is cleared once something stands there again (or the gate re-forms, or the stair does after the siege).
        private void OnCellsChanged(IReadOnlyList<DualCellAddress> cells)
        {
            // Story 023: the storeys follow the blocks; health is a fraction, so the remaining proportion carries over.
            _keepStoreys = _settings.Keep.StoreysOf(_castle);
            var touched = new HashSet<VertexAddress>();
            foreach (DualCellAddress cell in cells)
                foreach (int corner in _castle.Topology.GetCorners(cell.QuadIndex))
                    touched.Add(new VertexAddress(corner, cell.Level));
            foreach (VertexAddress vertex in touched)
            {
                bool cleared = false;
                if (_remaining.TryGetValue(vertex, out var entry))
                {
                    bool same = _castle.TryGetBlock(vertex, out BlockRecord now)
                        ? now.TypeId == entry.Record.TypeId && now.ColorIndex == entry.Record.ColorIndex
                        // A damaged column or gate has no record; a gate keeps its damage while it stays a gate or gatehouse
                        // (story 017: a gatehouse that loses a tower is a gate again, with the same damage fraction).
                        : entry.Record.TypeId == null && entry.Derived == DerivedAt(vertex) && (entry.Derived != CellShape.Empty ||
                            _castle.IsColumn(vertex) || VertexClassifier.IsGateway(_castle.Classify(vertex)));
                    if (!same) cleared = _remaining.Remove(vertex);
                }
                if (_breaches.ContainsKey(vertex) &&
                    (_castle.Contains(vertex) || _castle.IsStair(vertex) || VertexClassifier.IsGateway(_castle.Classify(vertex)) ||
                        (vertex.Level == 0 && _castle.IsWater(vertex.VertexIndex)))) // dug away (story 029)
                    cleared |= _breaches.Remove(vertex);
                if (cleared) HealthChanged?.Invoke(vertex);
            }
            if (_castle.KeepVertex.Equals(_keepVertex)) return;
            // The keep was moved: it is a fresh keep with full health.
            VertexAddress previous = _keepVertex;
            _keepVertex = _castle.KeepVertex;
            _keepFraction = 1f;
            HealthChanged?.Invoke(previous);
            HealthChanged?.Invoke(_keepVertex);
        }
    }
}
