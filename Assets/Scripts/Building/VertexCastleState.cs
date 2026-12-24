using System;
using System.Collections.Generic;
using CastleArchitect.DualGrid;
using CastleArchitect.Grid;
using CastleArchitect.Siege;

namespace CastleArchitect.Building
{
    /// <summary>
    /// The main-game castle on the dual grid (story 032, <c>design/game-brief.md</c>): a block sits on a grid vertex at a
    /// level, with a type and colour, and each quad draws itself from which of its corners are filled. Combines what
    /// <see cref="DualGridState"/> (story 031) does with what the retired cell castle offered: keep, edit batches,
    /// strokes, undo/redo, capture/restore. Pure C#. A vertex's level 0 is its
    /// own ground (<see cref="GroundLevel"/>), so levels are relative to the terrain under the vertex.
    /// </summary>
    public sealed class VertexCastleState
    {
        private readonly struct Change
        {
            public readonly VertexAddress Vertex;
            public readonly BlockRecord? Before;
            public readonly BlockRecord? After;

            public Change(VertexAddress vertex, BlockRecord? before, BlockRecord? after)
            {
                Vertex = vertex;
                Before = before;
                After = after;
            }
        }

        private sealed class Command
        {
            public readonly Change[] Changes;
            // Story 029: the points this command digs (true) or fills (false).
            public readonly KeyValuePair<int, bool>[] Water;

            public Command(Change[] changes, KeyValuePair<int, bool>[] water = null)
            {
                Changes = changes;
                Water = water ?? Array.Empty<KeyValuePair<int, bool>>();
            }
        }

        private readonly GridData _grid;
        private readonly QuadTopology _topology;
        private readonly BuildSettings _settings;
        private readonly string _keepTypeId;
        private readonly Dictionary<VertexAddress, BlockRecord> _blocks = new Dictionary<VertexAddress, BlockRecord>();
        private readonly Stack<Command> _undo = new Stack<Command>();
        private readonly Stack<Command> _redo = new Stack<Command>();
        private readonly HashSet<DualCellAddress> _deferredCells = new HashSet<DualCellAddress>();
        private readonly HashSet<int> _deferredVertices = new HashSet<int>();
        // Story 040: columns are derived from the blocks after every change (SupportRule) and never saved or put in undo.
        // During the Test phase they are frozen: no new ones appear, and a destroyed one stays broken (AC-9).
        private HashSet<VertexAddress> _columns = new HashSet<VertexAddress>();
        private HashSet<VertexAddress> _siegeColumns;
        private readonly HashSet<VertexAddress> _brokenColumns = new HashSet<VertexAddress>();
        // Story 020: doors and stairs are derived from the blocks once per change (AccessRule), with the life of the columns:
        // never saved or in undo, frozen during the Test phase, and a destroyed stair stays broken.
        private AccessMap _access;
        private Dictionary<int, AccessStair> _stairs = new Dictionary<int, AccessStair>();
        private Dictionary<int, AccessStair> _siegeStairs;
        private readonly HashSet<int> _brokenStairs = new HashSet<int>();
        private readonly HashSet<int> _forgottenStairs = new HashSet<int>(); // broken in a siege now over: their landings are to be redrawn
        // Story 029: the dug points are part of the castle like the blocks (undo, snapshot, save). The drawbridges over them are
        // derived (MoatRule), by the water point they span, and frozen from the start of a wave until Build returns: a broken one
        // stays broken and can be walked over.
        private readonly HashSet<int> _water = new HashSet<int>();
        private Dictionary<int, Drawbridge> _bridges = new Dictionary<int, Drawbridge>();
        private Dictionary<int, Drawbridge> _siegeBridges;
        // Story 045: the caps standing when the wave began, by the block they stand on. Kept as long as the drawbridges: no cap switches and
        // none appears on a stump until the castle is restored, Build returns, or the player builds in Review.
        private Dictionary<VertexAddress, TowerCap> _siegeCaps;
        private readonly HashSet<int> _brokenBridges = new HashSet<int>();
        private readonly HashSet<int> _forgottenBridges = new HashSet<int>(); // broken in a siege now over: to be redrawn
        private int[] _borderDistances;
        private Dictionary<VertexAddress, Change> _strokeChanges;
        private Dictionary<int, bool> _strokeWater; // whether each point touched in the stroke held water before it
        private VertexAddress _keepVertex;
        private bool _deferEvents;
        private readonly HashSet<VertexAddress> _demolished = new HashSet<VertexAddress>();

        /// <summary>Raised after a placement, removal, dig, fill, undo, redo or restore changes blocks or water (pathfinding, UI).</summary>
        public event Action StateChanged;

        /// <summary>
        /// Raised with exactly the dual cells that must be redrawn (the 031 rule): the cells around each edited vertex, one
        /// level either side. Once per batch. The list is the handler's to keep.
        /// </summary>
        public event Action<IReadOnlyList<DualCellAddress>> CellsChanged;

        /// <summary>
        /// Raised with the vertex indices whose shape may have changed (<see cref="GetAffectedVertices"/>, unioned over the
        /// batch), just before <see cref="CellsChanged"/>. Once per batch. The list is the handler's to keep.
        /// </summary>
        public event Action<IReadOnlyList<int>> ShapesAffected;

        /// <summary>
        /// Create a castle on a quad grid and seed its mandatory keep at level 0 of <paramref name="keepVertex"/>. Level cap
        /// comes from <paramref name="settings"/>.
        /// </summary>
        public VertexCastleState(GridData grid, QuadTopology topology, BuildSettings settings, string keepTypeId,
            int keepVertex)
        {
            _grid = grid ?? throw new ArgumentNullException(nameof(grid));
            _topology = topology ?? throw new ArgumentNullException(nameof(topology));
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _keepTypeId = string.IsNullOrWhiteSpace(keepTypeId)
                ? throw new ArgumentException("A keep type identifier is required.", nameof(keepTypeId)) : keepTypeId;
            if (keepVertex < 0 || keepVertex >= grid.Vertices.Count) throw new ArgumentOutOfRangeException(nameof(keepVertex));
            _keepVertex = new VertexAddress(keepVertex, 0);
            _blocks.Add(_keepVertex, new BlockRecord(_keepTypeId));
            _access = AccessRule.Compute(this);
        }

