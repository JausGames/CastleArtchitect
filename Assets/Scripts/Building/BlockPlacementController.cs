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
    /// run on one level, Ctrl+Z / Ctrl+Y undo and redo. Owns the <see cref="VertexCastleState"/> and binds it to the
    /// <see cref="DualCastleView"/>. The painting tools, siege and pathfinding still use the cell model and are off here
    /// until stories 036-038; the HUD says so.
    /// </summary>
    public sealed class BlockPlacementController : MonoBehaviour
    {
        /// <summary>Note shown on screen while the cell-model systems are not migrated.</summary>
        private const string SiegeNote = "Siege not yet migrated";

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

        private VertexCastleState _vertexState;
        private PlacementHoverPreview _hoverPreview;
        private BuildToolSettings _toolSettings;
        private BuildToolGeometry _geometry;
        private int _selectedTypeIndex;
        private int _selectedColorIndex;
        private StrokeMode _strokeMode;
        private int _strokeLevel;
        private string _strokeTypeId;
        private Vector2 _previousStrokePosition;
        private readonly HashSet<VertexAddress> _strokeVisited = new HashSet<VertexAddress>();
        private readonly List<CellAddress> _noSelection = new List<CellAddress>();
        private readonly Vector2[] _corners = new Vector2[4];
        private Func<Vector2, bool> _additionalHudHitTest;
        private bool _editingAllowed = true;
        private ClayUi _ui;
        private string _strokeFeedback;
        private float _feedbackUntil;

        /// <summary>The vertex castle being edited; null until the scene starts.</summary>
        public VertexCastleState VertexState => _vertexState;

        /// <summary>Stand-in for the retired cell castle (story 039): always null, so cell-model systems stay idle.</summary>
        public CastleState State => null;

        /// <summary>The block palette in use: one Building type plus the Keep.</summary>
        public BlockPalette Palette => _palette;

        /// <summary>Height of one build level.</summary>
        public float BlockHeight => _settings.BlockHeight;

        /// <summary>Whether placement, removal, undo and hover are on (see <see cref="SetEditingAllowed"/>).</summary>
        public bool EditingAllowed => _editingAllowed;

        /// <summary>Tuning for the painting tools, from <c>BuildTools.json</c> (used again by story 038).</summary>
        public BuildToolSettings ToolSettings => _toolSettings;

        /// <summary>Stand-in for the cell painting tools' geometry (story 038): null.</summary>
        public BuildToolGeometry ToolGeometry => _geometry;

        /// <summary>Stand-in for the box selection (story 038): always empty.</summary>
        public IReadOnlyList<CellAddress> Selection => _noSelection;

        /// <summary>Stand-in for the hover ghost the tower range rings follow (story 037).</summary>
        internal PlacementHoverPreview HoverPreview => _hoverPreview;

        /// <summary>Stand-in for the block quad under the pointer (story 037): always -1.</summary>
        internal int HoverHitQuad => -1;

        /// <summary>Stand-in for the cell hover pin used by demo stages (retired by story 039): does nothing.</summary>
        internal void PinHover(CellAddress? cell, int hitQuad = -1, bool repaint = false) { }

        /// <summary>Stand-in for the cell blueprint paste (story 038): changes nothing and returns false.</summary>
        public bool PasteBlueprint(IEnumerable<BuildClipboard.Entry> entries) => false;

        /// <summary>Stand-in for the tile solver's placeholder switch (retired by story 039): does nothing.</summary>
        public void SetPlaceholderRendering(bool enabled) { }

        /// <summary>Turn all placement, removal, undo and hover off or on (the siege locks building during Test).</summary>
        public void SetEditingAllowed(bool allowed)
        {
            _editingAllowed = allowed;
            if (allowed) return;
            EndActiveStroke();
            _hoverPreview?.Hide();
        }

        /// <summary>Allow a preview overlay to reserve screen space from painting and hover.</summary>
        public void SetAdditionalHudHitTest(Func<Vector2, bool> hitTest) => _additionalHudHitTest = hitTest;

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
            _hoverPreview = new PlacementHoverPreview(_gridRenderer.transform, grid, _vertexState,
                _placementReasons != null ? PlacementReasons.Parse(_placementReasons.text) : null);
            if (_buildTools == null)
                Debug.LogWarning("Block placement has no BuildTools.json: the painting tools use their default tuning.");
            _toolSettings = BuildToolSettings.Parse(_buildTools != null ? _buildTools.text : null);
            _geometry = new BuildToolGeometry(grid, topology);
            if (_seedPreviewBlocks) SeedPreviewBlocks(topology);
        }

        private void OnDestroy()
        {
            EndActiveStroke();
            _hoverPreview?.Dispose();
            _ui?.Dispose();
        }

        private void OnDisable() => EndActiveStroke();

        private void OnApplicationFocus(bool focused)
        {
            if (!focused) EndActiveStroke();
        }

        private void Update()
        {
            if (_vertexState == null || !_editingAllowed) return;
            Keyboard keyboard = Keyboard.current;
            Mouse mouse = Mouse.current;
            if (keyboard != null)
            {
                bool control = keyboard.leftCtrlKey.isPressed || keyboard.rightCtrlKey.isPressed;
                if (control && keyboard.zKey.wasPressedThisFrame)
                {
                    EndActiveStroke();
                    _vertexState.Undo();
                    return;
                }
                if (control && keyboard.yKey.wasPressedThisFrame)
                {
                    EndActiveStroke();
                    _vertexState.Redo();
                    return;
                }
                if (keyboard.digit1Key.wasPressedThisFrame) SelectType(0);
                if (keyboard.digit2Key.wasPressedThisFrame) SelectType(1);
                if (!control && keyboard.cKey.wasPressedThisFrame)
                    _selectedColorIndex = (_selectedColorIndex + 1) % CastleArchitect.TileSolver.CastleVisualStyle.ColorCount;
                if (keyboard.gKey.wasPressedThisFrame) _gridRenderer.SetGridVisible(!_gridRenderer.GridVisible);
            }
            if (mouse == null)
            {
                EndActiveStroke();
                _hoverPreview.Hide();
                return;
            }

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
                    if (!overHud && !startedStroke) PaintStrokeSegment(_previousStrokePosition, screenPosition);
                    _previousStrokePosition = screenPosition;
                }
            }

            if (mouse.middleButton.isPressed || mouse.leftButton.isPressed || mouse.rightButton.isPressed || overHud ||
                !TryPick(screenPosition, out Pick hovered) || !hovered.HasEmpty)
                _hoverPreview.Hide();
            else
                _hoverPreview.Show(hovered.Empty, _palette.Definitions[_selectedTypeIndex].Id, _selectedColorIndex,
                    BlockHeight);
        }

        private bool StartStroke(Vector2 screenPosition, bool build)
        {
            if (!TryPick(screenPosition, out Pick pick)) return false;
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
                if (build && pick.HasEmpty && pick.Empty.Level == _strokeLevel) ApplyStrokeVertex(pick.Empty);
                else if (!build && pick.HasSolid && pick.Solid.Level == _strokeLevel) ApplyStrokeVertex(pick.Solid);
            }
        }

        private void ApplyStrokeVertex(VertexAddress vertex)
        {
            if (_strokeVisited.Contains(vertex)) return;
            bool changed = _strokeMode == StrokeMode.Build
                ? _vertexState.TryPlace(vertex, _strokeTypeId, _selectedColorIndex)
                : _vertexState.TryRemove(vertex);
            if (changed) _strokeVisited.Add(vertex);
            else if (_strokeMode == StrokeMode.Erase) Notify("Stroke paused: no removable block here");
            // A refused build point says nothing during the stroke: its reason shows when the point is hovered.
        }

        private void EndActiveStroke()
        {
            if (_strokeMode == StrokeMode.None) return;
            _vertexState?.EndStroke();
            _strokeMode = StrokeMode.None;
            _strokeTypeId = null;
            _strokeVisited.Clear();
        }

        private void SelectType(int index)
        {
            if (index < _palette.Definitions.Count) _selectedTypeIndex = index;
        }

        private void Notify(string text)
        {
            _strokeFeedback = text;
            _feedbackUntil = Time.unscaledTime + 1.5f;
        }

        // ---- Picking (story 031 logic, with each vertex's level 0 at its terrain ground height) ----

        private float GroundHeight(int vertex) => _vertexState.GroundLevel(vertex) * _gridRenderer.Data.TerrainLevelHeight;

        private float LevelBottom(VertexAddress vertex) => GroundHeight(vertex.VertexIndex) + vertex.Level * BlockHeight;

        // Nearest of: a block top, a wall face of a block, and the ground.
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
                IReadOnlyList<int> quads = _vertexState.Topology.GetVertexQuads(solid.VertexIndex);
                if (!_vertexState.Contains(new VertexAddress(solid.VertexIndex, solid.Level + 1)))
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

        // The roof of the occupied quarter at `solid` inside `quad`.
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
                HasEmpty = true, Empty = new VertexAddress(solid.VertexIndex, solid.Level + 1)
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
        private const int HelpLines = 6;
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
            if (_palette == null || _vertexState == null || !_editingAllowed) return;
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
                string name = (i + 1) + " " + _palette.Definitions[i].DisplayName;
                if (i != _selectedTypeIndex)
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
                "Top: stack  •  Side: beside",
                "Middle drag: orbit  •  Scroll: zoom",
                "Ctrl+Z / Ctrl+Y: undo / redo",
                "C: color " + (_selectedColorIndex + 1) + "/" +
                    CastleArchitect.TileSolver.CastleVisualStyle.ColorCount,
                "G: grid " + (_gridRenderer.GridVisible ? "on" : "off")
            };
            float smallLine = ClayUi.S(ClayUi.Tuning.SmallLine);
            foreach (string hint in hints)
            {
                _ui.Label(new Rect(x, y, width, smallLine), hint, ClayText.Small, ClayUi.Tuning.KilnInk);
                y += smallLine;
            }

            float noteY = panel.yMax + gap;
            DrawNote(new Vector2(panel.x, noteY), SiegeNote, ClayIcon.Info, ClayUi.Tuning.SiegeIndigo);
            noteY += chipHeight + gap;
            if (Time.unscaledTime < _feedbackUntil)
                DrawNote(new Vector2(panel.x, noteY), _strokeFeedback, ClayIcon.Info, ClayUi.Tuning.InnerLine);
            if (_hoverPreview != null && !string.IsNullOrEmpty(_hoverPreview.Description) && Mouse.current != null)
            {
                Vector2 mouse = Mouse.current.position.ReadValue();
                bool invalid = _hoverPreview.DescribesInvalid;
                DrawNote(new Vector2(mouse.x + 16f, Screen.height - mouse.y + 16f), _hoverPreview.Description,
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
