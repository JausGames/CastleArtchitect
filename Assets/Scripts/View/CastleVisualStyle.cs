using System.Collections.Generic;
using UnityEngine;

namespace CastleArchitect.View
{
    /// <summary>Shared miniature palette and reusable low-poly meshes for resolved pieces.</summary>
    internal static class CastleVisualStyle
    {
        private static readonly Dictionary<string, Material> Materials = new Dictionary<string, Material>();
        private static Mesh _plainBox;
        private static Mesh _beveledBox;
        private static Mesh _roundColumn;
        private static Texture2D _roofTiles;

        /// <summary>
        /// Single palette block for the built world and board (art bible 4.1, 4.3). Hex values without '#'.
        /// Every built-world colour stays at chroma 25 or below; Verdigris is reserved for the keep cap.
        /// </summary>
        internal static class Palette
        {
            /// <summary>Kiln Stone, lit face (walkways, trims, platforms).</summary>
            internal const string KilnStoneLit = "CFC2B1";
            /// <summary>Kiln Stone, shade (wall, tower and keep bodies).</summary>
            internal const string KilnStoneShade = "B0A393";
            /// <summary>Kiln Stone shade stepped down one value for footings and floors (derived, not in 4.1).</summary>
            internal const string KilnStoneDeep = "9B8F82";
            /// <summary>Terracotta: default roof and tower caps.</summary>
            internal const string Terracotta = "B06F58";
            /// <summary>Timber: roof rims, gate doors, framing.</summary>
            internal const string Timber = "7A5646";
            /// <summary>Iron hardware of gates and drawbridges (art bible 3.4, 4.3).</summary>
            internal const string Iron = "4A4744";
            /// <summary>Dark void behind doors, windows and slits.</summary>
            internal const string Recess = "49404B";
            /// <summary>Verdigris: keep cap only.</summary>
            internal const string Verdigris = "5F9488";
            /// <summary>Kiln Core: exposed damage and breaches (art bible 4.3). Chroma ~31, the one built-world exception.</summary>
            internal const string KilnCore = "8C2A1C";
            /// <summary>Test-only rim around crack patches (art bible 4.1, 4.3); emissive, off in Review.</summary>
            internal const string CrackRim = "E8622C";
            /// <summary>Tabletop ground.</summary>
            internal const string Tabletop = "938F70";
            /// <summary>Tabletop grid grooves.</summary>
            internal const string TabletopGroove = "837F62";
            /// <summary>House plaster variants (unchanged).</summary>
            internal static readonly string[] Plaster = { "E5CDB8", "D6C8B7", "E7BAA4", "C3D1C4" };
            /// <summary>House roof variants (unchanged).</summary>
            internal static readonly string[] Roofs = { "BD8066", "A77C71", "B67462", "9C7E77" };

            /// <summary>Parse a palette hex value into a colour.</summary>
            internal static Color Color(string hex)
            {
                ColorUtility.TryParseHtmlString("#" + hex, out Color color);
                return color;
            }
        }

        /// <summary>Thinnest allowed feature in world units (art bible 3.1).</summary>
        internal const float MinFeature = 0.05f;
        /// <summary>Bevel inset as a fraction of each box or column axis; at least 8% of the shortest dimension (art bible 3.1).</summary>
        internal const float BevelFraction = 0.08f;

        internal static Material Stone => ColorMaterial("Stone", Palette.KilnStoneShade);
        internal static Material LightStone => ColorMaterial("Light stone", Palette.KilnStoneLit);
        internal static Material DarkStone => ColorMaterial("Deep stone", Palette.KilnStoneDeep);
        internal static Material Roof => ColorMaterial("Terracotta", Palette.Terracotta);
        internal static Material RoofEdge => ColorMaterial("Roof edge", Palette.Timber);
        internal static Material Wood => ColorMaterial("Timber", Palette.Timber);
        internal static Material Iron => ColorMaterial("Iron", Palette.Iron);
        internal static Material Recess => ColorMaterial("Recess", Palette.Recess);
        internal static Material Core => ColorMaterial("Kiln Core", Palette.KilnCore);
        internal static Material Verdigris => ColorMaterial("Verdigris", Palette.Verdigris);
        /// <summary>The shared beveled unit box mesh, for decor (story 030).</summary>
        internal static Mesh BoxMesh => BeveledBox;

