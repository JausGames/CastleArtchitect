using System;
using System.Collections.Generic;
using CastleArchitect.Grid;

namespace CastleArchitect.Building
{
    /// <summary>One grid quad at one vertical height step.</summary>
    public readonly struct CellAddress : IEquatable<CellAddress>
    {
        /// <summary>Index into the source grid's quad list.</summary>
        public int QuadIndex { get; }

        /// <summary>Zero-based vertical layer occupied by a block.</summary>
        public int HeightStep { get; }

        /// <summary>Create a cell address from a quad and layer.</summary>
        public CellAddress(int quadIndex, int heightStep)
        {
            QuadIndex = quadIndex;
            HeightStep = heightStep;
        }

        /// <summary>Compare both quad and height coordinates.</summary>
        public bool Equals(CellAddress other) => QuadIndex == other.QuadIndex && HeightStep == other.HeightStep;
        /// <summary>Compare an object with this address.</summary>
        public override bool Equals(object obj) => obj is CellAddress other && Equals(other);
        /// <summary>Hash the quad and height coordinates.</summary>
        public override int GetHashCode() => unchecked(QuadIndex * 397) ^ HeightStep;
    }

    /// <summary>A block type placed in a particular cell.</summary>
    public readonly struct BlockRecord
    {
        /// <summary>Data-defined identifier from the block palette.</summary>
        public string TypeId { get; }

        /// <summary>Player-selected façade palette index, stored with the block for stable redraws.</summary>
        public int ColorIndex { get; }

        /// <summary>Create a block record from its type identifier.</summary>
        public BlockRecord(string typeId, int colorIndex = 0)
        {
            TypeId = typeId;
            ColorIndex = colorIndex;
        }
    }

    /// <summary>Mutable castle topology with one keep, shared corner occupancy, and exact command undo/redo.</summary>
    public sealed class CastleState
    {
        private readonly struct CornerAddress : IEquatable<CornerAddress>
        {
            public readonly int VertexIndex;
            public readonly int HeightPlane;

            public CornerAddress(int vertexIndex, int heightPlane)
            {
                VertexIndex = vertexIndex;
                HeightPlane = heightPlane;
            }

            public bool Equals(CornerAddress other) => VertexIndex == other.VertexIndex && HeightPlane == other.HeightPlane;
            public override bool Equals(object obj) => obj is CornerAddress other && Equals(other);
            public override int GetHashCode() => unchecked(VertexIndex * 397) ^ HeightPlane;
        }

        private readonly struct Change
        {
            public readonly CellAddress Cell;
            public readonly BlockRecord? Before;
            public readonly BlockRecord? After;

            public Change(CellAddress cell, BlockRecord? before, BlockRecord? after)
            {
                Cell = cell;
                Before = before;
                After = after;
            }
        }

        private sealed class Command
        {
            public readonly Change[] Changes;
            public Command(params Change[] changes) => Changes = changes;
        }

        private readonly GridData _grid;
        private readonly string _keepTypeId;
        private readonly int _maximumHeightSteps;
        private readonly Dictionary<CellAddress, BlockRecord> _blocks = new Dictionary<CellAddress, BlockRecord>();
        private readonly Dictionary<CornerAddress, int> _cornerCounts = new Dictionary<CornerAddress, int>();
        private readonly Dictionary<CellAddress, byte> _cornerMasks = new Dictionary<CellAddress, byte>();
        private readonly Dictionary<CellAddress, CellShape> _shapeCache =
            new Dictionary<CellAddress, CellShape>();
        private readonly QuadTopology _topology;
        private readonly Func<CellAddress, CellOccupant> _occupancy;
        private readonly Stack<Command> _undo = new Stack<Command>();
        private readonly Stack<Command> _redo = new Stack<Command>();
        private readonly HashSet<CellAddress> _breachedGates = new HashSet<CellAddress>();
        private Dictionary<CellAddress, Change> _strokeChanges;
        private CellAddress _keepCell;

        /// <summary>Raised after a placement, removal, undo, or redo changes blocks or corner occupancy.</summary>
        public event Action StateChanged;

