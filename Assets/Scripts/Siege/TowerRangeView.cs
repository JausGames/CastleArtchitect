using System.Collections.Generic;
using CastleArchitect.Building;
using CastleArchitect.Grid;
using CastleArchitect.UI;
using UnityEngine;
using UnityEngine.Rendering;

namespace CastleArchitect.Siege
{
    /// <summary>
    /// Tower range rings on the ground (story 015, brief building-tool item 13). Outside Test, hovering a tower draws its
    /// firing range; hovering a placement that would create or raise a tower draws the range it would have after the
    /// placement (with the current range faded beside it); a placement that would turn a tower into a wall or house shows
    /// the range it would lose as a faded dashed ring. Holding R (or <see cref="ShowAll"/>) draws every tower's ring, and
    /// the faint fill inside each ring stacks, so ground covered by several towers reads darker.
    /// The radius is the ground reach of <see cref="TowerFireSettings.RangeFor"/>, the range the siege fires with, measured
    /// from the top of the tower as <see cref="TowerFireController"/> does. Rings use the selection colours of art bible
    /// 4.3 (Chalk rim, dark inner keyline), never Ember Gold, which means fire. Sizes and opacities are data
    /// (<c>SiegeLookData.json</c>, group <c>range</c>).
    /// Flanking (story 018): when a hovered tower flanks a wall (<see cref="FlankingRule"/>), each flanked wall cell is
    /// outlined on the ground in the same Chalk rim and keyline as the ring, just inside the cell's edges where the narrow
    /// wall leaves the ground visible. A hovered placement shows the walls the tower would flank after it.
    /// </summary>
    public sealed class TowerRangeView
    {
        /// <summary>How a ring is drawn.</summary>
        public enum RingStyle
        {
            /// <summary>The range a tower has (or would have after the hovered placement): full rim, keyline and fill.</summary>
            Full,
            /// <summary>The range a tower has now, drawn faded beside the larger or smaller range a placement gives it.</summary>
            Before,
            /// <summary>The range a tower would lose: faded and dashed, no fill.</summary>
            Lost
        }

        /// <summary>One ring: the tower's grid quad, its height in blocks, and how it is drawn.</summary>
        public readonly struct Ring
        {
            /// <summary>Grid quad the tower stands on.</summary>
            public readonly int Quad;
            /// <summary>Tower height in blocks (its top block's level plus one).</summary>
            public readonly int Height;
            /// <summary>How the ring is drawn.</summary>
            public readonly RingStyle Style;

            /// <summary>Create a ring description.</summary>
            public Ring(int quad, int height, RingStyle style)
            {
                Quad = quad;
                Height = height;
                Style = style;
            }
        }

        private readonly Transform _root;
        private readonly GridData _grid;
        private readonly CastleState _castle;
        private readonly TowerFireSettings _fire;
        private readonly SiegeLookSettings.RangeLook _look;
        private readonly float _blockHeight;
        private readonly Material _fill;
        private readonly Material _rimFull, _rimBefore, _rimLost;
        private readonly Material _keyFull, _keyBefore, _keyLost;
        private readonly List<GameObject> _parts = new List<GameObject>();
        private readonly List<Mesh> _meshes = new List<Mesh>();
        private readonly Dictionary<int, int> _tops = new Dictionary<int, int>();
        private readonly List<Ring> _rings = new List<Ring>();
        private readonly HashSet<int> _groundWalls = new HashSet<int>();
        private readonly HashSet<int> _flanked = new HashSet<int>();
        private readonly List<int> _flankScratch = new List<int>();
        private readonly int[] _borderDistance;
        private bool _topsStale = true;
        private int _castleVersion;
        private string _drawnKey;

        /// <summary>Screenshot aid: draw every tower's ring as if R were held.</summary>
        public bool ShowAll { get; set; }

        /// <summary>The rings currently drawn, for validation and screenshot logs.</summary>
        public IReadOnlyList<Ring> Rings => _rings;

        /// <summary>The wall cells (grid quads) highlighted as flanked by a hovered tower, for validation and screenshot logs.</summary>
        public IReadOnlyCollection<int> FlankedWalls => _flanked;

