using System.Collections.Generic;
using CastleArchitect.Grid;
using CastleArchitect.UI;
using UnityEngine;
using UnityEngine.Rendering;

namespace CastleArchitect.Building
{
    /// <summary>
    /// A non-interactive, translucent silhouette of the result under the pointer. Its ghost fill breathes gently
    /// (the one idle loop the UI allows, art bible 7.1; rate and depth in <see cref="ClayUi.Tuning"/>).
    /// A refused placement shows a desaturated ghost with a diagonal hatch (art bible 4.3, never red) and its reason
    /// (story 016): <see cref="Description"/> is then the one-line reason from <c>PlacementReasons.json</c>.
    /// </summary>
    internal sealed class PlacementHoverPreview
    {
        private readonly CastleState _state;
        private readonly GridData _grid;
        private readonly Transform _root;
        private readonly Material _valid;
        private readonly Material _invalid;
        private readonly Material _changed;
        private readonly Texture2D _hatch;
        private readonly PlacementReasons _reasons;
        private readonly List<GameObject> _objects = new List<GameObject>();
        private CellAddress? _lastCell;
        private string _lastType;
        private int _lastColor;
        private bool _lastRepaint;
        private int _revision;
        private int _drawnRevision = -1;
        private readonly GhostLayer _ghosts;
        private readonly GhostLayer _selection;

        // A set of extra ghosts beside the hover (story 024): the cells of a line, box, fill, mirror or paste, or the box
        // selection. Redrawn only when its content key changes.
        private sealed class GhostLayer
        {
            public readonly Transform Root;
            public readonly List<GameObject> Objects = new List<GameObject>();
            public int Key;
            public bool Shown;

            public GhostLayer(string name, Transform parent)
            {
                Root = new GameObject(name).transform;
                Root.SetParent(parent, false);
            }
        }

        private static readonly Color ValidColor = new Color(0.30f, 0.87f, 0.73f, 0.43f);
        private static readonly Color ChangedColor = new Color(1f, 0.73f, 0.35f, 0.32f);
        // Art bible 4.3: invalid is the desaturated grey ghost, hatched; never red, which means damage.
        private static Color InvalidColor => WithAlpha(ClayUi.Tuning.InvalidGrey, ClayUi.Tuning.InvalidGhostAlpha);

        internal string Description { get; private set; }

        /// <summary>The cell the ghost is drawn for, or null when nothing is hovered.</summary>
        internal CellAddress? HoveredCell => _lastCell;

        /// <summary>Block type of the hovered placement (valid while <see cref="HoveredCell"/> is set).</summary>
        internal string HoveredTypeId => _lastType;

        /// <summary>Colour index of the hovered placement (valid while <see cref="HoveredCell"/> is set).</summary>
        internal int HoveredColorIndex => _lastColor;

        /// <summary>Whether the hover is a Shift repaint of an existing block rather than a placement.</summary>
        internal bool HoveredRepaint => _lastRepaint;

        /// <summary>Whether the hovered placement (or repaint) is allowed.</summary>
        internal bool HoveredValid { get; private set; }

        /// <summary>Goes up whenever the hover changes (a redraw or a hide), so views that follow it rebuild only then.</summary>
        internal int HoverVersion { get; private set; }

        /// <summary>True when <see cref="Description"/> says the placement cannot happen.</summary>
        internal bool DescribesInvalid { get; private set; }

        /// <summary>Why the hovered placement or repaint is refused; <see cref="PlacementRefusal.None"/> when it is allowed.</summary>
        internal PlacementRefusal HoveredRefusal { get; private set; }

        internal PlacementHoverPreview(Transform parent, GridData grid, CastleState state, PlacementReasons reasons)
        {
            _grid = grid;
            _state = state;
            _reasons = reasons;
            _root = new GameObject("Placement Preview").transform;
            _root.SetParent(parent, false);
            _valid = MakeMaterial("Valid placement", ValidColor);
            _invalid = MakeMaterial("Invalid placement", InvalidColor);
            _hatch = MakeHatch();
            _invalid.mainTexture = _hatch;
            _invalid.mainTextureScale = Vector2.one * ClayUi.Tuning.HatchStripesPerFace;
            _changed = MakeMaterial("Affected neighbors", ChangedColor);
            _ghosts = new GhostLayer("Tool Ghosts", parent);
            _selection = new GhostLayer("Box Selection", parent);
            _state.StateChanged += Invalidate;
        }

