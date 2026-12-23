using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using CastleArchitect.View;

namespace CastleArchitect.Grid
{
    /// <summary>
    /// Generates the grid on enable, renders the tabletop board with inset grid grooves and a bevelled
    /// plinth edge (art bible 3.4), and draws corner and quad gizmos. With terrain on (story 028) raised quads
    /// become stacked clay terraces with a bevelled top edge, and rock outcrops become rounded clay boulders. Dug points
    /// (story 029) sink to a flat glazed sheet of water between straight banks.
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
        // How glossy the water's glaze is (art bible 3.4: a still, glazed plane); the built world's clay is 0.08.
        private const float WaterSmoothness = 0.6f;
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
        // Story 029: the geometry of each quad's cell, so a cell with water can be taken out of the ground mesh and built again
        // with banks. A dig then touches those cells only, never the whole board.
        private readonly List<GroundCell> _cells = new List<GroundCell>();
        private List<int>[] _pointCells;
        private int[] _groundIndices;
        private readonly HashSet<int> _drawnWater = new HashSet<int>();
        private readonly Dictionary<int, GameObject> _wetCells = new Dictionary<int, GameObject>();
        private GameObject _moat;
        private Material _waterMaterial;
        private Material[][] _moatMaterials; // by the tone of the cell

        // One quad's cell in plan: its corners, where its top face ends on each edge, and its faces in the ground mesh.
        private sealed class GroundCell
        {
            public int[] Quad;
            public Vector2[] Points;
            public Vector2[] Corner;
            public Vector2[] InwardNormal;
            public float[] Inset;
            public bool[] Riser;
            public float[] LowerY;
            public float Y;
            public int Tone;
            // Its triangles in the ground mesh: one run in its tone's submesh and one in the grooves'.
            public int ToneStart, ToneCount, GrooveStart, GrooveCount;
        }

        // Flat-shaded faces with their own vertices, by submesh.
        private sealed class Faces
        {
            public readonly List<Vector3> Vertices = new List<Vector3>();
            public readonly List<Vector2> Uv = new List<Vector2>();
            public readonly List<int>[] Triangles;

            public Faces(int submeshes)
            {
                Triangles = new List<int>[submeshes];
                for (int i = 0; i < submeshes; i++) Triangles[i] = new List<int>();
            }

            // Winding is chosen so the geometric normal agrees with the hint.
            public void Face(int submesh, Vector3 hint, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                int start = Vertices.Count;
                Vertices.Add(a); Vertices.Add(b); Vertices.Add(c); Vertices.Add(d);
                Uv.Add(new Vector2(a.x, a.z)); Uv.Add(new Vector2(b.x, b.z)); Uv.Add(new Vector2(c.x, c.z)); Uv.Add(new Vector2(d.x, d.z));
                bool flip = Vector3.Dot(Vector3.Cross(b - a, c - a), hint) < 0f;
                List<int> list = Triangles[submesh];
                list.Add(start); list.Add(start + (flip ? 2 : 1)); list.Add(start + (flip ? 1 : 2));
                list.Add(start); list.Add(start + (flip ? 3 : 2)); list.Add(start + (flip ? 2 : 3));
            }

            public void Tri(int submesh, Vector3 hint, Vector3 a, Vector3 b, Vector3 c)
            {
                int start = Vertices.Count;
                Vertices.Add(a); Vertices.Add(b); Vertices.Add(c);
                Uv.Add(new Vector2(a.x, a.z)); Uv.Add(new Vector2(b.x, b.z)); Uv.Add(new Vector2(c.x, c.z));
                bool flip = Vector3.Dot(Vector3.Cross(b - a, c - a), hint) < 0f;
                List<int> list = Triangles[submesh];
                list.Add(start); list.Add(start + (flip ? 2 : 1)); list.Add(start + (flip ? 1 : 2));
            }

            public void Clear()
            {
                Vertices.Clear();
                Uv.Clear();
                foreach (List<int> list in Triangles) list.Clear();
            }

            public void Upload(Mesh mesh)
            {
                mesh.Clear();
                mesh.SetVertices(Vertices);
                mesh.SetUVs(0, Uv);
                mesh.subMeshCount = Triangles.Length;
                for (int i = 0; i < Triangles.Length; i++) mesh.SetTriangles(Triangles[i], i);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
            }
        }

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

