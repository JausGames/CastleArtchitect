using System;
using System.Collections.Generic;
using CastleArchitect.Building;
using CastleArchitect.DualGrid;
using CastleArchitect.Grid;
using CastleArchitect.View;
using UnityEngine;
using UnityEngine.Rendering;

namespace CastleArchitect.Siege
{
    /// <summary>
    /// Draws the automatic decor of <see cref="DecorRule"/> (story 030, art bible 1.3, 2.1, 4.4, 6): tower pennants, gatehouse
    /// banners, torches and toy trees. No GameObjects, no colliders, no real lights, so decor never takes a click. Trees and torches
    /// are GPU-instanced; pennants and banners are few, so they are merged into one mesh. Everything but the flames shares one
    /// material with a palette texture, which keeps the decor to four draws a pass. The decor is recomputed whenever the castle changes in Build; when a wave
    /// starts it freezes: nothing new appears until Build returns, and only what the siege destroys goes (a pennant with its
    /// tower's top block, a banner with its gatehouse, a torch with its block or its gate). Torches are lit and flags sway only
    /// in Test. Instances above the cutaway cut (story 025) are not drawn.
    /// </summary>
    public sealed class DecorView : MonoBehaviour
    {
        private const int MaxInstances = 1023;
        // Own calls: proportions that are not in the data table. Widths and heights are fractions of the grid point's shortest
        // edge or of one block height; nothing is thinner than the art bible's smallest feature.
        private const float FlagLength = 0.55f, FlagHeight = 0.42f;
        private const float BannerFace = 0.5f, BannerBase = 1f, BannerPostHeight = 1f, BannerClothHeight = 0.75f;
        private const float BannerSpan = 0.55f, BannerPostReach = 0.36f, BannerRodOverhang = 0.82f;
        private const float TorchPostHeight = 0.28f, TorchWallLift = 0.45f, TorchFaceGap = 0.03f;
        private const float TorchHead = 0.07f, FlameWidth = 0.085f, FlameHeight = 0.13f; // world units
        private const float TrunkTop = 0.4f, TrunkWidth = 0.25f, CrownFoot = 0.34f; // fractions of the tree
        private const float PennantSway = 14f, BannerSway = 6f, SwayHertz = 0.45f;
        private const float FlickerHertz = 2.1f;
        private const string CrownHex = "7E8A62"; // muted painted-wood green, inside the built-world chroma cap

        // Texels of the palette texture: the house-variant roofs (flags) first.
        private const int TimberTexel = 4, RecessTexel = 5, CrownTexel = 6;
        private static readonly string[] Texels =
        {
            CastleVisualStyle.Palette.Roofs[0], CastleVisualStyle.Palette.Roofs[1], CastleVisualStyle.Palette.Roofs[2],
            CastleVisualStyle.Palette.Roofs[3], CastleVisualStyle.Palette.Timber, CastleVisualStyle.Palette.Recess, CrownHex
        };

        // Instances of one mesh: trees, torches or flames.
        private sealed class Batch
        {
            public Mesh Mesh;
            public Material Material;
            public bool Flicker;
            public ShadowCastingMode Shadows = ShadowCastingMode.On;
            public readonly List<Item> Items = new List<Item>();
            public Matrix4x4[] Worlds = new Matrix4x4[16];
            public int Count;
        }

        private struct Item
        {
            public Vector3 Foot;
            public Quaternion Rotation;
            public Vector3 Scale;
            public int Level;
            public float Phase;
        }

        // One part of a pennant or banner, merged into the flags mesh. Still parts have no sway.
        private struct Part
        {
            public Mesh Mesh;
            public Matrix4x4 Local;
            public int Level;
            public Vector3 Pivot, Axis;
            public float SwayDegrees, Phase;
        }

        private VertexCastleState _castle;
        private GridData _data;
        private Transform _parent;
        private SiegeLookSettings.DecorLook _look;
        private float _blockHeight;
        private System.Func<VertexAddress, float> _capRise; // null: towers have no caps
        private CutawayState _cutaway;
        private PhaseMachine _phases;
        private DecorSet _decor;
        private bool _recompute = true, _rebuild = true;
        private Batch _trees, _torches, _flames;
        private readonly List<Batch> _batches = new List<Batch>();
        private readonly List<Part> _parts = new List<Part>();
        private readonly List<CombineInstance> _combine = new List<CombineInstance>();
        private readonly List<UnityEngine.Object> _owned = new List<UnityEngine.Object>();
        private readonly Mesh[] _pennantMeshes = new Mesh[4], _clothMeshes = new Mesh[4];
        private Mesh _woodMesh, _flagsMesh;
        private Material _painted;
        private CombineInstance[] _combineBuffer = Array.Empty<CombineInstance>();