        /// <summary>
        /// Create the (empty) ring view under <paramref name="gridTransform"/> for <paramref name="castle"/>, with the
        /// siege's tower settings and the range look group.
        /// </summary>
        public TowerRangeView(Transform gridTransform, GridData grid, CastleState castle, TowerFireSettings fire,
            SiegeLookSettings.RangeLook look, float blockHeight)
        {
            _grid = grid;
            _castle = castle;
            _fire = fire;
            _look = look;
            _blockHeight = blockHeight;
            _borderDistance = FlankingRule.BorderDistances(castle.Topology);
            _root = new GameObject("Tower Range Rings").transform;
            _root.SetParent(gridTransform, false);
            Color chalk = ClayUi.Tuning.Chalk, keyline = ClayUi.Tuning.InnerLine;
            _fill = MakeMaterial("Range fill", keyline, look.fill_alpha, RenderQueue.Transparent);
            _keyFull = MakeMaterial("Range keyline", keyline, look.ring_alpha, RenderQueue.Transparent + 1);
            _keyBefore = MakeMaterial("Range keyline (before)", keyline, look.before_alpha, RenderQueue.Transparent + 1);
            _keyLost = MakeMaterial("Range keyline (lost)", keyline, look.lost_alpha, RenderQueue.Transparent + 1);
            _rimFull = MakeMaterial("Range rim", chalk, look.ring_alpha, RenderQueue.Transparent + 2);
            _rimBefore = MakeMaterial("Range rim (before)", chalk, look.before_alpha, RenderQueue.Transparent + 2);
            _rimLost = MakeMaterial("Range rim (lost)", chalk, look.lost_alpha, RenderQueue.Transparent + 2);
            _castle.StateChanged += MarkStale;
        }

        private void MarkStale()
        {
            _topsStale = true;
            _castleVersion++;
        }

        /// <summary>
        /// Tower tops by grid quad: for every quad holding blocks the castle classifies as tower masonry, the level of the
        /// highest such block. A tower's height in blocks is its top plus one. The siege derives its towers with this.
        /// </summary>
        public static void CollectTowerTops(CastleState castle, Dictionary<int, int> tops)
        {
            tops.Clear();
            foreach (KeyValuePair<CellAddress, BlockRecord> block in castle.Blocks)
            {
                CellAddress cell = block.Key;
                if (castle.Classify(cell) != CellShape.Tower) continue;
                if (!tops.TryGetValue(cell.QuadIndex, out int top) || cell.HeightStep > top)
                    tops[cell.QuadIndex] = cell.HeightStep;
            }
        }

        /// <summary>
        /// Height in blocks of the tower on <paramref name="quad"/> after placing <paramref name="typeId"/> at
        /// <paramref name="target"/>, or 0 when the quad would hold no tower. Uses the same classification the castle
        /// applies after the placement (<see cref="CastleState.PreviewClassify"/>).
        /// </summary>
        public static int PreviewTowerHeight(CastleState castle, int quad, CellAddress target, string typeId, int colorIndex)
        {
            bool movingKeep = typeId == castle.KeepTypeId;
            int top = -1;
            for (int level = 0; level < castle.MaximumHeightSteps; level++)
            {
                var cell = new CellAddress(quad, level);
                bool occupied = cell.Equals(target) ||
                    (castle.TryGetBlock(cell, out _) && !(movingKeep && cell.Equals(castle.KeepCell)));
                if (occupied && castle.PreviewClassify(cell, target, typeId, colorIndex) == CellShape.Tower) top = level;
            }
            return top + 1;
        }

        /// <summary>
        /// Work out the rings for this frame and redraw them if they changed. <paramref name="visible"/> is false during
        /// Test (and behind an end screen); <paramref name="allHeld"/> is the R key. The hover comes from the placement
        /// controller: the hovered placement cell and the quad of the block under the pointer.
        /// </summary>
        internal void Tick(bool visible, bool allHeld, PlacementHoverPreview hover, int hoverHitQuad)
        {
            bool all = visible && (allHeld || ShowAll);
            CellAddress? cell = visible && hover != null ? hover.HoveredCell : null;
            string key = !visible ? "hidden" : _castleVersion + "|" + all + "|" +
                (cell.HasValue ? hover.HoverVersion + ":" + hoverHitQuad : "none");
            if (key == _drawnKey) return;
            _drawnKey = key;
            _rings.Clear();
            _flanked.Clear();
            if (visible)
            {
                if (_topsStale)
                {
                    CollectTowerTops(_castle, _tops);
                    FlankingRule.CollectGroundWalls(_castle, _groundWalls);
                    _topsStale = false;
                }
                var hovered = new HashSet<int>();
                if (cell.HasValue) AddHoverRings(hover, cell.Value, hoverHitQuad, hovered);
                if (all)
                    foreach (KeyValuePair<int, int> top in _tops)
                        if (!hovered.Contains(top.Key)) _rings.Add(new Ring(top.Key, top.Value + 1, RingStyle.Full));
            }
            Redraw();
        }