        /// <summary>The exact edited cells, so local solvers need not scan the whole castle per paint step.</summary>
        public event Action<IReadOnlyList<CellAddress>> CellsChanged;

        /// <summary>All placed blocks, keyed by quad and height. Enumerate to render the castle.</summary>
        public IEnumerable<KeyValuePair<CellAddress, BlockRecord>> Blocks => _blocks;

        /// <summary>The unique keep's current cell.</summary>
        public CellAddress KeepCell => _keepCell;

        /// <summary>Stable type identifier of the singular keep.</summary>
        public string KeepTypeId => _keepTypeId;

        /// <summary>Maximum number of buildable levels from the configured build data.</summary>
        public int MaximumHeightSteps => _maximumHeightSteps;

        /// <summary>Create a castle on a quad grid and seed its mandatory keep at height zero.</summary>
        public CastleState(GridData grid, string keepTypeId, int initialKeepQuad, BuildSettings settings = null)
        {
            _grid = grid ?? throw new ArgumentNullException(nameof(grid));
            _maximumHeightSteps = (settings ?? new BuildSettings()).HeightStepCount;
            _keepTypeId = string.IsNullOrWhiteSpace(keepTypeId)
                ? throw new ArgumentException("A keep type identifier is required.", nameof(keepTypeId)) : keepTypeId;
            if (initialKeepQuad < 0 || initialKeepQuad >= grid.Quads.Count)
                throw new ArgumentOutOfRangeException(nameof(initialKeepQuad));

            _topology = new QuadTopology(grid);
            _occupancy = OccupantAt;

            _keepCell = new CellAddress(initialKeepQuad, 0);
            _blocks.Add(_keepCell, new BlockRecord(_keepTypeId));
            AdjustCorners(_keepCell, 1);
            RefreshMasks(new[] { _keepCell });
        }

        /// <summary>Grid adjacency shared with the tile solver.</summary>
        public QuadTopology Topology => _topology;

        /// <summary>Classify a cell from its neighbours and any tower it supports above.</summary>
        public CellShape Classify(CellAddress cell)
        {
            if (_shapeCache.TryGetValue(cell, out CellShape shape)) return shape;
            shape = CellClassifier.Classify(_topology, _occupancy, cell);
            if (shape == CellShape.Gate && _breachedGates.Contains(cell)) shape = CellShape.Empty;
            _shapeCache.Add(cell, shape);
            return shape;
        }

        /// <summary>Whether the cell is an implied gate: an empty ground cell between walls on two opposite sides.</summary>
        public bool IsGate(CellAddress cell) =>
            !_breachedGates.Contains(cell) && CellClassifier.IsGate(_topology, _occupancy, cell);

        /// <summary>
        /// Destroy an implied gate (Story 006). The cell becomes open ground, so the tile solver and the enemy path
        /// re-resolve through the usual change events. Editing the cell or any side neighbour at ground level
        /// (rebuilding the walls) clears the breach, and the gate returns if the walls still imply one.
        /// </summary>
        public bool TryBreachGate(CellAddress cell)
        {
            if (!IsGate(cell)) return false;
            _breachedGates.Add(cell);
            _shapeCache.Clear();
            CellsChanged?.Invoke(new[] { cell });
            StateChanged?.Invoke();
            return true;
        }

        /// <summary>Whether something solid stands here: a block, or an implied gate.</summary>
        public bool IsSolid(CellAddress cell) => _blocks.ContainsKey(cell) || IsGate(cell);

        /// <summary>A one-cell upper span held by two opposite, grounded upper blocks.</summary>
        public bool IsBridge(CellAddress cell) =>
            _blocks.ContainsKey(cell) && TryBridgeAxis(cell, null, out _);

        /// <summary>Whether a candidate would become a supported bridge after placement.</summary>
        public bool PreviewIsBridge(CellAddress cell, string selectedTypeId) =>
            selectedTypeId != _keepTypeId && CanPlace(cell, selectedTypeId) &&
            TryBridgeAxis(cell, null, out _);

