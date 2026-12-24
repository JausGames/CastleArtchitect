using System.Collections.Generic;
using CastleArchitect.DualGrid;
using CastleArchitect.Grid;
using CastleArchitect.UI;
using UnityEngine;

namespace CastleArchitect.Building
{
    /// <summary>
    /// Non-interactive outline of the grid-point region under the pointer (story 034, the story 031 hover): the loop of
    /// half-midlines around the vertex, drawn at the level a placement would fill. A refused placement is outlined in the
    /// desaturated grey (art bible 4.3, never red) and <see cref="Description"/> is the one-line reason from
    /// <c>PlacementReasons.json</c> (story 016).
    /// </summary>
    internal sealed class PlacementHoverPreview
    {
        private static readonly Color ValidColor = new Color(0.30f, 0.87f, 0.73f, 1f);

        private readonly VertexCastleState _state;
        private readonly GridData _grid;
        private readonly PlacementReasons _reasons;
        private readonly GameObject _object;
        private readonly Mesh _mesh;
        private readonly Material _validMaterial;
        private readonly Material _invalidMaterial;
        private readonly MeshRenderer _renderer;
        private readonly Vector2[] _corners = new Vector2[4];
        private readonly List<Vector3> _points = new List<Vector3>();
        private readonly List<int> _indices = new List<int>();
        private string _lastType;
        private int _lastColor;
        private int _revision;
        private int _drawnRevision = -1;
        private int _digPoint = -1; // the point ShowDig outlines, or -1

        /// <summary>One-line text for the hover note: what a click does, or why it is refused.</summary>
        internal string Description { get; private set; }

        /// <summary>The vertex the outline is drawn for, or null when nothing is hovered.</summary>
        internal VertexAddress? HoveredVertex { get; private set; }

        /// <summary>Block type of the hovered placement (valid while <see cref="HoveredVertex"/> is set).</summary>
        internal string HoveredTypeId => _lastType;

        /// <summary>Colour index of the hovered placement (valid while <see cref="HoveredVertex"/> is set).</summary>
        internal int HoveredColorIndex => _lastColor;

        /// <summary>Whether the hovered placement is allowed.</summary>
        internal bool HoveredValid { get; private set; }

        /// <summary>Goes up whenever the hover changes (a redraw or a hide).</summary>
        internal int HoverVersion { get; private set; }

        /// <summary>True when <see cref="Description"/> says the placement cannot happen.</summary>
        internal bool DescribesInvalid { get; private set; }

        /// <summary>Why the hovered placement is refused; <see cref="PlacementRefusal.None"/> when it is allowed.</summary>
        internal PlacementRefusal HoveredRefusal { get; private set; }

        /// <summary>The player-facing line for <paramref name="refusal"/> (story 081: the HUD shows Test's refusal with it).</summary>
        internal string Line(PlacementRefusal refusal) => _reasons != null ? _reasons.Line(refusal) : refusal.ToString();

        internal PlacementHoverPreview(Transform parent, GridData grid, VertexCastleState state, PlacementReasons reasons)
        {
            _grid = grid;
            _state = state;
            _reasons = reasons;
            _object = new GameObject("Placement Preview");
            _object.transform.SetParent(parent, false);
            _mesh = new Mesh { name = "Placement Preview" };
            _object.AddComponent<MeshFilter>().sharedMesh = _mesh;
            _validMaterial = MakeMaterial("Valid placement", ValidColor);
            _invalidMaterial = MakeMaterial("Invalid placement", ClayUi.Tuning.InvalidGrey);
            _renderer = _object.AddComponent<MeshRenderer>();
            _object.SetActive(false);
            _state.StateChanged += Invalidate;
        }