        // The quads whose tower a placement at `cell` can change: its own and every quad sharing a corner with it. A quad
        // whose tower stays the same gets a ring only when it is the hovered quad or the block under the pointer.
        private void AddHoverRings(PlacementHoverPreview hover, CellAddress cell, int hitQuad, HashSet<int> hovered)
        {
            var quads = new HashSet<int> { cell.QuadIndex };
            if (hitQuad >= 0) quads.Add(hitQuad);
            foreach (int vertex in _castle.Topology.GetCorners(cell.QuadIndex))
                foreach (int quad in _castle.Topology.GetVertexQuads(vertex))
                    quads.Add(quad);
            bool changes = hover.HoveredValid && !hover.HoveredRepaint;
            // The walls as they would stand after the hovered placement, or as they stand now.
            string typeId = hover.HoveredTypeId;
            int colorIndex = hover.HoveredColorIndex;
            System.Func<int, bool> isWall = changes
                ? (System.Func<int, bool>)(q => _castle.PreviewClassify(new CellAddress(q, _castle.GroundLevel(q)), cell, typeId, colorIndex) == CellShape.Wall)
                : _groundWalls.Contains;
            foreach (int quad in quads)
            {
                int before = _tops.TryGetValue(quad, out int top) ? top + 1 : 0;
                int after = changes ?
                    PreviewTowerHeight(_castle, quad, cell, hover.HoveredTypeId, hover.HoveredColorIndex) : before;
                if (before == 0 && after == 0) continue;
                if (before == after && quad != cell.QuadIndex && quad != hitQuad) continue;
                hovered.Add(quad);
                if (after > 0) AddFlanked(quad, after, isWall);
                if (after == before) _rings.Add(new Ring(quad, before, RingStyle.Full));
                else if (after > 0)
                {
                    _rings.Add(new Ring(quad, after, RingStyle.Full));
                    if (before > 0) _rings.Add(new Ring(quad, before, RingStyle.Before));
                }
                else _rings.Add(new Ring(quad, before, RingStyle.Lost));
            }
        }

        // The walls a hovered tower (after the placement, if any) flanks within its ring join the highlighted set.
        private void AddFlanked(int quad, int height, System.Func<int, bool> isWall)
        {
            FlankingRule.FindFlankedWalls(_grid, _castle.Topology, _borderDistance, isWall, quad, RadiusFor(height),
                _fire.FlankMinProjection, _flankScratch);
            foreach (int wall in _flankScratch) _flanked.Add(wall);
        }

        /// <summary>Ground radius, in world units, of the ring of a tower <paramref name="heightInBlocks"/> blocks tall.</summary>
        public float RadiusFor(int heightInBlocks) =>
            _fire.GroundReachFor(heightInBlocks, heightInBlocks * _blockHeight);

        private void Redraw()
        {
            foreach (GameObject part in _parts) Object.Destroy(part);
            foreach (Mesh mesh in _meshes) Object.Destroy(mesh);
            _parts.Clear();
            _meshes.Clear();
            foreach (Ring ring in _rings)
            {
                float outer = RadiusFor(ring.Height);
                float rimInner = outer - _look.ring_width;
                float keyInner = rimInner - _look.keyline_width;
                if (keyInner <= 0f) continue;
                Vector2 centre = Centre(ring.Quad);
                bool dashed = ring.Style == RingStyle.Lost;
                Material rim = ring.Style == RingStyle.Full ? _rimFull : ring.Style == RingStyle.Before ? _rimBefore : _rimLost;
                Material key = ring.Style == RingStyle.Full ? _keyFull : ring.Style == RingStyle.Before ? _keyBefore : _keyLost;
                if (ring.Style == RingStyle.Full) AddPart("Range fill " + ring.Quad, centre, Disc(keyInner), _fill);
                AddPart("Range keyline " + ring.Quad, centre, Annulus(keyInner, rimInner, dashed), key);
                AddPart("Range rim " + ring.Quad, centre, Annulus(rimInner, outer, dashed), rim);
            }
            // Flanked wall cells: a Chalk band with the dark keyline inside it, inset from the cell's edges by one rim width.
            float margin = _look.ring_width;
            foreach (int wall in _flanked)
            {
                Vector2 centre = Centre(wall);
                Mesh rimBand = Band(wall, margin, margin + _look.ring_width);
                Mesh keyBand = Band(wall, margin + _look.ring_width, margin + _look.ring_width + _look.keyline_width);
                if (rimBand != null) AddPart("Flanked wall rim " + wall, centre, rimBand, _rimFull);
                if (keyBand != null) AddPart("Flanked wall keyline " + wall, centre, keyBand, _keyFull);
            }
        }

