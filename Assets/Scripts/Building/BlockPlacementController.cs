using System;
using System.Collections.Generic;
using CastleArchitect.Grid;
using CastleArchitect.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CastleArchitect.Building
{
    /// <summary>Mouse placement, keyboard selection, and plain cube views for the castle state.</summary>
    public sealed class BlockPlacementController : MonoBehaviour
    {
        [SerializeField] private GridRenderer _gridRenderer;
        [SerializeField] private BlockPalette _palette;
        [SerializeField] private UnityEngine.Camera _viewCamera;
        [SerializeField] private BuildSettings _settings = new BuildSettings();
        [SerializeField] private bool _seedPreviewBlocks;
        [SerializeField] private TextAsset _placementReasons;
        [SerializeField] private TextAsset _buildTools;

        private CastleState _state;
        private Transform _blockRoot;
        private PlacementHoverPreview _hoverPreview;
        private int _selectedTypeIndex;
        private enum StrokeMode { None, Build, Erase }
        private StrokeMode _strokeMode;
        private int _strokeLevel;
        private string _strokeTypeId;
        private Vector2 _previousStrokePosition;
        private readonly HashSet<CellAddress> _strokeVisited = new HashSet<CellAddress>();
        private Func<Vector2, bool> _additionalHudHitTest;
        private int _selectedColorIndex;
        private int _manualLevel = -1;
        private string _strokeFeedback;
        private float _feedbackUntil;
        private bool _renderPlaceholders = true;
        private bool _editingAllowed = true;
        private ClayUi _ui;
        private CellAddress? _pinnedHover;
        private int _pinnedHitQuad = -1;
        private bool _pinnedRepaint;

        // Painting tools (story 024).
        private BuildToolSettings _toolSettings;
        private BuildToolGeometry _geometry;
        private BuildTool _tool = BuildTool.Brush;
        private MirrorAxis _mirror = MirrorAxis.Off;
        private enum DragMode { None, Shape, Select }
        private DragMode _drag;
        private bool _dragErase;
        private bool _dragAlt;
        private CellAddress _dragStart;
        private CellAddress _dragEnd;
        private Vector2 _dragPressPosition;
        private int _dragKey;
        private readonly List<BlockEdit> _dragEdits = new List<BlockEdit>();
        private readonly List<CellAddress> _selection = new List<CellAddress>();
        private readonly BuildClipboard _clipboard = new BuildClipboard();
        private bool _pasting;
        private readonly List<BlockEdit> _ghostEdits = new List<BlockEdit>();
        private readonly List<CellAddress> _fillRegion = new List<CellAddress>();
        private CellAddress? _fillPreviewCell;
        private int _fillPreviewVersion = -1;
        private bool _fillPreviewEnclosed;
        private int _stateVersion;
        private string _toolNote;

        /// <summary>The painting tool a left drag uses (story 024: L line, B box, F fill; the same key again: brush).</summary>
        public BuildTool CurrentTool => _tool;

        /// <summary>The mirror axis through the keep (story 024, M cycles off / left-right / front-back).</summary>
        public MirrorAxis Mirror => _mirror;

        /// <summary>
        /// The cells of the current box selection (Ctrl+drag), all on one level; empty when nothing is selected. Ctrl+C
        /// copies its blocks; story 027 saves it as a blueprint.
        /// </summary>
        public IReadOnlyList<CellAddress> Selection => _selection;

        /// <summary>Tuning for the painting tools, from <c>BuildTools.json</c>.</summary>
        public BuildToolSettings ToolSettings => _toolSettings;

        /// <summary>Grid geometry shared by the painting tools (nearest quad, lines, boxes, floods).</summary>
        public BuildToolGeometry ToolGeometry => _geometry;

        /// <summary>Current castle state, including blocks and eight-corner occupancy for future tile solving.</summary>
        public CastleState State => _state;

        /// <summary>The block palette in use: one Building type plus the Keep.</summary>
        public BlockPalette Palette => _palette;

        /// <summary>The hover ghost under the pointer; views that follow the hover (tower range rings) read it.</summary>
        internal PlacementHoverPreview HoverPreview => _hoverPreview;

        /// <summary>
        /// Grid quad of the block under the pointer when the hover was picked from a block face, or -1 when it was picked
        /// from the ground or a level plane. The hovered cell is the one the placement goes to, beside or above this block.
        /// </summary>
        internal int HoverHitQuad { get; private set; } = -1;

        /// <summary>
        /// Screenshot aid: hold the hover on <paramref name="cell"/> instead of following the mouse, as if the pointer rested
        /// on the block of <paramref name="hitQuad"/> (-1 for the ground). Null releases it. Repaint is the Shift hover.
        /// </summary>
        internal void PinHover(CellAddress? cell, int hitQuad = -1, bool repaint = false)
        {
            _pinnedHover = cell;
            _pinnedHitQuad = hitQuad;
            _pinnedRepaint = repaint;
        }

        /// <summary>Height of one build level, shared with the tile solver view.</summary>
        public float BlockHeight => _settings.BlockHeight;

        /// <summary>Whether placement, removal, undo and hover are on (see <see cref="SetEditingAllowed"/>).</summary>
        public bool EditingAllowed => _editingAllowed;

        /// <summary>
        /// Start pasting a blueprint (story 027): its entries replace the clipboard, and the next click places them as
        /// one undo step, exactly like Ctrl+V. Returns false, changing nothing, when editing is off or there are no
        /// entries.
        /// </summary>
        public bool PasteBlueprint(IEnumerable<BuildClipboard.Entry> entries)
        {
            if (entries == null || _state == null || !_editingAllowed) return false;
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
            _hoverPreview?.HideGhosts();
            _hoverPreview?.ShowSelection(Array.Empty<CellAddress>(), BlockHeight, _settings.FootprintFraction);
        }

        /// <summary>Allow a preview overlay to reserve screen space from painting and hover.</summary>
        public void SetAdditionalHudHitTest(Func<Vector2, bool> hitTest) =>
            _additionalHudHitTest = hitTest;

        /// <summary>Disable redundant cube rebuilding when the resolved tile view is active.</summary>
        public void SetPlaceholderRendering(bool enabled)
        {
            _renderPlaceholders = enabled;
            if (_blockRoot != null) RebuildBlockViews();
        }

        /// <summary>Bind scene references when authoring a preview through Unity Editor APIs.</summary>
        public void Configure(GridRenderer gridRenderer, BlockPalette palette, UnityEngine.Camera viewCamera,
            bool seedPreviewBlocks, TextAsset placementReasons = null, TextAsset buildTools = null)
        {
            _gridRenderer = gridRenderer;
            _palette = palette;
            _viewCamera = viewCamera;
            _seedPreviewBlocks = seedPreviewBlocks;
            if (placementReasons != null) _placementReasons = placementReasons; // a re-configure keeps the reasons file
            if (buildTools != null) _buildTools = buildTools;
        }

        /// <summary>Screenshot aid: select palette entry <paramref name="index"/> as the 1 / 2 keys do.</summary>
        internal void SelectPaletteEntry(int index) => SelectType(index);

        private void Start()
        {
            if (_gridRenderer == null || _gridRenderer.Data == null || _palette == null)
                throw new InvalidOperationException("Block placement needs a generated grid and a block palette.");
            if (_viewCamera == null) _viewCamera = UnityEngine.Camera.main;
            if (_viewCamera == null) throw new InvalidOperationException("Block placement needs a camera.");

            _selectedTypeIndex = 0;
            int keepQuad = FindClosestQuad(Vector2.zero);
            _state = new CastleState(_gridRenderer.Data, _palette.Keep.Id, keepQuad, _settings);
            _blockRoot = new GameObject("Placeholder Blocks").transform;
            _blockRoot.SetParent(_gridRenderer.transform, false);
            if (_placementReasons == null)
                Debug.LogWarning("Block placement has no PlacementReasons.json: refusals show their value names.");
            _hoverPreview = new PlacementHoverPreview(_gridRenderer.transform, _gridRenderer.Data, _state,
                _placementReasons != null ? PlacementReasons.Parse(_placementReasons.text) : null);
            if (_buildTools == null)
                Debug.LogWarning("Block placement has no BuildTools.json: the painting tools use their default tuning.");
            _toolSettings = BuildToolSettings.Parse(_buildTools != null ? _buildTools.text : null);
            _geometry = new BuildToolGeometry(_gridRenderer.Data, _state.Topology);
            if (_seedPreviewBlocks) SeedPreviewBlocks();
            _state.StateChanged += RebuildBlockViews;
            _state.StateChanged += CountStateChange;
            RebuildBlockViews();
        }

        private void CountStateChange() => _stateVersion++;

        private void OnDestroy()
        {
            EndActiveStroke();
            CancelDrag();
            _hoverPreview?.Dispose();
            _ui?.Dispose();
            if (_state == null) return;
            _state.StateChanged -= RebuildBlockViews;
            _state.StateChanged -= CountStateChange;
        }

        private void OnDisable()
        {
            EndActiveStroke();
            CancelDrag();
        }

        private void OnApplicationFocus(bool focused)
        {
            if (focused) return;
            EndActiveStroke();
            CancelDrag();
        }

        private void Update()
        {
            if (_state == null || !_editingAllowed) return;
            Keyboard keyboard = Keyboard.current;
            Mouse mouse = Mouse.current;
            bool control = keyboard != null && (keyboard.leftCtrlKey.isPressed || keyboard.rightCtrlKey.isPressed);
            bool shift = keyboard != null && (keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed);
            bool alt = keyboard != null && (keyboard.leftAltKey.isPressed || keyboard.rightAltKey.isPressed);
            if (keyboard != null)
            {
                if (control && keyboard.zKey.wasPressedThisFrame)
                {
                    EndActiveStroke();
                    CancelDrag();
                    _state.Undo();
                    return;
                }
                if (control && keyboard.yKey.wasPressedThisFrame)
                {
                    EndActiveStroke();
                    CancelDrag();
                    _state.Redo();
                    return;
                }

                if (keyboard.digit1Key.wasPressedThisFrame) SelectType(0);
                if (keyboard.digit2Key.wasPressedThisFrame) SelectType(1);
                // Ctrl+C copies the selection (story 024); C alone still cycles the colour.
                if (keyboard.cKey.wasPressedThisFrame)
                {
                    if (control) CopySelection();
                    else _selectedColorIndex = (_selectedColorIndex + 1) % 4;
                }
                if (control && keyboard.vKey.wasPressedThisFrame) BeginPaste();
                if (!control)
                {
                    if (keyboard.lKey.wasPressedThisFrame) ToggleTool(BuildTool.Line);
                    if (keyboard.bKey.wasPressedThisFrame) ToggleTool(BuildTool.Box);
                    if (keyboard.fKey.wasPressedThisFrame) ToggleTool(BuildTool.Fill);
                    if (keyboard.mKey.wasPressedThisFrame) CycleMirror();
                }
                if (keyboard.escapeKey.wasPressedThisFrame) Escape();
                if (keyboard.qKey.wasPressedThisFrame)
                    _manualLevel = Mathf.Clamp(_manualLevel < 0 ? 0 : _manualLevel - 1,
                        0, _state.MaximumHeightSteps - 1);
                if (keyboard.eKey.wasPressedThisFrame)
                    _manualLevel = Mathf.Clamp(_manualLevel + 1, 0, _state.MaximumHeightSteps - 1);
                if (keyboard.digit0Key.wasPressedThisFrame) _manualLevel = -1;
                if (keyboard.gKey.wasPressedThisFrame)
                    _gridRenderer.SetGridVisible(!_gridRenderer.GridVisible);
            }
            _hoverPreview.ShowSelection(_selection, BlockHeight, _settings.FootprintFraction);

            if (_pinnedHover.HasValue)
            {
                HoverHitQuad = _pinnedHitQuad;
                _hoverPreview.Show(_pinnedHover.Value, _palette.Definitions[_selectedTypeIndex].Id, _selectedColorIndex,
                    BlockHeight, _settings.FootprintFraction, _pinnedRepaint);
                ShowHoverGhosts(_pinnedHover.Value, _pinnedRepaint);
                return;
            }
            if (mouse == null)
            {
                EndActiveStroke();
                CancelDrag();
                _hoverPreview.Hide();
                _hoverPreview.HideGhosts();
                return;
            }

            Vector2 screenPosition = mouse.position.ReadValue();
            bool overHud = HelpPanel.Contains(new Vector2(screenPosition.x, Screen.height - screenPosition.y)) ||
                (_additionalHudHitTest != null && _additionalHudHitTest(screenPosition));
            bool startedStroke = false;
            if (_strokeMode == StrokeMode.None && _drag == DragMode.None && !overHud && !mouse.middleButton.isPressed)
            {
                if (mouse.leftButton.wasPressedThisFrame && !mouse.rightButton.isPressed)
                    startedStroke = StartLeft(screenPosition, control, shift, alt);
                else if (mouse.rightButton.wasPressedThisFrame && !mouse.leftButton.isPressed)
                    startedStroke = StartRight(screenPosition);
            }
            if (_strokeMode != StrokeMode.None)
            {
                bool held = _strokeMode == StrokeMode.Build ? mouse.leftButton.isPressed : mouse.rightButton.isPressed;
                if (!held || mouse.middleButton.isPressed) EndActiveStroke();
                else
                {
                    if (!overHud && !startedStroke)
                        PaintStrokeSegment(_previousStrokePosition, screenPosition);
                    _previousStrokePosition = screenPosition;
                }
            }
            if (_drag != DragMode.None) UpdateDrag(mouse, screenPosition, alt);

            if (_drag != DragMode.None)
            {
                _hoverPreview.Hide(); // The drag's own ghosts stand in for the hover.
                return;
            }
            _toolNote = null;
            if (mouse.middleButton.isPressed || mouse.leftButton.isPressed ||
                mouse.rightButton.isPressed || overHud)
            {
                _hoverPreview.Hide();
                _hoverPreview.HideGhosts();
            }
            else if (_pasting)
            {
                _hoverPreview.Hide();
                if (TryPickCell(screenPosition, true, out CellAddress target))
                {
                    BuildPasteEdits(target, _ghostEdits);
                    _hoverPreview.ShowGhosts(_ghostEdits, BlockHeight, _settings.FootprintFraction);
                    _toolNote = "Paste " + _clipboard.Entries.Count + " blocks  •  click to place, Esc cancels";
                }
                else _hoverPreview.HideGhosts();
            }
            else if (TryPickCell(screenPosition, !shift, out CellAddress hovered))
            {
                _hoverPreview.Show(hovered, _palette.Definitions[_selectedTypeIndex].Id,
                    _selectedColorIndex, BlockHeight, _settings.FootprintFraction, shift);
                ShowHoverGhosts(hovered, shift);
            }
            else
            {
                _hoverPreview.Hide();
                _hoverPreview.HideGhosts();
            }
        }

        // A left press: paste, select (Ctrl), eyedropper (Alt, except Box where Alt fills), repaint (Shift), the keep,
        // or the current tool. Returns true when a brush stroke started this frame.
        private bool StartLeft(Vector2 screenPosition, bool control, bool shift, bool alt)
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
                PickColour(screenPosition);
                return false;
            }
            if (shift)
            {
                Repaint(screenPosition);
                return false;
            }
            string typeId = _palette.Definitions[_selectedTypeIndex].Id;
            if (typeId == _state.KeepTypeId)
            {
                // The singular keep remains a one-click action with every tool, and is never mirrored.
                if (TryPickCell(screenPosition, true, out CellAddress keepCell)) _state.TryPlace(keepCell, typeId);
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

        // A right press: cancels a paste; with Line or Box, an erase line or box; otherwise the erase stroke.
        private bool StartRight(Vector2 screenPosition)
        {
            if (_pasting)
            {
                _pasting = false;
                return false;
            }
            if (_tool == BuildTool.Line || _tool == BuildTool.Box)
            {
                StartDrag(screenPosition, DragMode.Shape, true, false);
                return false;
            }
            return StartStroke(screenPosition, false);
        }

        private bool StartStroke(Vector2 screenPosition, bool build)
        {
            if (!TryPickCell(screenPosition, build, out CellAddress cell)) return false;
            _strokeMode = build ? StrokeMode.Build : StrokeMode.Erase;
            _strokeLevel = cell.HeightStep;
            _strokeTypeId = _palette.Definitions[_selectedTypeIndex].Id;
            _previousStrokePosition = screenPosition;
            _strokeVisited.Clear();
            _state.BeginStroke();
            ApplyStrokeCell(cell);
            return true;
        }

        private void PaintStrokeSegment(Vector2 from, Vector2 to)
        {
            int steps = Mathf.Clamp(Mathf.CeilToInt(Vector2.Distance(from, to) / 10f), 1, 256);
            for (int step = 1; step <= steps; step++)
                if (TryPickCellAtLevel(Vector2.Lerp(from, to, step / (float)steps), _strokeLevel,
                    _strokeMode == StrokeMode.Erase, out CellAddress cell)) ApplyStrokeCell(cell);
        }

        // The stroke edits the cell and, with the mirror on, its mirrored cell (story 024), in the same undo step.
        private void ApplyStrokeCell(CellAddress cell)
        {
            ApplyStrokeEdit(cell, true);
            if (TryMirror(cell, out CellAddress mirrored)) ApplyStrokeEdit(mirrored, false);
        }

        private void ApplyStrokeEdit(CellAddress cell, bool reportPause)
        {
            if (_strokeVisited.Contains(cell)) return;
            bool changed = _strokeMode == StrokeMode.Build
                ? _state.TryPlace(cell, _strokeTypeId, _selectedColorIndex)
                : _state.TryRemove(cell);
            if (changed) _strokeVisited.Add(cell);
            else if (_strokeMode == StrokeMode.Erase && reportPause)
            {
                // A refused build cell says nothing during the stroke: its reason shows when the cell is hovered (story 016).
                Notify("Stroke paused: no removable block here");
            }
        }

        // Pick the cell under the pointer on one level: the level's floor plane for a placement, its top for a removal
        // or a selection (the top faces of the blocks there).
        private bool TryPickCellAtLevel(Vector2 screenPosition, int level, bool top, out CellAddress cell)
        {
            cell = default;
            if (screenPosition.x < 0f || screenPosition.y < 0f ||
                screenPosition.x >= Screen.width || screenPosition.y >= Screen.height) return false;
            Transform gridTransform = _gridRenderer.transform;
            Ray viewRay = _viewCamera.ScreenPointToRay(screenPosition);
            var ray = new Ray(gridTransform.InverseTransformPoint(viewRay.origin),
                gridTransform.InverseTransformDirection(viewRay.direction));
            float planeHeight = (level + (top ? 1 : 0)) * BlockHeight;
            if (!new Plane(Vector3.up, new Vector3(0f, planeHeight, 0f)).Raycast(ray,
                out float distance)) return false;
            Vector3 point = ray.GetPoint(distance);
            var flat = new Vector2(point.x, point.z);
            GridData grid = _gridRenderer.Data;
            for (int quad = 0; quad < grid.Quads.Count; quad++)
            {
                if (!ContainsPoint(grid, quad, flat)) continue;
                cell = new CellAddress(quad, level);
                return true;
            }
            return false;
        }

        // ---- Painting tools (story 024) ----

        private void ToggleTool(BuildTool tool)
        {
            CancelDrag();
            _pasting = false;
            _tool = _tool == tool ? BuildTool.Brush : tool;
        }

        private void CycleMirror()
        {
            _mirror = _mirror == MirrorAxis.Off ? MirrorAxis.LeftRight :
                _mirror == MirrorAxis.LeftRight ? MirrorAxis.FrontBack : MirrorAxis.Off;
            Notify(_mirror == MirrorAxis.Off ? "Mirror off" : "Mirror " + MirrorName(_mirror) + " through the keep");
        }

        private static string MirrorName(MirrorAxis axis) =>
            axis == MirrorAxis.LeftRight ? "left / right" : axis == MirrorAxis.FrontBack ? "front / back" : "off";

        private static string ToolName(BuildTool tool) =>
            tool == BuildTool.Line ? "Line" : tool == BuildTool.Box ? "Box" : tool == BuildTool.Fill ? "Fill" : "Brush";

        // Esc backs out one step: a paste, then a drag, then the selection, then the tool (back to the brush).
        private void Escape()
        {
            if (_pasting) _pasting = false;
            else if (_drag != DragMode.None) CancelDrag();
            else if (_selection.Count > 0) _selection.Clear();
            else _tool = BuildTool.Brush;
        }

        private void Notify(string text)
        {
            _strokeFeedback = text;
            _feedbackUntil = Time.unscaledTime + 1.5f;
        }

        private float SnapDistance => _toolSettings.SnapDistance * _geometry.MeanEdge;

        // The mirrored cell on the same level: the cell centre reflected through the keep's centre, then the nearest quad.
        private bool TryMirror(CellAddress cell, out CellAddress mirrored)
        {
            mirrored = cell;
            if (_mirror == MirrorAxis.Off || _geometry == null) return false;
            int quad = _geometry.MirrorQuad(cell.QuadIndex, _geometry.Centre(_state.KeepCell.QuadIndex), _mirror,
                SnapDistance);
            if (quad < 0 || quad == cell.QuadIndex) return false;
            mirrored = new CellAddress(quad, cell.HeightStep);
            return true;
        }

        // Add an edit and, with the mirror on, the same edit at the mirrored cell; each cell is edited once.
        private void AddEdit(List<BlockEdit> edits, HashSet<CellAddress> seen, BlockEdit edit)
        {
            if (seen.Add(edit.Cell)) edits.Add(edit);
            if (TryMirror(edit.Cell, out CellAddress mirrored) && seen.Add(mirrored)) edits.Add(edit.At(mirrored));
        }

        private void StartDrag(Vector2 screenPosition, DragMode mode, bool erase, bool alt)
        {
            bool placing = mode == DragMode.Shape && !erase;
            if (!TryPickCell(screenPosition, placing, out CellAddress cell)) return;
            _drag = mode;
            _dragErase = erase;
            _dragAlt = alt;
            _dragStart = cell;
            _dragEnd = cell;
            _dragPressPosition = screenPosition;
            _dragKey = int.MinValue;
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
            bool held = _dragErase ? mouse.rightButton.isPressed : mouse.leftButton.isPressed;
            if (!held)
            {
                FinishDrag();
                return;
            }
            bool top = _dragErase || _drag == DragMode.Select;
            if (TryPickCellAtLevel(screenPosition, _dragStart.HeightStep, top, out CellAddress end)) _dragEnd = end;
            if (_drag == DragMode.Shape && !_dragErase) _dragAlt = alt;
            RefreshDrag();
        }

        // Recompute the drag's cells when its end, Alt, the colour or the castle changed, and show them as ghosts.
        private void RefreshDrag()
        {
            int key;
            unchecked
            {
                key = ((_dragEnd.GetHashCode() * 31 + (_dragAlt ? 1 : 0)) * 31 + _selectedColorIndex) * 31 +
                    _selectedTypeIndex + _stateVersion * 7919;
            }
            if (key == _dragKey) return;
            _dragKey = key;
            _dragEdits.Clear();
            int level = _dragStart.HeightStep;

            if (_drag == DragMode.Select)
            {
                _selection.Clear();
                List<int> area = _geometry.Box(_dragStart.QuadIndex, _dragEnd.QuadIndex, true,
                    _toolSettings.BoxMaxCells);
                if (area == null)
                {
                    _toolNote = "Selection too large: at most " + _toolSettings.BoxMaxCells + " cells";
                    return;
                }
                foreach (int quad in area) _selection.Add(new CellAddress(quad, level));
                _toolNote = "Select " + _selection.Count + " cells  •  Ctrl+C copies";
                return;
            }

            List<int> quads = _tool == BuildTool.Line
                ? _geometry.Line(_dragStart.QuadIndex, _dragEnd.QuadIndex)
                : _geometry.Box(_dragStart.QuadIndex, _dragEnd.QuadIndex, _dragAlt, _toolSettings.BoxMaxCells);
            if (quads == null)
            {
                _hoverPreview.HideGhosts();
                _toolNote = "Box too large: at most " + _toolSettings.BoxMaxCells + " cells";
                return;
            }
            var seen = new HashSet<CellAddress>();
            string typeId = _palette.Definitions[_selectedTypeIndex].Id;
            foreach (int quad in quads)
            {
                var cell = new CellAddress(quad, level);
                AddEdit(_dragEdits, seen, _dragErase ? BlockEdit.Remove(cell) :
                    BlockEdit.Place(cell, typeId, _selectedColorIndex));
            }
            if (_dragErase) RemoveUnremovable(_dragEdits);
            _hoverPreview.ShowGhosts(_dragEdits, BlockHeight, _settings.FootprintFraction);
            string shape = _tool == BuildTool.Line ? "Line" : _dragAlt ? "Filled box" : "Box outline";
            _toolNote = (_dragErase ? "Erase " : "") + shape + "  •  " + _dragEdits.Count + " cells";
        }

        private bool IsRemovable(CellAddress cell) =>
            _state.TryGetBlock(cell, out BlockRecord block) && block.TypeId != _state.KeepTypeId;

        // An erase line or box (and its mirror) only removes cells that hold a removable block.
        private void RemoveUnremovable(List<BlockEdit> edits) => edits.RemoveAll(edit => !IsRemovable(edit.Cell));

        private void FinishDrag()
        {
            DragMode mode = _drag;
            _drag = DragMode.None;
            _toolNote = null;
            _hoverPreview.HideGhosts();
            if (mode == DragMode.Select)
            {
                if (_selection.Count > 0)
                    Notify("Selected " + _selection.Count + " cells  •  Ctrl+C copies");
                return;
            }
            // In the Box tool Alt fills, so an Alt click that never left its cell is the eyedropper.
            if (_tool == BuildTool.Box && _dragAlt && !_dragErase && _dragEnd.Equals(_dragStart))
                PickColour(_dragPressPosition);
            else if (_dragEdits.Count > 0) _state.ApplyEdits(_dragEdits);
            _dragEdits.Clear();
        }

        private void CancelDrag()
        {
            if (_drag == DragMode.None) return;
            if (_drag == DragMode.Select) _selection.Clear();
            _drag = DragMode.None;
            _dragEdits.Clear();
            _toolNote = null;
            _hoverPreview?.HideGhosts();
        }

        // Fill: the enclosed empty region around the clicked cell, on its level, as one undo step (and mirrored).
        private void Fill(Vector2 screenPosition)
        {
            if (!TryPickCell(screenPosition, true, out CellAddress cell)) return;
            if (!FloodFrom(cell, _fillRegion))
            {
                Notify(_fillRegion.Count == 0 ? "Nothing to fill here"
                    : "Not enclosed: fill stops at " + _toolSettings.FillMaxCells + " cells");
                return;
            }
            BuildFillEdits(_fillRegion, _ghostEdits);
            _state.ApplyEdits(_ghostEdits);
            _fillPreviewCell = null;
        }

        // The open cells (no block, no gate) side-connected to `cell` on its level; false when over fill_max_cells.
        private bool FloodFrom(CellAddress cell, List<CellAddress> region) =>
            _geometry.TryFlood(cell, open => !_state.IsSolid(open), _toolSettings.FillMaxCells, region);

        private void BuildFillEdits(List<CellAddress> region, List<BlockEdit> edits)
        {
            edits.Clear();
            var seen = new HashSet<CellAddress>();
            string typeId = _palette.Definitions[_selectedTypeIndex].Id;
            foreach (CellAddress cell in region) AddEdit(edits, seen, BlockEdit.Place(cell, typeId, _selectedColorIndex));
        }

        // The hover's extra ghosts: the fill region in the Fill tool, else the mirrored cell when the mirror is on.
        private void ShowHoverGhosts(CellAddress hovered, bool repaint)
        {
            string typeId = _palette.Definitions[_selectedTypeIndex].Id;
            if (typeId == _state.KeepTypeId)
            {
                _hoverPreview.HideGhosts();
                return;
            }
            if (_tool == BuildTool.Fill && !repaint)
            {
                if (!_fillPreviewCell.HasValue || !_fillPreviewCell.Value.Equals(hovered) ||
                    _fillPreviewVersion != _stateVersion)
                {
                    _fillPreviewCell = hovered;
                    _fillPreviewVersion = _stateVersion;
                    _fillPreviewEnclosed = FloodFrom(hovered, _fillRegion);
                }
                if (_fillPreviewEnclosed)
                {
                    BuildFillEdits(_fillRegion, _ghostEdits);
                    _hoverPreview.ShowGhosts(_ghostEdits, BlockHeight, _settings.FootprintFraction);
                    _toolNote = "Fill " + _ghostEdits.Count + " cells";
                }
                else
                {
                    _hoverPreview.HideGhosts();
                    if (_fillRegion.Count > 0)
                        _toolNote = "Not enclosed: fill stops at " + _toolSettings.FillMaxCells + " cells";
                }
                return;
            }
            if (!TryMirror(hovered, out CellAddress mirrored))
            {
                _hoverPreview.HideGhosts();
                return;
            }
            _ghostEdits.Clear();
            if (!repaint) _ghostEdits.Add(BlockEdit.Place(mirrored, typeId, _selectedColorIndex));
            else if (_state.TryGetBlock(mirrored, out BlockRecord block) && block.TypeId != _state.KeepTypeId)
                _ghostEdits.Add(BlockEdit.Place(mirrored, block.TypeId, _selectedColorIndex));
            if (_ghostEdits.Count > 0) _hoverPreview.ShowGhosts(_ghostEdits, BlockHeight, _settings.FootprintFraction);
            else _hoverPreview.HideGhosts();
        }

        // Shift+click: repaint the block (and its mirrored block) in the current colour, as one undo step.
        private void Repaint(Vector2 screenPosition)
        {
            if (!TryPickCell(screenPosition, false, out CellAddress painted) ||
                !_state.TryGetBlock(painted, out BlockRecord original) || original.TypeId == _state.KeepTypeId) return;
            var edits = new List<BlockEdit> { BlockEdit.Place(painted, original.TypeId, _selectedColorIndex) };
            if (TryMirror(painted, out CellAddress mirrored) && _state.TryGetBlock(mirrored, out BlockRecord other) &&
                other.TypeId != _state.KeepTypeId)
                edits.Add(BlockEdit.Place(mirrored, other.TypeId, _selectedColorIndex));
            _state.ApplyEdits(edits);
        }

        // Eyedropper (Alt+click): take the façade colour of the clicked block.
        private void PickColour(Vector2 screenPosition)
        {
            if (!TryPickCell(screenPosition, false, out CellAddress cell) ||
                !_state.TryGetBlock(cell, out BlockRecord block) || block.TypeId == _state.KeepTypeId)
            {
                Notify("No block to take a colour from");
                return;
            }
            _selectedColorIndex = block.ColorIndex;
            Notify("Colour " + (block.ColorIndex + 1) + " picked");
        }

        private void CopySelection()
        {
            if (_selection.Count == 0)
            {
                Notify("Nothing selected: Ctrl+drag a box first");
                return;
            }
            int copied = _clipboard.Copy(_state, _selection, _geometry, _toolSettings.ClipboardMaxCells);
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

        // The copied blocks placed around the hovered cell, each mapped to the nearest quad (and mirrored).
        private void BuildPasteEdits(CellAddress target, List<BlockEdit> edits)
        {
            edits.Clear();
            var seen = new HashSet<CellAddress>();
            Vector2 origin = _geometry.Centre(target.QuadIndex);
            foreach (BuildClipboard.Entry entry in _clipboard.Entries)
            {
                int quad = _geometry.NearestQuad(origin + entry.Offset, SnapDistance);
                int level = target.HeightStep + entry.LevelOffset;
                if (quad < 0 || level >= _state.MaximumHeightSteps) continue;
                AddEdit(edits, seen, BlockEdit.Place(new CellAddress(quad, level), entry.TypeId, entry.ColorIndex));
            }
        }

        private void ApplyPaste(Vector2 screenPosition)
        {
            if (!TryPickCell(screenPosition, true, out CellAddress target)) return;
            BuildPasteEdits(target, _ghostEdits);
            int placed = _state.ApplyEdits(_ghostEdits);
            _pasting = false;
            _hoverPreview.HideGhosts();
            Notify("Pasted " + placed + " of " + _ghostEdits.Count + " blocks");
        }

        private void EndActiveStroke()
        {
            if (_strokeMode == StrokeMode.None) return;
            _state?.EndStroke();
            _strokeMode = StrokeMode.None;
            _strokeTypeId = null;
            _strokeVisited.Clear();
        }

        private void SelectType(int index)
        {
            if (index < _palette.Definitions.Count) _selectedTypeIndex = index;
        }

        private bool TryPickCell(Vector2 screenPosition, bool placing, out CellAddress cell)
        {
            cell = default;
            if (screenPosition.x < 0f || screenPosition.y < 0f ||
                screenPosition.x >= Screen.width || screenPosition.y >= Screen.height) return false;
            Transform gridTransform = _gridRenderer.transform;
            Ray viewRay = _viewCamera.ScreenPointToRay(screenPosition);
            var ray = new Ray(gridTransform.InverseTransformPoint(viewRay.origin),
                gridTransform.InverseTransformDirection(viewRay.direction));
            GridData grid = _gridRenderer.Data;
            HoverHitQuad = -1;

            if (_manualLevel >= 0)
            {
                float y = (_manualLevel + (placing ? 0 : 1)) * BlockHeight;
                if (!new Plane(Vector3.up, new Vector3(0f, y, 0f)).Raycast(ray,
                    out float manualDistance)) return false;
                Vector3 manualPoint = ray.GetPoint(manualDistance);
                Vector2 flatPoint = new Vector2(manualPoint.x, manualPoint.z);
                for (int q = 0; q < grid.Quads.Count; q++)
                    if (ContainsPoint(grid, q, flatPoint))
                    {
                        cell = new CellAddress(q, _manualLevel);
                        return true;
                    }
                return false;
            }

            float nearest = float.PositiveInfinity;
            CellAddress hitCell = default;
            Vector3 hitPoint = default;
            foreach (KeyValuePair<CellAddress, BlockRecord> block in _state.Blocks)
            {
                int[] quad = grid.Quads[block.Key.QuadIndex];
                Vector2 centre = QuadCentre(grid, block.Key.QuadIndex);
                float width = BlockWidth(grid, quad);
                var bounds = new Bounds(new Vector3(centre.x,
                    (block.Key.HeightStep + 0.5f) * BlockHeight, centre.y),
                    new Vector3(width, BlockHeight, width));
                if (!bounds.IntersectRay(ray, out float distance) || distance < 0f || distance >= nearest) continue;
                nearest = distance;
                hitCell = block.Key;
                hitPoint = ray.GetPoint(distance);
            }

            var ground = new Plane(Vector3.up, Vector3.zero);
            bool groundHit = ground.Raycast(ray, out float groundDistance);
            if (nearest < groundDistance || (!groundHit && nearest < float.PositiveInfinity))
            {
                HoverHitQuad = hitCell.QuadIndex;
                if (!placing) { cell = hitCell; return true; }
                float top = (hitCell.HeightStep + 1) * BlockHeight;
                if (Mathf.Abs(hitPoint.y - top) < BlockHeight * 0.05f)
                {
                    cell = new CellAddress(hitCell.QuadIndex, hitCell.HeightStep + 1);
                    return true;
                }

                Vector2 centre = QuadCentre(grid, hitCell.QuadIndex);
                Vector2 offset = new Vector2(hitPoint.x - centre.x, hitPoint.z - centre.y);
                Vector2 outward = Mathf.Abs(offset.x) > Mathf.Abs(offset.y)
                    ? new Vector2(Mathf.Sign(offset.x), 0f)
                    : new Vector2(0f, Mathf.Sign(offset.y));
                if (!TryAdjacentQuad(grid, hitCell.QuadIndex, outward, out int adjacent)) return false;
                cell = new CellAddress(adjacent, hitCell.HeightStep);
                return true;
            }

            if (!groundHit) return false;
            Vector3 local = ray.GetPoint(groundDistance);
            Vector2 point = new Vector2(local.x, local.z);
            for (int q = 0; q < grid.Quads.Count; q++)
            {
                if (!ContainsPoint(grid, q, point)) continue;
                cell = new CellAddress(q, 0);
                return true;
            }
            return false;
        }

        private bool TryAdjacentQuad(GridData grid, int quadIndex, Vector2 outward, out int adjacent)
        {
            adjacent = -1;
            int[] quad = grid.Quads[quadIndex];
            Vector2 centre = QuadCentre(grid, quadIndex);
            int bestSide = 0;
            float bestScore = float.NegativeInfinity;
            for (int side = 0; side < 4; side++)
            {
                Vector2 midpoint = (grid.Vertices[quad[side]] + grid.Vertices[quad[(side + 1) % 4]]) * 0.5f;
                float score = Vector2.Dot(midpoint - centre, outward);
                if (score <= bestScore) continue;
                bestScore = score;
                bestSide = side;
            }

            int first = quad[bestSide], second = quad[(bestSide + 1) % 4];
            for (int candidate = 0; candidate < grid.Quads.Count; candidate++)
            {
                if (candidate == quadIndex) continue;
                int[] other = grid.Quads[candidate];
                if (Array.IndexOf(other, first) < 0 || Array.IndexOf(other, second) < 0) continue;
                adjacent = candidate;
                return true;
            }
            return false;
        }

        private float BlockWidth(GridData grid, int[] quad)
        {
            float shortest = float.PositiveInfinity;
            for (int i = 0; i < 4; i++)
                shortest = Mathf.Min(shortest, Vector2.Distance(grid.Vertices[quad[i]], grid.Vertices[quad[(i + 1) % 4]]));
            return shortest * _settings.FootprintFraction;
        }

        private static bool ContainsPoint(GridData grid, int quadIndex, Vector2 point)
        {
            int[] quad = grid.Quads[quadIndex];
            for (int i = 0; i < 4; i++)
            {
                Vector2 a = grid.Vertices[quad[i]], b = grid.Vertices[quad[(i + 1) % 4]];
                Vector2 edge = b - a, relative = point - a;
                if (edge.x * relative.y - edge.y * relative.x < -0.0001f) return false;
            }
            return true;
        }

        private int FindClosestQuad(Vector2 point)
        {
            GridData grid = _gridRenderer.Data;
            int best = 0;
            float bestDistance = float.PositiveInfinity;
            for (int q = 0; q < grid.Quads.Count; q++)
            {
                Vector2 centre = QuadCentre(grid, q);
                float distance = (centre - point).sqrMagnitude;
                if (distance >= bestDistance) continue;
                best = q;
                bestDistance = distance;
            }
            return best;
        }

        private static Vector2 QuadCentre(GridData grid, int quadIndex)
        {
            int[] quad = grid.Quads[quadIndex];
            Vector2 centre = Vector2.zero;
            for (int i = 0; i < 4; i++) centre += grid.Vertices[quad[i]];
            return centre * 0.25f;
        }

        private void SeedPreviewBlocks()
        {
            // One building type now (story 003c); shapes come from context. A lone block reads as a tower.
            BlockDefinition building = FirstBuildingType();
            if (building == null) return;
            var cell = new CellAddress(FindClosestQuad(new Vector2(2.1f, -0.8f)), 0);
            if (!_state.TryGetBlock(cell, out _)) _state.TryPlace(cell, building.Id);
        }

        private BlockDefinition FirstBuildingType()
        {
            foreach (BlockDefinition definition in _palette.Definitions)
                if (!definition.IsKeep) return definition;
            return null;
        }

        private void RebuildBlockViews()
        {
            foreach (Transform child in _blockRoot) Destroy(child.gameObject);
            if (!_renderPlaceholders) return;
            GridData grid = _gridRenderer.Data;
            foreach (KeyValuePair<CellAddress, BlockRecord> item in _state.Blocks)
            {
                BlockDefinition definition = _palette.Find(item.Value.TypeId);
                if (definition == null) continue;
                int[] quad = grid.Quads[item.Key.QuadIndex];
                float width = BlockWidth(grid, quad);
                Vector2 centre = QuadCentre(grid, item.Key.QuadIndex);
                var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
                cube.name = definition.DisplayName + " " + item.Key.QuadIndex + ":" + item.Key.HeightStep;
                cube.transform.SetParent(_blockRoot, false);
                cube.transform.localPosition = new Vector3(centre.x,
                    (item.Key.HeightStep + 0.5f) * _settings.BlockHeight, centre.y);
                cube.transform.localScale = new Vector3(width, _settings.BlockHeight, width);
                cube.GetComponent<MeshRenderer>().sharedMaterial = definition.Material;
                Destroy(cube.GetComponent<BoxCollider>());
            }
        }

        // The Build help panel in the top-left corner, in IMGUI coordinates (y counts from the top). In 1080p pixels:
        // padding, a heading line, the type chips, then one small line per hint.
        private const int HelpLines = 15;
        private const float HelpWidth = 340f;

        private static Rect HelpPanel
        {
            get
            {
                float height = ClayUi.Tuning.Pad * 2f + ClayUi.Tuning.BodyLine + ClayUi.Tuning.Gap +
                    ClayUi.Tuning.ChipHeight + ClayUi.Tuning.Gap + ClayUi.Tuning.ChipHeight + ClayUi.Tuning.Gap +
                    HelpLines * ClayUi.Tuning.SmallLine;
                float margin = ClayUi.S(ClayUi.Tuning.Margin);
                return new Rect(margin, margin, ClayUi.S(HelpWidth), ClayUi.S(height));
            }
        }

        private void OnGUI()
        {
            if (_palette == null || _state == null || !_editingAllowed) return;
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

            // One chip per block type; the chosen one is the arch-framed, terracotta primary context.
            int types = Mathf.Min(_palette.Definitions.Count, 2);
            float chipWidth = (width - gap * (types - 1)) / Mathf.Max(types, 1);
            float chipHeight = ClayUi.S(ClayUi.Tuning.ChipHeight);
            float icon = ClayUi.S(ClayUi.Tuning.IconSize);
            for (int i = 0; i < types; i++)
            {
                var chip = new Rect(x + i * (chipWidth + gap), y, chipWidth, chipHeight);
                bool chosen = i == _selectedTypeIndex;
                string name = (i + 1) + " " + _palette.Definitions[i].DisplayName;
                if (!chosen)
                {
                    _ui.Chip(chip, ClayIcon.Action, ClayUi.Tuning.GlazeCream, name);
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

            // The current tool (story 024): a clay chip with the arch stamp of the selected context.
            string tool = "Tool: " + ToolName(_tool) + (_pasting ? "  •  pasting" : "") +
                (_mirror != MirrorAxis.Off ? "  •  mirror" : "");
            _ui.Chip(new Rect(x, y, width, chipHeight), ClayIcon.Selected, ClayUi.Tuning.FiredTerracotta, tool);
            y += chipHeight + gap;

            string[] hints =
            {
                "Drag L/R: build / erase",
                "Top: stack  •  Side: adjacent",
                "Middle drag: orbit  •  Scroll: zoom",
                "Ctrl+Z / Ctrl+Y: undo / redo",
                "C: color " + (_selectedColorIndex + 1) + "/4   Q/E: level " +
                    (_manualLevel < 0 ? "auto" : (_manualLevel + 1).ToString()),
                "0: auto height   G: grid " + (_gridRenderer.GridVisible ? "on" : "off"),
                "Shift+click: repaint block",
                "Hold R: all tower ranges",
                "L line   B box   F fill   Esc: back",
                "Box: Alt fills  •  right-drag erases",
                "Alt+click: pick a block's color",
                "M: mirror " + MirrorName(_mirror),
                "Ctrl+drag: select  •  Ctrl+C / V",
                // Save, load and blueprints (story 027): handled by UI.SaveLoadPanel.
                "Ctrl+S: save   Ctrl+O: load",
                "Ctrl+B: selection to blueprint"
            };
            float smallLine = ClayUi.S(ClayUi.Tuning.SmallLine);
            foreach (string hint in hints)
            {
                _ui.Label(new Rect(x, y, width, smallLine), hint, ClayText.Small, ClayUi.Tuning.KilnInk);
                y += smallLine;
            }

            if (Time.unscaledTime < _feedbackUntil)
                DrawNote(new Vector2(panel.x, panel.yMax + gap), _strokeFeedback, ClayIcon.Info, ClayUi.Tuning.InnerLine);
            bool hoverNote = _hoverPreview != null && !string.IsNullOrEmpty(_hoverPreview.Description);
            if ((hoverNote || !string.IsNullOrEmpty(_toolNote)) && (Mouse.current != null || _pinnedHover.HasValue))
            {
                Vector2 mouse = _pinnedHover.HasValue ? PinnedPointer() : Mouse.current.position.ReadValue();
                var corner = new Vector2(mouse.x + 16f, Screen.height - mouse.y + 16f);
                if (hoverNote)
                {
                    bool invalid = _hoverPreview.DescribesInvalid;
                    DrawNote(corner, _hoverPreview.Description,
                        invalid ? ClayIcon.Refused : ClayIcon.Action,
                        invalid ? ClayUi.Tuning.InvalidGrey : ClayUi.Tuning.FiredTerracotta);
                    corner.y += ClayUi.S(ClayUi.Tuning.ChipHeight) + gap;
                }
                // The line, box, fill, selection or paste under way (story 024).
                if (!string.IsNullOrEmpty(_toolNote))
                    DrawNote(corner, _toolNote, ClayIcon.Info, ClayUi.Tuning.SiegeIndigo);
            }
        }

        // Where a pinned hover's note goes: the screen point of the pinned cell's centre, half a level up.
        private Vector2 PinnedPointer()
        {
            CellAddress cell = _pinnedHover.Value;
            Vector2 centre = QuadCentre(_gridRenderer.Data, cell.QuadIndex);
            Vector3 world = _gridRenderer.transform.TransformPoint(
                new Vector3(centre.x, (cell.HeightStep + 0.5f) * BlockHeight, centre.y));
            return _viewCamera.WorldToScreenPoint(world);
        }

        // A one-line clay tile with an icon at `corner`, kept on screen: the hover prediction and the stroke feedback.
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
