using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using CastleArchitect.TileSolver;

namespace CastleArchitect.Grid
{
    /// <summary>
    /// Generates the grid on enable, renders the tabletop board with inset grid grooves and a bevelled
    /// plinth edge (art bible 3.4), and draws corner and quad gizmos.
    /// </summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class GridRenderer : MonoBehaviour
    {
        [SerializeField] private GridSettings _settings = new GridSettings();
        [SerializeField] private Vector2Int _regionPosition;
        [SerializeField] private Material _groundMaterialAsset;
        [SerializeField] private Material _lineMaterialAsset;
        [SerializeField] private bool _gridVisible = true;

        // Grooves and plinth (art bible 3.1, 3.4). Groove size is the minimum feature size; the plinth
        // is a chunky slab edge.
        private const float GrooveWidth = CastleVisualStyle.MinFeature;
        private const float GrooveDepth = CastleVisualStyle.MinFeature;
        private const float PlinthBevel = 0.1f;
        private const float PlinthHeight = 0.3f;

        private GridData _data;
        private Mesh _groundMesh;
        private Material _fallbackGroundMaterial;
        private Material _fallbackLineMaterial;
        private Material[] _groundVariants;
        private Material _grooveMaterial;

        /// <summary>Current generated topology. For example, inspect Quads to place blocks on this patch.</summary>
        public GridData Data => _data;

        /// <summary>True while the grid grooves show their groove colour.</summary>
        public bool GridVisible => _gridVisible;

        private Color GrooveColor => CastleVisualStyle.Palette.Color(_gridVisible ?
            CastleVisualStyle.Palette.TabletopGroove : CastleVisualStyle.Palette.Tabletop);

        /// <summary>Show or hide the grid grooves. Hidden grooves take the ground colour; the geometry stays so the board has no holes.</summary>
        public void SetGridVisible(bool visible)
        {
            _gridVisible = visible;
            if (_grooveMaterial != null) SetMaterialColor(_grooveMaterial, GrooveColor);
        }

        /// <summary>
        /// Retained so existing callers compile. Colours and groove width now come from the palette
        /// (<c>CastleVisualStyle.Palette</c>) and the arguments are ignored; this only rebuilds.
        /// </summary>
        public void SetPresentation(Color ground, Color lines, float lineWidth)
        {
            if (isActiveAndEnabled) Rebuild();
        }

        /// <summary>Assign saved materials so their shaders are included in player builds.</summary>
        public void SetMaterials(Material ground, Material lines)
        {
            _groundMaterialAsset = ground;
            _lineMaterialAsset = lines;
            if (isActiveAndEnabled) Rebuild();
        }

        private void OnEnable() => Rebuild();

        private void OnDisable() => ClearGenerated();

        /// <summary>Regenerate from the serialized settings and global region position.</summary>
        [ContextMenu("Rebuild Grid")]
        public void Rebuild()
        {
            ClearGenerated();
            _data = GridGenerator.Generate(_settings, _regionPosition);
            _groundMesh = MakeGroundMesh(_data);
            GetComponent<MeshFilter>().sharedMesh = _groundMesh;
            var groundRenderer = GetComponent<MeshRenderer>();
            groundRenderer.receiveShadows = true;
            if (_groundMaterialAsset == null) _fallbackGroundMaterial = MakeMaterial();
            Material groundSource = _groundMaterialAsset != null ? _groundMaterialAsset : _fallbackGroundMaterial;
            Color ground = CastleVisualStyle.Palette.Color(CastleVisualStyle.Palette.Tabletop);
            _groundVariants = new Material[3];
            for (int i = 0; i < _groundVariants.Length; i++)
            {
                float tone = i == 0 ? 0.992f : i == 1 ? 1f : 1.008f;
                _groundVariants[i] = new Material(groundSource)
                {
                    name = "Tabletop tone " + i,
                    hideFlags = HideFlags.DontSave
                };
                SetMaterialColor(_groundVariants[i], new Color(
                    ground.r * tone, ground.g * tone, ground.b * tone, 1f));
            }
            if (_lineMaterialAsset == null) _fallbackLineMaterial = MakeMaterial();
            _grooveMaterial = new Material(_lineMaterialAsset != null ? _lineMaterialAsset : _fallbackLineMaterial)
            {
                name = "Tabletop groove",
                hideFlags = HideFlags.DontSave
            };
            SetMaterialColor(_grooveMaterial, GrooveColor);
            groundRenderer.sharedMaterials = new[]
                { _groundVariants[0], _groundVariants[1], _groundVariants[2], _grooveMaterial };
        }

        private static Material MakeMaterial()
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
                throw new System.InvalidOperationException("Assign saved grid materials; no fallback shader is available in this player.");
            return new Material(shader) { hideFlags = HideFlags.DontSave };
        }