        /// <summary>The Test-only crack rim material, glowing at <paramref name="intensity"/> times its colour.</summary>
        internal static Material CrackRim(float intensity)
        {
            Material material = ColorMaterial("Crack rim", Palette.CrackRim);
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", Palette.Color(Palette.CrackRim) * intensity);
            return material;
        }

        private static readonly string[] PlasterColors = Palette.Plaster;
        private static readonly string[] RoofColors = Palette.Roofs;
        internal static int ColorCount => PlasterColors.Length;
        internal static Material PlasterFor(int index) => ColorMaterial("Plaster " + index,
            PlasterColors[Mathf.Abs(index) % PlasterColors.Length]);
        internal static Material RoofFor(int index) => ColorMaterial("Roof " + index,
            RoofColors[Mathf.Abs(index) % RoofColors.Length]);
        internal static Material TiledRoofFor(int index)
        {
            Material material = ColorMaterial("Tiled roof " + index,
                RoofColors[Mathf.Abs(index) % RoofColors.Length]);
            if (material.mainTexture != RoofTiles) material.mainTexture = RoofTiles;
            return material;
        }

        private static Texture2D RoofTiles
        {
            get
            {
                if (_roofTiles != null) return _roofTiles;
                const int size = 64;
                _roofTiles = new Texture2D(size, size, TextureFormat.RGBA32, false)
                {
                    name = "Original staggered roof tiles",
                    wrapMode = TextureWrapMode.Repeat,
                    filterMode = FilterMode.Bilinear
                };
                var pixels = new Color[size * size];
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        int row = y / 16;
                        int shifted = (x + (row % 2) * 8) % size;
                        int column = shifted / 16;
                        bool seam = y % 16 < 2 || shifted % 16 < 1;
                        float variation = 0.96f + ((row * 7 + column * 3) % 5) * 0.013f;
                        pixels[y * size + x] = seam ?
                            new Color(0.92f, 0.92f, 0.92f) :
                            new Color(variation, variation * 0.985f, variation * 0.97f);
                    }
                _roofTiles.SetPixels(pixels);
                _roofTiles.Apply(false, true);
                return _roofTiles;
            }
        }

        /// <summary>Stable per-edge choice, independent of redraw order or edits elsewhere.</summary>
        internal static int EdgeVariant(int a, int b, int height, int choices)
        {
            unchecked
            {
                uint hash = (uint)Mathf.Min(a, b) * 73856093u ^
                    (uint)Mathf.Max(a, b) * 19349663u ^ (uint)height * 83492791u;
                hash ^= hash >> 16;
                hash *= 0x7feb352du;
                hash ^= hash >> 15;
                return (int)(hash % (uint)choices);
            }
        }

        private static Material ColorMaterial(string name, string hex)
        {
            if (Materials.TryGetValue(name, out Material material) && material != null) return material;
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
                throw new System.InvalidOperationException("URP Lit shader is missing from this build.");
            material = new Material(shader) { name = "Castle " + name };
            material.color = Palette.Color(hex);
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", 0.08f);
            if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", 0f);
            Materials[name] = material;
            return material;
        }

        private static Vector3 MinThickness(Vector3 scale) => new Vector3(
            Mathf.Max(scale.x, MinFeature), Mathf.Max(scale.y, MinFeature), Mathf.Max(scale.z, MinFeature));