        /// <summary>Read the supporting axis, in canonical side order, of an existing or candidate bridge.</summary>
        public bool TryGetBridgeAxis(CellAddress cell, out int side) =>
            TryBridgeAxis(cell, null, out side);

        /// <summary>Whether this exposed house block belongs to an enclosed courtyard terrace.</summary>
        public bool IsTerrace(CellAddress cell) =>
            Classify(cell) == CellShape.House &&
            !IsSolid(new CellAddress(cell.QuadIndex, cell.HeightStep + 1)) &&
            CellClassifier.TouchesCourtyard(_topology, _occupancy, cell);

        /// <summary>Whether an empty cell is the center of a completed courtyard.</summary>
        public bool IsCourtyardHole(CellAddress cell) =>
            CellClassifier.IsCourtyardHole(_topology, _occupancy, cell);

        private bool TryBridgeAxis(CellAddress cell, CellAddress? ignored, out int side)
        {
            side = -1;
            if (cell.HeightStep <= 0 || cell.HeightStep >= _maximumHeightSteps ||
                HasBlock(new CellAddress(cell.QuadIndex, cell.HeightStep - 1), ignored)) return false;
            for (int candidate = 0; candidate < 2; candidate++)
            {
                int a = _topology.GetNeighbor(cell.QuadIndex, candidate);
                int b = _topology.GetNeighbor(cell.QuadIndex, candidate + 2);
                if (a < 0 || b < 0) continue;
                if (!HasBlock(new CellAddress(a, cell.HeightStep), ignored) ||
                    !HasBlock(new CellAddress(b, cell.HeightStep), ignored) ||
                    !HasBlock(new CellAddress(a, cell.HeightStep - 1), ignored) ||
                    !HasBlock(new CellAddress(b, cell.HeightStep - 1), ignored)) continue;
                int openA = _topology.GetNeighbor(cell.QuadIndex, (candidate + 1) % 4);
                int openB = _topology.GetNeighbor(cell.QuadIndex, (candidate + 3) % 4);
                if ((openA >= 0 && HasBlock(new CellAddress(openA, cell.HeightStep), ignored)) ||
                    (openB >= 0 && HasBlock(new CellAddress(openB, cell.HeightStep), ignored))) continue;
                side = candidate;
                return true;
            }
            return false;
        }

        private bool HasBlock(CellAddress cell, CellAddress? ignored) =>
            (!ignored.HasValue || !cell.Equals(ignored.Value)) && _blocks.ContainsKey(cell);

        private CellOccupant OccupantAt(CellAddress cell)
        {
            if (!_blocks.TryGetValue(cell, out BlockRecord block)) return CellOccupant.Empty;
            return block.TypeId == _keepTypeId ? CellOccupant.Keep : CellOccupant.Block;
        }

        /// <summary>Read one block, if present, in the given cell.</summary>
        public bool TryGetBlock(CellAddress cell, out BlockRecord block) => _blocks.TryGetValue(cell, out block);

        /// <summary>Eight-bit corner occupancy for a cell: bits 0–3 are bottom, 4–7 are top, in the quad's canonical corner order.</summary>
        public byte GetCornerMask(CellAddress cell) => _cornerMasks.TryGetValue(cell, out byte mask) ? mask : (byte)0;

        /// <summary>Check a placement without changing the castle or its undo history.</summary>
        public bool CanPlace(CellAddress cell, string selectedTypeId, int colorIndex = 0)
        {
            if (cell.QuadIndex < 0 || cell.QuadIndex >= _grid.Quads.Count ||
                cell.HeightStep < 0 || cell.HeightStep >= _maximumHeightSteps ||
                string.IsNullOrWhiteSpace(selectedTypeId)) return false;

            if (cell.HeightStep > 0)
            {
                var below = new CellAddress(cell.QuadIndex, cell.HeightStep - 1);
                if (!(_blocks.ContainsKey(below) || IsGate(below) ||
                    (selectedTypeId != _keepTypeId && TryBridgeAxis(cell, null, out _))) ||
                    (selectedTypeId == _keepTypeId && below.Equals(_keepCell))) return false;
            }

            if (selectedTypeId == _keepTypeId) return !cell.Equals(_keepCell);
            return !_blocks.TryGetValue(cell, out BlockRecord existing) ||
                (existing.TypeId != _keepTypeId &&
                 (existing.TypeId != selectedTypeId || existing.ColorIndex != colorIndex));
        }

