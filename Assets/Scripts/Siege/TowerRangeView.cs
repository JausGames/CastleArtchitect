using System.Collections.Generic;
using CastleArchitect.Building;
using CastleArchitect.DualGrid;
using CastleArchitect.Grid;
using CastleArchitect.UI;
using UnityEngine;
using UnityEngine.Rendering;

namespace CastleArchitect.Siege
{
    /// <summary>
    /// Tower range rings on the ground (story 015, brief building-tool item 13; on grid points since story 037). Outside Test, hovering a tower draws its
    /// firing range; hovering a placement that would create or raise a tower draws the range it would have after the
    /// placement (with the current range faded beside it); a placement that would turn a tower into a wall or house shows
    /// the range it would lose as a faded dashed ring. Holding R (or <see cref="ShowAll"/>) draws every tower's ring, and
    /// the faint fill inside each ring stacks, so ground covered by several towers reads darker.
    /// The radius is the ground reach of <see cref="TowerFireSettings.RangeFor"/>, the range the siege fires with, measured
    /// from the top of the tower as <see cref="TowerFireController"/> does. Rings use the selection colours of art bible
    /// 4.3 (Chalk rim, dark inner keyline), never Ember Gold, which means fire. Sizes and opacities are data
    /// (<c>SiegeLookData.json</c>, group <c>range</c>).
    /// Flanking (story 018): when a hovered tower flanks a wall (<see cref="FlankingRule"/>), each flanked wall point is
    /// outlined on the ground in the same Chalk rim and keyline as the ring, just inside its region's boundary. A hovered placement shows the walls the tower would flank after it.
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

        /// <summary>One ring: the tower's grid point, its height in blocks, and how it is drawn.</summary>
        public readonly struct Ring
        {
            /// <summary>Grid point the tower stands on.</summary>
            public readonly int Vertex;
            /// <summary>Tower height in blocks (its top block's level plus one, plus the ground level under it).</summary>
            public readonly int Height;
            /// <summary>How the ring is drawn.</summary>
            public readonly RingStyle Style;

            /// <summary>Create a ring description.</summary>
            public Ring(int vertex, int height, RingStyle style)
            {
                Vertex = vertex;
                Height = height;
                Style = style;
            }
        }

        private readonly Transform _root;
        private readonly GridData _grid;
        private readonly VertexCastleState _castle;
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

        /// <summary>The wall points (grid vertices) highlighted as flanked by a hovered tower, for validation and screenshot logs.</summary>
        public IReadOnlyCollection<int> FlankedWalls => _flanked;

        /// <summary>
        /// Create the (empty) ring view under <paramref name="gridTransform"/> for <paramref name="castle"/>, with the
        /// siege's tower settings and the range look group.
        /// </summary>
        public TowerRangeView(Transform gridTransform, GridData grid, VertexCastleState castle, TowerFireSettings fire,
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
        /// Tower tops by grid point: for every point holding blocks the castle classifies as tower masonry, the absolute
        /// level of the highest such block (the point's terrain ground level plus the block level, so a tower on a terrace
        /// counts the terrain under it, story 028). A tower's height in blocks is its top plus one. The siege derives its
        /// towers with this.
        /// </summary>
        public static void CollectTowerTops(VertexCastleState castle, Dictionary<int, int> tops)
        {
            tops.Clear();
            foreach (KeyValuePair<VertexAddress, BlockRecord> block in castle.Blocks)
            {
                VertexAddress vertex = block.Key;
                if (castle.Classify(vertex) != CellShape.Tower) continue;
                int level = castle.GroundLevel(vertex.VertexIndex) + vertex.Level;
                if (!tops.TryGetValue(vertex.VertexIndex, out int top) || level > top)
                    tops[vertex.VertexIndex] = level;
            }
        }

        /// <summary>
        /// The castle as it would stand after placing <paramref name="typeId"/> at <paramref name="target"/>: a scratch copy,
        /// so the real castle, its events and its undo history are untouched. Null when the placement is refused.
        /// </summary>
        private VertexCastleState Preview(VertexAddress target, string typeId, int colorIndex)
        {
            var settings = new BuildSettings { HeightStepCount = _castle.LevelCap };
            var copy = new VertexCastleState(_grid, _castle.Topology, settings, _castle.KeepTypeId,
                _castle.KeepVertex.VertexIndex);
            copy.Restore(_castle.Capture());
            return copy.TryPlace(target, typeId, colorIndex) ? copy : null;
        }

        /// <summary>
        /// Work out the rings for this frame and redraw them if they changed. <paramref name="visible"/> is false during
        /// Test (and behind an end screen); <paramref name="allHeld"/> is the R key. The hover comes from the placement
        /// controller: the hovered placement point and the grid point of the block under the pointer (-1 for none).
        /// </summary>
        internal void Tick(bool visible, bool allHeld, PlacementHoverPreview hover, int hoverSolidVertex)
        {
            bool all = visible && (allHeld || ShowAll);
            VertexAddress? target = visible && hover != null ? hover.HoveredVertex : null;
            bool hovering = target.HasValue || (visible && hoverSolidVertex >= 0);
            string key = !visible ? "hidden" : _castleVersion + "|" + all + "|" +
                (hovering ? (hover != null ? hover.HoverVersion : 0) + ":" + hoverSolidVertex : "none");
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
                if (hovering) AddHoverRings(hover, target, hoverSolidVertex, hovered);
                if (all)
                    foreach (KeyValuePair<int, int> top in _tops)
                        if (!hovered.Contains(top.Key)) _rings.Add(new Ring(top.Key, top.Value + 1, RingStyle.Full));
            }
            Redraw();
        }