        /// <summary>The decor now standing (the frozen set during a wave). Null until the first computation.</summary>
        public DecorSet Decor => _decor;

        /// <summary>Pennants standing now (after the siege took some).</summary>
        public int PennantCount { get; private set; }
        /// <summary>Gatehouse banners standing now.</summary>
        public int BannerCount { get; private set; }
        /// <summary>Torches standing now, lit or not.</summary>
        public int TorchCount { get; private set; }
        /// <summary>Torches burning now: in Test only.</summary>
        public int LitTorchCount { get; private set; }
        /// <summary>Trees standing now.</summary>
        public int TreeCount { get; private set; }

        /// <summary>Draws issued per pass now (at most 1023 instances each). The frame repeats them for shadows and normals.</summary>
        public int DrawCalls
        {
            get
            {
                int calls = _combineBuffer.Length > 0 ? 1 : 0;
                foreach (Batch batch in _batches) calls += (batch.Count + MaxInstances - 1) / MaxInstances;
                return calls;
            }
        }

        /// <summary>
        /// Follow the director's castle, phases and cutaway. The two materials (matte and emissive) are assets with GPU instancing
        /// ticked: a build strips the instancing shader variants when only runtime materials ask for them.
        /// </summary>
        public void Begin(SiegeDirector director, GridRenderer grid, Material matte, Material glow) =>
            Bind(director.Placement.VertexState, grid.Data, grid.transform, director.Look.Decor, director.Placement.BlockHeight,
                director.Placement.Cutaway, director.Phases, matte, glow, director.Placement.TowerCapRise);

        /// <summary>
        /// Follow a castle without a director (the story 030 validation does). <paramref name="capRise"/>: how high the cap on a tower
        /// stands over its top block, so a pennant stands on the cap (story 045); without it towers have no caps.
        /// </summary>
        public void Bind(VertexCastleState castle, GridData data, Transform parent, SiegeLookSettings.DecorLook look,
            float blockHeight, CutawayState cutaway, PhaseMachine phases, Material matte, Material glow,
            System.Func<VertexAddress, float> capRise = null)
        {
            _capRise = capRise;
            _castle = castle;
            _data = data;
            _parent = parent;
            _look = look;
            _blockHeight = blockHeight;
            _cutaway = cutaway;
            _phases = phases;
            var palette = Own(new Texture2D(Texels.Length, 1, TextureFormat.RGBA32, false)
                { name = "Decor palette", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp });
            for (int i = 0; i < Texels.Length; i++) palette.SetPixel(i, 0, CastleVisualStyle.Palette.Color(Texels[i]));
            palette.Apply();
            _painted = Own(new Material(matte) { name = "Decor painted", color = Color.white, mainTexture = palette });

            _woodMesh = Painted(CastleVisualStyle.BoxMesh, TimberTexel);
            for (int i = 0; i < 4; i++)
            {
                _pennantMeshes[i] = Painted(Own(PennantMesh()), i);
                _clothMeshes[i] = Painted(CastleVisualStyle.BoxMesh, i);
            }
            Mesh round = Own(RoundMesh());
            // A tree one unit wide and tall: a short trunk and one rounded crown, its foot at the origin.
            Mesh tree = Merge(
                (Painted(CastleVisualStyle.BoxMesh, TimberTexel), Matrix4x4.TRS(new Vector3(0f, TrunkTop * 0.5f, 0f), Quaternion.identity,
                    new Vector3(TrunkWidth, TrunkTop, TrunkWidth))),
                (Painted(round, CrownTexel), Matrix4x4.TRS(new Vector3(0f, CrownFoot, 0f), Quaternion.identity,
                    new Vector3(1f, 1f - CrownFoot, 1f))));
            // A torch in world units for this block height: a post with a charred head.
            float post = TorchPostHeight * blockHeight, thin = CastleVisualStyle.MinFeature;
            Mesh torch = Merge(
                (_woodMesh, Matrix4x4.TRS(new Vector3(0f, post * 0.5f, 0f), Quaternion.identity, new Vector3(thin, post, thin))),
                (Painted(CastleVisualStyle.BoxMesh, RecessTexel), Matrix4x4.TRS(new Vector3(0f, post + TorchHead * 0.5f, 0f),
                    Quaternion.identity, Vector3.one * TorchHead)));
            _flagsMesh = Own(new Mesh { name = "Decor flags", indexFormat = IndexFormat.UInt32 });
            _flagsMesh.MarkDynamic();
            _trees = NewBatch(tree, _painted);
            _torches = NewBatch(torch, _painted);
            _flames = NewBatch(round, glow);
            _flames.Flicker = true;
            _flames.Shadows = ShadowCastingMode.Off; // a light source throws no shadow
            castle.StateChanged += OnCastleChanged;
            cutaway.Changed += OnCutawayChanged;
            phases.PhaseChanged += OnPhaseChanged;
        }