        /// <summary>Number of levels: levels 0 to <c>LevelCap - 1</c> can hold blocks.</summary>
        public int LevelCap => _settings.HeightStepCount;

        /// <summary>All placed blocks, keyed by vertex and level.</summary>
        public IEnumerable<KeyValuePair<VertexAddress, BlockRecord>> Blocks => _blocks;

        /// <summary>The quad topology this castle was built on.</summary>
        public QuadTopology Topology => _topology;

        /// <summary>The battered-base tuning (story 019); null until <see cref="SetBatter"/>, which means no base is battered.</summary>
        public BatterSettings Batter { get; private set; }

        /// <summary>
        /// Set the battered-base tuning. Every ground block's shape is raised as affected, so views redraw their flares. Nothing
        /// is added to the undo history and no block changes, so <see cref="StateChanged"/> (pathfinding) is not raised.
        /// </summary>
        public void SetBatter(BatterSettings settings)
        {
            if (ReferenceEquals(Batter, settings)) return;
            Batter = settings;
            var vertices = new HashSet<int>();
            foreach (VertexAddress block in _blocks.Keys)
                if (block.Level == 0) CollectAffected(block, vertices);
            ShapesAffected?.Invoke(new List<int>(vertices));
            CellsChanged?.Invoke(new List<DualCellAddress>());
        }

        /// <summary>Whether the ground point is battered now (<see cref="BatterRule.IsBattered"/> with <see cref="Batter"/>).</summary>
        public bool IsBattered(int vertex) => BatterRule.IsBattered(this, vertex, Batter);

        /// <summary>Classify the block (or gate, or nothing) at a vertex and level; see <see cref="VertexClassifier"/>.</summary>
        public CellShape Classify(VertexAddress vertex) => VertexClassifier.Classify(this, vertex);

        /// <summary>
        /// Every vertex whose shape, at any level, can change when <paramref name="edited"/> is placed, removed or
        /// recoloured (story 033 AC-5): the vertex and its edge neighbours, and for an edit at level 0 also the neighbours of
        /// those neighbours, because a gate reads whether its neighbours are walls and a wall reads its own neighbours.
        /// A gatehouse reads the towers at the ends of its wall sides (story 017): gate, wall point, the wall point's neighbour
        /// and that tower's own neighbours at any level, so every edit reaches three points out.
        /// Story 034 re-tints the dual cells around these vertices. Superset by design; never misses the changed shape of a block
        /// or gate. A derived stair (story 020) can come or go anywhere along a run: <see cref="ShapesAffected"/> names those too.
        /// </summary>
        public IReadOnlyList<int> GetAffectedVertices(VertexAddress edited)
        {
            var affected = new HashSet<int>();
            CollectAffected(edited, affected);
            return new List<int>(affected);
        }

        private void CollectAffected(VertexAddress edited, HashSet<int> affected)
        {
            affected.Add(edited.VertexIndex);
            foreach (int neighbor in _topology.GetVertexNeighbors(edited.VertexIndex))
            {
                affected.Add(neighbor);
                // Story 017: a gatehouse reads the towers up to three points away at any level, so every level reaches three.
                foreach (int far in _topology.GetVertexNeighbors(neighbor))
                {
                    affected.Add(far);
                    foreach (int farther in _topology.GetVertexNeighbors(far)) affected.Add(farther);
                }
            }
        }

        /// <summary>
        /// Whether placing <paramref name="typeId"/> at <paramref name="vertex"/> would make a gatehouse that is not one now
        /// (story 017, the hover note). Works on a scratch copy, so this castle, its events and its undo history are untouched.
        /// </summary>
        public bool PreviewMakesGatehouse(VertexAddress vertex, string typeId, int colorIndex)
        {
            VertexCastleState copy = CopyWith(vertex, typeId, colorIndex);
            if (copy == null) return false;
            foreach (int affected in GetAffectedVertices(vertex))
            {
                var ground = new VertexAddress(affected, 0);
                if (copy.Classify(ground) == CellShape.Gatehouse && Classify(ground) != CellShape.Gatehouse) return true;
            }
            return false;
        }

        /// <summary>
        /// Whether placing <paramref name="typeId"/> at <paramref name="vertex"/> would leave a walkway that nothing can reach
        /// (story 020 AC-3, the hover note): the new block's own walkway, or one that can be reached now. Works on a scratch copy.
        /// </summary>
        public bool PreviewCannotBeDefended(VertexAddress vertex, string typeId, int colorIndex)
        {
            VertexCastleState copy = CopyWith(vertex, typeId, colorIndex);
            if (copy == null) return false;
            foreach (AccessRun run in AccessRule.Compute(copy).Runs)
            {
                if (run.Reachable) continue;
                foreach (int walkway in run.Walkways)
                    if (walkway == vertex.VertexIndex || Access.HasCrenels(walkway)) return true;
            }
            return false;
        }

        // A scratch copy of the castle with one more block; null when the placement is refused.
        private VertexCastleState CopyWith(VertexAddress vertex, string typeId, int colorIndex)
        {
            VertexCastleState copy = CreateScratchCopy();
            return copy.TryPlace(vertex, typeId, colorIndex) ? copy : null;
        }

