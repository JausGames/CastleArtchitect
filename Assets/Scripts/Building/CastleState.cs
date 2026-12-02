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

    /// <summary>
    /// One cell of a multi-cell action (story 024: line, box, fill, mirror, paste): place a block type and colour, or
    /// remove the block. A repaint is a placement of the block's own type in the new colour.
    /// </summary>
    public readonly struct BlockEdit
    {
        /// <summary>The cell the edit applies to.</summary>
        public CellAddress Cell { get; }

        /// <summary>Block type to place, or null for a removal.</summary>
        public string TypeId { get; }

        /// <summary>Façade palette index of the placed block (ignored for a removal).</summary>
        public int ColorIndex { get; }

        /// <summary>Whether the edit removes the block in <see cref="Cell"/>.</summary>
        public bool IsRemoval => TypeId == null;

        private BlockEdit(CellAddress cell, string typeId, int colorIndex)
        {
            Cell = cell;
            TypeId = typeId;
            ColorIndex = colorIndex;
        }

        /// <summary>Place <paramref name="typeId"/> in <paramref name="colorIndex"/> at <paramref name="cell"/>.</summary>
        public static BlockEdit Place(CellAddress cell, string typeId, int colorIndex) =>
            new BlockEdit(cell, typeId ?? throw new ArgumentNullException(nameof(typeId)), colorIndex);

        /// <summary>Remove the block at <paramref name="cell"/>.</summary>
        public static BlockEdit Remove(CellAddress cell) => new BlockEdit(cell, null, 0);

        /// <summary>The same edit at another cell (the mirrored or pasted copy).</summary>
        public BlockEdit At(CellAddress cell) => new BlockEdit(cell, TypeId, ColorIndex);
    }

    /// <summary>
    /// Why a placement or repaint is refused (story 016). Every refusal path in <see cref="CastleState.CanPlace(CellAddress, string, int, out PlacementRefusal)"/>
    /// and <see cref="CastleState.CheckRepaint"/> returns one of these; the player-facing line for each is in
    /// <c>Assets/Data/Building/PlacementReasons.json</c>, and the editor validation fails on a value with no line there or
    /// no scenario that produces it. Add new reasons (battered bases, terrain) at the end.
    /// </summary>
    public enum PlacementRefusal
    {
        /// <summary>Not refused: the placement is allowed.</summary>
        None,
        /// <summary>The cell is not on the board, or below the ground.</summary>
        OutsideGrid,
        /// <summary>The cell is at or above the level cap.</summary>
        AboveHeightLimit,
        /// <summary>No block type is selected.</summary>
        NoBlockType,
        /// <summary>An air block with nothing under it and no block beside it on its own level.</summary>
        NothingToHoldIt,
        /// <summary>The keep above the ground with no block or gate directly under it (or only the keep itself).</summary>
        KeepNeedsSolidGround,
        /// <summary>The keep is moved onto the cell it already stands in.</summary>
        KeepAlreadyHere,
        /// <summary>A block would replace the keep.</summary>
        KeepCannotBeRemoved,
        /// <summary>The keep would replace a support column.</summary>
        CellIsColumn,
        /// <summary>The same block in the same colour is already in the cell.</summary>
        AlreadyBuilt,
        /// <summary>A repaint where no block stands.</summary>
        NothingToRepaint,
        /// <summary>A repaint of the keep.</summary>
        KeepCannotBeRepainted,
        /// <summary>A repaint to the colour the block already has.</summary>
        AlreadyThisColour,
        /// <summary>The quad is a rock outcrop (story 028): nothing can be built on it.</summary>
        Rock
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
        private readonly int _maxOverhang;
        private HashSet<CellAddress> _columns = new HashSet<CellAddress>();
        private readonly Func<CellAddress, bool> _hasBlock;
        private readonly Func<CellAddress, bool> _isGate;
        private readonly Func<CellAddress, bool> _isHeld;
        private bool _columnsFrozen;
        private Dictionary<CellAddress, Change> _strokeChanges;
        private CellAddress _keepCell;
        private bool _deferEvents;
        private readonly HashSet<CellAddress> _deferredCells = new HashSet<CellAddress>();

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

        /// <summary>N of the reach rule: how many cells a block may reach sideways from a supported cell.</summary>
        public int MaxOverhang => _maxOverhang;

        /// <summary>
        /// Support columns (story 013), derived from occupancy after every edit and never stored or undone. Each entry is
        /// one column segment: an empty cell holding up the block or column segment above it.
        /// </summary>
        public IReadOnlyCollection<CellAddress> Columns => _columns;

        /// <summary>Incremented whenever the set of columns changes, so views can redraw them.</summary>
        public int ColumnsVersion { get; private set; }

        /// <summary>Whether columns are frozen for the Test phase: none is generated, and broken ones stay broken.</summary>
        public bool ColumnsFrozen => _columnsFrozen;

        /// <summary>Whether a column segment stands in this cell.</summary>
        public bool IsColumn(CellAddress cell) => _columns.Contains(cell);

        /// <summary>Whether the cell is above its quad's ground with nothing solid under it, held up only by the reach rule.</summary>
        public bool IsAir(CellAddress cell) => cell.HeightStep > GroundLevel(cell.QuadIndex) && !IsHeld(cell);

        /// <summary>
        /// The quad's ground level (story 028): the <c>HeightStep</c> of a block standing on its terrain. Heights are
        /// absolute levels, so a block on a two-level terrace is at <c>HeightStep</c> 2 and is drawn on the terrace top.
        /// Always 0 on a flat map.
        /// </summary>
        public int GroundLevel(int quad) => _topology.GroundLevel(quad);

        /// <summary>Whether the cell is the one standing on its quad's terrain (level 0 on a flat map).</summary>
        public bool IsGroundLevel(CellAddress cell) => cell.HeightStep == GroundLevel(cell.QuadIndex);

        /// <summary>Whether the quad is a rock outcrop (story 028): unbuildable, and walkers cannot enter it.</summary>
        public bool IsRock(int quad) => _topology.IsRock(quad);

        /// <summary>Create a castle on a quad grid and seed its mandatory keep on the ground of its quad (height zero on a flat map).</summary>
        public CastleState(GridData grid, string keepTypeId, int initialKeepQuad, BuildSettings settings = null)
        {
            _grid = grid ?? throw new ArgumentNullException(nameof(grid));
            settings = settings ?? new BuildSettings();
            _maximumHeightSteps = settings.HeightStepCount;
            _maxOverhang = settings.MaxOverhang;
            _keepTypeId = string.IsNullOrWhiteSpace(keepTypeId)
                ? throw new ArgumentException("A keep type identifier is required.", nameof(keepTypeId)) : keepTypeId;
            if (initialKeepQuad < 0 || initialKeepQuad >= grid.Quads.Count)
                throw new ArgumentOutOfRangeException(nameof(initialKeepQuad));

            _topology = new QuadTopology(grid);
            _occupancy = OccupantAt;
            _hasBlock = _blocks.ContainsKey;
            _isGate = IsGate;
            _isHeld = IsHeld;

            _keepCell = new CellAddress(initialKeepQuad, _topology.GroundLevel(initialKeepQuad));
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

        /// <summary>
        /// Whether a block belongs to a span: a straight run of air blocks between two held blocks, at most 2N long. The
        /// old one-cell bridge is a span of length one. Spans get an arch on their underside.
        /// </summary>
        public bool IsBridge(CellAddress cell) =>
            cell.HeightStep > 0 && _blocks.ContainsKey(cell) && !IsHeld(cell) &&
            TryGetSpan(cell, null, out _, out _, out _, out _);

        /// <summary>Whether a candidate would become part of a span after placement.</summary>
        public bool PreviewIsBridge(CellAddress cell, string selectedTypeId) =>
            PreviewIsBridge(cell, selectedTypeId, out _);

        /// <summary>Whether a candidate would become part of a span after placement, and the side facing along it.</summary>
        public bool PreviewIsBridge(CellAddress cell, string selectedTypeId, out int axisSide)
        {
            axisSide = -1;
            if (selectedTypeId == _keepTypeId || !CanPlace(cell, selectedTypeId)) return false;
            return SupportSolver.TryFindSpan(_topology, c => c.Equals(cell) || _blocks.ContainsKey(c), IsHeld,
                _maxOverhang, cell, new List<CellAddress>(), out _, out axisSide, out _, out _);
        }

        /// <summary>Read the side of a span block that faces along its span.</summary>
        public bool TryGetBridgeAxis(CellAddress cell, out int side) =>
            TryGetSpan(cell, null, out _, out side, out _, out _);

        /// <summary>
        /// Read the span a block belongs to: its air blocks in order from <paramref name="pierA"/> to
        /// <paramref name="pierB"/>, and the position of <paramref name="cell"/> in it.
        /// </summary>
        public bool TryGetSpan(CellAddress cell, List<CellAddress> run, out int index, out int axisSide,
            out CellAddress pierA, out CellAddress pierB) =>
            SupportSolver.TryFindSpan(_topology, _hasBlock, _isHeld, _maxOverhang, cell,
                run ?? new List<CellAddress>(), out index, out axisSide, out pierA, out pierB);

        /// <summary>
        /// The number of empty levels under a cell, down to the first solid thing or the ground (the terrain top, story
        /// 028): the clear height an arch under it can use.
        /// </summary>
        public int ClearanceBelow(CellAddress cell)
        {
            int clear = 0;
            for (int level = cell.HeightStep - 1; level >= GroundLevel(cell.QuadIndex); level--)
            {
                var below = new CellAddress(cell.QuadIndex, level);
                if (_blocks.ContainsKey(below) || _columns.Contains(below) || IsGate(below)) break;
                clear++;
            }
            return clear;
        }

        // Something solid directly under it: a block, a gate or a column. Ground-level cells always stand: the terrain
        // under them is solid (story 028).
        private bool IsHeld(CellAddress cell)
        {
            if (cell.HeightStep <= GroundLevel(cell.QuadIndex)) return true;
            var below = new CellAddress(cell.QuadIndex, cell.HeightStep - 1);
            return _blocks.ContainsKey(below) || _columns.Contains(below) || IsGate(below);
        }

        /// <summary>Whether this exposed house block belongs to an enclosed courtyard terrace.</summary>
        public bool IsTerrace(CellAddress cell) =>
            Classify(cell) == CellShape.House &&
            !IsSolid(new CellAddress(cell.QuadIndex, cell.HeightStep + 1)) &&
            CellClassifier.TouchesCourtyard(_topology, _occupancy, cell);

        /// <summary>Whether an empty cell is the center of a completed courtyard.</summary>
        public bool IsCourtyardHole(CellAddress cell) =>
            CellClassifier.IsCourtyardHole(_topology, _occupancy, cell);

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
        public bool CanPlace(CellAddress cell, string selectedTypeId, int colorIndex = 0) =>
            CanPlace(cell, selectedTypeId, colorIndex, out _);

        /// <summary>
        /// Check a placement without changing the castle or its undo history, and say why it is refused
        /// (<see cref="PlacementRefusal.None"/> when it is allowed). Story 016.
        /// </summary>
        public bool CanPlace(CellAddress cell, string selectedTypeId, int colorIndex, out PlacementRefusal reason)
        {
            reason = CheckPlacement(cell, selectedTypeId, colorIndex);
            return reason == PlacementRefusal.None;
        }

        private PlacementRefusal CheckPlacement(CellAddress cell, string selectedTypeId, int colorIndex)
        {
            // A cell inside the terrain is below the ground (story 028), like a negative level on a flat map.
            if (cell.QuadIndex < 0 || cell.QuadIndex >= _grid.Quads.Count || cell.HeightStep < GroundLevel(cell.QuadIndex))
                return PlacementRefusal.OutsideGrid;
            if (IsRock(cell.QuadIndex)) return PlacementRefusal.Rock;
            if (cell.HeightStep >= _maximumHeightSteps) return PlacementRefusal.AboveHeightLimit;
            if (string.IsNullOrWhiteSpace(selectedTypeId)) return PlacementRefusal.NoBlockType;
            bool keep = selectedTypeId == _keepTypeId;

            if (cell.HeightStep > GroundLevel(cell.QuadIndex))
            {
                // The keep needs a block or gate under it. Any other block may also go in the air beside a block on its
                // own level: the reach rule then holds it, adding columns where it reaches too far.
                var below = new CellAddress(cell.QuadIndex, cell.HeightStep - 1);
                if (keep)
                {
                    if (!(_blocks.ContainsKey(below) || IsGate(below)) || below.Equals(_keepCell))
                        return PlacementRefusal.KeepNeedsSolidGround;
                }
                else if (!IsHeld(cell) && !HasSideNeighbor(cell)) return PlacementRefusal.NothingToHoldIt;
            }

            if (keep)
            {
                if (cell.Equals(_keepCell)) return PlacementRefusal.KeepAlreadyHere;
                // A block may replace a column segment (story 013), but the keep would end up standing in as a pier.
                return _columns.Contains(cell) ? PlacementRefusal.CellIsColumn : PlacementRefusal.None;
            }
            if (!_blocks.TryGetValue(cell, out BlockRecord existing)) return PlacementRefusal.None;
            if (existing.TypeId == _keepTypeId) return PlacementRefusal.KeepCannotBeRemoved;
            return existing.TypeId == selectedTypeId && existing.ColorIndex == colorIndex ?
                PlacementRefusal.AlreadyBuilt : PlacementRefusal.None;
        }

        /// <summary>
        /// Check a Shift repaint of the block in <paramref name="cell"/> to <paramref name="colorIndex"/>, and say why it
        /// is refused (<see cref="PlacementRefusal.None"/> when it is allowed). Story 016.
        /// </summary>
        public PlacementRefusal CheckRepaint(CellAddress cell, int colorIndex)
        {
            if (!_blocks.TryGetValue(cell, out BlockRecord block))
                return _columns.Contains(cell) ? PlacementRefusal.CellIsColumn : PlacementRefusal.NothingToRepaint;
            if (block.TypeId == _keepTypeId) return PlacementRefusal.KeepCannotBeRepainted;
            return block.ColorIndex == colorIndex ? PlacementRefusal.AlreadyThisColour : PlacementRefusal.None;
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

        /// <summary>
        /// Apply a multi-cell action (story 024) as one undo step. Each edit goes through <see cref="TryPlace"/> or
        /// <see cref="TryRemove"/> in order, so the reach rule, refusals and columns apply exactly as for single clicks and
        /// later cells may lean on earlier ones; refused edits are skipped. Change events are raised once, after the last
        /// edit. Returns how many edits changed the castle.
        /// </summary>
        public int ApplyEdits(IEnumerable<BlockEdit> edits)
        {
            if (edits == null) throw new ArgumentNullException(nameof(edits));
            BeginStroke();
            _deferEvents = true;
            int changed = 0;
            try
            {
                foreach (BlockEdit edit in edits)
                    if (edit.IsRemoval ? TryRemove(edit.Cell) : TryPlace(edit.Cell, edit.TypeId, edit.ColorIndex))
                        changed++;
            }
            finally
            {
                _deferEvents = false;
                EndStroke();
                FlushDeferredEvents();
            }
            return changed;
        }

        private void FlushDeferredEvents()
        {
            if (_deferredCells.Count == 0) return;
            var cells = new List<CellAddress>(_deferredCells);
            _deferredCells.Clear();
            CellsChanged?.Invoke(cells);
            StateChanged?.Invoke();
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

        // Removing a block re-runs the support rule in Apply, so nothing else is removed with it.
        private Command BuildRemoveCommand(CellAddress cell)
        {
            if (!_blocks.TryGetValue(cell, out BlockRecord existing) || existing.TypeId == _keepTypeId) return null;
            return new Command(new Change(cell, existing, null));
        }

        private bool HasSideNeighbor(CellAddress cell)
        {
            for (int side = 0; side < 4; side++)
            {
                int neighbor = _topology.GetNeighbor(cell.QuadIndex, side);
                if (neighbor >= 0 && _blocks.ContainsKey(new CellAddress(neighbor, cell.HeightStep))) return true;
            }
            return false;
        }

        /// <summary>
        /// The column segments a placement would add, for the hover preview. Empty when the placement is invalid or needs
        /// no new column.
        /// </summary>
        public List<CellAddress> PreviewColumns(CellAddress target, string selectedTypeId, int colorIndex = 0)
        {
            var added = new List<CellAddress>();
            if (!CanPlace(target, selectedTypeId, colorIndex)) return added;
            var blocks = new HashSet<CellAddress>(_blocks.Keys);
            if (selectedTypeId == _keepTypeId) blocks.Remove(_keepCell);
            blocks.Add(target);
            var next = new HashSet<CellAddress>();
            SupportSolver.Solve(_topology, blocks, blocks.Contains, _isGate, _maxOverhang, _maximumHeightSteps,
                null, next, null);
            foreach (CellAddress column in next)
                if (!_columns.Contains(column)) added.Add(column);
            return added;
        }

        /// <summary>
        /// Freeze the columns for the Test phase: from now on no column is generated, and a broken one stays broken until
        /// <see cref="ThawColumns"/>.
        /// </summary>
        public void FreezeColumns() => _columnsFrozen = true;

        /// <summary>End the Test phase freeze and derive the columns from occupancy again.</summary>
        public void ThawColumns()
        {
            if (!_columnsFrozen) return;
            _columnsFrozen = false;
            var changed = new List<CellAddress>();
            UpdateColumns(changed);
            if (changed.Count == 0) return;
            CellsChanged?.Invoke(changed);
            StateChanged?.Invoke();
        }

        /// <summary>
        /// The siege destroyed the column in this cell: the whole column it belongs to is gone for the rest of the Test
        /// phase, and every block that no longer meets the reach rule falls (<see cref="CollapseUnsupported"/>). Only
        /// while columns are frozen; returns false otherwise or when no column stands here.
        /// </summary>
        public bool TryBreakColumn(CellAddress cell)
        {
            if (!_columnsFrozen || !_columns.Contains(cell)) return false;
            var removed = new List<CellAddress>();
            for (int level = cell.HeightStep; _columns.Remove(new CellAddress(cell.QuadIndex, level)); level++)
                removed.Add(new CellAddress(cell.QuadIndex, level));
            for (int level = cell.HeightStep - 1; _columns.Remove(new CellAddress(cell.QuadIndex, level)); level--)
                removed.Add(new CellAddress(cell.QuadIndex, level));
            ColumnsVersion++;
            CellsChanged?.Invoke(removed);
            StateChanged?.Invoke();
            CollapseUnsupported();
            return true;
        }

        /// <summary>
        /// Demolish, with no undo history (like <see cref="TryDemolish"/>), every block that fails the reach rule with the
        /// columns that stand now, and repeat until nothing else is unsupported. The keep never falls. Returns the blocks
        /// that fell. Only acts while columns are frozen: otherwise generated columns hold everything up.
        /// </summary>
        public List<CellAddress> CollapseUnsupported()
        {
            var fallen = new List<CellAddress>();
            if (!_columnsFrozen) return fallen;
            var unsupported = new List<CellAddress>();
            while (true)
            {
                unsupported.Clear();
                SupportSolver.Solve(_topology, _blocks.Keys, _hasBlock, _isGate, _maxOverhang,
                    _maximumHeightSteps, _columns, null, unsupported);
                var changes = new List<Change>();
                foreach (CellAddress cell in unsupported)
                    if (_blocks.TryGetValue(cell, out BlockRecord block) && block.TypeId != _keepTypeId)
                        changes.Add(new Change(cell, block, null));
                if (changes.Count == 0) return fallen;
                foreach (Change change in changes) fallen.Add(change.Cell);
                Apply(new Command(changes.ToArray()), true);
            }
        }

        // Derive the columns from occupancy; while frozen, only drop the segments left holding nothing up. Adds every
        // column cell that appeared or vanished to `changed`.
        private void UpdateColumns(List<CellAddress> changed)
        {
            HashSet<CellAddress> next;
            if (_columnsFrozen)
            {
                next = new HashSet<CellAddress>(_columns);
                bool pruned = true;
                while (pruned)
                {
                    pruned = false;
                    foreach (CellAddress column in _columns)
                    {
                        if (!next.Contains(column)) continue;
                        var above = new CellAddress(column.QuadIndex, column.HeightStep + 1);
                        if (!_blocks.ContainsKey(column) && (_blocks.ContainsKey(above) || next.Contains(above))) continue;
                        next.Remove(column);
                        pruned = true;
                    }
                }
            }
            else
            {
                next = new HashSet<CellAddress>();
                SupportSolver.Solve(_topology, _blocks.Keys, _hasBlock, _isGate, _maxOverhang,
                    _maximumHeightSteps, null, next, null);
            }
            int before = changed.Count;
            foreach (CellAddress column in _columns) if (!next.Contains(column)) changed.Add(column);
            foreach (CellAddress column in next) if (!_columns.Contains(column)) changed.Add(column);
            _columns = next;
            if (changed.Count != before) ColumnsVersion++;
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
            ThawColumns();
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
            var cells = new List<CellAddress>(command.Changes.Length + healedGates.Count);
            foreach (Change change in command.Changes) cells.Add(change.Cell);
            cells.AddRange(healedGates);
            RefreshMasks(cells);
            UpdateColumns(cells);
            if (_deferEvents)
            {
                // Inside ApplyEdits: one event for the whole action, raised by FlushDeferredEvents.
                _deferredCells.UnionWith(cells);
                return;
            }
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
                if (!IsGroundLevel(change.Cell)) continue;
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
            var gate = new CellAddress(quad, GroundLevel(quad));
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