        // A flat band around the inside of a quad, between two insets measured from each corner toward the centre, in
        // coordinates relative to the quad centre. Null when the quad is too small for the inner inset.
        private Mesh Band(int quadIndex, float outerInset, float innerInset)
        {
            int[] quad = _grid.Quads[quadIndex];
            Vector2 centre = Centre(quadIndex);
            var vertices = new List<Vector3>();
            for (int i = 0; i < 4; i++)
            {
                Vector2 corner = _grid.Vertices[quad[i]] - centre;
                float distance = corner.magnitude;
                if (innerInset >= distance) return null;
                Vector2 inward = -corner / distance;
                Vector2 outer = corner + inward * outerInset, inner = corner + inward * innerInset;
                vertices.Add(new Vector3(outer.x, 0f, outer.y));
                vertices.Add(new Vector3(inner.x, 0f, inner.y));
            }
            var triangles = new List<int>();
            for (int i = 0; i < 4; i++)
            {
                int a = i * 2, b = ((i + 1) % 4) * 2;
                triangles.Add(a); triangles.Add(b); triangles.Add(a + 1);
                triangles.Add(a + 1); triangles.Add(b); triangles.Add(b + 1);
            }
            return Build("Flanked wall band", vertices, triangles);
        }

        private void AddPart(string name, Vector2 centre, Mesh mesh, Material material)
        {
            var part = new GameObject(name);
            part.transform.SetParent(_root, false);
            part.transform.localPosition = new Vector3(centre.x, _look.ground_lift, centre.y);
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = part.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            _parts.Add(part);
            _meshes.Add(mesh);
        }

        // A flat ring between two radii, facing up; dashed rings keep `dash_fill` of each of `dash_count` periods.
        private Mesh Annulus(float inner, float outer, bool dashed)
        {
            int segments = _look.segments;
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            int dashes = dashed ? _look.dash_count : 1;
            float period = 2f * Mathf.PI / dashes;
            float drawn = dashed ? period * Mathf.Clamp01(_look.dash_fill) : period;
            int steps = Mathf.Max(2, Mathf.CeilToInt(segments * drawn / (2f * Mathf.PI)));
            for (int d = 0; d < dashes; d++)
            {
                int first = vertices.Count;
                for (int i = 0; i <= steps; i++)
                {
                    float angle = d * period + drawn * i / steps;
                    var direction = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                    vertices.Add(direction * inner);
                    vertices.Add(direction * outer);
                }
                for (int i = 0; i < steps; i++)
                {
                    int a = first + i * 2;
                    triangles.Add(a); triangles.Add(a + 2); triangles.Add(a + 1);
                    triangles.Add(a + 1); triangles.Add(a + 2); triangles.Add(a + 3);
                }
            }
            return Build("Range annulus", vertices, triangles);
        }

        private Mesh Disc(float radius)
        {
            int segments = _look.segments;
            var vertices = new List<Vector3> { Vector3.zero };
            var triangles = new List<int>();
            for (int i = 0; i <= segments; i++)
            {
                float angle = 2f * Mathf.PI * i / segments;
                vertices.Add(new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius);
            }
            for (int i = 1; i <= segments; i++)
            {
                triangles.Add(0); triangles.Add(i + 1); triangles.Add(i);
            }
            return Build("Range disc", vertices, triangles);
        }

        private static Mesh Build(string name, List<Vector3> vertices, List<int> triangles)
        {
            var mesh = new Mesh { name = name };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            var normals = new Vector3[vertices.Count];
            for (int i = 0; i < normals.Length; i++) normals[i] = Vector3.up;
            mesh.normals = normals;
            mesh.RecalculateBounds();
            return mesh;
        }

        private Vector2 Centre(int quadIndex)
        {
            int[] quad = _grid.Quads[quadIndex];
            Vector2 sum = Vector2.zero;
            for (int i = 0; i < 4; i++) sum += _grid.Vertices[quad[i]];
            return sum * 0.25f;
        }

        // Unlit, transparent, no depth write: rings and fills blend over the ground and over each other.
        private static Material MakeMaterial(string name, Color color, float alpha, RenderQueue queue) =>
            MakeMaterial(name, color, alpha, (int)queue);

        private static Material MakeMaterial(string name, Color color, float alpha, int queue)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) throw new System.InvalidOperationException("URP Unlit shader is missing from this build.");
            color.a = Mathf.Clamp01(alpha);
            var material = new Material(shader) { name = name, color = color };
            material.SetFloat("_Surface", 1f);
            material.SetOverrideTag("RenderType", "Transparent");
            material.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            material.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.SetInt("_ZWrite", 0);
            material.SetInt("_Cull", (int)CullMode.Off);
            material.renderQueue = queue;
            return material;
        }

        /// <summary>Remove the rings and their materials.</summary>
        public void Dispose()
        {
            _castle.StateChanged -= MarkStale;
            foreach (Mesh mesh in _meshes) Object.Destroy(mesh);
            if (_root != null) Object.Destroy(_root.gameObject);
            foreach (Material material in new[] { _fill, _rimFull, _rimBefore, _rimLost, _keyFull, _keyBefore, _keyLost })
                Object.Destroy(material);
        }
    }
}