        /// <summary>
        /// A scratch copy of the castle's blocks, keep and water, with its columns derived again, to try edits on without
        /// touching this castle, its events or its undo history (story 080 prices an edit on one). The copy holds its events
        /// back for good, so no doors or stairs are derived for it: a caller pays for them only when it asks
        /// <see cref="AccessRule"/>. It has no siege freeze and no undo history of its own.
        /// </summary>
        public VertexCastleState CreateScratchCopy()
        {
            var copy = new VertexCastleState(_grid, _topology, _settings, _keepTypeId, _keepVertex.VertexIndex);
            copy._deferEvents = true;
            copy._borderDistances = _borderDistances;
            copy.Batter = Batter;
            copy.Restore(Capture());
            return copy;
        }

        /// <summary>
        /// Derive the doors, stairs and drawbridges now, as a change of a live castle does (a scratch copy from
        /// <see cref="CreateScratchCopy"/> holds them back). Raises no event. Story 080 calls it before it prices a copy, since a
        /// stair point is neither a gate nor open ground.
        /// </summary>
        public void DeriveAccess()
        {
            RefreshAccess(new HashSet<DualCellAddress>(), new HashSet<int>());
            RefreshBridges(new HashSet<DualCellAddress>(), new HashSet<int>());
        }

        /// <summary>
        /// Where <see cref="TryDemolish"/> took a block that nobody has built again, until <see cref="Restore"/>. Views read it to
        /// tell siege damage from the player's own edits (story 022); it is never saved or in undo.
        /// </summary>
        public IReadOnlyCollection<VertexAddress> Demolished => _demolished;

        /// <summary>Whether <see cref="Demolished"/> holds the address.</summary>
        public bool IsDemolished(VertexAddress vertex) => _demolished.Contains(vertex);

        /// <summary>The keep's current vertex address.</summary>
        public VertexAddress KeepVertex => _keepVertex;

        /// <summary>Stable type identifier of the singular keep.</summary>
        public string KeepTypeId => _keepTypeId;

        /// <summary>N of the reach rule, from <see cref="BuildSettings.MaxOverhang"/>.</summary>
        public int MaxOverhang => _settings.MaxOverhang;

        /// <summary>The derived support columns (story 040): points with no block that hold up the block above them.</summary>
        public IReadOnlyCollection<VertexAddress> Columns => _columns;

        /// <summary>Whether a derived column stands at the address.</summary>
        public bool IsColumn(VertexAddress vertex) => _columns.Contains(vertex);

        /// <summary>
        /// The runs of walkways and what the access rule gives each (story 020), from the blocks standing now. During the siege
        /// the stairs that really stand are <see cref="Stairs"/>: no new one is built and a destroyed one is gone.
        /// </summary>
        public AccessMap Access => _access;

        /// <summary>
        /// Whether the wave's frozen picture stands (story 045 caps, story 048 house styles): from <see cref="BeginSiege"/> until the castle is restored,
        /// Build returns, or the player builds in Review.
        /// </summary>
        public bool SiegeFrozen => _siegeCaps != null;

        /// <summary>
        /// The cap on a block (story 045): <see cref="TowerCapRule"/>, except from <see cref="BeginSiege"/> until the castle is restored,
        /// Build returns, or the player builds in Review. Until then it is the cap that stood there when the wave began, gone with its block.
        /// </summary>
        public TowerCap TowerCapAt(VertexAddress block)
        {
            if (_siegeCaps == null) return TowerCapRule.Compute(this, block);
            return _blocks.ContainsKey(block) && _siegeCaps.TryGetValue(block, out TowerCap cap) ? cap : TowerCap.None;
        }

        /// <summary>The derived stairs standing now (story 020), one per point.</summary>
        public IReadOnlyCollection<AccessStair> Stairs => _stairs.Values;

        /// <summary>Whether a derived stair stands on the address (always a ground point, level 0).</summary>
        public bool IsStair(VertexAddress vertex) => vertex.Level == 0 && _stairs.ContainsKey(vertex.VertexIndex);

        /// <summary>Read the derived stair standing on a ground point, if any.</summary>
        public bool TryGetStair(int vertex, out AccessStair stair) => _stairs.TryGetValue(vertex, out stair);

        /// <summary>
        /// Whether the stair on <paramref name="point"/> lands on the walkway of <paramref name="wall"/>. Stays true for the rest
        /// of the siege when that stair is destroyed, so the gap it left in the crenels stays open.
        /// </summary>
        public bool IsStairLanding(int wall, int point) =>
            (_siegeStairs ?? _stairs).TryGetValue(point, out AccessStair stair) && stair.Wall == wall;

        /// <summary>The dug grid points (story 029), in no particular order. Nothing is ever built on or above one.</summary>
        public IReadOnlyCollection<int> Water => _water;

        /// <summary>Counts the changes of <see cref="Water"/>, so a view can tell whether the moat must be redrawn.</summary>
        public int WaterVersion { get; private set; }

        /// <summary>Whether the grid point holds water, with or without a drawbridge over it.</summary>
        public bool IsWater(int vertex) => _water.Contains(vertex);

        /// <summary>The derived drawbridges that stand now (story 029), lowered or raised; a broken one is in <see cref="BrokenDrawbridges"/>.</summary>
        public IReadOnlyCollection<Drawbridge> Drawbridges => _bridges.Values;

        /// <summary>The drawbridges broken in the wave now running or in Review: they lie across the water and can be walked over.</summary>
        public IEnumerable<Drawbridge> BrokenDrawbridges
        {
            get
            {
                foreach (int water in _brokenBridges)
                    if (_water.Contains(water)) yield return _siegeBridges[water];
            }
        }

        /// <summary>
        /// Whether the drawbridges are frozen (<see cref="BeginSiege"/> to <see cref="ReleaseDrawbridges"/>): the standing ones are
        /// raised. False while they are lowered in Build.
        /// </summary>
        public bool DrawbridgesRaised => _siegeBridges != null;