        /// <summary>Stop following and release the materials.</summary>
        public void Unbind()
        {
            if (_castle == null) return;
            _castle.StateChanged -= OnCastleChanged;
            _cutaway.Changed -= OnCutawayChanged;
            _phases.PhaseChanged -= OnPhaseChanged;
            foreach (UnityEngine.Object owned in _owned)
                if (Application.isPlaying) Destroy(owned);
                else DestroyImmediate(owned); // the edit-mode validation
            _owned.Clear();
            _batches.Clear();
            _castle = null;
        }

        private void OnDestroy() => Unbind();

        /// <summary>Bring the decor up to date now instead of at the next frame.</summary>
        public void RefreshNow()
        {
            if (_castle == null) return;
            if (_recompute && _phases.Current == GamePhase.Build) Recompute();
            if (_rebuild) Rebuild();
        }

        private Batch NewBatch(Mesh mesh, Material material)
        {
            var batch = new Batch { Mesh = mesh, Material = material };
            _batches.Add(batch);
            return batch;
        }

        private T Own<T>(T made) where T : UnityEngine.Object
        {
            _owned.Add(made);
            return made;
        }

        // A copy of the mesh whose every vertex reads one texel of the palette.
        private Mesh Painted(Mesh source, int texel)
        {
            Mesh mesh = Own(Instantiate(source));
            var uv = new Vector2[mesh.vertexCount];
            for (int i = 0; i < uv.Length; i++) uv[i] = new Vector2((texel + 0.5f) / Texels.Length, 0.5f);
            mesh.uv = uv;
            return mesh;
        }

        private Mesh Merge(params (Mesh Mesh, Matrix4x4 Local)[] parts)
        {
            var combine = new CombineInstance[parts.Length];
            for (int i = 0; i < parts.Length; i++) combine[i] = new CombineInstance { mesh = parts[i].Mesh, transform = parts[i].Local };
            Mesh mesh = Own(new Mesh());
            mesh.CombineMeshes(combine);
            return mesh;
        }

        // One rounded mass, one unit wide and tall, standing on the origin: a tree crown or a flame (art bible 1.3).
        private static Mesh RoundMesh()
        {
            const int Sides = 10;
            float[] heights = { 0f, 0.1f, 0.32f, 0.6f, 0.82f, 0.95f }, radii = { 0.28f, 0.41f, 0.5f, 0.45f, 0.31f, 0.14f };
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            for (int ring = 0; ring < heights.Length; ring++)
                for (int side = 0; side < Sides; side++)
                {
                    float angle = side * Mathf.PI * 2f / Sides;
                    vertices.Add(new Vector3(Mathf.Cos(angle) * radii[ring], heights[ring], Mathf.Sin(angle) * radii[ring]));
                }
            int bottom = vertices.Count, top = bottom + 1, last = (heights.Length - 1) * Sides;
            vertices.Add(Vector3.zero);
            vertices.Add(Vector3.up);
            for (int side = 0; side < Sides; side++)
            {
                int next = (side + 1) % Sides;
                for (int ring = 0; ring < heights.Length - 1; ring++)
                {
                    int a = ring * Sides + side, b = ring * Sides + next;
                    triangles.AddRange(new[] { a, a + Sides, b, b, a + Sides, b + Sides });
                }
                triangles.AddRange(new[] { bottom, side, next, top, last + next, last + side });
            }
            var mesh = new Mesh { name = "Decor round" };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            return mesh;
        }