        /// <summary>The board seed the grid is generated from (the scene's, until <see cref="ApplyRunSeed"/>).</summary>
        public int Seed => _settings.Seed;

        /// <summary>
        /// Story 070: generate the board from the run's seed instead of the scene's. Call it before anything reads
        /// <see cref="Data"/> (the run's composition root does, in Awake); a grid already built is rebuilt.
        /// </summary>
        public void ApplyRunSeed(int seed)
        {
            if (_settings.Seed == seed) return;
            _settings.Seed = seed;
            if (_data != null) Rebuild();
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
        /// Story 029: sink the ground at every point of <paramref name="water"/> to a flat sheet of water
        /// <paramref name="depth"/> below it, and bring back the ground everywhere else. Water fills the quarter of each cell that
        /// belongs to the point, so its banks run along the same lines as the walls and meet their bases. The depth must be less
        /// than the plinth's height. Costs the cells that hold water, not the board, so it can follow a stroke.
        /// </summary>
        public void SetWater(IReadOnlyCollection<int> water, float depth, Color colour)
        {
            if (_moat == null)
            {
                if (water.Count == 0) return;
                _waterMaterial = new Material(_groundVariants[0]) { name = "Moat water", hideFlags = HideFlags.DontSave };
                if (_waterMaterial.HasProperty("_Smoothness")) _waterMaterial.SetFloat("_Smoothness", WaterSmoothness);
                _moat = new GameObject("Moat") { hideFlags = HideFlags.DontSave };
                _moat.transform.SetParent(transform, false);
                _moatMaterials = System.Array.ConvertAll(_groundVariants, tone => new[] { tone, _grooveMaterial, _waterMaterial });
            }
            SetMaterialColor(_waterMaterial, colour);

            // Only the cells round a point that was dug or filled in change.
            var changed = new HashSet<int>(water);
            changed.SymmetricExceptWith(_drawnWater);
            _drawnWater.SymmetricExceptWith(changed);
            var cells = new HashSet<int>();
            foreach (int point in changed) cells.UnionWith(_pointCells[point]);
            var faces = new Faces(3);
            foreach (int q in cells)
            {
                GroundCell cell = _cells[q];
                bool holdsWater = System.Array.Exists(cell.Quad, _drawnWater.Contains);
                if (_wetCells.TryGetValue(q, out GameObject shown) != holdsWater) ShowInGround(cell, !holdsWater);
                if (!holdsWater)
                {
                    RemoveWetCell(shown);
                    _wetCells.Remove(q);
                    continue;
                }
                if (shown == null)
                {
                    shown = new GameObject("Moat cell", typeof(MeshFilter), typeof(MeshRenderer)) { hideFlags = HideFlags.DontSave };
                    shown.transform.SetParent(_moat.transform, false);
                    shown.GetComponent<MeshFilter>().sharedMesh = new Mesh { hideFlags = HideFlags.DontSave };
                    shown.GetComponent<MeshRenderer>().sharedMaterials = _moatMaterials[cell.Tone];
                    _wetCells.Add(q, shown);
                }
                faces.Clear();
                AddWetCell(cell, _drawnWater, depth, faces);
                faces.Upload(shown.GetComponent<MeshFilter>().sharedMesh);
            }
        }

        // A cell with water leaves the ground mesh: its triangles shrink to a point. Without water they are put back.
        private void ShowInGround(GroundCell cell, bool visible)
        {
            const MeshUpdateFlags Quiet = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices;
            void Set(int start, int count) =>
                _groundMesh.SetIndexBufferData(visible ? _groundIndices : new int[count], visible ? start : 0, start, count, Quiet);
            Set(cell.ToneStart, cell.ToneCount);
            Set(cell.GrooveStart, cell.GrooveCount);
        }

        private static void RemoveWetCell(GameObject cell)
        {
            DestroyGenerated(cell.GetComponent<MeshFilter>().sharedMesh);
            DestroyGenerated(cell);
        }

        // One cell with water in at least one quarter: the dry quarters keep the top, grooves and terrace edges the whole cell has,
        // the wet ones are water, and a bank closes each line between the two. All cells round a water point lie at one level
        // (MoatRule), so an edge that reaches a wet corner is always a groove, never a terrace edge or the board's rim.
        private static void AddWetCell(GroundCell cell, HashSet<int> wet, float depth, Faces faces)
        {
            Vector3 P(Vector2 point, float y) => new Vector3(point.x, y, point.y);
            Vector2[] p = cell.Points;
            Vector2 centre = (p[0] + p[1] + p[2] + p[3]) * 0.25f;
            float top = cell.Y, groove = cell.Y - GrooveDepth, water = cell.Y - depth;
            // Where the line from each edge's middle to the centre starts, and where it crosses the top face's own edge.
            var middle = new Vector2[4];
            var inner = new Vector2[4];
            for (int i = 0; i < 4; i++)
            {
                middle[i] = (p[i] + p[(i + 1) % 4]) * 0.5f;
                inner[i] = Vector2.Lerp(middle[i], centre, cell.Inset[i] / Vector2.Dot(centre - p[i], cell.InwardNormal[i]));
            }
            for (int i = 0; i < 4; i++)
            {
                int next = (i + 1) % 4, previous = (i + 3) % 4;
                if (wet.Contains(cell.Quad[i]))
                {
                    faces.Face(2, Vector3.up, P(p[i], water), P(middle[i], water), P(centre, water), P(middle[previous], water));
                    continue;
                }
                faces.Face(0, Vector3.up, P(cell.Corner[i], top), P(inner[i], top), P(centre, top), P(inner[previous], top));
                AddEdge(cell, i, cell.Corner[i], inner[i], p[i], middle[i], faces, 0, 1);
                AddEdge(cell, previous, inner[previous], cell.Corner[i], middle[previous], p[i], faces, 0, 1);
                AddCornerGap(cell, i, faces, 1);
                if (wet.Contains(cell.Quad[next])) Bank(i, p[next] - p[i]);
                if (wet.Contains(cell.Quad[previous])) Bank(previous, p[previous] - p[i]);
            }

            // The side of the dry quarter along the line that starts at edge `side`, down to the water. It closes the end of the groove
            // up to the top, from both sides, so a wall on the bank stands on an unbroken edge.
            void Bank(int side, Vector2 towardWater)
            {
                Vector3 facing = P(towardWater, 0f);
                faces.Face(1, facing, P(inner[side], top), P(centre, top), P(centre, water), P(inner[side], water));
                faces.Face(1, facing, P(middle[side], top), P(inner[side], top), P(inner[side], water), P(middle[side], water));
                faces.Face(1, -facing, P(middle[side], top), P(inner[side], top), P(inner[side], groove), P(middle[side], groove));
            }
        }

        // What lies between a top face's edge (from a to b) and the same stretch of the quad's own edge (from outerA to outerB): a
        // groove, or a terrace edge down to a lower neighbour. Nothing on the board's rim. The last two arguments are
        // the submeshes of the top tone and of the grooves in `faces`.
        private static void AddEdge(GroundCell cell, int side, Vector2 a, Vector2 b, Vector2 outerA, Vector2 outerB, Faces faces,
            int topSubmesh, int grooveSubmesh)
        {
            if (cell.Inset[side] <= 0f) return;
            Vector3 P(Vector2 point, float height) => new Vector3(point.x, height, point.y);
            float y = cell.Y;
            // The wall faces into the groove, away from this quad's interior.
            Vector3 intoGroove = new Vector3(-cell.InwardNormal[side].x, 0f, -cell.InwardNormal[side].y);
            if (cell.Riser[side])
            {
                // Terrace edge: a 45-degree chamfer out to the shared edge, then a riser down to the foot of
                // the lower quad's groove, which closes against it.
                faces.Face(topSubmesh, intoGroove + Vector3.up, P(a, y), P(b, y), P(outerB, y - TerraceBevel), P(outerA, y - TerraceBevel));
                faces.Face(grooveSubmesh, intoGroove, P(outerA, y - TerraceBevel), P(outerB, y - TerraceBevel),
                    P(outerB, cell.LowerY[side] - GrooveDepth), P(outerA, cell.LowerY[side] - GrooveDepth));
                return;
            }
            faces.Face(grooveSubmesh, intoGroove, P(a, y), P(b, y), P(b, y - GrooveDepth), P(a, y - GrooveDepth));
            // Groove floor from the inset line out to the shared edge; the neighbour fills the rest.
            faces.Face(grooveSubmesh, Vector3.up, P(a, y - GrooveDepth), P(b, y - GrooveDepth), P(outerB, y - GrooveDepth), P(outerA, y - GrooveDepth));
        }

        // Where a terrace chamfer meets a groove at a corner, close the small gaps between them: one seen from the groove, and
        // one under the end of the groove's floor, seen from below the terrace.
        private static void AddCornerGap(GroundCell cell, int i, Faces faces, int submesh)
        {
            int previous = (i + 3) % 4;
            if (cell.Riser[i] == cell.Riser[previous] || cell.Inset[i] <= 0f || cell.Inset[previous] <= 0f) return;
            int grooveEdge = cell.Riser[i] ? previous : i;
            Vector3 outward = new Vector3(-cell.InwardNormal[grooveEdge].x, 0f, -cell.InwardNormal[grooveEdge].y);
            Vector2 corner = cell.Corner[i], foot = Vector2.Lerp(corner, cell.Points[i], GrooveDepth / TerraceBevel);
            faces.Tri(submesh, outward, new Vector3(corner.x, cell.Y, corner.y), new Vector3(corner.x, cell.Y - GrooveDepth, corner.y),
                new Vector3(foot.x, cell.Y - GrooveDepth, foot.y));
            Vector2 point = cell.Points[i];
            faces.Tri(submesh, -outward, new Vector3(foot.x, cell.Y - GrooveDepth, foot.y), new Vector3(point.x, cell.Y - GrooveDepth, point.y),
                new Vector3(point.x, cell.Y - TerraceBevel, point.y));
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
        private Mesh MakeGroundMesh(GridData data)
        {
            var faces = new Faces(5);
            List<Vector3> vertices = faces.Vertices;
            List<Vector2> uv = faces.Uv;
            List<int>[] triangles = faces.Triangles;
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
                var cell = new GroundCell
                {
                    Quad = quad, Points = p, Corner = corner, InwardNormal = inwardNormal, Inset = inset, Riser = riser,
                    LowerY = new float[4], Y = y, Tone = tone,
                    ToneStart = triangles[tone].Count, GrooveStart = triangles[3].Count
                };
                for (int i = 0; i < 4; i++)
                    if (riser[i]) cell.LowerY[i] = data.TerrainHeight(across[q, i]);
                faces.Face(tone, Vector3.up,
                    P(corner[0], y), P(corner[1], y), P(corner[2], y), P(corner[3], y));
                for (int i = 0; i < 4; i++)
                    AddEdge(cell, i, corner[i], corner[(i + 1) % 4], p[i], p[(i + 1) % 4], faces, tone, 3);
                for (int i = 0; i < 4; i++) AddCornerGap(cell, i, faces, 3);
                cell.ToneCount = triangles[tone].Count - cell.ToneStart;
                cell.GrooveCount = triangles[3].Count - cell.GrooveStart;
                _cells.Add(cell);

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
                faces.Face(3, outward3 + Vector3.up, P(a, 0f), P(b, 0f), P(rb, -PlinthBevel), P(ra, -PlinthBevel));
                faces.Face(3, outward3, P(ra, -PlinthBevel), P(rb, -PlinthBevel),
                    P(rb, -PlinthHeight), P(ra, -PlinthHeight));
            }

            var mesh = new Mesh { name = "Tabletop Ground", indexFormat = IndexFormat.UInt32, hideFlags = HideFlags.DontSave };
            faces.Upload(mesh);
            // The index buffer holds the submeshes one after the other.
            var indices = new List<int>();
            var submeshStart = new int[triangles.Length];
            for (int i = 0; i < triangles.Length; i++)
            {
                submeshStart[i] = indices.Count;
                indices.AddRange(triangles[i]);
            }
            _groundIndices = indices.ToArray();
            _pointCells = new List<int>[data.Vertices.Count];
            for (int point = 0; point < _pointCells.Length; point++) _pointCells[point] = new List<int>();
            for (int q = 0; q < _cells.Count; q++)
            {
                _cells[q].ToneStart += submeshStart[_cells[q].Tone];
                _cells[q].GrooveStart += submeshStart[3];
                foreach (int point in _cells[q].Quad) _pointCells[point].Add(q);
            }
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
            foreach (GameObject cell in _wetCells.Values)
                if (cell != null) RemoveWetCell(cell);
            if (_moat != null) DestroyGenerated(_moat);
            if (_waterMaterial != null) DestroyGenerated(_waterMaterial);
            _moat = null;
            _waterMaterial = null;
            _cells.Clear();
            _wetCells.Clear();
            _drawnWater.Clear();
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