        /// <summary>Whether a drawbridge that is not broken spans the water at the address (always level 0).</summary>
        public bool IsDrawbridge(VertexAddress vertex) => vertex.Level == 0 && _bridges.ContainsKey(vertex.VertexIndex);

        /// <summary>Read the drawbridge over a water point, standing or broken.</summary>
        public bool TryGetDrawbridge(int water, out Drawbridge bridge)
        {
            if (_bridges.TryGetValue(water, out bridge)) return true;
            return _brokenBridges.Contains(water) && _water.Contains(water) && _siegeBridges.TryGetValue(water, out bridge);
        }

        /// <summary>Whether the point is water that no drawbridge, standing or broken, spans.</summary>
        public bool IsOpenWater(int vertex) => _water.Contains(vertex) && !TryGetDrawbridge(vertex, out _);

        /// <summary>
        /// Whether a walker may step between two neighbouring points as far as water goes: never onto open water, and onto or off a
        /// drawbridge only at its two ends.
        /// </summary>
        public bool WaterAllowsStep(int from, int to) =>
            _water.Count == 0 || (!IsOpenWater(to) && IsBridgeEnd(from, to) && IsBridgeEnd(to, from));

        private bool IsBridgeEnd(int bridgePoint, int other) =>
            !TryGetDrawbridge(bridgePoint, out Drawbridge bridge) || other == bridge.Gate || other == bridge.FarBank;

        /// <summary>Edge steps from each grid point to the map border (<see cref="FlankingRule.BorderDistances"/>), worked out once.</summary>
        public IReadOnlyList<int> BorderDistances =>
            _borderDistances ?? (_borderDistances = FlankingRule.BorderDistances(_topology));

        /// <summary>
        /// The columns that placing a block at <paramref name="vertex"/> would add (not already standing), for the hover
        /// preview. Uses the same <see cref="SupportRule.ComputeColumns"/> as the castle itself.
        /// </summary>
        public List<VertexAddress> PreviewColumnsAdded(VertexAddress vertex)
        {
            var blocks = new HashSet<VertexAddress>(_blocks.Keys) { vertex };
            HashSet<VertexAddress> after = SupportRule.ComputeColumns(_topology, blocks, _settings.MaxOverhang);
            after.ExceptWith(_columns);
            var added = new List<VertexAddress>(after);
            added.Sort((a, b) => a.Level != b.Level ? a.Level.CompareTo(b.Level) : a.VertexIndex.CompareTo(b.VertexIndex));
            return added;
        }

        /// <summary>
        /// The siege starts (Test phase): the columns and stairs standing now are frozen. No new one appears until
        /// <see cref="EndSiege"/> or <see cref="Restore"/>, and one destroyed through <see cref="BreakColumn"/> or
        /// <see cref="BreakStair"/> stays broken. The drawbridges are frozen too, and raised, until <see cref="ReleaseDrawbridges"/>.
        /// </summary>
        public void BeginSiege()
        {
            _siegeColumns = new HashSet<VertexAddress>(_columns);
            _brokenColumns.Clear();
            _siegeStairs = new Dictionary<int, AccessStair>(_stairs);
            _brokenStairs.Clear();
            _siegeBridges = new Dictionary<int, Drawbridge>(_bridges);
            _brokenBridges.Clear();
            var caps = new Dictionary<VertexAddress, TowerCap>();
            foreach (VertexAddress block in _blocks.Keys)
            {
                TowerCap cap = TowerCapAt(block);
                if (cap != TowerCap.None) caps.Add(block, cap);
            }
            _siegeCaps = caps;
        }

        /// <summary>
        /// The siege ends (Review): forget the frozen and broken columns and stairs and derive both from the blocks again. The
        /// drawbridges stay as the wave left them until <see cref="ReleaseDrawbridges"/>.
        /// </summary>
        public void EndSiege()
        {
            if (_siegeColumns == null && _brokenColumns.Count == 0) return;
            ForgetSiege();
            RefreshColumnsAndRaise();
        }

        private void ForgetSiege()
        {
            _siegeColumns = null;
            _brokenColumns.Clear();
            _siegeStairs = null;
            _forgottenStairs.UnionWith(_brokenStairs);
            _brokenStairs.Clear();
        }

        /// <summary>Build returns (story 029): the drawbridges are derived from the castle again, lowered and whole.</summary>
        public void ReleaseDrawbridges()
        {
            if (_siegeBridges == null) return;
            ForgetBridges();
            RefreshColumnsAndRaise();
        }

        private void ForgetBridges()
        {
            _siegeBridges = null;
            _siegeCaps = null;
            _forgottenBridges.UnionWith(_brokenBridges);
            _brokenBridges.Clear();
        }

        /// <summary>
        /// A walker destroyed the drawbridge over the water point <paramref name="water"/> (story 029): it falls across the water and
        /// stays there until <see cref="ReleaseDrawbridges"/>. Returns false when none stands there or no siege runs.
        /// </summary>
        public bool BreakDrawbridge(int water)
        {
            if (_siegeBridges == null || !_bridges.ContainsKey(water)) return false;
            _brokenBridges.Add(water);
            RefreshColumnsAndRaise();
            return true;
        }

        /// <summary>
        /// A walker destroyed the stair on the ground point <paramref name="vertex"/> (story 020): it is broken for the rest of
        /// the siege. Nothing stands on a stair, so nothing falls. Returns false when no stair stands there or no siege runs.
        /// </summary>
        public bool BreakStair(int vertex)
        {
            if (_siegeStairs == null || !_stairs.ContainsKey(vertex)) return false;
            _brokenStairs.Add(vertex);
            RefreshColumnsAndRaise();
            return true;
        }