        /// <summary>Classify a cell as it would look after a valid placement, without applying that placement.</summary>
        public CellShape PreviewClassify(CellAddress query, CellAddress target, string selectedTypeId,
            int colorIndex = 0)
        {
            if (!CanPlace(target, selectedTypeId, colorIndex)) return Classify(query);
            return CellClassifier.Classify(_topology, cell =>
            {
                if (cell.Equals(target))
                    return selectedTypeId == _keepTypeId ? CellOccupant.Keep : CellOccupant.Block;
                if (selectedTypeId == _keepTypeId && cell.Equals(_keepCell)) return CellOccupant.Empty;
                return OccupantAt(cell);
            }, query);
        }

        /// <summary>Predict whether placement completes a flat courtyard terrace.</summary>
        public bool PreviewIsTerrace(CellAddress query, CellAddress target, string selectedTypeId,
            int colorIndex = 0)
        {
            if (!CanPlace(target, selectedTypeId, colorIndex)) return IsTerrace(query);
            Func<CellAddress, CellOccupant> preview = cell =>
            {
                if (cell.Equals(target))
                    return selectedTypeId == _keepTypeId ? CellOccupant.Keep : CellOccupant.Block;
                if (selectedTypeId == _keepTypeId && cell.Equals(_keepCell)) return CellOccupant.Empty;
                return OccupantAt(cell);
            };
            return CellClassifier.Classify(_topology, preview, query) == CellShape.House &&
                preview(new CellAddress(query.QuadIndex, query.HeightStep + 1)) == CellOccupant.Empty &&
                CellClassifier.TouchesCourtyard(_topology, preview, query);
        }

        /// <summary>Place the selected type in a cell, replacing a regular block or relocating the unique keep.</summary>
        public bool TryPlace(CellAddress cell, string selectedTypeId, int colorIndex = 0)
        {
            if (!CanPlace(cell, selectedTypeId, colorIndex)) return false;

            bool occupied = _blocks.TryGetValue(cell, out BlockRecord existing);
            if (selectedTypeId == _keepTypeId)
            {
                ApplyAndRecord(new Command(
                    new Change(_keepCell, new BlockRecord(_keepTypeId), null),
                    new Change(cell, occupied ? existing : (BlockRecord?)null, new BlockRecord(_keepTypeId))));
                return true;
            }

            ApplyAndRecord(new Command(new Change(cell, occupied ? existing : (BlockRecord?)null,
                new BlockRecord(selectedTypeId, colorIndex))));
            return true;
        }

        /// <summary>Remove a regular block from a cell; the keep is protected.</summary>
        public bool TryRemove(CellAddress cell)
        {
            Command command = BuildRemoveCommand(cell);
            if (command == null) return false;
            ApplyAndRecord(command);
            return true;
        }

        /// <summary>
        /// Remove a regular block exactly as <see cref="TryRemove"/> does, so the solver and path re-resolve, but leave
        /// the undo and redo history alone. Used when the siege destroys a block; the keep is protected.
        /// </summary>
        public bool TryDemolish(CellAddress cell)
        {
            Command command = BuildRemoveCommand(cell);
            if (command == null) return false;
            Apply(command, true);
            return true;
        }

        private Command BuildRemoveCommand(CellAddress cell)
        {
            if (!_blocks.TryGetValue(cell, out BlockRecord existing) || existing.TypeId == _keepTypeId) return null;
            var changes = new List<Change> { new Change(cell, existing, null) };
            // Removing a pier or its upper support removes any span that would otherwise float.
            var candidates = new HashSet<CellAddress>();
            for (int level = cell.HeightStep; level <= cell.HeightStep + 1; level++)
            {
                candidates.Add(new CellAddress(cell.QuadIndex, level));
                for (int side = 0; side < 4; side++)
                {
                    int neighbor = _topology.GetNeighbor(cell.QuadIndex, side);
                    if (neighbor >= 0) candidates.Add(new CellAddress(neighbor, level));
                }
            }
            foreach (CellAddress candidate in candidates)
            {
                if (candidate.Equals(cell) || !IsBridge(candidate) ||
                    TryBridgeAxis(candidate, cell, out _) ||
                    !_blocks.TryGetValue(candidate, out BlockRecord bridge)) continue;
                changes.Add(new Change(candidate, bridge, null));
            }
            return new Command(changes.ToArray());
        }

