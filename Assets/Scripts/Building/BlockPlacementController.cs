using System;
using System.Collections.Generic;
using CastleArchitect.DualGrid;
using CastleArchitect.Grid;
using CastleArchitect.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CastleArchitect.Building
{
    /// <summary>
    /// Mouse placement and keyboard selection on the dual grid (story 034, <c>design/game-brief.md</c>). Left click places a
    /// block on the grid point under the cursor (ground, block top or block side), right click removes one, strokes paint a
    /// run on one level, Ctrl+Z / Ctrl+Y undo and redo. With the Moat tool (key 3, story 029) a right drag digs grid points and a
    /// left drag fills them in. Owns the <see cref="VertexCastleState"/> and binds it to the
    /// <see cref="DualCastleView"/>. The siege (story 037) runs on this castle.
    /// </summary>
    public sealed class BlockPlacementController : MonoBehaviour
    {
        [SerializeField] private GridRenderer _gridRenderer;
        [SerializeField] private BlockPalette _palette;
        [SerializeField] private UnityEngine.Camera _viewCamera;
        [SerializeField] private BuildSettings _settings = new BuildSettings();
        [SerializeField] private bool _seedPreviewBlocks;
        [SerializeField] private TextAsset _placementReasons;
        [SerializeField] private TextAsset _buildTools;
        [SerializeField] private DualCastleView _castleView;

        // What the pointer is over: the block it would remove and the empty point a placement would fill. A face whose
        // empty side lies off the grid has a solid vertex but no empty one.
        private struct Pick
        {
            public bool HasSolid;
            public VertexAddress Solid;
            public bool HasEmpty;
            public VertexAddress Empty;
        }

        private enum StrokeMode { None, Build, Erase }

        // A shape drag (line or box, build or erase) or a Ctrl+drag box selection (story 038).
        private enum DragMode { None, Shape, Select }

        private VertexCastleState _vertexState;
        private PlacementHoverPreview _hoverPreview;
        private BuildToolSettings _toolSettings;
        private VertexBuildTools _vertexTools;
        private BuildTool _tool = BuildTool.Brush;
        private MirrorAxis _mirror = MirrorAxis.Off;
        private DragMode _drag;
        private bool _dragErase;
        private bool _dragAlt;
        private Pick _dragPick;
        private VertexAddress _dragStart;
        private int _dragEnd;
        private readonly List<int> _selection = new List<int>();
        private int _selectionLevel;
        private readonly BuildClipboard _clipboard = new BuildClipboard();
        private bool _pasting;
        private string _toolNote;
        private int _selectedTypeIndex;
        private int _selectedColorIndex;
        private bool _moat;       // the Moat tool is chosen in place of a block type (story 029)
        private bool _strokeMoat; // and it was when the running stroke started
        private StrokeMode _strokeMode;
        private int _strokeLevel;
        private string _strokeTypeId;
        private Vector2 _previousStrokePosition;
        private readonly HashSet<VertexAddress> _strokeVisited = new HashSet<VertexAddress>();
        private readonly Vector2[] _corners = new Vector2[4];
        private Func<Vector2, bool> _additionalHudHitTest;
        private Func<bool> _pointerCapture; // story 082: the mend tool holds the pointer while this is true
        private bool _editingAllowed = true;
        private bool _inputLocked;
        private bool _escapeRouted;
        private ClayUi _ui;
        private string _strokeFeedback;
        private float _feedbackUntil;
        // Story 080 (Siege): every player edit is priced and paid through the ledger; null in Sandbox (no credits, no prices).
        private CreditLedger _ledger;
        private PlacementReasons _reasons;
        private int _castleVersion; // bumped on every castle change, so a cached price is never stale
        private string _quoteKey;
        private EditQuote _quote;
        private string _hoverPrice; // the hovered click's price, refund or refusal (Siege), or null
        private bool _hoverUnaffordable;
        private bool _refusedForCredits; // the last priced edit was refused for credits (its note is already up)

        /// <summary>The vertex castle being edited; null until the scene starts.</summary>
        public VertexCastleState VertexState => _vertexState;

        /// <summary>The block palette in use: one Building type plus the Keep.</summary>
        public BlockPalette Palette => _palette;

        /// <summary>The cutaway view (story 025): Q / E move the cut level, X switches it. View only.</summary>
        public CutawayState Cutaway => _castleView.Cutaway;

        /// <summary>The material of the cutaway's flat caps; available once the scene has started.</summary>
        public Material CutCapMaterial => _castleView.CutCapMaterial;

        /// <summary>Set the look-only portcullis pose and whether Test freezes gateway membership (story 046).</summary>
        public void SetGateLook(bool raised, bool freezeGateways) => _castleView.SetGateLook(raised, freezeGateways);

        /// <summary>Use the torch material, phase and actual decor for authored house windows.</summary>
        public void SetHouseLook(Material glow,CastleArchitect.Siege.SiegeLookSettings.DecorLook look,System.Func<DecorSet> decor,bool lit)
            => _castleView.SetHouseLook(glow,look,decor,lit);

        /// <summary>How high the roof stands over the top of a block that carries one (<see cref="DualCastleView.TryGetRoofRise"/>).</summary>
        public bool TryGetRoofRise(VertexAddress block, out float rise) => _castleView.TryGetRoofRise(block, out rise);

        /// <summary>How high the cap of a tower stands over the top of its block (<see cref="DualCastleView.TowerCapRise"/>).</summary>
        public float TowerCapRise(VertexAddress block) => _castleView.TowerCapRise(block);

        /// <summary>Story 049: the highest point of a tower's cap over its top block, the cutaway ignored (<see cref="DualCastleView.TowerCapTop"/>).</summary>
        public float TowerCapTop(VertexAddress block) => _castleView != null ? _castleView.TowerCapTop(block) : 0f;

        /// <summary>The castle view's transform, the space of the triangles the two collectors below give; null before the view is set (story 050).</summary>
        internal Transform CastleViewTransform => _castleView != null ? _castleView.transform : null;

        /// <summary>The triangles drawn for one block (<see cref="DualCastleView.CollectBlockTriangles"/>, story 050). Appends.</summary>
        internal void CollectBlockTriangles(VertexAddress block, List<Vector3> triangles) => _castleView.CollectBlockTriangles(block, triangles);

        /// <summary>The castle's block triangles near a place (<see cref="DualCastleView.CollectCastleTriangles"/>, story 050). Appends.</summary>
        internal void CollectCastleTriangles(Vector2 near, float reach, List<Vector3> triangles) => _castleView.CollectCastleTriangles(near, reach, triangles);

        /// <summary>The meshes the castle's block triangles near a place come from (<see cref="DualCastleView.CollectCastleMeshes"/>, story 050). Appends.</summary>
        internal void CollectCastleMeshes(Vector2 near, float reach, List<Mesh> meshes) => _castleView.CollectCastleMeshes(near, reach, meshes);

        /// <summary>A castle mesh's triangles (<see cref="DualCastleView.AppendTriangles"/>, story 050). Appends.</summary>
        internal void AppendTriangles(Mesh mesh, List<Vector3> triangles) => _castleView.AppendTriangles(mesh, triangles);

        /// <summary>The triangles of the castle's window panes (<see cref="DualCastleView.CollectWindowTriangles"/>, story 050). Appends.</summary>
        internal void CollectWindowTriangles(List<Vector3> triangles) => _castleView.CollectWindowTriangles(triangles);

        /// <summary>The triangles of the authored keep's door and window slots, no patch goes over one (story 049). Appends.</summary>
        internal void CollectKeepOpeningTriangles(List<Vector3> triangles) =>
            _castleView.CollectKeepTriangles(_vertexState.KeepVertex, triangles, true);

        /// <summary>Whether the keep is drawn from its authored pieces (<see cref="DualCastleView.DrawsAuthoredKeep"/>, story 049).</summary>
        public bool DrawsAuthoredKeep => _castleView != null && _castleView.DrawsAuthoredKeep;

        /// <summary>The shape of an octagon tower (<see cref="DualCastleView.TryGetTowerShape"/>).</summary>
        public bool TryGetTowerShape(VertexAddress top, out TowerShape shape) => _castleView.TryGetTowerShape(top, out shape);

        /// <summary>The actual authored gateway frame used for surface damage.</summary>
        public bool TryGetGatewayFrame(int vertex, out DualCastleView.GatewayFrame frame) => _castleView.TryGetGatewayFrame(vertex, out frame);

        /// <summary>Whether neighbouring damage would be buried in an authored gate's stone.</summary>
        public bool ContainsGatewayStone(Vector3 point) => _castleView.ContainsGatewayStone(point);

        /// <summary>The current authored gateway surface in grid coordinates, or null.</summary>
        public Mesh GatewaySurface(int vertex) => _castleView.GatewaySurface(vertex);

        /// <summary>The bare octagon of a tower that fell (<see cref="DualCastleView.TryGetFallenTowerShape"/>).</summary>
        public bool TryGetFallenTowerShape(int vertex, out TowerShape shape) => _castleView.TryGetFallenTowerShape(vertex, out shape);

        /// <summary>
        /// Grid-local height of the cut plane at a grid point: the top of the cut level there, or infinity with no cut.
        /// </summary>
        public float CutPlaneHeight(int vertex) => Cutaway.HiddenAbove == int.MaxValue
            ? float.PositiveInfinity
            : GroundHeight(vertex) + (Cutaway.HiddenAbove + 1) * BlockHeight;

        /// <summary>Height of one build level.</summary>
        public float BlockHeight => _settings.BlockHeight;

        /// <summary>Whether placement, removal, undo and hover are on (see <see cref="SetEditingAllowed"/>).</summary>
        public bool EditingAllowed => _editingAllowed;

        /// <summary>Tuning for the painting tools, from <c>BuildTools.json</c> (used again by story 038).</summary>
        public BuildToolSettings ToolSettings => _toolSettings;

        /// <summary>The hover outline the tower range rings follow (story 037).</summary>
        internal PlacementHoverPreview HoverPreview => _hoverPreview;

        /// <summary>Grid point of the block under the pointer (so hovering a tower shows its range), or -1 when none.</summary>
        internal int HoverSolidVertex { get; private set; } = -1;

        /// <summary>The painting tool a left drag uses (L line, B box, F fill; the same key again: brush).</summary>
        public BuildTool CurrentTool => _tool;

        /// <summary>The mirror axis through the keep (key M cycles off, left / right, front / back).</summary>
        public MirrorAxis Mirror => _mirror;

        /// <summary>The painting tools on grid points (story 038); null until the scene starts.</summary>
        public VertexBuildTools VertexTools => _vertexTools;

        /// <summary>Number of grid points in the current Ctrl+drag box selection (story 038).</summary>
        public int SelectionCount => _selection.Count;

        /// <summary>
        /// Copy the blocks standing on the selected grid points into <paramref name="clipboard"/> (used by the save-blueprint
        /// panel, story 027 on the vertex model). Returns how many blocks were copied; 0 with no selection or no blocks.
        /// </summary>
        public int CopySelectionTo(BuildClipboard clipboard)
        {
            if (clipboard == null) throw new ArgumentNullException(nameof(clipboard));
            if (_vertexState == null || _selection.Count == 0) return 0;
            return clipboard.CopyVertices(_vertexState, _selection, _selectionLevel, _vertexTools,
                _toolSettings.ClipboardMaxCells);
        }

        /// <summary>
        /// Start pasting a blueprint (story 027): its entries replace the clipboard, and the next click places them as one
        /// undo step, exactly like Ctrl+V. Returns false, changing nothing, when editing is off or there are no entries.
        /// </summary>
        public bool PasteBlueprint(IEnumerable<BuildClipboard.Entry> entries)
        {
            if (entries == null || _vertexState == null || !_editingAllowed) return false;
            if (_clipboard.Load(entries, _toolSettings.ClipboardMaxCells) == 0) return false;
            BeginPaste();
            return true;
        }


        /// <summary>Turn all placement, removal, undo and hover off or on (the siege locks building during Test).</summary>
        public void SetEditingAllowed(bool allowed)
        {
            _editingAllowed = allowed;
            if (allowed) return;
            EndActiveStroke();
            CancelDrag();
            _pasting = false;
            _hoverPreview?.Hide();
        }

        /// <summary>
        /// Whether the front end holds world input (story 060: Pause or Title is up). Separate from
        /// <see cref="EditingAllowed"/>, which the siege and the Save/Load panel own: neither lock lifts the other.
        /// </summary>
        public bool InputLocked => _inputLocked;

        /// <summary>
        /// Lock or unlock world input for the front end (story 060): while locked no click, drag, key tool, undo or hover
        /// reaches the board and the help panel hides. Locking ends a running stroke and cancels a drag.
        /// </summary>
        public void SetInputLocked(bool locked)
        {
            _inputLocked = locked;
            if (!locked) return;
            EndActiveStroke();
            CancelDrag();
            _hoverPreview?.Hide();
            HoverSolidVertex = -1;
        }

        /// <summary>
        /// Whether Esc would back out a build step now (story 060, Esc order step 4): a paste, a drag, a selection or a
        /// non-brush tool, while editing is on.
        /// </summary>
        public bool CanBackOut => _vertexState != null && _editingAllowed && !_inputLocked &&
            (_pasting || _drag != DragMode.None || _selection.Count > 0 || _tool != BuildTool.Brush);

        /// <summary>
        /// Back out one build step (Esc order step 4): a paste, then a drag, then the selection, then the tool (back to
        /// the brush).
        /// </summary>
        public void BackOut()
        {
            if (_pasting) _pasting = false;
            else if (_drag != DragMode.None) CancelDrag();
            else if (_selection.Count > 0) _selection.Clear();
            else _tool = BuildTool.Brush;
        }

        /// <summary>
        /// Story 060: when true the front end's <c>EscOrder</c> answers Esc and calls <see cref="BackOut"/>, so this
        /// controller no longer reads the key itself. Scenes without a front end keep the old behaviour.
        /// </summary>
        public void SetEscapeRouted(bool routed) => _escapeRouted = routed;

        /// <summary>Allow a preview overlay to reserve screen space from painting and hover.</summary>
        public void SetAdditionalHudHitTest(Func<Vector2, bool> hitTest) => _additionalHudHitTest = hitTest;

        /// <summary>
        /// Story 082: give the pointer to another tool (the Siege mend tool) while <paramref name="captured"/> returns true:
        /// no painting, erasing, dragging or hover preview then; keys still work. Null gives the pointer back.
        /// </summary>
        public void SetPointerCapture(Func<bool> captured) => _pointerCapture = captured;

        /// <summary>
        /// Story 082: what the pointer at <paramref name="screenPosition"/> (screen pixels) is over, as painting sees it: the
        /// block a removal would take (<paramref name="solid"/>) and the free point a placement would fill
        /// (<paramref name="empty"/>), each null when there is none. False when it is over neither.
        /// </summary>
        public bool TryPickPoints(Vector2 screenPosition, out VertexAddress? solid, out VertexAddress? empty)
        {
            solid = null;
            empty = null;
            if (_vertexState == null || !TryPick(screenPosition, out Pick pick)) return false;
            if (pick.HasSolid) solid = pick.Solid;
            if (pick.HasEmpty) empty = pick.Empty;
            return pick.HasSolid || pick.HasEmpty;
        }

        /// <summary>Story 082: the player-facing line for <paramref name="refusal"/>, from <c>PlacementReasons.json</c>.</summary>
        public string RefusalLine(PlacementRefusal refusal) => _reasons != null ? _reasons.Line(refusal) : refusal.ToString();

        /// <summary>Story 082: where the pointer is in screen pixels: <see cref="PinnedPointer"/> in a staged capture, else the mouse.</summary>
        public Vector2? PointerPosition => PinnedPointer ?? (Mouse.current != null ? Mouse.current.position.ReadValue() : (Vector2?)null);

        /// <summary>Bind scene references when authoring a preview through Unity Editor APIs.</summary>
        public void Configure(GridRenderer gridRenderer, BlockPalette palette, UnityEngine.Camera viewCamera,
            bool seedPreviewBlocks, TextAsset placementReasons = null, TextAsset buildTools = null,
            DualCastleView castleView = null)
        {
            _gridRenderer = gridRenderer;
            _palette = palette;
            _viewCamera = viewCamera;
            _seedPreviewBlocks = seedPreviewBlocks;
            if (placementReasons != null) _placementReasons = placementReasons; // a re-configure keeps the reasons file
            if (buildTools != null) _buildTools = buildTools;
            if (castleView != null) _castleView = castleView;
        }

        /// <summary>
        /// Capture hook (story 080 evidence): a fixed pointer position in screen pixels for hidden runs, where no mouse moves.
        /// Hover and the hover note follow it instead of the mouse. Null: the real mouse.
        /// </summary>
        internal Vector2? PinnedPointer { get; set; }

        /// <summary>The Siege credits every edit is paid from (story 080); null in Sandbox.</summary>
        public CreditLedger Ledger => _ledger;

        /// <summary>
        /// Story 080: price every placement, removal, tool use, dig, fill, undo and redo through <paramref name="ledger"/>, show
        /// the price by the cursor and refuse what the player cannot pay for. Null (Sandbox) turns credits and prices off.
        /// </summary>
        public void SetLedger(CreditLedger ledger)
        {
            _ledger = ledger;
            _quoteKey = null;
            _hoverPrice = null;
        }

        /// <summary>Whether the Moat tool (key 3, story 029) is selected in place of a block type.</summary>
        public bool MoatSelected => _moat;

        /// <summary>Screenshot aid: select palette entry <paramref name="index"/> as the 1 / 2 keys do.</summary>
        internal void SelectPaletteEntry(int index) => SelectType(index);

        private void Start()
        {
            if (_gridRenderer == null || _gridRenderer.Data == null || _palette == null)
                throw new InvalidOperationException("Block placement needs a generated grid and a block palette.");
            if (_castleView == null) throw new InvalidOperationException("Block placement needs a DualCastleView.");
            if (_viewCamera == null) _viewCamera = UnityEngine.Camera.main;
            if (_viewCamera == null) throw new InvalidOperationException("Block placement needs a camera.");

            GridData grid = _gridRenderer.Data;
            var topology = new QuadTopology(grid);
            _vertexState = new VertexCastleState(grid, topology, _settings, _palette.Keep.Id,
                FindClosestVertex(topology, Vector2.zero));
            _castleView.Bind(grid, _vertexState, _palette, _settings.BlockHeight, _gridRenderer.transform);
            if (_placementReasons == null)
                Debug.LogWarning("Block placement has no PlacementReasons.json: refusals show their value names.");
            _reasons = _placementReasons != null ? PlacementReasons.Parse(_placementReasons.text) : null;
            _hoverPreview = new PlacementHoverPreview(_gridRenderer.transform, grid, _vertexState, _reasons);
            _vertexState.StateChanged += OnCastleChanged;
            if (_buildTools == null)
                Debug.LogWarning("Block placement has no BuildTools.json: the painting tools use their default tuning.");
            _toolSettings = BuildToolSettings.Parse(_buildTools != null ? _buildTools.text : null);
            _vertexTools = new VertexBuildTools(grid, _vertexState, _toolSettings);
            if (_seedPreviewBlocks) SeedPreviewBlocks(topology);
        }

        private void OnDestroy()
        {
            if (_vertexState != null) _vertexState.StateChanged -= OnCastleChanged;
            EndActiveStroke();
            _hoverPreview?.Dispose();
            _ui?.Dispose();
        }

        private void OnDisable() => EndActiveStroke();

        private void OnCastleChanged() => _castleVersion++;

        private void OnApplicationFocus(bool focused)
        {
            if (!focused) EndActiveStroke();
        }

        private void Update()
        {
            if (_vertexState == null || !_editingAllowed || _inputLocked) return;
            Keyboard keyboard = Keyboard.current;
            Mouse mouse = Mouse.current;
            bool control = keyboard != null && (keyboard.leftCtrlKey.isPressed || keyboard.rightCtrlKey.isPressed);
            bool alt = keyboard != null && (keyboard.leftAltKey.isPressed || keyboard.rightAltKey.isPressed);
            if (keyboard != null)
            {
                if (control && keyboard.zKey.wasPressedThisFrame)
                {
                    UndoOrRedo(true);
                    return;
                }
                if (control && keyboard.yKey.wasPressedThisFrame)
                {
                    UndoOrRedo(false);
                    return;
                }
                if (keyboard.digit1Key.wasPressedThisFrame) SelectType(0);
                if (keyboard.digit2Key.wasPressedThisFrame) SelectType(1);
                if (keyboard.digit3Key.wasPressedThisFrame) SelectMoat();
                if (keyboard.cKey.wasPressedThisFrame)
                {
                    if (control) CopySelection();
                    else _selectedColorIndex = (_selectedColorIndex + 1) % CastleArchitect.View.CastleVisualStyle.ColorCount;
                }
                if (control && keyboard.vKey.wasPressedThisFrame) BeginPaste();
                if (!control)
                {
                    if (keyboard.lKey.wasPressedThisFrame) ToggleTool(BuildTool.Line);
                    if (keyboard.bKey.wasPressedThisFrame) ToggleTool(BuildTool.Box);
                    if (keyboard.fKey.wasPressedThisFrame) ToggleTool(BuildTool.Fill);
                    if (keyboard.mKey.wasPressedThisFrame) CycleMirror();
                    if (keyboard.qKey.wasPressedThisFrame) Cutaway.Lower(HighestLevel());
                    if (keyboard.eKey.wasPressedThisFrame) Cutaway.Raise(HighestLevel());
                    if (keyboard.xKey.wasPressedThisFrame) Cutaway.Toggle(HighestLevel());
                }
                if (!_escapeRouted && keyboard.escapeKey.wasPressedThisFrame) BackOut();
                if (keyboard.gKey.wasPressedThisFrame) _gridRenderer.SetGridVisible(!_gridRenderer.GridVisible);
            }
            if (mouse == null || (_pointerCapture != null && _pointerCapture())) // story 082: the mend tool has the pointer
            {
                EndActiveStroke();
                CancelDrag();
                _hoverPreview.Hide();
                HoverSolidVertex = -1;
                _toolNote = null;
                _hoverPrice = null;
                return;
            }

            Vector2 screenPosition = PinnedPointer ?? mouse.position.ReadValue();
            bool overHud = HelpPanel.Contains(new Vector2(screenPosition.x, Screen.height - screenPosition.y)) ||
                (_additionalHudHitTest != null && _additionalHudHitTest(screenPosition));
            bool startedStroke = false;
            if (_strokeMode == StrokeMode.None && _drag == DragMode.None && !overHud && !mouse.middleButton.isPressed)
            {
                if (mouse.leftButton.wasPressedThisFrame && !mouse.rightButton.isPressed)
                    startedStroke = StartLeft(screenPosition, control, alt);
                else if (mouse.rightButton.wasPressedThisFrame && !mouse.leftButton.isPressed)
                    startedStroke = StartRight(screenPosition, alt);
            }
            if (_strokeMode != StrokeMode.None)
            {
                bool held = _strokeMode == StrokeMode.Build ? mouse.leftButton.isPressed : mouse.rightButton.isPressed;
                if (!held || mouse.middleButton.isPressed) EndActiveStroke();
                else
                {
                    if (!overHud && !startedStroke) PaintStrokeSegment(_previousStrokePosition, screenPosition);
                    _previousStrokePosition = screenPosition;
                }
            }
            if (_drag != DragMode.None) UpdateDrag(mouse, screenPosition, alt);

            if (_drag != DragMode.None)
            {
                _hoverPreview.Hide(); // The drag's own note stands in for the hover.
                return;
            }
            _toolNote = null;
            _hoverPrice = null;
            HoverSolidVertex = -1;
            if (_pasting)
            {
                _hoverPreview.Hide();
                _toolNote = "Paste " + _clipboard.Entries.Count + " blocks  •  click to place, Esc cancels" +
                    PastePriceNote(screenPosition);
            }
            else if (mouse.middleButton.isPressed || mouse.leftButton.isPressed || mouse.rightButton.isPressed || overHud ||
                !TryPick(screenPosition, out Pick hovered) || !(hovered.HasSolid || hovered.HasEmpty))
                _hoverPreview.Hide();
            else if (_moat)
            {
                HoverSolidVertex = hovered.HasSolid ? hovered.Solid.VertexIndex : -1;
                _hoverPreview.ShowDig(GroundPointOf(hovered));
                PriceHover(hovered);
            }
            else if (!hovered.HasEmpty)
            {
                _hoverPreview.Hide();
                HoverSolidVertex = hovered.Solid.VertexIndex;
            }
            else
            {
                HoverSolidVertex = hovered.HasSolid ? hovered.Solid.VertexIndex : -1;
                _hoverPreview.Show(hovered.Empty, _palette.Definitions[_selectedTypeIndex].Id, _selectedColorIndex,
                    BlockHeight);
                PriceHover(hovered);
            }
        }

        // A left press: paste, select (Ctrl), eyedropper (Alt, except Box where Alt fills), or the current tool. Returns
        // true when a brush stroke started this frame.
        private bool StartLeft(Vector2 screenPosition, bool control, bool alt)
        {
            if (_pasting)
            {
                ApplyPaste(screenPosition);
                return false;
            }
            if (control)
            {
                StartDrag(screenPosition, DragMode.Select, false, false);
                return false;
            }
            if (alt && _tool != BuildTool.Box)
            {
                Eyedrop(screenPosition);
                return false;
            }
            switch (_tool)
            {
                case BuildTool.Line:
                case BuildTool.Box:
                    StartDrag(screenPosition, DragMode.Shape, false, alt);
                    return false;
                case BuildTool.Fill:
                    Fill(screenPosition);
                    return false;
                default:
                    return StartStroke(screenPosition, true);
            }
        }

        // A right press: cancels a paste; with Line or Box, an erase line or box; otherwise the erase stroke. With the Moat tool
        // each of these digs, and the same left press fills in.
        private bool StartRight(Vector2 screenPosition, bool alt)
        {
            if (_pasting)
            {
                _pasting = false;
                return false;
            }
            if (_tool == BuildTool.Line || _tool == BuildTool.Box)
            {
                StartDrag(screenPosition, DragMode.Shape, true, _moat && alt);
                return false;
            }
            return StartStroke(screenPosition, false);
        }

        private bool StartStroke(Vector2 screenPosition, bool build)
        {
            if (!TryPick(screenPosition, out Pick pick)) return false;
            if (_moat)
            {
                _strokeMode = build ? StrokeMode.Build : StrokeMode.Erase;
                _strokeMoat = true;
                _previousStrokePosition = screenPosition;
                _strokeVisited.Clear();
                _vertexState.BeginStroke();
                ApplyWaterStroke(GroundPointOf(pick));
                return true;
            }
            if (build ? !pick.HasEmpty : !pick.HasSolid) return false;
            _strokeMode = build ? StrokeMode.Build : StrokeMode.Erase;
            _strokeLevel = build ? pick.Empty.Level : pick.Solid.Level;
            _strokeTypeId = _palette.Definitions[_selectedTypeIndex].Id;
            _previousStrokePosition = screenPosition;
            _strokeVisited.Clear();
            _vertexState.BeginStroke();
            ApplyStrokeVertex(build ? pick.Empty : pick.Solid);
            return true;
        }

        // Each sample along the drag picks like a click, but only a point on the stroke's own level is edited.
        private void PaintStrokeSegment(Vector2 from, Vector2 to)
        {
            bool build = _strokeMode == StrokeMode.Build;
            int steps = Mathf.Clamp(Mathf.CeilToInt(Vector2.Distance(from, to) / 10f), 1, 256);
            for (int step = 1; step <= steps; step++)
            {
                if (!TryPick(Vector2.Lerp(from, to, step / (float)steps), out Pick pick)) continue;
                if (_strokeMoat) ApplyWaterStroke(GroundPointOf(pick));
                else if (build && pick.HasEmpty && pick.Empty.Level == _strokeLevel) ApplyStrokeVertex(pick.Empty);
                else if (!build && pick.HasSolid && pick.Solid.Level == _strokeLevel) ApplyStrokeVertex(pick.Solid);
            }
        }

        // The ground point under the pointer, for the Moat tool: a block's own point, so the hover says what is in the way.
        private static int GroundPointOf(Pick pick) => pick.HasSolid ? pick.Solid.VertexIndex : pick.Empty.VertexIndex;

        // Right held (Erase) digs the point, left held fills it in; mirrored like a block stroke and part of the same undo step.
        private void ApplyWaterStroke(int point)
        {
            if (!_strokeVisited.Add(new VertexAddress(point, 0))) return;
            List<int> points = _vertexTools.WithMirror(new[] { point }, _mirror);
            bool dig = _strokeMode == StrokeMode.Erase;
            if (!Priced(state => state.ApplyWater(points, dig) > 0) && _refusedForCredits)
                _strokeVisited.Remove(new VertexAddress(point, 0)); // refused for credits: it may be tried again
        }

        // The stroke edits the point and, with the mirror on, its mirrored point (story 038), in the same undo step. Both are
        // priced and paid together (story 080), so a mirrored click takes exactly the price its hover showed.
        private void ApplyStrokeVertex(VertexAddress vertex)
        {
            int mirroredIndex = _vertexTools.MirrorVertex(vertex.VertexIndex, _mirror);
            var mirrored = new VertexAddress(mirroredIndex, vertex.Level);
            bool first = !_strokeVisited.Contains(vertex);
            bool second = mirroredIndex >= 0 && !mirrored.Equals(vertex) && !_strokeVisited.Contains(mirrored);
            if (!first && !second) return;
            bool firstChanged = false, secondChanged = false;
            bool applied = Priced(state =>
            {
                firstChanged = first && ApplyStrokeEdit(state, vertex);
                secondChanged = second && ApplyStrokeEdit(state, mirrored);
                return firstChanged || secondChanged;
            });
            if (!applied) firstChanged = secondChanged = false; // the flags came from the scratch copy that priced it
            if (firstChanged) _strokeVisited.Add(vertex);
            if (secondChanged) _strokeVisited.Add(mirrored);
            if (first && !firstChanged && !_refusedForCredits && _strokeMode == StrokeMode.Erase)
                Notify("Stroke paused: no removable block here");
            // A refused build point says nothing during the stroke: its reason shows when the point is hovered.
        }

        private bool ApplyStrokeEdit(VertexCastleState state, VertexAddress vertex) => _strokeMode == StrokeMode.Build
            ? state.TryPlace(vertex, _strokeTypeId, _selectedColorIndex)
            : state.TryRemove(vertex);

        private void EndActiveStroke()
        {
            if (_strokeMode == StrokeMode.None) return;
            _vertexState?.EndStroke();
            _strokeMode = StrokeMode.None;
            _strokeMoat = false;
            _strokeTypeId = null;
            _strokeVisited.Clear();
        }

        private void SelectType(int index)
        {
            if (index >= _palette.Definitions.Count) return;
            if (_moat) CancelDrag();
            _moat = false;
            _selectedTypeIndex = index;
        }

        // Key 3 (story 029). The Fill tool does not work on water, so it gives way to the brush.
        private void SelectMoat()
        {
            EndActiveStroke();
            CancelDrag();
            _pasting = false;
            _moat = true;
            if (_tool == BuildTool.Fill) _tool = BuildTool.Brush;
        }

        // ---- Painting tools on grid points (story 038): every use is one ApplyEdits call, so one undo step ----

        private void ToggleTool(BuildTool tool)
        {
            CancelDrag();
            _pasting = false;
            if (_moat && tool == BuildTool.Fill)
            {
                Notify("Fill does not dig: use brush, line or box");
                return;
            }
            _tool = _tool == tool ? BuildTool.Brush : tool;
            Notify("Tool: " + _tool);
        }

        private void CycleMirror()
        {
            _mirror = _mirror == MirrorAxis.Off ? MirrorAxis.LeftRight :
                _mirror == MirrorAxis.LeftRight ? MirrorAxis.FrontBack : MirrorAxis.Off;
            Notify(_mirror == MirrorAxis.Off ? "Mirror off" : "Mirror " + _mirror + " through the keep");
        }

        // Pick the grid point under the pointer on the horizontal plane at height `y` (grid-local).
        private bool TryPickVertexAtHeight(Vector2 screenPosition, float y, out int vertex)
        {
            vertex = -1;
            if (screenPosition.x < 0f || screenPosition.y < 0f ||
                screenPosition.x >= Screen.width || screenPosition.y >= Screen.height) return false;
            Transform gridTransform = _gridRenderer.transform;
            Ray viewRay = _viewCamera.ScreenPointToRay(screenPosition);
            var ray = new Ray(gridTransform.InverseTransformPoint(viewRay.origin),
                gridTransform.InverseTransformDirection(viewRay.direction));
            if (!new Plane(Vector3.up, new Vector3(0f, y, 0f)).Raycast(ray, out float distance)) return false;
            Vector3 point = ray.GetPoint(distance);
            var flat = new Vector2(point.x, point.z);
            GridData grid = _gridRenderer.Data;
            for (int quad = 0; quad < grid.Quads.Count; quad++)
            {
                if (!QuadMath.ContainsPoint(grid, quad, flat)) continue;
                FillCorners(quad);
                Vector2 unit = QuadMath.InverseBilinear(_corners, flat);
                vertex = grid.Quads[quad][QuadMath.NearestCorner(unit.x, unit.y)];
                return true;
            }
            return false;
        }

        private void StartDrag(Vector2 screenPosition, DragMode mode, bool erase, bool alt)
        {
            if (!TryPick(screenPosition, out Pick pick)) return;
            bool water = _moat && mode == DragMode.Shape;
            bool onBlock = !water && (erase || mode == DragMode.Select);
            if (!water && onBlock ? !pick.HasSolid : !pick.HasEmpty) return;
            _drag = mode;
            _dragErase = erase;
            _dragAlt = alt;
            _dragPick = pick;
            _dragStart = water ? new VertexAddress(GroundPointOf(pick), 0) : onBlock ? pick.Solid : pick.Empty;
            _dragEnd = _dragStart.VertexIndex;
            if (mode == DragMode.Select) _selection.Clear();
            RefreshDrag();
        }

        private void UpdateDrag(Mouse mouse, Vector2 screenPosition, bool alt)
        {
            if (mouse.middleButton.isPressed)
            {
                CancelDrag();
                return;
            }
            if (!(_dragErase ? mouse.rightButton.isPressed : mouse.leftButton.isPressed))
            {
                FinishDrag();
                return;
            }
            bool top = _drag == DragMode.Select || (_dragErase && !_moat);
            float y = LevelBottom(_dragStart) + (top ? BlockHeight : 0f);
            if (TryPickVertexAtHeight(screenPosition, y, out int end)) _dragEnd = end;
            if (_drag == DragMode.Shape && (!_dragErase || _moat)) _dragAlt = alt;
            RefreshDrag();
        }

        // The grid points of the current drag: the line, or the box (filled when asked) between start and end.
        private List<int> DragVertices(DragMode mode, bool filled) => _tool == BuildTool.Line && mode == DragMode.Shape
            ? _vertexTools.Line(_dragStart.VertexIndex, _dragEnd)
            : _vertexTools.Box(VertexBuildTools.AlignedCorners(_vertexTools.Position(_dragStart.VertexIndex),
                _vertexTools.Position(_dragEnd)), filled);

        private string TooLargeNote => "Box too large: at most " + _toolSettings.BoxMaxCells + " points";

        private void RefreshDrag()
        {
            List<int> vertices = DragVertices(_drag, _drag == DragMode.Select || _dragAlt);
            if (_drag == DragMode.Select)
            {
                _selection.Clear();
                if (vertices == null) { _toolNote = "Selection too large: at most " + _toolSettings.BoxMaxCells + " points"; return; }
                _selection.AddRange(vertices);
                _selectionLevel = _dragStart.Level;
                _toolNote = "Select " + _selection.Count + " points  •  Ctrl+C copies";
                return;
            }
            if (vertices == null) { _toolNote = TooLargeNote; return; }
            string shape = _tool == BuildTool.Line ? "Line" : _dragAlt ? "Filled box" : "Box outline";
            _toolNote = (_moat ? (_dragErase ? "Dig: " : "Fill in: ") : _dragErase ? "Erase " : "") + shape + "  •  " + vertices.Count + " points";
            if (_ledger != null)
                _toolNote += PriceNote(QuoteFor("drag|" + _dragStart.VertexIndex + "|" + _dragStart.Level + "|" + _dragEnd + "|" +
                    _dragAlt + "|" + _dragErase + "|" + _moat + "|" + _tool + "|" + _mirror + "|" + _selectedTypeIndex + "|" +
                    _selectedColorIndex, () => DragEdit(vertices)));
        }

        private void FinishDrag()
        {
            DragMode mode = _drag;
            _drag = DragMode.None;
            _toolNote = null;
            if (mode == DragMode.Select)
            {
                if (_selection.Count > 0) Notify("Selected " + _selection.Count + " points  •  Ctrl+C copies");
                return;
            }
            // In the Box tool Alt fills, so an Alt click that never left its point is the eyedropper.
            if (_tool == BuildTool.Box && _dragAlt && !_dragErase && !_moat && _dragEnd == _dragStart.VertexIndex)
            {
                Eyedrop(_dragPick);
                return;
            }
            List<int> vertices = DragVertices(mode, _dragAlt); // _drag is over already
            if (vertices == null)
            {
                Notify(TooLargeNote);
                return;
            }
            Priced(DragEdit(vertices));
        }

        // What releasing the drag does to the castle: dig or fill the points, or place or erase blocks on them (and mirrored).
        // The same edit prices the drag's note and applies it, so the note shows what the release takes.
        private Func<VertexCastleState, bool> DragEdit(List<int> vertices)
        {
            if (_moat)
            {
                List<int> points = _vertexTools.WithMirror(vertices, _mirror);
                bool dig = _dragErase;
                return state => state.ApplyWater(points, dig) > 0;
            }
            List<VertexEdit> edits = _dragErase
                ? _vertexTools.RemoveEdits(vertices, _dragStart.Level, _mirror)
                : _vertexTools.PlaceEdits(vertices, _dragStart.Level, _palette.Definitions[_selectedTypeIndex].Id,
                    _selectedColorIndex, _mirror);
            return state => edits.Count > 0 && state.ApplyEdits(edits) > 0;
        }

        private void CancelDrag()
        {
            if (_drag == DragMode.None) return;
            if (_drag == DragMode.Select) _selection.Clear();
            _drag = DragMode.None;
            _toolNote = null;
        }

        // Fill: the enclosed region of same-occupancy points around the clicked point, on its level (and mirrored).
        private void Fill(Vector2 screenPosition)
        {
            if (!TryPick(screenPosition, out Pick pick) || !pick.HasEmpty) return;
            var region = new List<int>();
            if (!_vertexTools.TryFlood(pick.Empty, region))
            {
                Notify("Not enclosed: fill stops at " + _toolSettings.FillMaxCells + " points");
                return;
            }
            List<VertexEdit> edits = _vertexTools.PlaceEdits(region, pick.Empty.Level,
                _palette.Definitions[_selectedTypeIndex].Id, _selectedColorIndex, _mirror);
            Priced(state => state.ApplyEdits(edits) > 0);
        }

        // Eyedropper (Alt+click): take the type and colour of the clicked block.
        private void Eyedrop(Vector2 screenPosition)
        {
            if (TryPick(screenPosition, out Pick pick)) Eyedrop(pick);
            else Notify("No block to take a colour from");
        }

        private void Eyedrop(Pick pick)
        {
            if (!pick.HasSolid || !_vertexTools.TryEyedrop(pick.Solid, out BlockRecord block))
            {
                Notify("No block to take a colour from");
                return;
            }
            for (int i = 0; i < _palette.Definitions.Count; i++)
                if (_palette.Definitions[i].Id == block.TypeId) SelectType(i);
            _selectedColorIndex = block.ColorIndex;
            Notify("Picked " + block.TypeId + ", colour " + (block.ColorIndex + 1));
        }

        private void CopySelection()
        {
            if (_selection.Count == 0)
            {
                Notify("Nothing selected: Ctrl+drag a box first");
                return;
            }
            int copied = _clipboard.CopyVertices(_vertexState, _selection, _selectionLevel, _vertexTools,
                _toolSettings.ClipboardMaxCells);
            Notify(copied == 0 ? "No blocks in the selection" : "Copied " + copied + " blocks  •  Ctrl+V pastes");
        }

        private void BeginPaste()
        {
            if (_clipboard.IsEmpty)
            {
                Notify("Nothing copied yet: Ctrl+C a selection");
                return;
            }
            CancelDrag();
            _pasting = true;
        }

        // The copied blocks placed around the clicked point (and mirrored), as one undo step.
        private void ApplyPaste(Vector2 screenPosition)
        {
            if (!TryPick(screenPosition, out Pick pick) || !pick.HasEmpty) return;
            List<VertexEdit> edits = _vertexTools.PasteEdits(_clipboard, pick.Empty, _mirror);
            int placed = 0;
            if (!Priced(state => (placed = state.ApplyEdits(edits)) > 0))
            {
                if (_refusedForCredits) return; // the note says why; the paste stays ready for a cheaper spot
                placed = 0;
            }
            _pasting = false;
            Notify("Pasted " + placed + " of " + edits.Count + " blocks");
        }

        // ---- Credits (story 080, Siege only) ----

        // Apply a player edit: in Sandbox directly, in Siege priced and paid through the ledger, or refused with a note when the
        // player cannot pay. Returns whether the castle changed.
        private bool Priced(Func<VertexCastleState, bool> edit)
        {
            _refusedForCredits = false;
            if (_ledger == null) return edit(_vertexState);
            if (_ledger.TryApply(_vertexState, edit, out EditQuote quote)) return true;
            if (quote.Refusal == PlacementRefusal.NotEnoughCredits)
            {
                _refusedForCredits = true;
                Notify(CreditRefusalLine(quote));
            }
            return false;
        }

        private void UndoOrRedo(bool undo)
        {
            EndActiveStroke();
            CancelDrag();
            if (_ledger == null)
            {
                if (undo) _vertexState.Undo();
                else _vertexState.Redo();
                return;
            }
            EditQuote quote;
            bool done = undo ? _ledger.TryUndo(_vertexState, out quote) : _ledger.TryRedo(_vertexState, out quote);
            if (!done && quote.Refusal == PlacementRefusal.NotEnoughCredits) Notify(CreditRefusalLine(quote));
        }

        // The quote for `key`, priced again only when the edit, the castle or the credits change. `edit` builds the edit to price.
        private EditQuote QuoteFor(string key, Func<Func<VertexCastleState, bool>> edit)
        {
            key += "|" + _castleVersion + "|" + _ledger.Credits;
            if (key == _quoteKey) return _quote;
            _quoteKey = key;
            _quote = _ledger.Quote(_vertexState, edit());
            return _quote;
        }

        // The hover note's price: what a click here does with the current tool (a brush click and its mirror, a fill, or the
        // Moat tool's dig or fill-in).
        private void PriceHover(Pick hovered)
        {
            if (_ledger == null) return;
            EditQuote quote;
            if (_moat)
            {
                int point = GroundPointOf(hovered);
                bool dig = !_vertexState.IsWater(point); // right-click digs a dry point; left-click fills a wet one
                quote = QuoteFor("water|" + point + "|" + dig + "|" + _mirror, () =>
                {
                    List<int> points = _vertexTools.WithMirror(new[] { point }, _mirror);
                    return state => state.ApplyWater(points, dig) > 0;
                });
            }
            else
            {
                if (!_hoverPreview.HoveredValid) return;
                VertexAddress target = hovered.Empty;
                string typeId = _palette.Definitions[_selectedTypeIndex].Id;
                int color = _selectedColorIndex;
                bool fill = _tool == BuildTool.Fill;
                quote = QuoteFor("place|" + fill + "|" + target.VertexIndex + "|" + target.Level + "|" + typeId + "|" + color +
                    "|" + _mirror, () =>
                {
                    var region = new List<int> { target.VertexIndex };
                    if (fill && !_vertexTools.TryFlood(target, region)) region.Clear();
                    List<VertexEdit> edits = _vertexTools.PlaceEdits(region, target.Level, typeId, color, _mirror);
                    return state => edits.Count > 0 && state.ApplyEdits(edits) > 0;
                });
            }
            _hoverUnaffordable = quote.Refusal == PlacementRefusal.NotEnoughCredits;
            _hoverPrice = _hoverUnaffordable ? CreditRefusalLine(quote) : PriceText(quote);
        }

        // The paste note's price at the hovered point, or nothing.
        private string PastePriceNote(Vector2 screenPosition)
        {
            if (_ledger == null || !TryPick(screenPosition, out Pick pick) || !pick.HasEmpty) return "";
            VertexAddress target = pick.Empty;
            return PriceNote(QuoteFor("paste|" + target.VertexIndex + "|" + target.Level + "|" + _mirror, () =>
            {
                List<VertexEdit> edits = _vertexTools.PasteEdits(_clipboard, target, _mirror);
                return state => state.ApplyEdits(edits) > 0;
            }));
        }

        // "  •  <price>" for a tool note, or the refusal when the player cannot pay; nothing when the edit changes nothing.
        private string PriceNote(EditQuote quote)
        {
            if (quote.Refusal == PlacementRefusal.NotEnoughCredits) return "  •  " + CreditRefusalLine(quote);
            string price = PriceText(quote);
            return price == null ? "" : "  •  " + price;
        }

        // Temporary wording until the CostLabel widget (UX story 058): "24 credits", "+24 refund", "no refund (faced a wave)",
        // "free".
        private static string PriceText(EditQuote quote)
        {
            if (!quote.Changes) return null;
            if (quote.Price > 0) return quote.Price + " credits";
            if (quote.Price < 0) return "+" + (-quote.Price) + " refund";
            return quote.RemovesWaveFaced ? "no refund (faced a wave)" : "free";
        }

        // "Not enough credits: 24 needed, 18 left" (design/ux/front-end-screens.md); the first part is the story 016 reason line.
        private string CreditRefusalLine(EditQuote quote) =>
            (_reasons != null ? _reasons.Line(PlacementRefusal.NotEnoughCredits) : PlacementRefusal.NotEnoughCredits.ToString()) +
            ": " + quote.Price + " needed, " + quote.CreditsLeft + " left";

        private void Notify(string text)
        {
            _strokeFeedback = text;
            _feedbackUntil = Time.unscaledTime + 1.5f;
        }

        // ---- Picking (story 031 logic, with each vertex's level 0 at its terrain ground height) ----

        private float GroundHeight(int vertex) => _vertexState.GroundLevel(vertex) * _gridRenderer.Data.TerrainLevelHeight;

        private float LevelBottom(VertexAddress vertex) => GroundHeight(vertex.VertexIndex) + vertex.Level * BlockHeight;

        private int HighestLevel()
        {
            int highest = 0;
            foreach (KeyValuePair<VertexAddress, BlockRecord> block in _vertexState.Blocks)
                highest = Mathf.Max(highest, block.Key.Level);
            return highest;
        }

        // Nearest of: a block top, a wall face of a block, and the ground. Blocks the cutaway hides are not there to pick.
        private bool TryPick(Vector2 screenPosition, out Pick pick)
        {
            pick = default;
            if (screenPosition.x < 0f || screenPosition.y < 0f ||
                screenPosition.x >= Screen.width || screenPosition.y >= Screen.height) return false;
            Transform gridTransform = _gridRenderer.transform;
            Ray viewRay = _viewCamera.ScreenPointToRay(screenPosition);
            var ray = new Ray(gridTransform.InverseTransformPoint(viewRay.origin),
                gridTransform.InverseTransformDirection(viewRay.direction));
            GridData grid = _gridRenderer.Data;
            float nearest = float.PositiveInfinity;

            foreach (KeyValuePair<VertexAddress, BlockRecord> block in _vertexState.Blocks)
            {
                VertexAddress solid = block.Key;
                if (solid.Level > Cutaway.HiddenAbove) continue;
                IReadOnlyList<int> quads = _vertexState.Topology.GetVertexQuads(solid.VertexIndex);
                if (solid.Level == Cutaway.HiddenAbove ||
                    !_vertexState.Contains(new VertexAddress(solid.VertexIndex, solid.Level + 1)))
                    foreach (int quad in quads) TestTop(ray, quad, solid, ref nearest, ref pick);
                foreach (int quad in quads) TestWalls(ray, quad, solid, ref nearest, ref pick);
            }

            if (GridRenderer.TryRaycastGround(grid, ray, out int groundQuad, out float groundDistance) &&
                groundDistance < nearest)
            {
                Vector3 point = ray.GetPoint(groundDistance);
                FillCorners(groundQuad);
                Vector2 unit = QuadMath.InverseBilinear(_corners, new Vector2(point.x, point.z));
                int vertex = grid.Quads[groundQuad][QuadMath.NearestCorner(unit.x, unit.y)];
                pick = new Pick { HasEmpty = true, Empty = new VertexAddress(vertex, 0) };
                return true;
            }
            return pick.HasSolid;
        }

        // The roof of the occupied quarter at `solid` inside `quad`. A cut cap has no empty point: a block there would be hidden.
        private void TestTop(Ray ray, int quad, VertexAddress solid, ref float nearest, ref Pick pick)
        {
            float y = LevelBottom(solid) + BlockHeight;
            if (!new Plane(Vector3.up, new Vector3(0f, y, 0f)).Raycast(ray, out float distance) || distance >= nearest)
                return;
            Vector3 point = ray.GetPoint(distance);
            var flat = new Vector2(point.x, point.z);
            if (!QuadMath.ContainsPoint(_gridRenderer.Data, quad, flat)) return;
            FillCorners(quad);
            Vector2 unit = QuadMath.InverseBilinear(_corners, flat);
            if (_gridRenderer.Data.Quads[quad][QuadMath.NearestCorner(unit.x, unit.y)] != solid.VertexIndex) return;
            nearest = distance;
            pick = new Pick
            {
                HasSolid = true, Solid = solid,
                HasEmpty = solid.Level != Cutaway.HiddenAbove, Empty = new VertexAddress(solid.VertexIndex, solid.Level + 1)
            };
        }

        // The wall faces of the occupied quarter at `solid` inside `quad`: toward each empty neighbouring quarter, and
        // along each grid-border edge (whose empty side is off the board).
        private void TestWalls(Ray ray, int quad, VertexAddress solid, ref float nearest, ref Pick pick)
        {
            int[] corners = _gridRenderer.Data.Quads[quad];
            int corner = Array.IndexOf(corners, solid.VertexIndex);
            int next = (corner + 1) % 4, previous = (corner + 3) % 4;
            FillCorners(quad);
            Vector2 cornerPoint = QuadMath.Bilinear(_corners, QuadMath.UnitCorner(corner));
            Vector2 nextMid = QuadMath.Bilinear(_corners, QuadMath.UnitEdgeMidpoint(corner));
            Vector2 previousMid = QuadMath.Bilinear(_corners, QuadMath.UnitEdgeMidpoint(previous));
            Vector2 centre = QuadMath.Bilinear(_corners, QuadMath.UnitCentre);
            QuadTopology topology = _vertexState.Topology;

            var nextVertex = new VertexAddress(corners[next], solid.Level);
            if (!_vertexState.Contains(nextVertex))
                TestWall(ray, nextMid, centre, solid, true, nextVertex, ref nearest, ref pick);
            var previousVertex = new VertexAddress(corners[previous], solid.Level);
            if (!_vertexState.Contains(previousVertex))
                TestWall(ray, centre, previousMid, solid, true, previousVertex, ref nearest, ref pick);
            if (topology.GetNeighbor(quad, corner) < 0)
                TestWall(ray, cornerPoint, nextMid, solid, false, default, ref nearest, ref pick);
            if (topology.GetNeighbor(quad, previous) < 0)
                TestWall(ray, previousMid, cornerPoint, solid, false, default, ref nearest, ref pick);
        }

        private void TestWall(Ray ray, Vector2 a, Vector2 b, VertexAddress solid, bool hasEmpty, VertexAddress empty,
            ref float nearest, ref Pick pick)
        {
            var origin = new Vector2(ray.origin.x, ray.origin.z);
            var direction = new Vector2(ray.direction.x, ray.direction.z);
            Vector2 along = b - a, toStart = a - origin;
            float denominator = Cross(direction, along);
            if (denominator == 0f) return;
            float distance = Cross(toStart, along) / denominator;
            float fraction = Cross(toStart, direction) / denominator;
            if (distance <= 0f || distance >= nearest || fraction < 0f || fraction > 1f) return;
            float y = ray.origin.y + distance * ray.direction.y;
            float floor = LevelBottom(solid);
            if (y < floor || y > floor + BlockHeight) return;
            nearest = distance;
            pick = new Pick { HasSolid = true, Solid = solid, HasEmpty = hasEmpty, Empty = empty };
        }

        private static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;

        private void FillCorners(int quad)
        {
            GridData grid = _gridRenderer.Data;
            int[] corners = grid.Quads[quad];
            for (int i = 0; i < 4; i++) _corners[i] = grid.Vertices[corners[i]];
        }

        // The vertex nearest `point` that no rock touches (the keep cannot stand on rock).
        private int FindClosestVertex(QuadTopology topology, Vector2 point)
        {
            GridData grid = _gridRenderer.Data;
            int best = 0;
            float bestDistance = float.PositiveInfinity;
            for (int v = 0; v < grid.Vertices.Count; v++)
            {
                float distance = (grid.Vertices[v] - point).sqrMagnitude;
                if (distance >= bestDistance) continue;
                bool rock = false;
                foreach (int quad in topology.GetVertexQuads(v)) rock |= topology.IsRock(quad);
                if (rock) continue;
                best = v;
                bestDistance = distance;
            }
            return best;
        }

        // One building type (story 003c); a lone block reads as a tower.
        private void SeedPreviewBlocks(QuadTopology topology)
        {
            BlockDefinition building = null;
            foreach (BlockDefinition definition in _palette.Definitions)
                if (!definition.IsKeep) { building = definition; break; }
            if (building == null) return;
            _vertexState.TryPlace(new VertexAddress(FindClosestVertex(topology, new Vector2(2.1f, -0.8f)), 0),
                building.Id);
        }

        // The Build help panel in the top-left corner, in IMGUI coordinates (y counts from the top). In 1080p pixels:
        // padding, a heading line, the type chips, then one small line per hint.
        private const int HelpLines = 9; // story 063: the last line points at the Controls overlay
        private const float HelpWidth = 340f;

        /// <summary>
        /// The Build help panel's rect (top-left, IMGUI coordinates), drawn while <see cref="EditingAllowed"/>. Public so
        /// the HUD frame (story 065) keeps its slots clear of it. Per instance: in Siege it grows by the credits line (story 080).
        /// </summary>
        public Rect HelpPanel
        {
            get
            {
                float height = ClayUi.Tuning.Pad * 2f + ClayUi.Tuning.BodyLine + ClayUi.Tuning.Gap +
                    ClayUi.Tuning.ChipHeight + ClayUi.Tuning.Gap + HelpLines * ClayUi.Tuning.SmallLine +
                    (_ledger != null ? ClayUi.Tuning.BodyLine : 0f); // Siege: the credits line (story 080)
                float margin = ClayUi.S(ClayUi.Tuning.Margin);
                return new Rect(margin, margin, ClayUi.S(HelpWidth), ClayUi.S(height));
            }
        }

        private void OnGUI()
        {
            if (_palette == null || _vertexState == null || !_editingAllowed || _inputLocked) return;
            if (_ui == null) _ui = new ClayUi();
            Rect home = HelpPanel;
            Rect panel = _ui.SlideIn("help", "build", home, new Vector2(-(home.xMax + 8f), 0f));
            _ui.Tile(panel, ClayUi.Tuning.GlazeCream);

            float pad = ClayUi.S(ClayUi.Tuning.Pad);
            float gap = ClayUi.S(ClayUi.Tuning.Gap);
            float x = panel.x + pad;
            float width = panel.width - pad * 2f;
            float y = panel.y + pad;
            float bodyLine = ClayUi.S(ClayUi.Tuning.BodyLine);
            _ui.Label(new Rect(x, y, width, bodyLine), "Castle Architect — Build", ClayText.Strong,
                ClayUi.Tuning.KilnInk);
            y += bodyLine + gap;

            // One chip per block type and one for the Moat tool; the chosen one is the arch-framed, terracotta primary context.
            int types = Mathf.Min(_palette.Definitions.Count, 2);
            float chipHeight = ClayUi.S(ClayUi.Tuning.ChipHeight);
            float icon = ClayUi.S(ClayUi.Tuning.IconSize);
            // Three names fit only without an icon on the chips that are not chosen; the chosen one takes the width they leave.
            string NameOf(int i) => (i + 1) + " " + (i == types ? "Moat" : _palette.Definitions[i].DisplayName);
            int chosen = _moat ? types : _selectedTypeIndex;
            float chosenWidth = width;
            for (int i = 0; i <= types; i++)
                if (i != chosen) chosenWidth -= _ui.Measure(NameOf(i), ClayText.Body) + gap * 3f;
            float chipX = x;
            for (int i = 0; i <= types; i++)
            {
                string name = NameOf(i);
                var chip = new Rect(chipX, y, i == chosen ? chosenWidth : _ui.Measure(name, ClayText.Body) + gap * 2f, chipHeight);
                chipX = chip.xMax + gap;
                if (i != chosen)
                {
                    _ui.Tile(chip, ClayUi.Tuning.PanelShade);
                    _ui.Label(new Rect(chip.x + gap, chip.y, chip.width - gap, chip.height), name, ClayText.Body, ClayUi.Tuning.KilnInk);
                    continue;
                }
                _ui.Tile(chip, ClayUi.Tuning.FiredTerracotta);
                _ui.Icon(new Rect(chip.x + gap, chip.y + (chip.height - icon) * 0.5f, icon, icon), ClayIcon.Selected,
                    ClayUi.Tuning.GlazeCream);
                float textX = chip.x + gap * 2f + icon;
                _ui.Label(new Rect(textX, chip.y, chip.xMax - textX - gap, chip.height), name, ClayText.Strong,
                    ClayUi.Tuning.GlazeCream);
            }
            y += chipHeight + gap;

            // Story 080, temporary until the Siege HUD chip (UX stories 058 and 065): the credits under the type chips.
            if (_ledger != null)
            {
                _ui.Label(new Rect(x, y, width, bodyLine), "Credits: " + _ledger.Credits, ClayText.Strong, ClayUi.Tuning.KilnInk);
                y += bodyLine;
            }

            string[] hints =
            {
                _moat ? "Drag R/L: dig / fill in" : "Drag L/R: build / erase",
                _moat ? "Bare, level ground only" : "Top: stack  •  Side: beside",
                "Middle drag: orbit  •  Scroll: zoom",
                "Ctrl+Z / Ctrl+Y: undo / redo",
                "L line  B box  F fill  M mirror: " + _tool + ", " + _mirror,
                "Alt: pick  Ctrl+drag: select  Ctrl+C / V",
                "C: color " + (_selectedColorIndex + 1) + "/" +
                    CastleArchitect.View.CastleVisualStyle.ColorCount + "  •  G: grid " + (_gridRenderer.GridVisible ? "on" : "off"),
                "X: cutaway " + (Cutaway.Enabled ? "on" : "off") + "  •  Q / E: level" +
                    (Cutaway.CutLevel == int.MaxValue ? "" : " " + (Cutaway.CutLevel + 1)),
                ControlsStrings.HelpLine
            };
            float smallLine = ClayUi.S(ClayUi.Tuning.SmallLine);
            foreach (string hint in hints)
            {
                _ui.Label(new Rect(x, y, width, smallLine), hint, ClayText.Small, ClayUi.Tuning.KilnInk);
                y += smallLine;
            }

            float noteY = panel.yMax + gap;
            if (Time.unscaledTime < _feedbackUntil)
            {
                DrawNote(new Vector2(panel.x, noteY), _strokeFeedback, ClayIcon.Info, ClayUi.Tuning.InnerLine);
                noteY += chipHeight + gap;
            }
            if (!string.IsNullOrEmpty(_toolNote))
                DrawNote(new Vector2(panel.x, noteY), _toolNote, ClayIcon.Info, ClayUi.Tuning.InnerLine);
            if (_hoverPreview != null && !string.IsNullOrEmpty(_hoverPreview.Description) && Mouse.current != null)
            {
                Vector2 mouse = PinnedPointer ?? Mouse.current.position.ReadValue();
                bool invalid = _hoverPreview.DescribesInvalid;
                string description = _hoverPreview.Description;
                if (_hoverPrice != null && _hoverUnaffordable)
                {
                    description = _hoverPrice; // story 080: the credits refusal replaces the placement line
                    invalid = true;
                }
                else if (_hoverPrice != null) description += "  •  " + _hoverPrice;
                DrawNote(new Vector2(mouse.x + 16f, Screen.height - mouse.y + 16f), description,
                    invalid ? ClayIcon.Refused : ClayIcon.Action,
                    invalid ? ClayUi.Tuning.InvalidGrey : ClayUi.Tuning.FiredTerracotta);
            }
        }

        // A one-line clay tile with an icon at `corner`, kept on screen: the hover note and the stroke feedback.
        private void DrawNote(Vector2 corner, string text, ClayIcon icon, Color iconColor)
        {
            float gap = ClayUi.S(ClayUi.Tuning.Gap);
            float size = ClayUi.S(ClayUi.Tuning.IconSize);
            float width = _ui.Measure(text, ClayText.Body) + size + gap * 4f;
            float height = ClayUi.S(ClayUi.Tuning.ChipHeight);
            var rect = new Rect(Mathf.Min(corner.x, Screen.width - width - gap),
                Mathf.Min(corner.y, Screen.height - height - gap), width, height);
            _ui.Tile(rect, ClayUi.Tuning.GlazeCream);
            _ui.Icon(new Rect(rect.x + gap, rect.y + (height - size) * 0.5f, size, size), icon, iconColor);
            _ui.Label(new Rect(rect.x + gap * 2f + size, rect.y, rect.width - size - gap * 3f, height), text,
                ClayText.Body, ClayUi.Tuning.KilnInk);
        }
    }
}