        /// <summary>
        /// A walker destroyed the ground column at <paramref name="vertex"/>: the ground-level run of its column segments is
        /// broken for the rest of the siege, then every block that no longer meets the reach rule falls
        /// (<see cref="CollapseUnsupported"/>). Returns false when no ground column stands there.
        /// </summary>
        public bool BreakColumn(int vertex)
        {
            if (_siegeColumns == null || !_columns.Contains(new VertexAddress(vertex, 0))) return false;
            for (int level = 0; _columns.Contains(new VertexAddress(vertex, level)); level++)
                _brokenColumns.Add(new VertexAddress(vertex, level));
            RefreshColumnsAndRaise();
            CollapseUnsupported();
            return true;
        }

        /// <summary>
        /// Remove, with <see cref="TryDemolish"/> (no undo history), every block that no longer meets the reach rule given the
        /// columns standing now, repeating until nothing is unsupported (story 040 AC-9). The keep stays. Events are raised
        /// once. Returns how many blocks fell.
        /// </summary>
        public int CollapseUnsupported()
        {
            int fallen = 0;
            bool wasDeferring = _deferEvents;
            _deferEvents = true;
            try
            {
                bool progress = true;
                while (progress)
                {
                    progress = false;
                    foreach (VertexAddress block in SupportRule.FindUnsupported(_topology, _blocks.Keys, _columns,
                                 _settings.MaxOverhang))
                        if (TryDemolish(block)) { fallen++; progress = true; }
                }
            }
            finally
            {
                _deferEvents = wasDeferring;
                if (!wasDeferring) FlushDeferredEvents();
            }
            return fallen;
        }

        /// <summary>Whether a block stands at the address.</summary>
        public bool Contains(VertexAddress vertex) => _blocks.ContainsKey(vertex);

        /// <summary>Read one block, if present.</summary>
        public bool TryGetBlock(VertexAddress vertex, out BlockRecord block) => _blocks.TryGetValue(vertex, out block);

        /// <summary>
        /// The vertex's ground level (story 028): the lowest <c>TerrainLevel</c> of the quads around it. Level 0 of a block
        /// on this vertex is this ground level.
        /// </summary>
        public int GroundLevel(int vertex)
        {
            int lowest = int.MaxValue;
            foreach (int quad in _topology.GetVertexQuads(vertex)) lowest = Math.Min(lowest, _topology.GroundLevel(quad));
            return lowest == int.MaxValue ? 0 : lowest;
        }

        /// <summary>Whether the vertex is rock (story 028): any quad around it is a rock outcrop, so nothing can be built on it.</summary>
        public bool IsRock(int vertex)
        {
            foreach (int quad in _topology.GetVertexQuads(vertex))
                if (_topology.IsRock(quad)) return true;
            return false;
        }

        /// <summary>The corner nibbles of one cell: its own level, the level above and the level below.</summary>
        public DualCellMask GetMask(DualCellAddress cell)
        {
            int[] corners = _grid.Quads[cell.QuadIndex];
            int here = 0, above = 0, below = 0;
            for (int corner = 0; corner < 4; corner++)
            {
                int vertex = corners[corner];
                // A column is solid like a block, so the pier and the deck it holds draw as one closed mass.
                if (Solid(new VertexAddress(vertex, cell.Level))) here |= 1 << corner;
                if (Solid(new VertexAddress(vertex, cell.Level + 1))) above |= 1 << corner;
                if (Solid(new VertexAddress(vertex, cell.Level - 1))) below |= 1 << corner;
            }
            return new DualCellMask((byte)here, (byte)above, (byte)below);
        }

        /// <summary>Check a placement without changing anything, and say why it is refused (<see cref="PlacementRefusal.None"/> when allowed).</summary>
        public bool CanPlace(VertexAddress vertex, string typeId, int colorIndex, out PlacementRefusal refusal)
        {
            refusal = CheckPlacement(vertex, typeId, colorIndex);
            return refusal == PlacementRefusal.None;
        }

        private PlacementRefusal CheckPlacement(VertexAddress vertex, string typeId, int colorIndex)
        {
            if (vertex.VertexIndex < 0 || vertex.VertexIndex >= _grid.Vertices.Count || vertex.Level < 0)
                return PlacementRefusal.OutsideGrid;
            if (IsRock(vertex.VertexIndex)) return PlacementRefusal.Rock;
            if (_water.Contains(vertex.VertexIndex)) return PlacementRefusal.Water; // story 029: at any level
            if (vertex.Level >= LevelCap) return PlacementRefusal.AboveHeightLimit;
            if (string.IsNullOrWhiteSpace(typeId)) return PlacementRefusal.NoBlockType;
            if (_blocks.TryGetValue(vertex, out BlockRecord existing) && existing.TypeId == _keepTypeId)
                return PlacementRefusal.KeepCannotBeRemoved;
            if (typeId == _keepTypeId)
            {
                // AC-10: the keep above level 0 needs a block directly under its point, never a column, never air.
                if (vertex.Level > 0 && !_blocks.ContainsKey(new VertexAddress(vertex.VertexIndex, vertex.Level - 1)))
                    return PlacementRefusal.KeepNeedsSolidGround;
                return PlacementRefusal.KeepAlreadyHere;
            }
            // AC-1: a block in the air needs something solid under its point (a block or a column) or a neighbouring point
            // on its own level that holds a block. How far the air reaches is the support rule's business (SupportRule).
            if (vertex.Level > 0 && !Solid(new VertexAddress(vertex.VertexIndex, vertex.Level - 1)) &&
                !HasNeighborOnLevel(vertex))
                return PlacementRefusal.NothingToHoldIt;
            if (_blocks.ContainsKey(vertex) && existing.TypeId == typeId && existing.ColorIndex == colorIndex)
                return PlacementRefusal.AlreadyBuilt;
            return PlacementRefusal.None;
        }

        private bool Solid(VertexAddress vertex) => _blocks.ContainsKey(vertex) || _columns.Contains(vertex);

