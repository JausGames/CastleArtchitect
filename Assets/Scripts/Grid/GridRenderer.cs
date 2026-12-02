using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using CastleArchitect.TileSolver;

namespace CastleArchitect.Grid
{
    /// <summary>
    /// Generates the grid on enable, renders the tabletop board with inset grid grooves and a bevelled
    /// plinth edge (art bible 3.4), and draws corner and quad gizmos. With terrain on (story 028) raised quads
    /// become stacked clay terraces with a bevelled top edge, and rock outcrops become rounded clay boulders.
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
        // Terraces (story 028, art bible 3.4): the top edge of a raised quad is chamfered at 45 degrees, like the plinth.
        private const float TerraceBevel = 0.08f;
        // Rock outcrops: boulder size as a fraction of the quad's mean edge length.
        private const float BoulderSize = 0.34f;

        /// <summary>Launch argument that turns terrain on for this run whatever the scene's settings say (screenshots, story 028).</summary>
        public const string TerrainArgument = "--terrain";

        private GridData _data;
        private Mesh _groundMesh;
        private Material _fallbackGroundMaterial;
        private Material _fallbackLineMaterial;
        private Material[] _groundVariants;
        private Material _grooveMaterial;
        private Material _rockMaterial;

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
            if (Application.isPlaying && !_settings.TerrainEnabled && HasLaunchArgument(TerrainArgument))
                _settings.TerrainEnabled = true;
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
            // Rocks keep the darker groove tone even when the grid grooves are hidden (art bible 3.4).
            _rockMaterial = new Material(_lineMaterialAsset != null ? _lineMaterialAsset : _fallbackLineMaterial)
            {
                name = "Tabletop rock",
                hideFlags = HideFlags.DontSave
            };
            SetMaterialColor(_rockMaterial, CastleVisualStyle.Palette.Color(CastleVisualStyle.Palette.TabletopGroove));
            groundRenderer.sharedMaterials = new[]
                { _groundVariants[0], _groundVariants[1], _groundVariants[2], _grooveMaterial, _rockMaterial };
        }

        /// <summary>
        /// Story 028: where a grid-local ray first meets the ground, counting each quad's terrain top. Returns the quad
        /// and the distance along the ray. On a flat map this is the y = 0 plane, as before terrain existed. Rocks are
        /// returned like any quad, so placement can say why they are refused.
        /// </summary>
        public static bool TryRaycastGround(GridData data, Ray localRay, out int quad, out float distance)
        {
            if (data == null) throw new System.ArgumentNullException(nameof(data));
            quad = -1;
            distance = float.PositiveInfinity;
            for (int q = 0; q < data.Quads.Count; q++)
            {
                if (!new Plane(Vector3.up, new Vector3(0f, data.TerrainHeight(q), 0f)).Raycast(localRay, out float hit) ||
                    hit >= distance) continue;
                Vector3 point = localRay.GetPoint(hit);
                if (!QuadContains(data, q, new Vector2(point.x, point.z))) continue;
                quad = q;
                distance = hit;
            }
            return quad >= 0;
        }

        private static bool QuadContains(GridData data, int quadIndex, Vector2 point)
        {
            int[] quad = data.Quads[quadIndex];
            for (int i = 0; i < 4; i++)
            {
                Vector2 a = data.Vertices[quad[i]], b = data.Vertices[quad[(i + 1) % 4]];
                Vector2 edge = b - a, relative = point - a;
                if (edge.x * relative.y - edge.y * relative.x < -0.0001f) return false;
            }
            return true;
        }

        private static bool HasLaunchArgument(string argument)
        {
            foreach (string arg in System.Environment.GetCommandLineArgs())
                if (arg == argument) return true;
            return false;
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
        /// With terrain (story 028) each quad's top sits on its terrain level; on an edge down to a lower neighbour
        /// the top is chamfered (in the top tone) and a riser (submesh 3, like the plinth side) drops to the foot of
        /// the lower quad's groove. Submesh 4 holds the rock boulders.
        /// </summary>
        private static Mesh MakeGroundMesh(GridData data)
        {
            var vertices = new List<Vector3>();
            var uv = new List<Vector2>();
            var triangles = new List<int>[5]
                { new List<int>(), new List<int>(), new List<int>(), new List<int>(), new List<int>() };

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
            void Tri(int submesh, Vector3 hint, Vector3 a, Vector3 b, Vector3 c)
            {
                int start = vertices.Count;
                vertices.Add(a); vertices.Add(b); vertices.Add(c);
                foreach (Vector3 v in new[] { a, b, c }) uv.Add(new Vector2(v.x, v.z));
                bool flip = Vector3.Dot(Vector3.Cross(b - a, c - a), hint) < 0f;
                List<int> list = triangles[submesh];
                list.Add(start); list.Add(start + (flip ? 2 : 1)); list.Add(start + (flip ? 1 : 2));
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
            var edgeOwner = new Dictionary<ulong, int>();
            var across = new int[data.Quads.Count, 4];
            for (int q = 0; q < data.Quads.Count; q++)
            {
                int[] quad = data.Quads[q];
                for (int i = 0; i < 4; i++)
                {
                    across[q, i] = -1;
                    ulong key = Key(quad[i], quad[(i + 1) % 4]);
                    edgeUse[key] = edgeUse.TryGetValue(key, out int uses) ? uses + 1 : 1;
                    if (edgeOwner.TryGetValue(key, out int other))
                    {
                        across[q, i] = other;
                        int[] otherQuad = data.Quads[other];
                        for (int j = 0; j < 4; j++)
                            if (Key(otherQuad[j], otherQuad[(j + 1) % 4]) == key) across[other, j] = q;
                    }
                    else edgeOwner.Add(key, q);
                }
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
                float y = data.TerrainHeight(q);
                int level = data.TerrainLevel(q);

                // Edge i runs p[i] -> p[i+1]; interior edges sit half a groove inside the quad.
                var origin = new Vector2[4];
                var direction = new Vector2[4];
                var inwardNormal = new Vector2[4];
                var inset = new float[4];
                var riser = new bool[4];
                for (int i = 0; i < 4; i++)
                {
                    direction[i] = (p[(i + 1) % 4] - p[i]).normalized;
                    inwardNormal[i] = new Vector2(-direction[i].y, direction[i].x) * orient;
                    bool interior = edgeUse[Key(quad[i], quad[(i + 1) % 4])] > 1;
                    // Down to a lower neighbour: a bevelled terrace edge instead of a groove.
                    riser[i] = interior && across[q, i] >= 0 && data.TerrainLevel(across[q, i]) < level;
                    inset[i] = riser[i] ? TerraceBevel : interior ? GrooveWidth * 0.5f : 0f;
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
                int tone = meadow < 0.38f ? 0 : meadow > 0.61f ? 2 : 1;
                Face(tone, Vector3.up,
                    P(corner[0], y), P(corner[1], y), P(corner[2], y), P(corner[3], y));

                for (int i = 0; i < 4; i++)
                {
                    if (inset[i] <= 0f) continue;
                    int next = (i + 1) % 4;
                    // The wall faces into the groove, away from this quad's interior.
                    Vector3 intoGroove = new Vector3(-inwardNormal[i].x, 0f, -inwardNormal[i].y);
                    if (riser[i])
                    {
                        // Terrace edge: a 45-degree chamfer out to the shared edge, then a riser down to the foot of
                        // the lower quad's groove, which closes against it.
                        float lowerY = data.TerrainHeight(across[q, i]);
                        Face(tone, intoGroove + Vector3.up, P(corner[i], y), P(corner[next], y),
                            P(p[next], y - TerraceBevel), P(p[i], y - TerraceBevel));
                        Face(3, intoGroove, P(p[i], y - TerraceBevel), P(p[next], y - TerraceBevel),
                            P(p[next], lowerY - GrooveDepth), P(p[i], lowerY - GrooveDepth));
                        continue;
                    }
                    Face(3, intoGroove, P(corner[i], y), P(corner[next], y),
                        P(corner[next], y - GrooveDepth), P(corner[i], y - GrooveDepth));
                    // Groove floor from the inset line out to the shared edge; the neighbour fills the rest.
                    Face(3, Vector3.up, P(corner[i], y - GrooveDepth), P(corner[next], y - GrooveDepth),
                        P(p[next], y - GrooveDepth), P(p[i], y - GrooveDepth));
                }

                // Where a terrace chamfer meets a groove at a corner, close the small gap between them.
                for (int i = 0; i < 4; i++)
                {
                    int previous = (i + 3) % 4;
                    if (riser[i] == riser[previous] || inset[i] <= 0f || inset[previous] <= 0f) continue;
                    int grooveEdge = riser[i] ? previous : i;
                    Vector3 outward = new Vector3(-inwardNormal[grooveEdge].x, 0f, -inwardNormal[grooveEdge].y);
                    Vector2 foot = Vector2.Lerp(corner[i], p[i], GrooveDepth / TerraceBevel);
                    Tri(3, outward, P(corner[i], y), P(corner[i], y - GrooveDepth), P(foot, y - GrooveDepth));
                }

                if (data.IsRock(q)) AddBoulders(q, centre, p, y);
            }

            // Rock outcrop (art bible 3.4): two or three chunky rounded clay boulders on the quad, smooth-shaded.
            void AddBoulders(int q, Vector2 centre, Vector2[] p, float y)
            {
                float edge = 0f;
                for (int i = 0; i < 4; i++) edge += (p[(i + 1) % 4] - p[i]).magnitude;
                edge *= 0.25f;
                int count = 2 + (q % 2);
                for (int b = 0; b < count; b++)
                {
                    float scale = edge * BoulderSize * (b == 0 ? 1f : 0.62f - 0.08f * b);
                    float angle = (q * 2.399f + b * 2.1f) % (Mathf.PI * 2f);
                    Vector2 offset = b == 0 ? Vector2.zero
                        : new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * edge * 0.27f;
                    Boulder(new Vector3(centre.x + offset.x, y, centre.y + offset.y), scale, q * 7 + b);
                }
            }

            // A low-poly squashed sphere with shared vertices, so RecalculateNormals shades it round.
            void Boulder(Vector3 foot, float radius, int variant)
            {
                const int rings = 4, segments = 7;
                const float squash = 0.72f;
                int start = vertices.Count;
                // Sunk by a fifth of its height into the board, so it reads as set into the clay.
                Vector3 middle = foot + Vector3.up * (radius * squash * 0.8f);
                vertices.Add(middle + Vector3.up * (radius * squash));
                for (int r = 1; r < rings; r++)
                {
                    float polar = Mathf.PI * r / rings;
                    for (int s = 0; s < segments; s++)
                    {
                        float azimuth = Mathf.PI * 2f * s / segments + variant * 0.7f;
                        // A little lumpiness keeps each boulder hand-made; deterministic per rock.
                        float lump = 1f + 0.09f * Mathf.Sin(variant * 1.7f + s * 2.3f + r * 1.1f);
                        vertices.Add(middle + new Vector3(Mathf.Sin(polar) * Mathf.Cos(azimuth) * radius * lump,
                            Mathf.Cos(polar) * radius * squash, Mathf.Sin(polar) * Mathf.Sin(azimuth) * radius * lump));
                    }
                }
                vertices.Add(middle - Vector3.up * (radius * squash));
                for (int i = start; i < vertices.Count; i++) uv.Add(new Vector2(vertices[i].x, vertices[i].z));
                int bottom = vertices.Count - 1;
                List<int> list = triangles[4];
                int Ring(int r, int s) => start + 1 + (r - 1) * segments + (s % segments);
                // Clockwise seen from outside, Unity's front-face winding: top cap, bands, bottom cap. Azimuth runs
                // from +X toward +Z, which is clockwise seen from above.
                for (int s = 0; s < segments; s++)
                {
                    list.Add(start); list.Add(Ring(1, s + 1)); list.Add(Ring(1, s));
                    for (int r = 1; r < rings - 1; r++)
                    {
                        list.Add(Ring(r, s)); list.Add(Ring(r, s + 1)); list.Add(Ring(r + 1, s));
                        list.Add(Ring(r, s + 1)); list.Add(Ring(r + 1, s + 1)); list.Add(Ring(r + 1, s));
                    }
                    list.Add(bottom); list.Add(Ring(rings - 1, s)); list.Add(Ring(rings - 1, s + 1));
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
            mesh.subMeshCount = 5;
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
            for (int q = 0; q < _data.Quads.Count; q++)
            {
                int[] quad = _data.Quads[q];
                float y = _data.TerrainHeight(q) + 0.05f;
                for (int i = 0; i < 4; i++)
                {
                    Vector2 a = _data.Vertices[quad[i]], b = _data.Vertices[quad[(i + 1) % 4]];
                    Gizmos.DrawLine(new Vector3(a.x, y, a.y), new Vector3(b.x, y, b.y));
                }
            }
        }

        private void ClearGenerated()
        {
            if (_groundMesh != null) DestroyGenerated(_groundMesh);
            if (_fallbackGroundMaterial != null) DestroyGenerated(_fallbackGroundMaterial);
            if (_fallbackLineMaterial != null) DestroyGenerated(_fallbackLineMaterial);
            if (_grooveMaterial != null) DestroyGenerated(_grooveMaterial);
            if (_rockMaterial != null) DestroyGenerated(_rockMaterial);
            if (_groundVariants != null)
                foreach (Material variant in _groundVariants)
                    if (variant != null) DestroyGenerated(variant);
            _groundMesh = null;
            _fallbackGroundMaterial = null;
            _fallbackLineMaterial = null;
            _grooveMaterial = null;
            _rockMaterial = null;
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