        // A tapering flag: one unit long from its pole (x 0) to its tip, one tall and one thick at the pole. Flat-shaded.
        private static Mesh PennantMesh()
        {
            Vector3 a = new Vector3(0f, -0.5f, -0.5f), b = new Vector3(0f, 0.5f, -0.5f), tip = new Vector3(1f, 0f, -0.5f);
            Vector3 c = new Vector3(0f, -0.5f, 0.5f), d = new Vector3(0f, 0.5f, 0.5f), end = new Vector3(1f, 0f, 0.5f);
            var vertices = new[] { a, b, tip, c, end, d, b, d, end, b, end, tip, a, tip, end, a, end, c, a, c, d, a, d, b };
            var triangles = new int[vertices.Length];
            for (int i = 0; i < triangles.Length; i++) triangles[i] = i;
            var mesh = new Mesh { name = "Decor pennant", vertices = vertices, triangles = triangles };
            mesh.RecalculateNormals();
            return mesh;
        }

        // Build: any change recomputes. Test and Review: the frozen set only loses what fell, so it is refiltered.
        private void OnCastleChanged()
        {
            if (_phases.Current == GamePhase.Build) _recompute = true;
            _rebuild = true;
        }

        private void OnCutawayChanged() => _rebuild = true;

        private void OnPhaseChanged(GamePhase previous, GamePhase next)
        {
            if (next == GamePhase.Build) _recompute = true;
            else if (next == GamePhase.Test && _recompute) Recompute(); // freeze what Build last showed
            _rebuild = true;
        }

        private void Update()
        {
            if (_castle == null) return;
            RefreshNow();
            bool animate = _phases.Current == GamePhase.Test;
            if (animate) MergeFlags(true);
            if (_combineBuffer.Length > 0)
                Graphics.RenderMesh(new RenderParams(_painted) { shadowCastingMode = ShadowCastingMode.On, receiveShadows = true },
                    _flagsMesh, 0, _parent.localToWorldMatrix);
            foreach (Batch batch in _batches)
            {
                if (animate && batch.Flicker) Fill(batch, true);
                if (batch.Count == 0) continue;
                var parameters = new RenderParams(batch.Material) { shadowCastingMode = batch.Shadows, receiveShadows = true };
                for (int start = 0; start < batch.Count; start += MaxInstances)
                    Graphics.RenderMeshInstanced(parameters, batch.Mesh, 0, batch.Worlds, Mathf.Min(MaxInstances, batch.Count - start), start);
            }
        }

        private void Recompute()
        {
            _decor = DecorRule.Compute(_castle, _data, _look);
            _recompute = false;
            _rebuild = true;
        }

        // Turns the decor set into instances, keeping what still stands (AC-8) and lighting torches only in Test (AC-7).
        private void Rebuild()
        {
            _rebuild = false;
            foreach (Batch batch in _batches) batch.Items.Clear();
            _parts.Clear();
            PennantCount = BannerCount = TorchCount = LitTorchCount = TreeCount = 0;
            if (_decor != null)
            {
                bool test = _phases.Current == GamePhase.Test;
                foreach (DecorPennant pennant in _decor.Pennants)
                    if (_castle.Contains(new VertexAddress(pennant.Vertex, pennant.Level))) { AddPennant(pennant); PennantCount++; }
                foreach (DecorBanner banner in _decor.Banners)
                    if (VertexClassifier.TryGetGatehouse(_castle, new VertexAddress(banner.Gate, 0), out _, out _, out _, out _))
                    { AddBanner(banner); BannerCount++; }
                foreach (DecorTorch torch in _decor.Torches)
                {
                    if (!_castle.Contains(new VertexAddress(torch.Vertex, torch.Level))) continue;
                    bool lit = test && (torch.Gate < 0 || VertexClassifier.IsGateway(_castle.Classify(new VertexAddress(torch.Gate, 0))));
                    AddTorch(torch, lit);
                    TorchCount++;
                    if (lit) LitTorchCount++;
                }
                foreach (DecorTree tree in _decor.Trees) { AddTree(tree); TreeCount++; }
            }
            foreach (Batch batch in _batches) Fill(batch, false);
            MergeFlags(false);
        }

