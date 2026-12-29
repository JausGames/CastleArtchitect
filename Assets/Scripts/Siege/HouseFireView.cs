using System.Collections.Generic;
using System.Text;
using CastleArchitect.DualGrid;
using CastleArchitect.View;
using UnityEngine;
using UnityEngine.Rendering;

namespace CastleArchitect.Siege
{
    /// <summary>
    /// Story 077: the fire of damaged houses (brief item 35; EPIC decision "Fire": no mechanic, no spreading). <see cref="HealthDamageView"/> hands
    /// it, block by block, the flames it placed on a house mark's patches and the smoke over a broken house's rubble, each time it draws that mark, so
    /// the fire always matches the mark (a repair, a reset, a load or an undo clears or redraws both). It owns no GameObject per flame and no collider:
    /// everything is GPU-instanced in three draws (the flame in the torch flame material, a brighter core, the smoke), on the grade-exempt layer so
    /// the fire keeps its colour in Lose (art bible 2.5). It draws only while <see cref="Burning"/>; the flicker and the rising smoke are computed
    /// each frame from the clock, which touches nothing else. Sizes come from <see cref="SiegeLookSettings.FireLook"/>.
    /// </summary>
    public sealed class HouseFireView : MonoBehaviour
    {
        private const int MaxInstances = 1023;
        private const float FrontGap = 0.002f; // how far a tongue's back stands off the patch front, in world units, so it never touches the face

        /// <summary>One flame tongue or one smoke puff, in grid space.</summary>
        internal struct Fire
        {
            /// <summary>Tongue: the foot of the tongue. Smoke: where the puff leaves the rubble.</summary>
            public Vector3 Foot;
            /// <summary>Tongue: forward out of the face. Smoke: unused.</summary>
            public Quaternion Turn;
            /// <summary>Tongue: width, height and depth. Smoke: the puff's size as it leaves the rubble in x, its rise in y.</summary>
            public Vector3 Size;
            /// <summary>Phase of the flicker in radians, or the share of a rise a puff starts at.</summary>
            public float Phase;
            /// <summary>Whether this is a smoke puff rather than a flame tongue.</summary>
            public bool Smoke;
        }

        private readonly Dictionary<VertexAddress, List<Fire>> _fires = new Dictionary<VertexAddress, List<Fire>>();
        private readonly HashSet<VertexAddress> _hidden = new HashSet<VertexAddress>();
        private readonly Stack<List<Fire>> _spare = new Stack<List<Fire>>();
        private readonly List<Object> _owned = new List<Object>();
        private SiegeLookSettings.FireLook _look;
        private Transform _space;
        private Mesh _tongue, _puff;
        private Material _flame, _core, _smoke;
        private Matrix4x4[] _flames = new Matrix4x4[64], _cores = new Matrix4x4[64], _puffs = new Matrix4x4[16];
        private int _flameCount, _puffCount;

        /// <summary>Whether the fire shows now: while the wave runs and in Lose (<see cref="HealthDamageView"/> decides).</summary>
        public bool Burning { get; set; }

        /// <summary>Flame tongues held now, shown or not.</summary>
        public int TongueCount { get; private set; }

        /// <summary>Smoke puffs held now, shown or not.</summary>
        public int PuffCount { get; private set; }

        /// <summary>The blocks that have fire now.</summary>
        public IEnumerable<VertexAddress> Blocks => _fires.Keys;