        private bool HasNeighborOnLevel(VertexAddress vertex)
        {
            foreach (int neighbor in _topology.GetVertexNeighbors(vertex.VertexIndex))
                if (_blocks.ContainsKey(new VertexAddress(neighbor, vertex.Level))) return true;
            return false;
        }

        /// <summary>Check whether a point can be dug without changing anything, and say why it is refused (story 029 AC-2).</summary>
        public bool CanDig(int vertex, out PlacementRefusal refusal)
        {
            refusal = MoatRule.CheckGround(_topology, vertex);
            if (refusal == PlacementRefusal.None)
                refusal = _water.Contains(vertex) ? PlacementRefusal.AlreadyWater : CheckNothingStands(vertex);
            return refusal == PlacementRefusal.None;
        }

        // A block or column at any level is in the way. Columns stand only under a block on their own point.
        private PlacementRefusal CheckNothingStands(int vertex)
        {
            for (int level = 0; level < LevelCap; level++)
            {
                var address = new VertexAddress(vertex, level);
                if (address.Equals(_keepVertex)) return PlacementRefusal.KeepInTheWay;
                if (_columns.Contains(address)) return PlacementRefusal.ColumnInTheWay;
                if (_blocks.ContainsKey(address)) return PlacementRefusal.BlockInTheWay;
            }
            return PlacementRefusal.None;
        }

        /// <summary>
        /// Dig (<paramref name="dig"/> true) or fill in each point, as one undo step or as part of the open stroke. Points that
        /// refuse are skipped. Events are raised once. Returns how many points changed.
        /// </summary>
        public int ApplyWater(IEnumerable<int> points, bool dig)
        {
            if (points == null) throw new ArgumentNullException(nameof(points));
            var changes = new List<KeyValuePair<int, bool>>();
            var seen = new HashSet<int>();
            foreach (int point in points)
                if (seen.Add(point) && (dig ? CanDig(point, out _) : _water.Contains(point)))
                    changes.Add(new KeyValuePair<int, bool>(point, dig));
            if (changes.Count > 0) ApplyAndRecord(new Command(Array.Empty<Change>(), changes.ToArray()));
            return changes.Count;
        }

        /// <summary>Place a block, replacing a different type or colour already there. Returns false, changing nothing, when refused.</summary>
        public bool TryPlace(VertexAddress vertex, string typeId, int colorIndex = 0)
        {
            if (!CanPlace(vertex, typeId, colorIndex, out _)) return false;
            BlockRecord? before = _blocks.TryGetValue(vertex, out BlockRecord existing) ? existing : (BlockRecord?)null;
            ApplyAndRecord(new Command(new[] { new Change(vertex, before, new BlockRecord(typeId, colorIndex)) }));
            return true;
        }

        /// <summary>
        /// Remove a block; the keep is protected. Blocks above stay (no collapse, as in story 031). Returns false when
        /// there is nothing to remove.
        /// </summary>
        public bool TryRemove(VertexAddress vertex)
        {
            Command command = BuildRemoveCommand(vertex);
            if (command == null) return false;
            ApplyAndRecord(command);
            return true;
        }

        /// <summary>Remove a block exactly as <see cref="TryRemove"/> does, but leave the undo and redo history alone (the siege destroys it).</summary>
        public bool TryDemolish(VertexAddress vertex)
        {
            Command command = BuildRemoveCommand(vertex);
            if (command == null) return false;
            _demolished.Add(vertex);
            Apply(command, true);
            return true;
        }

        private Command BuildRemoveCommand(VertexAddress vertex)
        {
            if (!_blocks.TryGetValue(vertex, out BlockRecord existing) || existing.TypeId == _keepTypeId) return null;
            return new Command(new[] { new Change(vertex, existing, null) });
        }