        private static Material MakeMaterial(string name, Color color)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null)
                throw new System.InvalidOperationException("URP Unlit shader is missing from this build.");
            return new Material(shader) { name = name, color = color };
        }

        private void Invalidate() => _revision++;

        internal void Hide()
        {
            if (!HoveredVertex.HasValue && _digPoint < 0) return;
            _object.SetActive(false);
            HoveredVertex = null;
            _digPoint = -1;
            Description = null;
            DescribesInvalid = false;
            HoveredValid = false;
            HoveredRefusal = PlacementRefusal.None;
            HoverVersion++;
        }

        /// <summary>Outline the region a placement of <paramref name="typeId"/> at <paramref name="vertex"/> would fill.</summary>
        internal void Show(VertexAddress vertex, string typeId, int colorIndex, float levelHeight)
        {
            if (HoveredVertex.HasValue && HoveredVertex.Value.Equals(vertex) && _lastType == typeId &&
                _lastColor == colorIndex && _drawnRevision == _revision) return;
            HoveredVertex = vertex;
            _digPoint = -1;
            _lastType = typeId;
            _lastColor = colorIndex;
            _drawnRevision = _revision;

            bool valid = _state.CanPlace(vertex, typeId, colorIndex, out PlacementRefusal refusal);
            HoveredRefusal = refusal;
            HoveredValid = valid;
            DescribesInvalid = !valid;
            // Story 040 AC-4: the columns this placement would add are outlined too, and the text says so.
            List<VertexAddress> added = valid ? _state.PreviewColumnsAdded(vertex) : null;
            string columnNote = added == null || added.Count == 0 ? "" :
                added.Count == 1 ? "  •  adds a column" : "  •  adds " + added.Count + " columns";
            // Story 017: the result is named when this placement completes a gatehouse.
            string gatehouseNote = valid && typeId != _state.KeepTypeId &&
                _state.PreviewMakesGatehouse(vertex, typeId, colorIndex) ? "  •  makes a gatehouse" : "";
            // Story 020 AC-3: said when no door, house top or stair could reach the resulting wall top.
            string accessNote = valid && _state.PreviewCannotBeDefended(vertex, typeId, colorIndex)
                ? "  •  no room for a stair, cannot be defended" : "";
            Description = valid ? "Place " + (typeId == _state.KeepTypeId ? "Keep" : "block") + "  •  level " +
                (vertex.Level + 1) + columnNote + gatehouseNote + accessNote : _reasons != null ? _reasons.Line(refusal) : refusal.ToString();
            HoverVersion++;

            float bottom = (_state.GroundLevel(vertex.VertexIndex) * _grid.TerrainLevelHeight) +
                vertex.Level * levelHeight;
            _points.Clear();
            _indices.Clear();
            AddOutline(vertex.VertexIndex, bottom, bottom + levelHeight);
            if (added != null)
                foreach (VertexAddress column in added)
                {
                    float columnBottom = (_state.GroundLevel(column.VertexIndex) * _grid.TerrainLevelHeight) +
                        column.Level * levelHeight;
                    AddOutline(column.VertexIndex, columnBottom, columnBottom + levelHeight);
                }
            _mesh.Clear();
            _mesh.SetVertices(_points);
            _mesh.SetIndices(_indices, MeshTopology.Lines, 0);
            _mesh.RecalculateBounds();
            _renderer.sharedMaterial = valid ? _validMaterial : _invalidMaterial;
            _object.SetActive(true);
        }

        // Height of the Moat tool's outline above the ground, so it does not flicker against it.
        private const float DigLift = 0.02f;

        /// <summary>
        /// Outline the region the Moat tool would dig or fill at <paramref name="vertex"/> (story 029), and say what a click does or
        /// why the point cannot be dug. <see cref="HoveredVertex"/> stays empty: no block would be placed.
        /// </summary>
        internal void ShowDig(int vertex)
        {
            if (_digPoint == vertex && _drawnRevision == _revision) return;
            _digPoint = vertex;
            HoveredVertex = null;
            _drawnRevision = _revision;
            bool valid = _state.CanDig(vertex, out PlacementRefusal refusal);
            bool water = refusal == PlacementRefusal.AlreadyWater;
            HoveredRefusal = refusal;
            HoveredValid = valid;
            DescribesInvalid = !valid && !water;
            string reason = _reasons != null ? _reasons.Line(refusal) : refusal.ToString();
            Description = valid ? "Right-click digs here" : water ? reason + "  •  left-click fills it in" : reason;
            HoverVersion++;

            float height = _state.GroundLevel(vertex) * _grid.TerrainLevelHeight + DigLift;
            _points.Clear();
            _indices.Clear();
            AddOutline(vertex, height, height);
            _mesh.Clear();
            _mesh.SetVertices(_points);
            _mesh.SetIndices(_indices, MeshTopology.Lines, 0);
            _mesh.RecalculateBounds();
            _renderer.sharedMaterial = DescribesInvalid ? _invalidMaterial : _validMaterial;
            _object.SetActive(true);
        }

        // The region's boundary inside each incident quad is its two half-midlines, plus any border half-edge: a loop
        // edge at the bottom and top, and a post at each end (as the story 031 hover).
        private void AddOutline(int vertex, float bottom, float top)
        {
            void Segment(Vector2 a, Vector2 b)
            {
                int start = _points.Count;
                _points.Add(new Vector3(a.x, bottom, a.y)); _points.Add(new Vector3(b.x, bottom, b.y));
                _points.Add(new Vector3(a.x, top, a.y)); _points.Add(new Vector3(b.x, top, b.y));
                _indices.AddRange(new[] { start, start + 1, start + 2, start + 3, start, start + 2, start + 1, start + 3 });
            }

            foreach (int quad in _state.Topology.GetVertexQuads(vertex))
            {
                int[] corners = _grid.Quads[quad];
                int corner = System.Array.IndexOf(corners, vertex);
                int previous = (corner + 3) % 4;
                for (int i = 0; i < 4; i++) _corners[i] = _grid.Vertices[corners[i]];
                Vector2 cornerPoint = QuadMath.Bilinear(_corners, QuadMath.UnitCorner(corner));
                Vector2 nextMid = QuadMath.Bilinear(_corners, QuadMath.UnitEdgeMidpoint(corner));
                Vector2 previousMid = QuadMath.Bilinear(_corners, QuadMath.UnitEdgeMidpoint(previous));
                Vector2 centre = QuadMath.Bilinear(_corners, QuadMath.UnitCentre);
                Segment(nextMid, centre);
                Segment(centre, previousMid);
                if (_state.Topology.GetNeighbor(quad, corner) < 0) Segment(cornerPoint, nextMid);
                if (_state.Topology.GetNeighbor(quad, previous) < 0) Segment(previousMid, cornerPoint);
            }
        }

        internal void Dispose()
        {
            _state.StateChanged -= Invalidate;
            if (_object != null) Object.Destroy(_object);
            Object.Destroy(_mesh);
            Object.Destroy(_validMaterial);
            Object.Destroy(_invalidMaterial);
        }
    }
}