        /// <summary>
        /// Show one ghost per edit of a multi-cell action (story 024): the line, box, fill, mirrored cell or paste the
        /// next click applies. Placements are the valid or hatched invalid ghost; removals are the amber "changes" tint.
        /// Each ghost is checked alone, so an air cell that will lean on another ghost beside or under it counts as held.
        /// </summary>
        internal void ShowGhosts(IReadOnlyList<BlockEdit> edits, float levelHeight, float footprintFraction)
        {
            Pulse();
            int key = _revision;
            unchecked
            {
                foreach (BlockEdit edit in edits)
                    key = key * 31 + edit.Cell.GetHashCode() * 7 + (edit.TypeId?.GetHashCode() ?? 1) + edit.ColorIndex;
            }
            if (_ghosts.Shown && _ghosts.Key == key) return;
            ClearLayer(_ghosts);
            _ghosts.Key = key;
            _ghosts.Shown = true;

            var cells = new HashSet<CellAddress>();
            foreach (BlockEdit edit in edits) cells.Add(edit.Cell);
            foreach (BlockEdit edit in edits)
            {
                CellAddress cell = edit.Cell;
                if (cell.QuadIndex < 0 || cell.QuadIndex >= _grid.Quads.Count) continue;
                float width = Footprint(cell.QuadIndex, footprintFraction, out Vector2 centre);
                if (edit.IsRemoval)
                {
                    AddTo(_ghosts, "Removal ghost", new Vector3(centre.x, (cell.HeightStep + 0.5f) * levelHeight, centre.y),
                        new Vector3(width * 1.04f, levelHeight * 1.04f, width * 1.04f), _changed);
                    continue;
                }
                AddTo(_ghosts, "Tool ghost", new Vector3(centre.x, (cell.HeightStep + 0.5f) * levelHeight, centre.y),
                    new Vector3(width * 0.8f, levelHeight, width * 0.8f), GhostValid(edit, cells) ? _valid : _invalid);
            }
        }

        /// <summary>Remove the tool ghosts.</summary>
        internal void HideGhosts()
        {
            if (!_ghosts.Shown) return;
            ClearLayer(_ghosts);
            _ghosts.Shown = false;
        }

        /// <summary>
        /// Mark the cells of the box selection (story 024, Ctrl+drag) with thin amber slabs: on top of a block, or on the
        /// floor of an empty cell. An empty list clears it.
        /// </summary>
        internal void ShowSelection(IReadOnlyList<CellAddress> cells, float levelHeight, float footprintFraction)
        {
            int key = _revision;
            unchecked
            {
                foreach (CellAddress cell in cells) key = key * 31 + cell.GetHashCode();
            }
            if (cells.Count == 0)
            {
                if (_selection.Shown) ClearLayer(_selection);
                _selection.Shown = false;
                return;
            }
            if (_selection.Shown && _selection.Key == key) return;
            ClearLayer(_selection);
            _selection.Key = key;
            _selection.Shown = true;
            foreach (CellAddress cell in cells)
            {
                if (cell.QuadIndex < 0 || cell.QuadIndex >= _grid.Quads.Count) continue;
                float width = Footprint(cell.QuadIndex, footprintFraction, out Vector2 centre);
                float top = (cell.HeightStep + (_state.IsSolid(cell) ? 1.04f : 0.04f)) * levelHeight;
                AddTo(_selection, "Selection mark", new Vector3(centre.x, top, centre.y),
                    new Vector3(width, levelHeight * 0.06f, width), _changed);
            }
        }

        private bool GhostValid(BlockEdit edit, HashSet<CellAddress> ghostCells)
        {
            CellAddress cell = edit.Cell;
            if (_state.CanPlace(cell, edit.TypeId, edit.ColorIndex, out PlacementRefusal refusal)) return true;
            if (refusal != PlacementRefusal.NothingToHoldIt) return false;
            if (ghostCells.Contains(new CellAddress(cell.QuadIndex, cell.HeightStep - 1))) return true;
            for (int side = 0; side < 4; side++)
            {
                int neighbor = _state.Topology.GetNeighbor(cell.QuadIndex, side);
                if (neighbor >= 0 && ghostCells.Contains(new CellAddress(neighbor, cell.HeightStep))) return true;
            }
            return false;
        }