        /// <summary>Record the blocks and keep position as they are now, to restore later with <see cref="Restore"/>.</summary>
        public CastleSnapshot Capture() => new CastleSnapshot(_blocks);

        /// <summary>
        /// Put the castle back to <paramref name="snapshot"/>: every block and the keep position, and every breached gate
        /// closed. The block changes are one undoable step. Returns false when nothing needed to change.
        /// </summary>
        public bool Restore(CastleSnapshot snapshot)
        {
            if (snapshot == null) throw new ArgumentNullException(nameof(snapshot));
            EndStroke();
            var changes = new List<Change>();
            foreach (KeyValuePair<CellAddress, BlockRecord> now in _blocks)
            {
                BlockRecord? wanted = snapshot.TryGet(now.Key, out BlockRecord record) ? record : (BlockRecord?)null;
                if (!SameRecord(now.Value, wanted)) changes.Add(new Change(now.Key, now.Value, wanted));
            }
            foreach (KeyValuePair<CellAddress, BlockRecord> wanted in snapshot.Blocks)
                if (!_blocks.ContainsKey(wanted.Key)) changes.Add(new Change(wanted.Key, null, wanted.Value));
            var reopened = new List<CellAddress>(_breachedGates);
            _breachedGates.Clear();
            if (changes.Count == 0 && reopened.Count == 0) return false;

            var command = new Command(changes.ToArray());
            if (changes.Count == 0) Apply(command, true, reopened);
            else
            {
                Apply(command, true, reopened);
                _undo.Push(command);
                _redo.Clear();
            }
            return true;
        }

        /// <summary>Toggle a regular block, or relocate the unique keep atomically when the keep type is selected.</summary>
        public bool TryToggle(CellAddress cell, string selectedTypeId)
        {
            if (selectedTypeId == _keepTypeId) return TryPlace(cell, selectedTypeId);
            return _blocks.ContainsKey(cell) ? TryRemove(cell) : TryPlace(cell, selectedTypeId);
        }

        /// <summary>Group live placement or removal edits into one undoable mouse stroke.</summary>
        public void BeginStroke()
        {
            EndStroke();
            _strokeChanges = new Dictionary<CellAddress, Change>();
        }

        /// <summary>Finish the current stroke. An empty stroke leaves undo and redo untouched.</summary>
        public void EndStroke()
        {
            if (_strokeChanges == null) return;
            var changes = new List<Change>(_strokeChanges.Count);
            foreach (Change change in _strokeChanges.Values)
                if (!SameRecord(change.Before, change.After)) changes.Add(change);
            _strokeChanges = null;
            if (changes.Count == 0) return;
            _undo.Push(new Command(changes.ToArray()));
            _redo.Clear();
        }

        private static bool SameRecord(BlockRecord? a, BlockRecord? b) =>
            a.HasValue == b.HasValue && (!a.HasValue ||
                (a.Value.TypeId == b.Value.TypeId && a.Value.ColorIndex == b.Value.ColorIndex));

        /// <summary>Undo the latest placement, removal, or keep relocation.</summary>
        public bool Undo()
        {
            EndStroke();
            if (_undo.Count == 0) return false;
            Command command = _undo.Pop();
            Apply(command, false);
            _redo.Push(command);
            return true;
        }

        /// <summary>Redo the latest undone change.</summary>
        public bool Redo()
        {
            EndStroke();
            if (_redo.Count == 0) return false;
            Command command = _redo.Pop();
            Apply(command, true);
            _undo.Push(command);
            return true;
        }