        private void Fill(Batch batch, bool animate)
        {
            int hidden = _cutaway.HiddenAbove;
            Matrix4x4 root = _parent.localToWorldMatrix;
            if (batch.Worlds.Length < batch.Items.Count) Array.Resize(ref batch.Worlds, batch.Items.Count);
            batch.Count = 0;
            float time = Time.time;
            foreach (Item item in batch.Items)
            {
                if (item.Level > hidden) continue;
                Vector3 scale = item.Scale;
                if (animate)
                    scale.y *= 1f + 0.12f * Mathf.Sin(time * FlickerHertz * 6.2832f + item.Phase) +
                        0.08f * Mathf.Sin(time * FlickerHertz * 14.66f + item.Phase * 2f);
                batch.Worlds[batch.Count++] = root * Matrix4x4.TRS(item.Foot, item.Rotation, scale);
            }
        }

        // Pennants and banners become one mesh in grid space; while a wave runs the cloth is swung and merged again each frame.
        private void MergeFlags(bool animate)
        {
            int hidden = _cutaway.HiddenAbove;
            _combine.Clear();
            foreach (Part part in _parts)
            {
                if (part.Level > hidden) continue;
                Matrix4x4 local = part.Local;
                if (animate && part.SwayDegrees != 0f)
                {
                    Quaternion sway = Quaternion.AngleAxis(part.SwayDegrees * Mathf.Sin(Time.time * SwayHertz * 6.2832f + part.Phase), part.Axis);
                    local = Matrix4x4.Translate(part.Pivot) * Matrix4x4.Rotate(sway) * Matrix4x4.Translate(-part.Pivot) * local;
                }
                _combine.Add(new CombineInstance { mesh = part.Mesh, transform = local });
            }
            if (_combineBuffer.Length != _combine.Count) _combineBuffer = new CombineInstance[_combine.Count];
            _combine.CopyTo(_combineBuffer);
            if (_combineBuffer.Length == 0) return;
            _flagsMesh.CombineMeshes(_combineBuffer);
            _flagsMesh.RecalculateBounds();
        }

        private void AddPart(Mesh mesh, Vector3 centre, Vector3 scale, Quaternion rotation, int level, float swayDegrees = 0f,
            Vector3 pivot = default, Vector3 axis = default, float phase = 0f)
        {
            float min = CastleVisualStyle.MinFeature;
            scale = new Vector3(Mathf.Max(scale.x, min), Mathf.Max(scale.y, min), Mathf.Max(scale.z, min));
            _parts.Add(new Part
            {
                Mesh = mesh, Local = Matrix4x4.TRS(centre, rotation, scale), Level = level, SwayDegrees = swayDegrees, Pivot = pivot,
                Axis = axis, Phase = phase
            });
        }

        private float GroundY(int vertex) => _castle.GroundLevel(vertex) * _data.TerrainLevelHeight;

        private Vector3 At(int vertex, float y) => new Vector3(_data.Vertices[vertex].x, y, _data.Vertices[vertex].y);

        private float ShortestEdge(int vertex)
        {
            float shortest = float.PositiveInfinity;
            foreach (int next in _castle.Topology.GetVertexNeighbors(vertex))
                shortest = Mathf.Min(shortest, Vector2.Distance(_data.Vertices[vertex], _data.Vertices[next]));
            return shortest;
        }

        private float AverageEdge(int vertex)
        {
            float sum = 0f;
            int[] around = _castle.Topology.GetVertexNeighbors(vertex);
            foreach (int next in around) sum += Vector2.Distance(_data.Vertices[vertex], _data.Vertices[next]);
            return sum / around.Length;
        }

        private static int Variant(int colorIndex) => ((colorIndex % 4) + 4) % 4;