        /// <summary>
        /// Follow the grid's space (<paramref name="space"/>, where the damage marks live). <paramref name="glow"/> is the torch flame material and
        /// <paramref name="matte"/> the decor's matte one, both assets with GPU instancing ticked (a build strips the instancing variants when only
        /// runtime materials ask for them); without them the fire is held but not drawn (a damage view of the checks).
        /// </summary>
        public void Bind(SiegeLookSettings.FireLook look, Transform space, Material glow, Material matte)
        {
            _look = look;
            _space = space;
            if (glow == null || matte == null) return;
            _flame = glow;
            _core = Own(new Material(glow) { name = "House fire core" });
            _core.EnableKeyword("_EMISSION");
            _core.SetColor("_EmissionColor", look.CoreColour * look.core_emission_intensity);
            _core.color = look.CoreColour;
            _smoke = Own(new Material(matte) { name = "House smoke", color = look.SmokeColour, mainTexture = Texture2D.whiteTexture });
            // A tongue: wide at its foot, pointed at its tip. A puff: a lumpy ball centred on the origin. One unit wide and tall.
            _tongue = Own(Lathe("House flame tongue", 8, new[] { 0f, 0.1f, 0.3f, 0.55f, 0.78f, 1f }, new[] { 0.3f, 0.44f, 0.45f, 0.34f, 0.18f, 0f }));
            _puff = Own(Lathe("House smoke puff", 8, new[] { -0.5f, -0.38f, -0.1f, 0.18f, 0.4f, 0.5f }, new[] { 0f, 0.33f, 0.5f, 0.45f, 0.28f, 0f }));
        }

        /// <summary>Replace a block's fire with <paramref name="fires"/> (copied); an empty list clears it.</summary>
        internal void Set(VertexAddress block, List<Fire> fires)
        {
            Clear(block);
            if (fires.Count == 0) return;
            List<Fire> held = _spare.Count > 0 ? _spare.Pop() : new List<Fire>();
            held.AddRange(fires);
            _fires.Add(block, held);
            foreach (Fire fire in fires)
                if (fire.Smoke) PuffCount++;
                else TongueCount++;
        }

        /// <summary>Remove a block's fire.</summary>
        public void Clear(VertexAddress block)
        {
            _hidden.Remove(block);
            if (!_fires.TryGetValue(block, out List<Fire> held)) return;
            foreach (Fire fire in held)
                if (fire.Smoke) PuffCount--;
                else TongueCount--;
            held.Clear();
            _spare.Push(held);
            _fires.Remove(block);
        }

        /// <summary>Show or hide a block's fire with its mark (the cutaway, story 025).</summary>
        public void SetShown(VertexAddress block, bool shown)
        {
            if (shown) _hidden.Remove(block);
            else if (_fires.ContainsKey(block)) _hidden.Add(block);
        }

        /// <summary>The fire of every block, sorted, one line each, for the checks and the evidence logs: the same castle gives the same text.</summary>
        public string Describe()
        {
            var blocks = new List<VertexAddress>(_fires.Keys);
            blocks.Sort((a, b) => a.VertexIndex != b.VertexIndex ? a.VertexIndex.CompareTo(b.VertexIndex) : a.Level.CompareTo(b.Level));
            var text = new StringBuilder();
            foreach (VertexAddress block in blocks)
            {
                text.Append(block.VertexIndex).Append(':').Append(block.Level).Append(_hidden.Contains(block) ? " hidden" : " shown");
                foreach (Fire fire in _fires[block])
                    text.Append(fire.Smoke ? " smoke" : " flame").AppendFormat(System.Globalization.CultureInfo.InvariantCulture,
                        "({0:F3},{1:F3},{2:F3}|{3:F3}x{4:F3})", fire.Foot.x, fire.Foot.y, fire.Foot.z, fire.Size.x, fire.Size.y);
                text.Append('\n');
            }
            return text.ToString();
        }

        private void OnDestroy()
        {
            foreach (Object owned in _owned)
                if (Application.isPlaying) Destroy(owned);
                else DestroyImmediate(owned);
            _owned.Clear();
        }

        private T Own<T>(T made) where T : Object
        {
            _owned.Add(made);
            return made;
        }

        private void LateUpdate()
        {
            if (!Burning || _fires.Count == 0 || _flame == null) return;
            Fill(Time.time);
            Matrix4x4 space = _space.localToWorldMatrix;
            Draw(_tongue, _flame, _flames, _flameCount, space);
            Draw(_tongue, _core, _cores, _flameCount, space);
            Draw(_puff, _smoke, _puffs, _puffCount, space);
        }