        /// <summary>
        /// Apply a multi-vertex action as one undo step. Each edit goes through <see cref="TryPlace"/> or
        /// <see cref="TryRemove"/> in order, so later edits may lean on earlier ones; refused edits are skipped. Events are
        /// raised once, after the last edit. Returns how many edits changed the castle.
        /// </summary>
        public int ApplyEdits(IEnumerable<VertexEdit> edits)
        {
            if (edits == null) throw new ArgumentNullException(nameof(edits));
            BeginStroke();
            _deferEvents = true;
            int changed = 0;
            try
            {
                foreach (VertexEdit edit in edits)
                    if (edit.IsRemoval ? TryRemove(edit.Vertex) : TryPlace(edit.Vertex, edit.TypeId, edit.ColorIndex))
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

        /// <summary>Group live placement, removal, dig or fill edits into one undoable stroke.</summary>
        public void BeginStroke()
        {
            EndStroke();
            _strokeChanges = new Dictionary<VertexAddress, Change>();
            _strokeWater = new Dictionary<int, bool>();
        }

        /// <summary>Finish the current stroke. An empty stroke leaves undo and redo untouched.</summary>
        public void EndStroke()
        {
            if (_strokeChanges == null) return;
            var changes = new List<Change>(_strokeChanges.Count);
            foreach (Change change in _strokeChanges.Values)
                if (!SameRecord(change.Before, change.After)) changes.Add(change);
            _strokeChanges = null;
            var water = new List<KeyValuePair<int, bool>>();
            foreach (KeyValuePair<int, bool> before in _strokeWater)
                if (before.Value != _water.Contains(before.Key)) water.Add(new KeyValuePair<int, bool>(before.Key, !before.Value));
            _strokeWater = null;
            if (changes.Count == 0 && water.Count == 0) return;
            _undo.Push(new Command(changes.ToArray(), water.ToArray()));
            _redo.Clear();
        }

        /// <summary>Undo the latest placement, removal or stroke.</summary>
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

        /// <summary>
        /// Story 086: forget the undo and redo history, so a resumed run cannot undo the load itself (that would take the whole
        /// castle away). The castle does not change.
        /// </summary>
        public void ClearHistory()
        {
            EndStroke();
            _undo.Clear();
            _redo.Clear();
        }

        /// <summary>Record every block, the keep included, and the water, to restore later with <see cref="Restore"/>.</summary>
        public VertexCastleSnapshot Capture() => new VertexCastleSnapshot(_blocks, _water);

        /// <summary>
        /// Put the castle back to <paramref name="snapshot"/>: every block, the keep position and the water. The changes are one
        /// undoable step. Returns false when nothing needed to change.
        /// </summary>
        public bool Restore(VertexCastleSnapshot snapshot)
        {
            if (snapshot == null) throw new ArgumentNullException(nameof(snapshot));
            EndStroke();
            _demolished.Clear();
            // Restoring the snapshot brings the castle, its columns and its stairs back: the siege's frozen and broken ones are forgotten.
            bool wasSiege = _siegeColumns != null || _brokenColumns.Count > 0 || _siegeBridges != null;
            ForgetSiege();
            ForgetBridges();
            var changes = new List<Change>();
            foreach (KeyValuePair<VertexAddress, BlockRecord> now in _blocks)
            {
                BlockRecord? wanted = snapshot.TryGet(now.Key, out BlockRecord record) ? record : (BlockRecord?)null;
                if (!SameRecord(now.Value, wanted)) changes.Add(new Change(now.Key, now.Value, wanted));
            }
            foreach (KeyValuePair<VertexAddress, BlockRecord> wanted in snapshot.Blocks)
                if (!_blocks.ContainsKey(wanted.Key)) changes.Add(new Change(wanted.Key, null, wanted.Value));
            var water = new List<KeyValuePair<int, bool>>();
            foreach (int point in _water)
                if (!snapshot.Water.Contains(point)) water.Add(new KeyValuePair<int, bool>(point, false));
            foreach (int point in snapshot.Water)
                if (!_water.Contains(point)) water.Add(new KeyValuePair<int, bool>(point, true));
            if (changes.Count == 0 && water.Count == 0)
            {
                if (wasSiege) RefreshColumnsAndRaise();
                return false;
            }

            var command = new Command(changes.ToArray(), water.ToArray());
            Apply(command, true);
            _undo.Push(command);
            _redo.Clear();
            return true;
        }

        private static bool SameRecord(BlockRecord? a, BlockRecord? b) =>
            a.HasValue == b.HasValue && (!a.HasValue ||
                (a.Value.TypeId == b.Value.TypeId && a.Value.ColorIndex == b.Value.ColorIndex));

        private void ApplyAndRecord(Command command)
        {
            if (_strokeWater != null)
                foreach (KeyValuePair<int, bool> change in command.Water) _strokeWater.TryAdd(change.Key, _water.Contains(change.Key));
            Apply(command, true);
            if (_strokeChanges != null)
            {
                foreach (Change change in command.Changes)
                {
                    if (_strokeChanges.TryGetValue(change.Vertex, out Change earlier))
                        _strokeChanges[change.Vertex] = new Change(change.Vertex, earlier.Before, change.After);
                    else _strokeChanges.Add(change.Vertex, change);
                }
            }
            else
            {
                _undo.Push(command);
                _redo.Clear();
            }
        }

        private void Apply(Command command, bool forward)
        {
            var cells = new HashSet<DualCellAddress>();
            var vertices = new HashSet<int>();
            foreach (Change change in command.Changes)
            {
                CollectAffected(change.Vertex, vertices);
                BlockRecord? desired = forward ? change.After : change.Before;
                if (desired.HasValue)
                {
                    _blocks[change.Vertex] = desired.Value;
                    _demolished.Remove(change.Vertex);
                    if (desired.Value.TypeId == _keepTypeId) _keepVertex = change.Vertex;
                }
                else _blocks.Remove(change.Vertex);

                // Level h of this vertex is Here of (q, h), Above of (q, h - 1) and Below of (q, h + 1).
                foreach (int quad in _topology.GetVertexQuads(change.Vertex.VertexIndex))
                    for (int level = change.Vertex.Level - 1; level <= change.Vertex.Level + 1; level++)
                        if (level >= 0 && level < LevelCap) cells.Add(new DualCellAddress(quad, level));
            }

            if (_siegeColumns == null) _siegeCaps = null; // an edit in Review: the player is building again

            // Before the water: a column that goes in this step must not refuse it. Water holds nothing up.
            if (command.Changes.Length > 0) RefreshColumns(cells);
            foreach (KeyValuePair<int, bool> change in command.Water)
            {
                bool wet = forward ? change.Value : !change.Value;
                // A block the siege demolished leaves no undo entry, so its point may have been dug since. Redoing the block and then
                // the dig must not put water under it.
                if (wet && CheckNothingStands(change.Key) != PlacementRefusal.None) continue;
                if (!(wet ? _water.Add(change.Key) : _water.Remove(change.Key))) continue;
                WaterVersion++;
                CollectAffected(new VertexAddress(change.Key, 0), vertices); // a gate next to it can come or go, and a gatehouse with it
                AddGroundCells(change.Key, cells);
            }

            Raise(cells, vertices);
        }

        private void AddGroundCells(int vertex, HashSet<DualCellAddress> cells)
        {
            foreach (int quad in _topology.GetVertexQuads(vertex)) cells.Add(new DualCellAddress(quad, 0));
        }

        private void Raise(HashSet<DualCellAddress> cells, HashSet<int> vertices)
        {
            if (_deferEvents)
            {
                _deferredCells.UnionWith(cells);
                _deferredVertices.UnionWith(vertices);
                return;
            }
            RefreshAccess(cells, vertices);
            RefreshBridges(cells, vertices);
            ShapesAffected?.Invoke(new List<int>(vertices));
            CellsChanged?.Invoke(new List<DualCellAddress>(cells));
            StateChanged?.Invoke();
        }

        private void RefreshColumnsAndRaise()
        {
            var cells = new HashSet<DualCellAddress>();
            RefreshColumns(cells);
            Raise(cells, new HashSet<int>());
        }

        // Re-derive the columns from the blocks (or, during the siege, keep the frozen ones that still stand and still hold
        // something) and name the dual cells around every column that appeared or went.
        private void RefreshColumns(HashSet<DualCellAddress> cells)
        {
            HashSet<VertexAddress> next = _siegeColumns == null
                ? SupportRule.ComputeColumns(_topology, _blocks.Keys, _settings.MaxOverhang)
                : SurvivingSiegeColumns();
            foreach (VertexAddress column in next)
                if (!_columns.Contains(column)) AddColumnCells(column, cells);
            foreach (VertexAddress column in _columns)
                if (!next.Contains(column)) AddColumnCells(column, cells);
            _columns = next;
        }

        // Re-derive the doors and stairs from the blocks and columns (during the siege, keep the frozen stairs that are not
        // broken) and name the dual cells and the points around every stair that appeared, went or changed its climb. Once per
        // batch: no placement depends on it.
        private void RefreshAccess(HashSet<DualCellAddress> cells, HashSet<int> vertices)
        {
            _access = AccessRule.Compute(this);
            var next = new Dictionary<int, AccessStair>();
            if (_siegeStairs == null)
            {
                foreach (AccessRun run in _access.Runs)
                    if (run.Stair.HasValue) next.Add(run.Stair.Value.Point, run.Stair.Value);
            }
            else
                foreach (AccessStair stair in _siegeStairs.Values)
                    if (!_brokenStairs.Contains(stair.Point)) next.Add(stair.Point, stair);
            foreach (AccessStair stair in next.Values)
                if (!_stairs.TryGetValue(stair.Point, out AccessStair before) || !before.Equals(stair))
                    AddStairSurroundings(stair.Point, cells, vertices);
            foreach (int point in _stairs.Keys)
                if (!next.ContainsKey(point)) AddStairSurroundings(point, cells, vertices);
            // A broken stair is gone from _stairs already, but its gap in the crenels lasted until the siege was forgotten.
            foreach (int point in _forgottenStairs) AddStairSurroundings(point, cells, vertices);
            _forgottenStairs.Clear();
            _stairs = next;
        }

        // Re-derive the drawbridges from the castle (while they are frozen, keep those that are not broken and still have water under
        // them: water can be filled in during Review, and a broken one stays broken if that is undone) and name the surroundings of every one that appeared, went or broke.
        private void RefreshBridges(HashSet<DualCellAddress> cells, HashSet<int> vertices)
        {
            var next = new Dictionary<int, Drawbridge>();
            if (_siegeBridges == null)
                foreach (Drawbridge bridge in MoatRule.Compute(this)) next.Add(bridge.Water, bridge);
            else
                foreach (Drawbridge bridge in _siegeBridges.Values)
                    if (_water.Contains(bridge.Water) && !_brokenBridges.Contains(bridge.Water)) next.Add(bridge.Water, bridge);
            foreach (Drawbridge bridge in next.Values)
                if (!_bridges.TryGetValue(bridge.Water, out Drawbridge before) || !before.Equals(bridge))
                    AddStairSurroundings(bridge.Water, cells, vertices);
            foreach (int water in _bridges.Keys)
                if (!next.ContainsKey(water)) AddStairSurroundings(water, cells, vertices);
            foreach (int water in _forgottenBridges) AddStairSurroundings(water, cells, vertices);
            _forgottenBridges.Clear();
            _bridges = next;
        }

        private void AddStairSurroundings(int point, HashSet<DualCellAddress> cells, HashSet<int> vertices)
        {
            vertices.Add(point);
            vertices.UnionWith(_topology.GetVertexNeighbors(point));
            AddGroundCells(point, cells);
        }

        private void AddColumnCells(VertexAddress column, HashSet<DualCellAddress> cells)
        {
            foreach (int quad in _topology.GetVertexQuads(column.VertexIndex))
                for (int level = column.Level - 1; level <= column.Level + 1; level++)
                    if (level >= 0 && level < LevelCap) cells.Add(new DualCellAddress(quad, level));
        }

        // A frozen column survives while it is not broken, rests on the ground or a block or a surviving column, and holds a
        // block (or a surviving column that does).
        private HashSet<VertexAddress> SurvivingSiegeColumns()
        {
            var ordered = new List<VertexAddress>(_siegeColumns);
            ordered.Sort((a, b) => a.Level != b.Level ? a.Level.CompareTo(b.Level) : a.VertexIndex.CompareTo(b.VertexIndex));
            var standing = new HashSet<VertexAddress>();
            foreach (VertexAddress column in ordered)
            {
                var under = new VertexAddress(column.VertexIndex, column.Level - 1);
                if (!_brokenColumns.Contains(column) && (column.Level == 0 || _blocks.ContainsKey(under) || standing.Contains(under)))
                    standing.Add(column);
            }
            var holding = new HashSet<VertexAddress>();
            for (int i = ordered.Count - 1; i >= 0; i--)
            {
                VertexAddress column = ordered[i];
                var above = new VertexAddress(column.VertexIndex, column.Level + 1);
                if (standing.Contains(column) && (_blocks.ContainsKey(above) || holding.Contains(above))) holding.Add(column);
            }
            return holding;
        }

        private void FlushDeferredEvents()
        {
            if (_deferredCells.Count == 0) return;
            var cells = new HashSet<DualCellAddress>(_deferredCells);
            var vertices = new HashSet<int>(_deferredVertices);
            _deferredCells.Clear();
            _deferredVertices.Clear();
            Raise(cells, vertices);
        }
    }
}