        // AC-2, AC-4: a pole on the tower's cap and a roof-coloured pennant, shorter than the keep's pole. It sways about the pole.
        private void AddPennant(DecorPennant pennant)
        {
            float edge = ShortestEdge(pennant.Vertex), pole = _look.pennant_height * _blockHeight, flag = _blockHeight * FlagHeight;
            Vector3 foot = At(pennant.Vertex, GroundY(pennant.Vertex) + (pennant.Level + 1) * _blockHeight +
                (_capRise?.Invoke(new VertexAddress(pennant.Vertex, pennant.Level)) ?? 0f));
            AddPart(_woodMesh, foot + Vector3.up * (pole * 0.5f), new Vector3(0f, pole, 0f), Quaternion.identity, pennant.Level);
            Quaternion turn = Quaternion.Euler(0f, DecorRule.Hash(pennant.Vertex, 11) * 360f, 0f);
            AddPart(_pennantMeshes[Variant(pennant.ColorIndex)], foot + Vector3.up * (pole - flag * 0.5f),
                new Vector3(edge * FlagLength, flag, 0f), turn, pennant.Level, PennantSway, foot, Vector3.up, pennant.Vertex * 0.37f);
        }

        // AC-3, AC-4: a cloth on a rod between two posts standing on the gatehouse's flat top, at its outer face. It clears the
        // arch and the portcullis because it stands above the one-level gatehouse block.
        private void AddBanner(DecorBanner banner)
        {
            Vector2 a = _data.Vertices[banner.WallA], b = _data.Vertices[banner.WallB], gate = _data.Vertices[banner.Gate];
            float width = (b - a).magnitude * 0.5f, thin = CastleVisualStyle.MinFeature;
            Vector2 face = gate * 0.5f + (a + b) * 0.25f + banner.Outward * (BannerFace * AverageEdge(banner.Gate) - thin);
            Vector2 along2 = (b - a).normalized;
            var along = new Vector3(along2.x, 0f, along2.y);
            Quaternion turn = Quaternion.FromToRotation(Vector3.right, along);
            float post = _blockHeight * BannerPostHeight, cloth = _blockHeight * BannerClothHeight;
            var middle = new Vector3(face.x, GroundY(banner.Gate) + _blockHeight * BannerBase, face.y);
            for (int side = -1; side <= 1; side += 2)
                AddPart(_woodMesh, middle + along * (side * width * BannerPostReach) + Vector3.up * (post * 0.5f),
                    new Vector3(0f, post, 0f), turn, 1);
            Vector3 rod = middle + Vector3.up * post;
            AddPart(_woodMesh, rod, new Vector3(width * BannerRodOverhang, 0f, 0f), turn, 1);
            AddPart(_clothMeshes[Variant(banner.ColorIndex)], rod - Vector3.up * (cloth * 0.5f), new Vector3(width * BannerSpan, cloth, 0f),
                turn, 1, BannerSway, rod, along, banner.Gate * 0.61f);
        }

        // AC-5, AC-7: a post with a charred head, and a flame on it while it burns. Gate torches stand out from the outer face of
        // the wall point; walkway torches stand on the walkway.
        private void AddTorch(DecorTorch torch, bool lit)
        {
            Vector3 foot;
            if (torch.Gate >= 0)
            {
                Vector2 out2 = torch.Outward * (0.5f * AverageEdge(torch.Vertex) + TorchFaceGap);
                foot = At(torch.Vertex, GroundY(torch.Vertex) + _blockHeight * TorchWallLift) + new Vector3(out2.x, 0f, out2.y);
            }
            else foot = At(torch.Vertex, GroundY(torch.Vertex) + (torch.Level + 1) * _blockHeight);
            Quaternion turn = Quaternion.Euler(0f, DecorRule.Hash(torch.Vertex, 21) * 90f, 0f);
            _torches.Items.Add(new Item { Foot = foot, Rotation = turn, Scale = Vector3.one, Level = torch.Level });
            if (lit)
                _flames.Items.Add(new Item
                {
                    Foot = foot + Vector3.up * (_blockHeight * TorchPostHeight + TorchHead * 0.6f), Rotation = turn,
                    Scale = new Vector3(FlameWidth, FlameHeight, FlameWidth), Level = torch.Level,
                    Phase = DecorRule.Hash(torch.Vertex, 22) * 6.2832f
                });
        }

        // AC-6: a short trunk under one rounded crown.
        private void AddTree(DecorTree tree) =>
            _trees.Items.Add(new Item
            {
                Foot = new Vector3(tree.Position.x, tree.GroundHeight, tree.Position.y), Rotation = Quaternion.Euler(0f, tree.Yaw, 0f),
                Scale = new Vector3(tree.Width, tree.Height, tree.Width), Level = 0
            });
    }
}
