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

        /// <summary>Turn all placement, removal, undo and hover off or on (the siege locks building during Test).</summary>
        public void SetEditingAllowed(bool allowed)
        {
            _editingAllowed = allowed;
            if (allowed) return;
            EndActiveStroke();
            _hoverPreview?.Hide();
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
            bool seedPreviewBlocks, TextAsset placementReasons = null)
        {
            _gridRenderer = gridRenderer;
            _palette = palette;
            _viewCamera = viewCamera;
            _seedPreviewBlocks = seedPreviewBlocks;
            if (placementReasons != null) _placementReasons = placementReasons; // a re-configure keeps the reasons file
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
            if (_seedPreviewBlocks) SeedPreviewBlocks();
            _state.StateChanged += RebuildBlockViews;
            RebuildBlockViews();
        }

        private void OnDestroy()
        {
            EndActiveStroke();
            _hoverPreview?.Dispose();
            _ui?.Dispose();
            if (_state != null) _state.StateChanged -= RebuildBlockViews;
        }

        private void OnDisable() => EndActiveStroke();

        private void OnApplicationFocus(bool focused)
        {
            if (!focused) EndActiveStroke();
        }

        private void Update()
        {
            if (_state == null || !_editingAllowed) return;
            Keyboard keyboard = Keyboard.current;
            Mouse mouse = Mouse.current;
            if (keyboard != null)
            {
                bool control = keyboard.leftCtrlKey.isPressed || keyboard.rightCtrlKey.isPressed;
                if (control && keyboard.zKey.wasPressedThisFrame)
                {
                    EndActiveStroke();
                    _state.Undo();
                    return;
                }
                if (control && keyboard.yKey.wasPressedThisFrame)
                {
                    EndActiveStroke();
                    _state.Redo();
                    return;
                }

                if (keyboard.digit1Key.wasPressedThisFrame) SelectType(0);
                if (keyboard.digit2Key.wasPressedThisFrame) SelectType(1);
                if (keyboard.cKey.wasPressedThisFrame)
                    _selectedColorIndex = (_selectedColorIndex + 1) % 4;
                if (keyboard.qKey.wasPressedThisFrame)
                    _manualLevel = Mathf.Clamp(_manualLevel < 0 ? 0 : _manualLevel - 1,
                        0, _state.MaximumHeightSteps - 1);
                if (keyboard.eKey.wasPressedThisFrame)
                    _manualLevel = Mathf.Clamp(_manualLevel + 1, 0, _state.MaximumHeightSteps - 1);
                if (keyboard.digit0Key.wasPressedThisFrame) _manualLevel = -1;
                if (keyboard.gKey.wasPressedThisFrame)
                    _gridRenderer.SetGridVisible(!_gridRenderer.GridVisible);
            }

            if (_pinnedHover.HasValue)
            {
                HoverHitQuad = _pinnedHitQuad;
                _hoverPreview.Show(_pinnedHover.Value, _palette.Definitions[_selectedTypeIndex].Id, _selectedColorIndex,
                    BlockHeight, _settings.FootprintFraction, _pinnedRepaint);
                return;
            }
            if (mouse == null) { EndActiveStroke(); _hoverPreview.Hide(); return; }

            Vector2 screenPosition = mouse.position.ReadValue();
            bool overHud = HelpPanel.Contains(new Vector2(screenPosition.x, Screen.height - screenPosition.y)) ||
                (_additionalHudHitTest != null && _additionalHudHitTest(screenPosition));
            bool startedStroke = false;
            if (_strokeMode == StrokeMode.None && !overHud && !mouse.middleButton.isPressed)
            {
                if (mouse.leftButton.wasPressedThisFrame && !mouse.rightButton.isPressed)
                    startedStroke = StartStroke(screenPosition, true);
                else if (mouse.rightButton.wasPressedThisFrame && !mouse.leftButton.isPressed)
                    startedStroke = StartStroke(screenPosition, false);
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

            if (mouse.middleButton.isPressed || mouse.leftButton.isPressed ||
                mouse.rightButton.isPressed || overHud)
                _hoverPreview.Hide();
            else if (TryPickCell(screenPosition,
                keyboard == null || (!keyboard.leftShiftKey.isPressed && !keyboard.rightShiftKey.isPressed),
                out CellAddress hovered))
                _hoverPreview.Show(hovered, _palette.Definitions[_selectedTypeIndex].Id,
                    _selectedColorIndex, BlockHeight, _settings.FootprintFraction,
                    keyboard != null && (keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed));
            else _hoverPreview.Hide();
        }

        private bool StartStroke(Vector2 screenPosition, bool build)
        {
            Keyboard keyboard = Keyboard.current;
            if (build && keyboard != null &&
                (keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed))
            {
                if (TryPickCell(screenPosition, false, out CellAddress painted) &&
                    _state.TryGetBlock(painted, out BlockRecord original) &&
                    original.TypeId != _state.KeepTypeId)
                    _state.TryPlace(painted, original.TypeId, _selectedColorIndex);
                return false;
            }
            if (!TryPickCell(screenPosition, build, out CellAddress cell)) return false;
            string typeId = _palette.Definitions[_selectedTypeIndex].Id;
            if (build && typeId == _state.KeepTypeId)
            {
                _state.TryPlace(cell, typeId); // The singular keep remains a one-click action.
                return false;
            }
            _strokeMode = build ? StrokeMode.Build : StrokeMode.Erase;
            _strokeLevel = cell.HeightStep;
            _strokeTypeId = typeId;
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
                if (TryPickCellAtStrokeLevel(Vector2.Lerp(from, to, step / (float)steps),
                    out CellAddress cell)) ApplyStrokeCell(cell);
        }

        private void ApplyStrokeCell(CellAddress cell)
        {
            if (_strokeVisited.Contains(cell)) return;
            bool changed = _strokeMode == StrokeMode.Build
                ? _state.TryPlace(cell, _strokeTypeId, _selectedColorIndex)
                : _state.TryRemove(cell);
            if (changed) _strokeVisited.Add(cell);
            else if (_strokeMode == StrokeMode.Erase)
            {
                // A refused build cell says nothing during the stroke: its reason shows when the cell is hovered (story 016).
                _strokeFeedback = "Stroke paused: no removable block here";
                _feedbackUntil = Time.unscaledTime + 1.5f;
            }
        }

        private bool TryPickCellAtStrokeLevel(Vector2 screenPosition, out CellAddress cell)
        {
            cell = default;
            if (screenPosition.x < 0f || screenPosition.y < 0f ||
                screenPosition.x >= Screen.width || screenPosition.y >= Screen.height) return false;
            Transform gridTransform = _gridRenderer.transform;
            Ray viewRay = _viewCamera.ScreenPointToRay(screenPosition);
            var ray = new Ray(gridTransform.InverseTransformPoint(viewRay.origin),
                gridTransform.InverseTransformDirection(viewRay.direction));
            float planeHeight = (_strokeLevel + (_strokeMode == StrokeMode.Erase ? 1 : 0)) * BlockHeight;
            if (!new Plane(Vector3.up, new Vector3(0f, planeHeight, 0f)).Raycast(ray,
                out float distance)) return false;
            Vector3 point = ray.GetPoint(distance);
            var flat = new Vector2(point.x, point.z);
            GridData grid = _gridRenderer.Data;
            for (int quad = 0; quad < grid.Quads.Count; quad++)
            {
                if (!ContainsPoint(grid, quad, flat)) continue;
                cell = new CellAddress(quad, _strokeLevel);
                return true;
            }
            return false;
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
        private const int HelpLines = 8;
        private const float HelpWidth = 340f;

        private static Rect HelpPanel
        {
            get
            {
                float height = ClayUi.Tuning.Pad * 2f + ClayUi.Tuning.BodyLine + ClayUi.Tuning.Gap +
                    ClayUi.Tuning.ChipHeight + ClayUi.Tuning.Gap + HelpLines * ClayUi.Tuning.SmallLine;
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
                "Hold R: all tower ranges"
            };
            float smallLine = ClayUi.S(ClayUi.Tuning.SmallLine);
            foreach (string hint in hints)
            {
                _ui.Label(new Rect(x, y, width, smallLine), hint, ClayText.Small, ClayUi.Tuning.KilnInk);
                y += smallLine;
            }

            if (Time.unscaledTime < _feedbackUntil)
                DrawNote(new Vector2(panel.x, panel.yMax + gap), _strokeFeedback, ClayIcon.Info, ClayUi.Tuning.InnerLine);
            if (_hoverPreview != null && !string.IsNullOrEmpty(_hoverPreview.Description) &&
                (Mouse.current != null || _pinnedHover.HasValue))
            {
                Vector2 mouse = _pinnedHover.HasValue ? PinnedPointer() : Mouse.current.position.ReadValue();
                bool invalid = _hoverPreview.DescribesInvalid;
                DrawNote(new Vector2(mouse.x + 16f, Screen.height - mouse.y + 16f), _hoverPreview.Description,
                    invalid ? ClayIcon.Refused : ClayIcon.Action,
                    invalid ? ClayUi.Tuning.InvalidGrey : ClayUi.Tuning.FiredTerracotta);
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