        private static void SetMaterialColor(Material material, Color color)
        {
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            if (material.HasProperty("_Color")) material.SetColor("_Color", color);
        }

        /// <summary>
        /// Board slab. Submeshes 0-2 are the top faces in three tones, each quad inset by half a groove
        /// on interior edges; submesh 3 holds the groove walls and floors plus the bevelled plinth rim.
        /// </summary>
        private static Mesh MakeGroundMesh(GridData data)
        {
            var vertices = new List<Vector3>();
            var uv = new List<Vector2>();
            var triangles = new List<int>[4]
                { new List<int>(), new List<int>(), new List<int>(), new List<int>() };

            // Flat-shaded face; winding is chosen so the geometric normal agrees with the hint.
            void Face(int submesh, Vector3 hint, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                int start = vertices.Count;
                vertices.Add(a); vertices.Add(b); vertices.Add(c); vertices.Add(d);
                foreach (Vector3 v in new[] { a, b, c, d }) uv.Add(new Vector2(v.x, v.z));
                bool flip = Vector3.Dot(Vector3.Cross(b - a, c - a), hint) < 0f;
                List<int> list = triangles[submesh];
                list.Add(start); list.Add(start + (flip ? 2 : 1)); list.Add(start + (flip ? 1 : 2));
                list.Add(start); list.Add(start + (flip ? 3 : 2)); list.Add(start + (flip ? 2 : 3));
            }
            Vector3 P(Vector2 point, float y) => new Vector3(point.x, y, point.y);
            ulong Key(int a, int b) => a < b ? ((ulong)(uint)a << 32) | (uint)b : ((ulong)(uint)b << 32) | (uint)a;
            float Orientation(int[] quad)
            {
                float area = 0f;
                for (int i = 0; i < 4; i++)
                {
                    Vector2 p = data.Vertices[quad[i]], q = data.Vertices[quad[(i + 1) % 4]];
                    area += p.x * q.y - q.x * p.y;
                }
                return area >= 0f ? 1f : -1f;
            }

            var edgeUse = new Dictionary<ulong, int>();
            foreach (int[] quad in data.Quads)
                for (int i = 0; i < 4; i++)
                {
                    ulong key = Key(quad[i], quad[(i + 1) % 4]);
                    edgeUse[key] = edgeUse.TryGetValue(key, out int uses) ? uses + 1 : 1;
                }

            // Border edges and the averaged outward direction at each border vertex, so plinth faces
            // meet cleanly at corners.
            var outwardSum = new Dictionary<int, Vector2>();
            var borderEdges = new List<(int a, int b, Vector2 outward)>();
            foreach (int[] quad in data.Quads)
            {
                float orient = Orientation(quad);
                for (int i = 0; i < 4; i++)
                {
                    int a = quad[i], b = quad[(i + 1) % 4];
                    if (edgeUse[Key(a, b)] != 1) continue;
                    Vector2 d = (data.Vertices[b] - data.Vertices[a]).normalized;
                    Vector2 outward = new Vector2(d.y, -d.x) * orient;
                    borderEdges.Add((a, b, outward));
                    outwardSum[a] = (outwardSum.TryGetValue(a, out Vector2 sa) ? sa : Vector2.zero) + outward;
                    outwardSum[b] = (outwardSum.TryGetValue(b, out Vector2 sb) ? sb : Vector2.zero) + outward;
                }
            }

            for (int q = 0; q < data.Quads.Count; q++)
            {
                int[] quad = data.Quads[q];
                var p = new Vector2[4];
                for (int i = 0; i < 4; i++) p[i] = data.Vertices[quad[i]];
                Vector2 centre = (p[0] + p[1] + p[2] + p[3]) * 0.25f;
                float orient = Orientation(quad);

                // Edge i runs p[i] -> p[i+1]; interior edges sit half a groove inside the quad.
                var origin = new Vector2[4];
                var direction = new Vector2[4];
                var inwardNormal = new Vector2[4];
                var inset = new float[4];
                for (int i = 0; i < 4; i++)
                {
                    direction[i] = (p[(i + 1) % 4] - p[i]).normalized;
                    inwardNormal[i] = new Vector2(-direction[i].y, direction[i].x) * orient;
                    inset[i] = edgeUse[Key(quad[i], quad[(i + 1) % 4])] > 1 ? GrooveWidth * 0.5f : 0f;
                    origin[i] = p[i] + inwardNormal[i] * inset[i];
                }
                var corner = new Vector2[4];
                for (int i = 0; i < 4; i++)
                {
                    // Corner i joins edge i-1 and edge i: intersect their offset lines.
                    int previous = (i + 3) % 4;
                    float cross = direction[previous].x * direction[i].y - direction[previous].y * direction[i].x;
                    if (Mathf.Abs(cross) < 0.0001f)
                    {
                        corner[i] = p[i] + inwardNormal[i] * inset[i];
                        continue;
                    }
                    Vector2 delta = origin[i] - origin[previous];
                    float t = (delta.x * direction[i].y - delta.y * direction[i].x) / cross;
                    corner[i] = origin[previous] + direction[previous] * t;
                }

                float meadow = Mathf.PerlinNoise(centre.x * 0.24f + 11.3f, centre.y * 0.24f + 7.1f);
                Face(meadow < 0.38f ? 0 : meadow > 0.61f ? 2 : 1, Vector3.up,
                    P(corner[0], 0f), P(corner[1], 0f), P(corner[2], 0f), P(corner[3], 0f));

                for (int i = 0; i < 4; i++)
                {
                    if (inset[i] <= 0f) continue;
                    int next = (i + 1) % 4;
                    // The wall faces into the groove, away from this quad's interior.
                    Vector3 intoGroove = new Vector3(-inwardNormal[i].x, 0f, -inwardNormal[i].y);
                    Face(3, intoGroove, P(corner[i], 0f), P(corner[next], 0f),
                        P(corner[next], -GrooveDepth), P(corner[i], -GrooveDepth));
                    // Groove floor from the inset line out to the shared edge; the neighbour fills the rest.
                    Face(3, Vector3.up, P(corner[i], -GrooveDepth), P(corner[next], -GrooveDepth),
                        P(p[next], -GrooveDepth), P(p[i], -GrooveDepth));
                }
            }

            Vector2 Rim(int vertex, Vector2 edgeOutward)
            {
                Vector2 average = outwardSum[vertex].normalized;
                return average * (PlinthBevel / Mathf.Max(0.5f, Vector2.Dot(average, edgeOutward)));
            }
            foreach ((int a, int b, Vector2 outward) edge in borderEdges)
            {
                Vector2 a = data.Vertices[edge.a], b = data.Vertices[edge.b];
                Vector2 ra = a + Rim(edge.a, edge.outward), rb = b + Rim(edge.b, edge.outward);
                Vector3 outward3 = new Vector3(edge.outward.x, 0f, edge.outward.y);
                // 45-degree chamfer down from the board edge, then the plinth's vertical side.
                Face(3, outward3 + Vector3.up, P(a, 0f), P(b, 0f), P(rb, -PlinthBevel), P(ra, -PlinthBevel));
                Face(3, outward3, P(ra, -PlinthBevel), P(rb, -PlinthBevel),
                    P(rb, -PlinthHeight), P(ra, -PlinthHeight));
            }

            var mesh = new Mesh { name = "Tabletop Ground", indexFormat = IndexFormat.UInt32, hideFlags = HideFlags.DontSave };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uv);
            mesh.subMeshCount = 4;
            for (int i = 0; i < triangles.Length; i++) mesh.SetTriangles(triangles[i], i);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private void OnDrawGizmos()
        {
            if (_data == null) return;
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.color = Color.yellow;
            float cornerRadius = Mathf.Max(0.01f, _settings.HexSpacing * 0.035f);
            foreach (Vector2 point in _data.Vertices)
                Gizmos.DrawSphere(new Vector3(point.x, 0.04f, point.y), cornerRadius);
            Gizmos.color = Color.cyan;
            foreach (int[] quad in _data.Quads)
                for (int i = 0; i < 4; i++)
                {
                    Vector2 a = _data.Vertices[quad[i]], b = _data.Vertices[quad[(i + 1) % 4]];
                    Gizmos.DrawLine(new Vector3(a.x, 0.05f, a.y), new Vector3(b.x, 0.05f, b.y));
                }
        }

        private void ClearGenerated()
        {
            if (_groundMesh != null) DestroyGenerated(_groundMesh);
            if (_fallbackGroundMaterial != null) DestroyGenerated(_fallbackGroundMaterial);
            if (_fallbackLineMaterial != null) DestroyGenerated(_fallbackLineMaterial);
            if (_grooveMaterial != null) DestroyGenerated(_grooveMaterial);
            if (_groundVariants != null)
                foreach (Material variant in _groundVariants)
                    if (variant != null) DestroyGenerated(variant);
            _groundMesh = null;
            _fallbackGroundMaterial = null;
            _fallbackLineMaterial = null;
            _grooveMaterial = null;
            _groundVariants = null;
            _data = null;
        }

        private static void DestroyGenerated(Object value)
        {
            if (Application.isPlaying) Destroy(value);
            else DestroyImmediate(value);
        }
    }
}