        internal static GameObject Box(Transform parent, string name, Vector3 position, Vector3 scale,
            Material material, bool beveled = false)
        {
            var obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            obj.transform.localPosition = position;
            obj.transform.localScale = MinThickness(scale);
            obj.AddComponent<MeshFilter>().sharedMesh = beveled ? BeveledBox : PrimitiveBox;
            obj.AddComponent<MeshRenderer>().sharedMaterial = material;
            return obj;
        }

        internal static GameObject Column(Transform parent, string name, Vector3 position, Vector3 scale,
            Material material)
        {
            var obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            obj.transform.localPosition = position;
            obj.transform.localScale = MinThickness(scale);
            obj.AddComponent<MeshFilter>().sharedMesh = RoundColumn;
            obj.AddComponent<MeshRenderer>().sharedMaterial = material;
            return obj;
        }

        /// <summary>A flat-sided octagon prism (story 045): <paramref name="scale"/> x and z are the distance from the axis to its sides, y its height. Side 0 faces +x.</summary>
        internal static GameObject Octagon(Transform parent, string name, Vector3 position, Vector3 scale, Material material)
        {
            var obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            obj.transform.localPosition = position;
            obj.transform.localScale = scale;
            obj.AddComponent<MeshFilter>().sharedMesh = OctagonPrism;
            obj.AddComponent<MeshRenderer>().sharedMaterial = material;
            return obj;
        }

        private static Mesh _octagonPrism;

        private static Mesh OctagonPrism
        {
            get
            {
                if (_octagonPrism != null) return _octagonPrism;
                const int sides = 8;
                var vertices = new List<Vector3>();
                var triangles = new List<int>();
                Vector3 Corner(int index, float y)
                {
                    float angle = (index - 0.5f) * Mathf.PI * 2f / sides, radius = 1f / Mathf.Cos(Mathf.PI / sides);
                    return new Vector3(Mathf.Cos(angle) * radius, y, Mathf.Sin(angle) * radius);
                }
                for (int side = 0; side < sides; side++)
                {
                    int start = vertices.Count;
                    vertices.AddRange(new[] { Corner(side, -0.5f), Corner(side, 0.5f), Corner(side + 1, 0.5f), Corner(side + 1, -0.5f) });
                    triangles.AddRange(new[] { start, start + 1, start + 2, start, start + 2, start + 3 });
                }
                for (int end = 0; end < 2; end++)
                {
                    int start = vertices.Count;
                    for (int corner = 0; corner < sides; corner++) vertices.Add(Corner(corner, end - 0.5f));
                    for (int corner = 1; corner < sides - 1; corner++)
                        triangles.AddRange(end == 0 ? new[] { start, start + corner, start + corner + 1 } : new[] { start, start + corner + 1, start + corner });
                }
                _octagonPrism = new Mesh { name = "Castle octagon" };
                _octagonPrism.SetVertices(vertices);
                _octagonPrism.SetTriangles(triangles, 0);
                _octagonPrism.RecalculateNormals();
                return _octagonPrism;
            }
        }

        private static Mesh PrimitiveBox
        {
            get
            {
                if (_plainBox != null) return _plainBox;
                var vertices = new List<Vector3>();
                var triangles = new List<int>();
                void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
                {
                    int start = vertices.Count;
                    vertices.AddRange(new[] { a, b, c, d });
                    triangles.AddRange(new[] { start, start + 1, start + 2,
                        start, start + 2, start + 3 });
                }
                const float h = 0.5f;
                Face(new Vector3(-h, -h, -h), new Vector3(-h, h, -h), new Vector3(h, h, -h), new Vector3(h, -h, -h));
                Face(new Vector3(h, -h, h), new Vector3(h, h, h), new Vector3(-h, h, h), new Vector3(-h, -h, h));
                Face(new Vector3(-h, -h, h), new Vector3(-h, h, h), new Vector3(-h, h, -h), new Vector3(-h, -h, -h));
                Face(new Vector3(h, -h, -h), new Vector3(h, h, -h), new Vector3(h, h, h), new Vector3(h, -h, h));
                Face(new Vector3(-h, h, -h), new Vector3(-h, h, h), new Vector3(h, h, h), new Vector3(h, h, -h));
                Face(new Vector3(-h, -h, h), new Vector3(-h, -h, -h), new Vector3(h, -h, -h), new Vector3(h, -h, h));
                _plainBox = new Mesh { name = "Castle box" };
                _plainBox.SetVertices(vertices);
                _plainBox.SetTriangles(triangles, 0);
                _plainBox.RecalculateNormals();
                return _plainBox;
            }
        }