        private float Footprint(int quadIndex, float footprintFraction, out Vector2 centre)
        {
            int[] quad = _grid.Quads[quadIndex];
            centre = Vector2.zero;
            float shortest = float.PositiveInfinity;
            for (int i = 0; i < 4; i++)
            {
                centre += _grid.Vertices[quad[i]];
                shortest = Mathf.Min(shortest, Vector2.Distance(_grid.Vertices[quad[i]], _grid.Vertices[quad[(i + 1) % 4]]));
            }
            centre *= 0.25f;
            return shortest * footprintFraction;
        }

        private static void AddTo(GhostLayer layer, string name, Vector3 position, Vector3 scale, Material material)
        {
            GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
            obj.name = name;
            obj.transform.SetParent(layer.Root, false);
            obj.transform.localPosition = position;
            obj.transform.localScale = scale;
            obj.GetComponent<MeshRenderer>().sharedMaterial = material;
            UnityEngine.Object.Destroy(obj.GetComponent<Collider>());
            layer.Objects.Add(obj);
        }

        private static void ClearLayer(GhostLayer layer)
        {
            foreach (GameObject obj in layer.Objects)
                if (obj != null)
                {
                    obj.SetActive(false);
                    UnityEngine.Object.Destroy(obj);
                }
            layer.Objects.Clear();
        }