        // The points whose tower a placement at `target` can change (the castle's affected vertices), plus the block under
        // the pointer. A point whose tower stays the same gets a ring only when it is the hovered point or the block under the pointer.
        private void AddHoverRings(PlacementHoverPreview hover, VertexAddress? target, int solid, HashSet<int> hovered)
        {
            var points = new HashSet<int>();
            if (solid >= 0) points.Add(solid);
            VertexCastleState after = null;
            if (target.HasValue)
            {
                foreach (int vertex in _castle.GetAffectedVertices(target.Value)) points.Add(vertex);
                if (hover.HoveredValid) after = Preview(target.Value, hover.HoveredTypeId, hover.HoveredColorIndex);
            }
            var afterTops = new Dictionary<int, int>();
            System.Func<int, bool> isWall = _groundWalls.Contains;
            if (after != null)
            {
                CollectTowerTops(after, afterTops);
                var afterWalls = new HashSet<int>();
                FlankingRule.CollectGroundWalls(after, afterWalls);
                isWall = afterWalls.Contains;
            }
            foreach (int vertex in points)
            {
                int before = _tops.TryGetValue(vertex, out int top) ? top + 1 : 0;
                int now = after == null ? before : afterTops.TryGetValue(vertex, out int afterTop) ? afterTop + 1 : 0;
                if (before == 0 && now == 0) continue;
                bool isTarget = target.HasValue && vertex == target.Value.VertexIndex;
                if (before == now && !isTarget && vertex != solid) continue;
                hovered.Add(vertex);
                if (now > 0) AddFlanked(vertex, now, isWall);
                if (now == before) _rings.Add(new Ring(vertex, before, RingStyle.Full));
                else if (now > 0)
                {
                    _rings.Add(new Ring(vertex, now, RingStyle.Full));
                    if (before > 0) _rings.Add(new Ring(vertex, before, RingStyle.Before));
                }
                else _rings.Add(new Ring(vertex, before, RingStyle.Lost));
            }
        }

        // The walls a hovered tower (after the placement, if any) flanks within its ring join the highlighted set.
        private void AddFlanked(int vertex, int height, System.Func<int, bool> isWall)
        {
            FlankingRule.FindFlankedWalls(_grid, _castle.Topology, _borderDistance, isWall, vertex, RadiusFor(height),
                _fire.FlankMinProjection, _flankScratch);
            foreach (int wall in _flankScratch) _flanked.Add(wall);
        }

        /// <summary>Ground radius, in world units, of the ring of a tower <paramref name="heightInBlocks"/> blocks tall.</summary>
        public float RadiusFor(int heightInBlocks) =>
            _fire.GroundReachFor(heightInBlocks, heightInBlocks * _blockHeight);