        // The matrices of this frame, in grid space: each tongue flickers in height (and a little in width) and each puff rises, grows and shrinks away.
        private void Fill(float time)
        {
            _flameCount = _puffCount = 0;
            if (_flames.Length < TongueCount) { System.Array.Resize(ref _flames, TongueCount); System.Array.Resize(ref _cores, TongueCount); }
            if (_puffs.Length < PuffCount) System.Array.Resize(ref _puffs, PuffCount);
            float turn = time * _look.flicker_hertz * 2f * Mathf.PI;
            foreach (KeyValuePair<VertexAddress, List<Fire>> block in _fires)
            {
                if (_hidden.Contains(block.Key)) continue;
                foreach (Fire fire in block.Value)
                {
                    if (fire.Smoke)
                    {
                        float age = Mathf.Repeat(time / _look.smoke_seconds + fire.Phase, 1f);
                        // A puff swells out of the rubble, grows as it rises and shrinks away at the top, then starts again (art bible 1.3: a toy's smoke).
                        float swell = Mathf.SmoothStep(0f, 1f, age / 0.15f) * Mathf.SmoothStep(0f, 1f, (1f - age) / 0.25f);
                        float size = fire.Size.x * Mathf.Lerp(1f, _look.smoke_grow, age) * swell;
                        Vector3 centre = fire.Foot + Vector3.up * (fire.Size.y * age + size * 0.5f);
                        _puffs[_puffCount++] = Matrix4x4.TRS(centre, Quaternion.Euler(0f, fire.Phase * 360f + age * 40f, 0f), Vector3.one * Mathf.Max(size, 1e-4f));
                        continue;
                    }
                    // Two slow waves, so the tongues do not beat together; the loader caps flicker_hertz so the faster one stays within 3 Hz (art bible 7.2).
                    float flicker = _look.flicker_amount * (0.7f * Mathf.Sin(turn + fire.Phase) + 0.3f * Mathf.Sin(turn * SiegeLookSettings.FireLook.SecondWaveRatio + fire.Phase * 2f));
                    var scale = new Vector3(fire.Size.x * (1f - 0.3f * flicker), fire.Size.y * (1f + flicker), fire.Size.z);
                    _flames[_flameCount] = Matrix4x4.TRS(fire.Foot, fire.Turn, scale);
                    // The core stands forward in the tongue, so its front shows through the tongue's front (the tongue is opaque).
                    float core = _look.core_scale;
                    Vector3 coreFoot = fire.Foot + fire.Turn * new Vector3(0f, scale.y * 0.04f, fire.Size.z * 0.3f);
                    _cores[_flameCount++] = Matrix4x4.TRS(coreFoot, fire.Turn, new Vector3(scale.x * core, scale.y * core, fire.Size.z * core));
                }
            }
        }

        private static void Draw(Mesh mesh, Material material, Matrix4x4[] grid, int count, Matrix4x4 space)
        {
            if (count == 0) return;
            for (int i = 0; i < count; i++) grid[i] = space * grid[i];
            // A light source throws no shadow; the smoke is a light toy puff, and a shadow would darken the damage it rises over.
            var parameters = new RenderParams(material) { shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false, layer = GradeExempt.Layer };
            for (int start = 0; start < count; start += MaxInstances)
                Graphics.RenderMeshInstanced(parameters, mesh, 0, grid, Mathf.Min(MaxInstances, count - start), start);
        }