        private static Mesh BeveledBox
        {
            get
            {
                if (_beveledBox != null) return _beveledBox;
                // Three nested rings give exposed edges a 45-degree cut of BevelFraction per axis.
                float[] y = { -0.5f, -0.5f + BevelFraction, 0.5f - BevelFraction, 0.5f };
                float[] radius = { 0.5f - BevelFraction, 0.5f, 0.5f, 0.5f - BevelFraction };
                var vertices = new List<Vector3>();
                var triangles = new List<int>();
                for (int ring = 0; ring < 4; ring++)
                    for (int corner = 0; corner < 4; corner++)
                    {
                        float x = corner == 0 || corner == 3 ? -radius[ring] : radius[ring];
                        float z = corner < 2 ? -radius[ring] : radius[ring];
                        vertices.Add(new Vector3(x, y[ring], z));
                    }
                for (int ring = 0; ring < 3; ring++)
                    for (int side = 0; side < 4; side++)
                    {
                        int a = ring * 4 + side, b = ring * 4 + (side + 1) % 4;
                        int c = b + 4, d = a + 4;
                        triangles.AddRange(new[] { a, d, b, b, d, c });
                    }
                triangles.AddRange(new[] { 0, 1, 2, 0, 2, 3, 12, 14, 13, 12, 15, 14 });
                _beveledBox = new Mesh { name = "Castle beveled box" };
                _beveledBox.SetVertices(vertices);
                _beveledBox.SetTriangles(triangles, 0);
                _beveledBox.RecalculateNormals();
                return _beveledBox;
            }
        }

        private static Mesh RoundColumn
        {
            get
            {
                if (_roundColumn != null) return _roundColumn;
                const int sides = 12;
                var vertices = new List<Vector3>();
                var triangles = new List<int>();
                for (int ring = 0; ring < 4; ring++)
                {
                    float y = ring == 0 ? -0.5f : ring == 1 ? -0.5f + BevelFraction :
                        ring == 2 ? 0.5f - BevelFraction : 0.5f;
                    float radius = ring == 0 || ring == 3 ? 0.5f - BevelFraction : 0.5f;
                    for (int side = 0; side < sides; side++)
                    {
                        float angle = (side + 0.5f) * Mathf.PI * 2f / sides;
                        vertices.Add(new Vector3(Mathf.Cos(angle) * radius, y, Mathf.Sin(angle) * radius));
                    }
                }
                for (int ring = 0; ring < 3; ring++)
                    for (int side = 0; side < sides; side++)
                    {
                        int a = ring * sides + side, b = ring * sides + (side + 1) % sides;
                        triangles.AddRange(new[] { a, a + sides, b, b, a + sides, b + sides });
                    }
                for (int side = 1; side < sides - 1; side++)
                {
                    triangles.AddRange(new[] { 0, side + 1, side });
                    triangles.AddRange(new[] { 3 * sides, 3 * sides + side, 3 * sides + side + 1 });
                }
                _roundColumn = new Mesh { name = "Castle twelve-sided column" };
                _roundColumn.SetVertices(vertices);
                _roundColumn.SetTriangles(triangles, 0);
                _roundColumn.RecalculateNormals();
                return _roundColumn;
            }
        }
    }
}