        private float GroundHeight(int vertex) => _castle.GroundLevel(vertex) * _grid.TerrainLevelHeight;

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
                Vector2 centre = _grid.Vertices[ring.Vertex];
                float ground = GroundHeight(ring.Vertex);
                bool dashed = ring.Style == RingStyle.Lost;
                Material rim = ring.Style == RingStyle.Full ? _rimFull : ring.Style == RingStyle.Before ? _rimBefore : _rimLost;
                Material key = ring.Style == RingStyle.Full ? _keyFull : ring.Style == RingStyle.Before ? _keyBefore : _keyLost;
                if (ring.Style == RingStyle.Full) AddPart("Range fill " + ring.Vertex, centre, ground, Disc(keyInner), _fill);
                AddPart("Range keyline " + ring.Vertex, centre, ground, Annulus(keyInner, rimInner, dashed), key);
                AddPart("Range rim " + ring.Vertex, centre, ground, Annulus(rimInner, outer, dashed), rim);
            }
            // Flanked wall points: a Chalk band with the dark keyline inside it, inset from the region's boundary by one rim width.
            float margin = _look.ring_width;
            foreach (int wall in _flanked)
            {
                Vector2 centre = _grid.Vertices[wall];
                float ground = GroundHeight(wall);
                Mesh rimBand = Band(wall, margin, margin + _look.ring_width);
                Mesh keyBand = Band(wall, margin + _look.ring_width, margin + _look.ring_width + _look.keyline_width);
                if (rimBand != null) AddPart("Flanked wall rim " + wall, centre, ground, rimBand, _rimFull);
                if (keyBand != null) AddPart("Flanked wall keyline " + wall, centre, ground, keyBand, _keyFull);
            }
        }

        // A flat band along the boundary of a grid point's region (the half-midlines of each incident quad, the story 031
        // hover loop), between two insets measured from the boundary toward the point, in coordinates relative to the point.
        // Null when the region is too small for the inner inset.
        private Mesh Band(int vertex, float outerInset, float innerInset)
        {
            Vector2 origin = _grid.Vertices[vertex];
            var corners = new Vector2[4];
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            foreach (int quad in _castle.Topology.GetVertexQuads(vertex))
            {
                int[] indices = _grid.Quads[quad];
                int corner = System.Array.IndexOf(indices, vertex);
                for (int i = 0; i < 4; i++) corners[i] = _grid.Vertices[indices[i]];
                Vector2 nextMid = QuadMath.Bilinear(corners, QuadMath.UnitEdgeMidpoint(corner));
                Vector2 previousMid = QuadMath.Bilinear(corners, QuadMath.UnitEdgeMidpoint((corner + 3) % 4));
                Vector2 middle = QuadMath.Bilinear(corners, QuadMath.UnitCentre);
                if (!AddStrip(origin, nextMid, middle, outerInset, innerInset, vertices, triangles) ||
                    !AddStrip(origin, middle, previousMid, outerInset, innerInset, vertices, triangles)) return null;
            }
            return Build("Flanked wall band", vertices, triangles);
        }

        // One boundary segment a-b as a strip between two insets toward `origin`.
        private static bool AddStrip(Vector2 origin, Vector2 a, Vector2 b, float outerInset, float innerInset,
            List<Vector3> vertices, List<int> triangles)
        {
            Vector2 fromA = origin - a, fromB = origin - b;
            if (innerInset >= fromA.magnitude || innerInset >= fromB.magnitude) return false;
            Vector2 towardA = fromA.normalized, towardB = fromB.normalized;
            Vector2 a1 = a - origin + towardA * outerInset, a2 = a - origin + towardA * innerInset;
            Vector2 b1 = b - origin + towardB * outerInset, b2 = b - origin + towardB * innerInset;
            int start = vertices.Count;
            vertices.Add(new Vector3(a1.x, 0f, a1.y)); vertices.Add(new Vector3(a2.x, 0f, a2.y));
            vertices.Add(new Vector3(b1.x, 0f, b1.y)); vertices.Add(new Vector3(b2.x, 0f, b2.y));
            triangles.Add(start); triangles.Add(start + 2); triangles.Add(start + 1);
            triangles.Add(start + 1); triangles.Add(start + 2); triangles.Add(start + 3);
            return true;
        }

        private void AddPart(string name, Vector2 centre, float ground, Mesh mesh, Material material)
        {
            var part = new GameObject(name);
            part.transform.SetParent(_root, false);
            part.transform.localPosition = new Vector3(centre.x, ground + _look.ground_lift, centre.y);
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