        // A solid of revolution: rings at the given heights and radii (a radius of 0 is a pole), smooth-shaded.
        private static Mesh Lathe(string name, int sides, float[] heights, float[] radii)
        {
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            for (int ring = 0; ring < heights.Length; ring++)
                for (int side = 0; side < sides; side++)
                {
                    float angle = (side + 0.5f * (ring % 2)) * Mathf.PI * 2f / sides; // every other ring turned half a side: a faceted, hand-made look
                    vertices.Add(new Vector3(Mathf.Cos(angle) * radii[ring], heights[ring], Mathf.Sin(angle) * radii[ring]));
                }
            int bottom = vertices.Count;
            vertices.Add(new Vector3(0f, heights[0], 0f));
            int last = (heights.Length - 1) * sides, top = vertices.Count;
            vertices.Add(new Vector3(0f, heights[heights.Length - 1], 0f));
            for (int side = 0; side < sides; side++)
            {
                int next = (side + 1) % sides;
                for (int ring = 0; ring < heights.Length - 1; ring++)
                {
                    int a = ring * sides + side, b = ring * sides + next;
                    triangles.AddRange(new[] { a, a + sides, b, b, a + sides, b + sides });
                }
                triangles.AddRange(new[] { bottom, side, next, top, last + next, last + side });
            }
            var mesh = new Mesh { name = name };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>
        /// Story 077: the tongues of one flame on a house patch whose face is <paramref name="face"/> (grid space): the main tongue in the middle of
        /// the patch, the others beside it. The foot sits <c>flame_foot_drop</c> of the patch height below its centre; each tongue's back stands just
        /// past the patch front, so the flame is on the face, never inside the house (AC-2).
        /// </summary>
        internal static void Tongues(SiegeLookSettings.FireLook look, BlockFaceFinder.Face face, bool crack, float shortest, float blockHeight,
            float standOut, int seed, List<Fire> fires)
        {
            var normal = new Vector3(face.Normal.x, 0f, face.Normal.y);
            Quaternion turn = Quaternion.LookRotation(normal, Vector3.up);
            Vector3 along = Vector3.Cross(Vector3.up, normal).normalized;
            float width = (crack ? look.crack_flame_width : look.chip_flame_width) * shortest;
            float height = (crack ? look.crack_flame_height : look.chip_flame_height) * blockHeight;
            int tongues = crack ? look.crack_tongues : look.chip_tongues;
            Vector3 foot = face.Point + Vector3.up * (-look.flame_foot_drop * face.Size.Height);
            for (int i = 0; i < tongues; i++)
            {
                float scale = i == 0 ? 1f : look.side_tongue_scale;
                float w = Mathf.Max(width * scale, CastleVisualStyle.MinFeature * 0.5f), h = height * scale, d = w * look.flame_depth_ratio;
                float side = i == 0 ? 0f : (i == 1 ? -1f : 1f) * (width * 0.5f); // side tongues lean on the main one's flanks
                // The tongue's widest ring reaches 0.45 of its depth from its axis: the axis stands that far past the patch front.
                Vector3 at = foot + along * side + normal * (standOut + 0.45f * d + FrontGap);
                float phase = CastleVisualStyle.EdgeVariant(seed, i + 7, 77, 628) / 100f;
                fires.Add(new Fire { Foot = at, Turn = turn, Size = new Vector3(w, h, d), Phase = phase });
            }
        }

        /// <summary>Story 077: the smoke puffs over a broken house's rubble at <paramref name="rubble"/> (grid space), spread a little round it.</summary>
        internal static void Smoke(SiegeLookSettings.FireLook look, Vector3 rubble, float shortest, float blockHeight, int seed, List<Fire> fires)
        {
            for (int i = 0; i < look.smoke_puffs; i++)
            {
                float angle = CastleVisualStyle.EdgeVariant(seed, i + 31, 77, 360) * Mathf.Deg2Rad;
                float reach = shortest * 0.15f * CastleVisualStyle.EdgeVariant(seed, i + 41, 77, 100) / 100f;
                fires.Add(new Fire
                {
                    Foot = rubble + new Vector3(Mathf.Cos(angle) * reach, 0f, Mathf.Sin(angle) * reach),
                    Size = new Vector3(look.smoke_size * shortest, look.smoke_rise * blockHeight, 0f),
                    Phase = (float)i / Mathf.Max(1, look.smoke_puffs), Smoke = true
                });
            }
        }
    }
}