        private void ApplyAndRecord(Command command)
        {
            Apply(command, true);
            if (_strokeChanges != null)
            {
                foreach (Change change in command.Changes)
                {
                    if (_strokeChanges.TryGetValue(change.Cell, out Change earlier))
                        _strokeChanges[change.Cell] = new Change(change.Cell, earlier.Before, change.After);
                    else _strokeChanges.Add(change.Cell, change);
                }
            }
            else
            {
                _undo.Push(command);
                _redo.Clear();
            }
        }

        private void Apply(Command command, bool forward, List<CellAddress> alsoChanged = null)
        {
            _shapeCache.Clear();
            var healedGates = HealBreachedGates(command);
            foreach (Change change in command.Changes)
            {
                if (!_blocks.Remove(change.Cell)) continue;
                AdjustCorners(change.Cell, -1);
            }
            foreach (Change change in command.Changes)
            {
                BlockRecord? desired = forward ? change.After : change.Before;
                if (!desired.HasValue) continue;
                _blocks.Add(change.Cell, desired.Value);
                AdjustCorners(change.Cell, 1);
                if (desired.Value.TypeId == _keepTypeId) _keepCell = change.Cell;
            }
            if (alsoChanged != null) healedGates.AddRange(alsoChanged);
            var cells = new CellAddress[command.Changes.Length + healedGates.Count];
            for (int i = 0; i < command.Changes.Length; i++) cells[i] = command.Changes[i].Cell;
            for (int i = 0; i < healedGates.Count; i++) cells[command.Changes.Length + i] = healedGates[i];
            RefreshMasks(cells);
            CellsChanged?.Invoke(cells);
            StateChanged?.Invoke();
        }

        // A ground edit at or beside a breached gate means the walls were rebuilt: the breach is cleared.
        private List<CellAddress> HealBreachedGates(Command command)
        {
            var healed = new List<CellAddress>();
            if (_breachedGates.Count == 0) return healed;
            foreach (Change change in command.Changes)
            {
                if (change.Cell.HeightStep != 0) continue;
                TryHeal(change.Cell.QuadIndex, healed);
                for (int side = 0; side < 4; side++)
                {
                    int neighbor = _topology.GetNeighbor(change.Cell.QuadIndex, side);
                    if (neighbor >= 0) TryHeal(neighbor, healed);
                }
            }
            return healed;
        }

        private void TryHeal(int quad, List<CellAddress> healed)
        {
            var gate = new CellAddress(quad, 0);
            if (_breachedGates.Remove(gate)) healed.Add(gate);
        }

        private void AdjustCorners(CellAddress cell, int delta)
        {
            foreach (int vertex in _grid.Quads[cell.QuadIndex])
                for (int plane = cell.HeightStep; plane <= cell.HeightStep + 1; plane++)
                {
                    var key = new CornerAddress(vertex, plane);
                    _cornerCounts.TryGetValue(key, out int count);
                    count += delta;
                    if (count == 0) _cornerCounts.Remove(key);
                    else _cornerCounts[key] = count;
                }
        }

        private void RefreshMasks(IEnumerable<CellAddress> changedCells)
        {
            var affected = new HashSet<CellAddress>();
            foreach (CellAddress cell in changedCells)
                foreach (int vertex in _grid.Quads[cell.QuadIndex])
                    foreach (int quad in _topology.GetVertexQuads(vertex))
                        for (int layer = Math.Max(0, cell.HeightStep - 1); layer <= cell.HeightStep + 1; layer++)
                            affected.Add(new CellAddress(quad, layer));

            foreach (CellAddress cell in affected)
            {
                byte mask = 0;
                int[] quad = _grid.Quads[cell.QuadIndex];
                for (int i = 0; i < 4; i++)
                {
                    if (_cornerCounts.ContainsKey(new CornerAddress(quad[i], cell.HeightStep))) mask |= (byte)(1 << i);
                    if (_cornerCounts.ContainsKey(new CornerAddress(quad[i], cell.HeightStep + 1))) mask |= (byte)(1 << (i + 4));
                }
                if (mask == 0) _cornerMasks.Remove(cell);
                else _cornerMasks[cell] = mask;
            }
        }
    }
}