        private static Material MakeMaterial(string name, Color color)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null)
                throw new System.InvalidOperationException("URP Unlit shader is missing from this build.");
            var material = new Material(shader) { name = name, color = color };
            material.SetFloat("_Surface", 1f);
            material.SetOverrideTag("RenderType", "Transparent");
            material.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            material.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.SetInt("_ZWrite", 0);
            material.renderQueue = (int)RenderQueue.Transparent;
            return material;
        }

        // Diagonal stripes for the invalid ghost: opaque bands, and gaps at a fraction of the ghost's alpha.
        private static Texture2D MakeHatch()
        {
            int size = ClayUi.Tuning.HatchTextureSize;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "Invalid hatch",
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear
            };
            var pixels = new Color[size * size];
            float band = size * ClayUi.Tuning.HatchBandFraction;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    pixels[y * size + x] = new Color(1f, 1f, 1f, (x + y) % size < band ? 1f : ClayUi.Tuning.HatchGapAlpha);
            texture.SetPixels(pixels);
            texture.Apply();
            return texture;
        }

        private void Invalidate() => _revision++;

        // Scale the ghost alpha with a slow sine (about 1 Hz, well under the 3 Hz flash limit).
        private void Pulse()
        {
            if (ClayUi.ReduceMotion) return;
            float k = 1f + ClayUi.Tuning.HoverPulseDepth *
                Mathf.Sin(Time.unscaledTime * 2f * Mathf.PI * ClayUi.Tuning.HoverPulseHz);
            _valid.color = WithAlpha(ValidColor, k);
            _invalid.color = WithAlpha(InvalidColor, k);
            _changed.color = WithAlpha(ChangedColor, k);
        }

        private static Color WithAlpha(Color color, float scale)
        {
            color.a = Mathf.Clamp01(color.a * scale);
            return color;
        }

        internal void Hide()
        {
            if (!_lastCell.HasValue) return;
            ClearObjects();
            _lastCell = null;
            Description = null;
            DescribesInvalid = false;
            HoveredValid = false;
            HoveredRefusal = PlacementRefusal.None;
            HoverVersion++;
        }

        internal void Show(CellAddress cell, string typeId, int colorIndex, float levelHeight,
            float footprintFraction, bool repaint = false)
        {
            Pulse();
            if (_lastCell.HasValue && _lastCell.Value.Equals(cell) && _lastType == typeId &&
                _lastColor == colorIndex && _lastRepaint == repaint &&
                _drawnRevision == _revision) return;

            ClearObjects();
            _lastCell = cell;
            _lastType = typeId;
            _lastColor = colorIndex;
            _lastRepaint = repaint;
            _drawnRevision = _revision;
            PlacementRefusal refusal = PlacementRefusal.None;
            bool valid = repaint ?
                (refusal = _state.CheckRepaint(cell, colorIndex)) == PlacementRefusal.None :
                _state.CanPlace(cell, typeId, colorIndex, out refusal);
            HoveredRefusal = refusal;
            HoveredValid = valid;
            HoverVersion++;
            CellShape shape = !valid ? CellShape.Empty : repaint ?
                _state.Classify(cell) : _state.PreviewClassify(cell, cell, typeId, colorIndex);
            int bridgeSide = -1;
            bool bridge = valid && (repaint ? _state.TryGetBridgeAxis(cell, out bridgeSide) :
                _state.PreviewIsBridge(cell, typeId, out bridgeSide));
            bool terrace = valid && (repaint ? _state.IsTerrace(cell) :
                _state.PreviewIsTerrace(cell, cell, typeId, colorIndex));
            int[] quad = _grid.Quads[cell.QuadIndex];
            Vector2 centre = Vector2.zero;
            float shortest = float.PositiveInfinity;
            for (int i = 0; i < 4; i++)
            {
                centre += _grid.Vertices[quad[i]];
                shortest = Mathf.Min(shortest,
                    Vector2.Distance(_grid.Vertices[quad[i]], _grid.Vertices[quad[(i + 1) % 4]]));
            }
            centre *= 0.25f;
            float width = shortest * footprintFraction;
            _root.localPosition = new Vector3(centre.x, cell.HeightStep * levelHeight, centre.y);
            Material material = valid ? _valid : _invalid;
            DrawSilhouette(shape, cell, centre, width, levelHeight, material, bridge, bridgeSide, terrace);
            int columns = valid && !repaint ? DrawColumns(cell, typeId, colorIndex, centre, width, levelHeight) : 0;

            int changed = valid && !repaint ? HighlightChangedNeighbors(cell, typeId, colorIndex, levelHeight,
                footprintFraction) : 0;
            DescribesInvalid = !valid;
            Description = valid ? (repaint ? "Repaint " : "Place ") +
                (bridge ? "Bridge arch" : terrace ? "Terrace" : shape.ToString()) +
                (repaint ? "  •  color " + (colorIndex + 1) : "") +
                (columns > 0 ? "  •  adds a column" : "") +
                (changed > 0 ? "  •  " + changed +
                " nearby " + (changed == 1 ? "piece changes" : "pieces change") : "") :
                ReasonLine(refusal);
        }

        // The one-line reason for a refusal; without a reasons file, the value name (the editor validation forbids that).
        private string ReasonLine(PlacementRefusal refusal) =>
            _reasons != null ? _reasons.Line(refusal) : refusal.ToString();

        // Ghost stone piers for the column segments the placement would add (story 013). Returns how many columns.
        private int DrawColumns(CellAddress cell, string typeId, int colorIndex, Vector2 centre, float width,
            float height)
        {
            var quads = new HashSet<int>();
            foreach (CellAddress column in _state.PreviewColumns(cell, typeId, colorIndex))
            {
                quads.Add(column.QuadIndex);
                int[] quad = _grid.Quads[column.QuadIndex];
                Vector2 at = Vector2.zero;
                for (int i = 0; i < 4; i++) at += _grid.Vertices[quad[i]];
                at = at * 0.25f - centre;
                AddPrimitive("Column preview", PrimitiveType.Cube,
                    new Vector3(at.x, (column.HeightStep - cell.HeightStep + 0.5f) * height, at.y),
                    new Vector3(width * 0.36f, height, width * 0.36f), _valid);
            }
            return quads.Count;
        }

        private int HighlightChangedNeighbors(CellAddress cell, string typeId, int colorIndex, float height,
            float footprintFraction)
        {
            var candidates = new HashSet<CellAddress>();
            foreach (int vertex in _state.Topology.GetCorners(cell.QuadIndex))
                foreach (int quad in _state.Topology.GetVertexQuads(vertex))
                {
                    candidates.Add(new CellAddress(quad, cell.HeightStep));
                    for (int layer = 0; layer < cell.HeightStep; layer++)
                        candidates.Add(new CellAddress(quad, layer));
                }
            if (cell.HeightStep + 1 < _state.MaximumHeightSteps)
                candidates.Add(new CellAddress(cell.QuadIndex, cell.HeightStep + 1));
            bool movingKeep = typeId == _state.KeepTypeId;
            if (movingKeep)
            {
                candidates.Add(_state.KeepCell);
                foreach (int vertex in _state.Topology.GetCorners(_state.KeepCell.QuadIndex))
                    foreach (int quad in _state.Topology.GetVertexQuads(vertex))
                        candidates.Add(new CellAddress(quad, _state.KeepCell.HeightStep));
            }

            int changed = 0;
            foreach (CellAddress nearby in candidates)
            {
                if (nearby.Equals(cell)) continue;
                bool shapeChanges = _state.Classify(nearby) !=
                    _state.PreviewClassify(nearby, cell, typeId, colorIndex);
                bool joinChanges = !_state.IsSolid(cell) &&
                    SharesSideAtSameLevel(cell, nearby) && _state.IsSolid(nearby);
                bool finishChanges = !_state.IsSolid(cell) &&
                    nearby.QuadIndex == cell.QuadIndex &&
                    Mathf.Abs(nearby.HeightStep - cell.HeightStep) == 1 &&
                    _state.IsSolid(nearby);
                if (!shapeChanges && !joinChanges && !finishChanges) continue;
                changed++;
                int[] vertices = _grid.Quads[nearby.QuadIndex];
                Vector2 centre = Vector2.zero;
                float shortest = float.PositiveInfinity;
                for (int i = 0; i < 4; i++)
                {
                    centre += _grid.Vertices[vertices[i]];
                    shortest = Mathf.Min(shortest,
                        Vector2.Distance(_grid.Vertices[vertices[i]],
                            _grid.Vertices[vertices[(i + 1) % 4]]));
                }
                centre *= 0.25f;
                Vector3 offset = new Vector3(centre.x - _root.localPosition.x,
                    height * (nearby.HeightStep - cell.HeightStep + 1.08f),
                    centre.y - _root.localPosition.z);
                AddPrimitive("Neighbor changes", PrimitiveType.Cube, offset,
                    new Vector3(shortest * footprintFraction * 0.80f, height * 0.09f,
                        shortest * footprintFraction * 0.80f), _changed);
            }
            return changed;
        }

        private bool SharesSideAtSameLevel(CellAddress a, CellAddress b)
        {
            if (a.HeightStep != b.HeightStep) return false;
            for (int side = 0; side < 4; side++)
                if (_state.Topology.GetNeighbor(a.QuadIndex, side) == b.QuadIndex) return true;
            return false;
        }

        private void DrawSilhouette(CellShape shape, CellAddress cell, Vector2 centre,
            float width, float height, Material material, bool bridge, int bridgeSide, bool terrace)
        {
            if (bridge)
            {
                Vector2 edge = (_grid.Vertices[_grid.Quads[cell.QuadIndex][bridgeSide]] +
                    _grid.Vertices[_grid.Quads[cell.QuadIndex][(bridgeSide + 1) % 4]]) * 0.5f;
                Vector3 direction = new Vector3(edge.x - centre.x, 0f, edge.y - centre.y);
                Quaternion rotation = Quaternion.LookRotation(direction);
                GameObject deck = AddPrimitive("Bridge deck preview", PrimitiveType.Cube,
                    new Vector3(0f, height * 0.16f, 0f),
                    new Vector3(width * 0.75f, height * 0.25f, width), material);
                deck.transform.localRotation = rotation;
                for (int rail = -1; rail <= 1; rail += 2)
                {
                    GameObject parapet = AddPrimitive("Bridge parapet preview", PrimitiveType.Cube,
                        new Vector3(rail * width * 0.33f, height * 0.37f, 0f),
                        new Vector3(width * 0.10f, height * 0.28f, width), material);
                    parapet.transform.localRotation = rotation;
                }
                return;
            }
            switch (shape)
            {
                case CellShape.Tower:
                    AddPrimitive("Tower preview", PrimitiveType.Cylinder,
                        new Vector3(0f, height * 0.5f, 0f),
                        new Vector3(width * 0.64f, height * 0.5f, width * 0.64f), material);
                    AddPrimitive("Platform preview", PrimitiveType.Cylinder,
                        new Vector3(0f, height * 1.04f, 0f),
                        new Vector3(width * 0.76f, height * 0.06f, width * 0.76f), material);
                    break;
                case CellShape.Wall:
                    AddPrimitive("Wall preview", PrimitiveType.Cube,
                        new Vector3(0f, height * 0.5f, 0f),
                        new Vector3(width * 0.36f, height, width * 0.36f), material);
                    int[] corners = _grid.Quads[cell.QuadIndex];
                    for (int side = 0; side < 4; side++)
                    {
                        int neighbor = _state.Topology.GetNeighbor(cell.QuadIndex, side);
                        if (neighbor < 0 || !_state.IsSolid(new CellAddress(neighbor, cell.HeightStep)))
                            continue;
                        Vector2 edge = (_grid.Vertices[corners[side]] +
                            _grid.Vertices[corners[(side + 1) % 4]]) * 0.5f;
                        Vector3 span = new Vector3(edge.x - centre.x, 0f, edge.y - centre.y);
                        GameObject arm = AddPrimitive("Wall join preview", PrimitiveType.Cube,
                            span * 0.5f + Vector3.up * height * 0.5f,
                            new Vector3(width * 0.29f, height, span.magnitude + width * 0.10f),
                            material);
                        arm.transform.localRotation = Quaternion.LookRotation(span);
                    }
                    break;
                case CellShape.House:
                    AddPrimitive("House preview", PrimitiveType.Cube,
                        new Vector3(0f, height * 0.5f, 0f),
                        new Vector3(width * 0.94f, height, width * 0.94f), material);
                    if (terrace)
                        AddPrimitive("Terrace preview", PrimitiveType.Cube,
                            new Vector3(0f, height * 1.03f, 0f),
                            new Vector3(width, height * 0.09f, width), material);
                    else
                    {
                        AddRoofPlane(-1f, width, height, material);
                        AddRoofPlane(1f, width, height, material);
                    }
                    break;
                case CellShape.Gate:
                    for (int side = -1; side <= 1; side += 2)
                        AddPrimitive("Gate pier preview", PrimitiveType.Cube,
                            new Vector3(side * width * 0.36f, height * 0.5f, 0f),
                            new Vector3(width * 0.22f, height, width * 0.36f), material);
                    AddPrimitive("Gate arch preview", PrimitiveType.Cube,
                        new Vector3(0f, height * 0.88f, 0f),
                        new Vector3(width * 0.8f, height * 0.24f, width * 0.36f), material);
                    break;
                case CellShape.Keep:
                    AddPrimitive("Keep preview", PrimitiveType.Cube,
                        new Vector3(0f, height * 0.5f, 0f),
                        new Vector3(width * 0.85f, height, width * 0.85f), material);
                    break;
                default:
                    AddPrimitive("Cell preview", PrimitiveType.Cube,
                        new Vector3(0f, height * 0.5f, 0f),
                        new Vector3(width * 0.8f, height, width * 0.8f), material);
                    break;
            }
        }

        private void AddRoofPlane(float side, float width, float height, Material material)
        {
            GameObject plane = AddPrimitive("Roof preview", PrimitiveType.Cube,
                new Vector3(side * width * 0.24f, height * 1.17f, 0f),
                new Vector3(width * 0.62f, height * 0.055f, width * 1.05f), material);
            plane.transform.localRotation = Quaternion.Euler(0f, 0f, -side * 31f);
        }

        private GameObject AddPrimitive(string name, PrimitiveType primitive, Vector3 position,
            Vector3 scale, Material material)
        {
            GameObject obj = GameObject.CreatePrimitive(primitive);
            obj.name = name;
            obj.transform.SetParent(_root, false);
            obj.transform.localPosition = position;
            obj.transform.localScale = scale;
            obj.GetComponent<MeshRenderer>().sharedMaterial = material;
            UnityEngine.Object.Destroy(obj.GetComponent<Collider>());
            _objects.Add(obj);
            return obj;
        }

        private void ClearObjects()
        {
            foreach (GameObject obj in _objects)
                if (obj != null)
                {
                    obj.SetActive(false);
                    UnityEngine.Object.Destroy(obj);
                }
            _objects.Clear();
        }

        internal void Dispose()
        {
            _state.StateChanged -= Invalidate;
            ClearObjects();
            ClearLayer(_ghosts);
            ClearLayer(_selection);
            if (_root != null) UnityEngine.Object.Destroy(_root.gameObject);
            if (_ghosts.Root != null) UnityEngine.Object.Destroy(_ghosts.Root.gameObject);
            if (_selection.Root != null) UnityEngine.Object.Destroy(_selection.Root.gameObject);
            UnityEngine.Object.Destroy(_valid);
            UnityEngine.Object.Destroy(_invalid);
            UnityEngine.Object.Destroy(_changed);
            UnityEngine.Object.Destroy(_hatch);
        }
    }
}
