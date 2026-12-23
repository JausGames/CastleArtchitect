using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CastleArchitect.Building;
using CastleArchitect.Grid;
using CastleArchitect.Siege;
using UnityEngine;

namespace CastleArchitect.DualGrid.Editor
{
    /// <summary>
    /// Story 050 slice 1: the oracle for damage marks on wall and house faces (<c>production/epics/castle-architect/story-050-damage-marks-on-faces.md</c>,
    /// approach item 2) and the fixed count of marks it tests. Run with <c>-executeMethod CastleArchitect.DualGrid.Editor.WallSeamValidation.RunDamageFaceOnly</c>
    /// and <c>-validationPath</c>; optional <c>-oracleBoards fixtures|seeds|all</c> and <c>-oracleRuns n</c> (the count of marks tested is compared across the runs).
    /// <para>
    /// The oracle does NOT call <see cref="BlockFaceFinder"/>. It reads the drawn mark boxes and the castle meshes as the castle view draws them
    /// (cells, tower columns, flares, gatehouses, access pieces and house timber; the marks are separate objects, so they are already "removed").
    /// For each patch it casts a 9 by 9 grid of rays from outside along the patch's own normal. Where it needs the face position (stand-out) it uses its own
    /// ray rule, independent of the finder: a horizontal ray from the grid point at the patch's height along the patch's own normal, taking the first
    /// outward-facing castle triangle beyond 0.02 shortest edges. While the placement is still the old one (slice 1) the patch's own normal is the world
    /// axis its box lies on, so that ray is the same axis the old placement used. The patch's own normal is the horizontal local axis of the box that
    /// points most along the vector from the grid point to the box.
    /// </para>
    /// <para>
    /// Interpretations the story leaves open, fixed here and listed in the slice report: rays start <see cref="FaceRayStart"/> shortest edges in front of
    /// the face, the free-face clearance (owner decision 2026-12-23; it was 0.30 in front of the patch front); "beside the patch" is the part of a grid spanning <see cref="FaceBesideSpan"/> times the patch outline that lies outside the outline;
    /// every distance the story gives in shortest edges is measured in shortest edges of the block's point; a patch fails a check when any of its samples
    /// fails it (Shows excepted, which is a share).
    /// </para>
    /// </summary>
    public static partial class WallSeamValidation
    {
        private const int FaceGrid = 9;
        private const float FaceRayStart = 0.10f, FaceBesideSpan = 1.5f; // ray start: the free-face clearance of the rule, measured from the face
        private const float FaceShows = 0.90f, FaceShowsFramed = 0.75f, FaceRimShows = 0.5f;
        private const float FaceSurfaceTolerance = 0.01f, FaceStandTolerance = 0.01f, FaceFloating = 0.06f;
        private const float FaceNearPoint = 0.02f, FaceChip = 0.45f, FaceCrack = 0.8f;
        private static readonly int FaceDirections = 8;

        // The castle's triangles in bins of the ground plane, for rays that are short.
        private sealed class FaceIndex
        {
            private const float Bin = 0.25f;
            private readonly List<Vector3> _tris = new List<Vector3>();
            private readonly List<string> _source = new List<string>(); // which mesh each triangle came from, for the diagnosis of a hidden patch
            private readonly List<float> _low = new List<float>(), _high = new List<float>(); // height range of each triangle, to skip most of a tall bin
            private readonly Dictionary<long, List<int>> _bins = new Dictionary<long, List<int>>();
            private int[] _seen = new int[0];
            private int _stamp;

            private static long Key(int x, int z) => ((long)(x + 100000) << 32) | (uint)(z + 100000);

            public int Triangles => _tris.Count / 3;

            public void Add(Mesh mesh, string source)
            {
                if (mesh == null || mesh.vertexCount == 0) return;
                Vector3[] v = mesh.vertices;
                for (int sub = 0; sub < mesh.subMeshCount; sub++)
                {
                    int[] t = mesh.GetTriangles(sub);
                    for (int i = 0; i < t.Length; i += 3)
                    {
                        Vector3 a = v[t[i]], b = v[t[i + 1]], c = v[t[i + 2]];
                        int id = _tris.Count / 3;
                        _tris.Add(a); _tris.Add(b); _tris.Add(c);
                        _source.Add(source);
                        _low.Add(Mathf.Min(a.y, Mathf.Min(b.y, c.y))); _high.Add(Mathf.Max(a.y, Mathf.Max(b.y, c.y)));
                        int x0 = Mathf.FloorToInt(Mathf.Min(a.x, Mathf.Min(b.x, c.x)) / Bin), x1 = Mathf.FloorToInt(Mathf.Max(a.x, Mathf.Max(b.x, c.x)) / Bin);
                        int z0 = Mathf.FloorToInt(Mathf.Min(a.z, Mathf.Min(b.z, c.z)) / Bin), z1 = Mathf.FloorToInt(Mathf.Max(a.z, Mathf.Max(b.z, c.z)) / Bin);
                        for (int x = x0; x <= x1; x++)
                            for (int z = z0; z <= z1; z++)
                            {
                                if (!_bins.TryGetValue(Key(x, z), out List<int> list)) _bins.Add(Key(x, z), list = new List<int>());
                                list.Add(id);
                            }
                    }
                }
                if (_seen.Length < _tris.Count / 3) Array.Resize(ref _seen, _tris.Count / 3 + 1024);
            }

            /// <summary>Every hit of a ray, with the triangle's front normal, nearest first.</summary>
            public void Hits(Vector3 origin, Vector3 direction, float maxT, List<(float T, Vector3 Normal)> hits)
            {
                hits.Clear();
                _stamp++;
                float lowest = Mathf.Min(origin.y, origin.y + direction.y * maxT) - 1e-4f, highest = Mathf.Max(origin.y, origin.y + direction.y * maxT) + 1e-4f;
                float step = Bin * 0.25f;
                int steps = Mathf.CeilToInt(maxT / step);
                int lastX = int.MinValue, lastZ = int.MinValue;
                for (int s = 0; s <= steps; s++)
                {
                    Vector3 p = origin + direction * Mathf.Min(maxT, s * step);
                    int x = Mathf.FloorToInt(p.x / Bin), z = Mathf.FloorToInt(p.z / Bin);
                    if (x == lastX && z == lastZ) continue;
                    lastX = x; lastZ = z;
                    if (!_bins.TryGetValue(Key(x, z), out List<int> list)) continue;
                    foreach (int id in list)
                    {
                        if (_high[id] < lowest || _low[id] > highest || _seen[id] == _stamp) continue;
                        _seen[id] = _stamp;
                        if (Triangle(_tris[id * 3], _tris[id * 3 + 1], _tris[id * 3 + 2], origin, direction, maxT, out float t, out Vector3 n)) hits.Add((t, n));
                    }
                }
                hits.Sort((a, b) => a.T.CompareTo(b.T));
            }

            /// <summary>The mesh of the nearest hit of a ray, or null; the same walk as <see cref="Hits"/>, keeping the triangle.</summary>
            public string NearestSource(Vector3 origin, Vector3 direction, float maxT, out float best)
            {
                _stamp++;
                best = float.PositiveInfinity;
                int bestId = -1;
                float step = Bin * 0.25f;
                int steps = Mathf.CeilToInt(maxT / step);
                for (int s = 0; s <= steps; s++)
                {
                    Vector3 p = origin + direction * Mathf.Min(maxT, s * step);
                    if (!_bins.TryGetValue(Key(Mathf.FloorToInt(p.x / Bin), Mathf.FloorToInt(p.z / Bin)), out List<int> list)) continue;
                    foreach (int id in list)
                    {
                        if (_seen[id] == _stamp) continue;
                        _seen[id] = _stamp;
                        if (Triangle(_tris[id * 3], _tris[id * 3 + 1], _tris[id * 3 + 2], origin, direction, maxT, out float t, out _) && t < best) { best = t; bestId = id; }
                    }
                }
                return bestId < 0 ? null : _source[bestId];
            }

            public bool Nearest(Vector3 origin, Vector3 direction, float maxT, List<(float T, Vector3 Normal)> scratch, out float t, out Vector3 normal)
            {
                Hits(origin, direction, maxT, scratch);
                t = float.PositiveInfinity;
                normal = Vector3.zero;
                if (scratch.Count == 0) return false;
                t = scratch[0].T;
                normal = scratch[0].Normal;
                return true;
            }

            /// <summary>Whether a place lies inside the drawn solid: three skewed rays upward leave it through a back face, at least two of them.</summary>
            public bool Inside(Vector3 at, List<(float T, Vector3 Normal)> scratch)
            {
                int inside = 0;
                foreach (Vector3 direction in new[] { new Vector3(0f, 1f, 0f), new Vector3(0.37f, 0.9f, 0.21f).normalized, new Vector3(-0.29f, 0.88f, 0.38f).normalized })
                    if (Nearest(at, direction, 3f, scratch, out _, out Vector3 normal) && Vector3.Dot(normal, direction) > 0f) inside++;
                return inside >= 2;
            }
        }

        // One ray against one triangle, either side; the normal is the front one as Unity winds triangles.
        private static bool Triangle(Vector3 a, Vector3 b, Vector3 c, Vector3 origin, Vector3 direction, float maxT, out float t, out Vector3 normal)
        {
            t = 0f;
            normal = Vector3.zero;
            Vector3 e1 = b - a, e2 = c - a, p = Vector3.Cross(direction, e2);
            float det = Vector3.Dot(e1, p);
            if (Mathf.Abs(det) < 1e-12f) return false;
            float inverse = 1f / det;
            Vector3 offset = origin - a;
            float u = Vector3.Dot(offset, p) * inverse;
            if (u < 0f || u > 1f) return false;
            Vector3 q = Vector3.Cross(offset, e1);
            float v = Vector3.Dot(direction, q) * inverse;
            if (v < 0f || u + v > 1f) return false;
            t = Vector3.Dot(e2, q) * inverse;
            if (t < 0f || t > maxT) return false;
            normal = Vector3.Cross(e1, e2);
            if (normal.sqrMagnitude < 1e-16f) return false;
            normal.Normalize();
            return true;
        }

        // The first hit of a ray with a short list of triangles (a mark box), or infinity.
        private static float FirstHit(List<Vector3> tris, Vector3 origin, Vector3 direction, float maxT)
        {
            float best = float.PositiveInfinity;
            for (int i = 0; i < tris.Count; i += 3)
                if (Triangle(tris[i], tris[i + 1], tris[i + 2], origin, direction, maxT, out float t, out _) && t < best) best = t;
            return best;
        }

        // The oracle's own ray rule for the face behind a mark, see the class comment.
        private static bool OracleFace(FaceIndex castle, Vector3 point, Vector3 along, float shortest, List<(float T, Vector3 Normal)> scratch, out Vector3 hit, out Vector3 normal)
        {
            castle.Hits(point, along, 3f * shortest, scratch);
            foreach ((float t, Vector3 n) in scratch)
            {
                if (t < FaceNearPoint * shortest || Vector3.Dot(n, along) <= 0f) continue;
                hit = point + along * t;
                normal = new Vector3(n.x, 0f, n.z).normalized;
                return true;
            }
            hit = point;
            normal = along;
            return false;
        }

        // The distances, in shortest edges, of the faces the oracle's own ray found along each patch's axis (compare fact 1 of the story).
        private static readonly List<float> FaceDistances = new List<float>();
        private static string FaceNote = "";
        private static readonly System.Text.StringBuilder FaceAxisFailures = new System.Text.StringBuilder(), FaceDisagreements = new System.Text.StringBuilder();
        private static readonly System.Diagnostics.Stopwatch FaceClock = new System.Diagnostics.Stopwatch(), FaceDraw = new System.Diagnostics.Stopwatch(), FaceFinder = new System.Diagnostics.Stopwatch(), FaceTests = new System.Diagnostics.Stopwatch();
        private static string FaceProgress = "";

        private static string FaceDistanceNote(string board, int patches)
        {
            if (FaceDistances.Count == 0) return "  oracle ray: no face for any of " + patches + " patches";
            List<float> sorted = FaceDistances.OrderBy(each => each).ToList();
            float At(float share) => sorted[Mathf.Min(sorted.Count - 1, (int)(share * sorted.Count))];
            return $"  oracle ray, face distance along the patch axis in shortest edges, {sorted.Count} of {patches} patches have a face: min {sorted[0]:F2}, 10% {At(0.1f):F2}, median {At(0.5f):F2}, 90% {At(0.9f):F2}, max {sorted[sorted.Count - 1]:F2}";
        }

        private sealed class FaceCounts
        {
            private readonly SortedDictionary<string, int> _counts = new SortedDictionary<string, int>(StringComparer.Ordinal);
            public void Add(string key, int by = 1) { _counts.TryGetValue(key, out int n); _counts[key] = n + by; }
            public int Get(string key) { _counts.TryGetValue(key, out int n); return n; }
            public void Merge(FaceCounts other) { foreach (KeyValuePair<string, int> pair in other._counts) Add(pair.Key, pair.Value); }
            public IEnumerable<KeyValuePair<string, int>> All => _counts;
        }

        private struct FacePatch
        {
            public Transform Part;
            public Vector3 Centre, Normal, Tangent, Front;
            public float Depth, Width, Height;
        }

        private static FacePatch FrameOfBox(Transform part, Vector2 point)
        {
            Vector3 axisX = part.right, axisZ = part.forward, scale = part.lossyScale;
            Vector3 outward = new Vector3(part.position.x - point.x, 0f, part.position.z - point.y);
            bool useX = Mathf.Abs(Vector3.Dot(outward, axisX)) > Mathf.Abs(Vector3.Dot(outward, axisZ));
            Vector3 axis = useX ? axisX : axisZ, other = useX ? axisZ : axisX;
            axis.y = 0f; other.y = 0f;
            axis.Normalize(); other.Normalize();
            if (Vector3.Dot(outward, axis) < 0f) axis = -axis;
            float depth = useX ? scale.x : scale.z, width = useX ? scale.z : scale.x;
            return new FacePatch { Part = part, Centre = part.position, Normal = axis, Tangent = other, Depth = depth, Width = width, Height = scale.y, Front = part.position + axis * (depth * 0.5f) };
        }

        private static List<Vector3> BoxTriangles(Transform part)
        {
            Mesh mesh = part.GetComponent<MeshFilter>().sharedMesh;
            Vector3[] v = mesh.vertices;
            int[] t = mesh.triangles;
            Matrix4x4 m = part.localToWorldMatrix;
            var tris = new List<Vector3>(t.Length);
            foreach (int index in t) tris.Add(m.MultiplyPoint3x4(v[index]));
            return tris;
        }

        // A sample of the 9 by 9 grid across a patch: (across, up) in units of the patch's width and height, from -0.5 to 0.5.
        private static (float U, float V) FaceSample(int i, int j, float span) => (((i + 0.5f) / FaceGrid - 0.5f) * span, ((j + 0.5f) / FaceGrid - 0.5f) * span);

        private static void AddTriangles(FaceIndex index, DualCastleView view, DualWallModuleSet set)
        {
            foreach (KeyValuePair<string, Mesh> cell in CellMeshes(view)) index.Add(cell.Value, "cell " + cell.Key);
            foreach (string table in new[] { "_towers", "_batters", "_gatehouses", "_accessObjects" })
                foreach ((int point, GameObject _, Mesh mesh) in PointObjects(view, table)) index.Add(mesh, table.TrimStart('_') + " at " + point);
            foreach (Mesh mesh in HouseSideMeshes(view)) index.Add(mesh, "house " + mesh.name);
        }

        // How far in front of a box's front its rays start: at the free-face clearance, FaceRayStart shortest edges from the face the oracle's own ray
        // found (owner decision 2026-12-23), so geometry farther out than a free face guarantees is left to the camera angle. No face: from the front.
        private static float RayStart(FacePatch box, bool haveFace, Vector3 faceHit, float shortest)
        {
            float stand = haveFace ? Vector3.Dot(box.Front - faceHit, box.Normal) : 0f;
            return Mathf.Max(0.005f * shortest, FaceRayStart * shortest - stand);
        }

        // Tests of one patch (a "Kiln Core patch" box) against the castle; counts into `counts` under the style of the block.
        private static string TestPatch(FacePatch patch, Vector3 point3, float shortest, float standOut, bool framed, FaceIndex castle, string style, string context,
            List<(float T, Vector3 Normal)> scratch, FaceCounts counts)
        {
            List<Vector3> box = BoxTriangles(patch.Part);
            Vector3 back = patch.Centre - patch.Normal * (patch.Depth * 0.5f);
            counts.Add("patches");
            counts.Add("patches " + style);
            bool haveFace = OracleFace(castle, new Vector3(point3.x, patch.Centre.y, point3.z), patch.Normal, shortest, scratch, out Vector3 faceHit, out Vector3 faceNormal);
            float start = RayStart(patch, haveFace, faceHit, shortest), length = start + patch.Depth + 0.05f;

            // Shows, and floating.
            int shown = 0, floating = 0;
            for (int i = 0; i < FaceGrid; i++)
                for (int j = 0; j < FaceGrid; j++)
                {
                    (float u, float v) = FaceSample(i, j, 1f);
                    Vector3 on = patch.Front + patch.Tangent * (u * patch.Width) + Vector3.up * (v * patch.Height);
                    Vector3 origin = on + patch.Normal * start;
                    float tPatch = FirstHit(box, origin, -patch.Normal, length);
                    castle.Nearest(origin, -patch.Normal, length, scratch, out float tCastle, out _);
                    if (tPatch < tCastle && !castle.Inside(origin, scratch))
                    {
                        shown++;
                        if (tCastle - tPatch > FaceFloating * shortest) floating++;
                    }
                }
            float share = shown / (float)(FaceGrid * FaceGrid);
            counts.Add("sum shows x1000", Mathf.RoundToInt(share * 1000f));
            counts.Add("sum shows x1000 " + style, Mathf.RoundToInt(share * 1000f));
            if (shown == 0) { counts.Add("hidden (no sample shows the patch)"); counts.Add("hidden " + style); }
            bool showsFailed = share < (framed ? FaceShowsFramed : FaceShows);
            counts.Add("why: patches " + context);
            if (showsFailed) { counts.Add("FAIL shows"); counts.Add("FAIL shows " + style); counts.Add("why: Shows fails " + context); }
            if (floating > 0) { counts.Add("FAIL floating over 0.06"); counts.Add("FAIL floating " + style); }

            // Sits on the face: the castle surface beside the patch, and the stand-out of the front.
            int offSurface = 0, beside = 0;
            for (int i = 0; i < FaceGrid; i++)
                for (int j = 0; j < FaceGrid; j++)
                {
                    (float u, float v) = FaceSample(i, j, FaceBesideSpan * 2f);
                    if (Mathf.Abs(u) <= 0.5f && Mathf.Abs(v) <= 0.5f) continue;
                    Vector3 origin = patch.Front + patch.Tangent * (u * patch.Width) + Vector3.up * (v * patch.Height) + patch.Normal * start;
                    beside++;
                    bool onSurface = haveFace && castle.Nearest(origin, -patch.Normal, length, scratch, out float t, out _) &&
                        Mathf.Abs(Vector3.Dot(origin - patch.Normal * t - faceHit, faceNormal)) <= FaceSurfaceTolerance * shortest;
                    if (!onSurface) offSurface++;
                }
            if (!haveFace || offSurface > 0) { counts.Add("FAIL surface beside the patch off 0.01"); counts.Add("FAIL surface " + style); }
            counts.Add("samples beside the patch", beside);
            counts.Add("samples beside the patch off the surface", offSurface);
            float stand = haveFace ? Vector3.Dot(patch.Front - faceHit, faceNormal) / shortest : float.NaN;
            if (showsFailed) counts.Add("why: Shows fails, " + (!haveFace ? "the oracle ray finds no face" : stand < -0.0005f ? "patch front is behind the face (buried)" : stand > 0.1f ? "patch front stands over 0.1 past the face" : "patch front on or just past the face but covered"));
            if (!haveFace) counts.Add("no face found for a patch");
            else
            {
                FaceDistances.Add(Vector3.Distance(faceHit, new Vector3(point3.x, patch.Centre.y, point3.z)) / shortest);
                counts.Add("stand-out histogram " + (Mathf.Round(Mathf.Clamp(stand, -0.5f, 1f) / 0.02f) * 0.02f).ToString("+0.00;-0.00;+0.00"));
            }
            if (!haveFace || Mathf.Abs(stand - standOut) > FaceStandTolerance) { counts.Add("FAIL stand-out"); counts.Add("FAIL stand-out " + style); }
            if (haveFace && stand < -0.0005f) counts.Add("patch front behind the face");

            // Buried back: the back of the patch lies inside the castle's solid, so it cannot be seen from the other side of a thin wall. Each sample on
            // the back plane, moved a hair forward, must be inside the solid (a ray from the other side meets the castle before the back of the patch
            // exactly when that holds; a ray started inside a thick wall would meet the patch first, so rays are not used here).
            bool comesOut = false;
            for (int i = 0; i < FaceGrid && !comesOut; i++)
                for (int j = 0; j < FaceGrid && !comesOut; j++)
                {
                    (float u, float v) = FaceSample(i, j, 1f);
                    Vector3 on = back + patch.Tangent * (u * patch.Width) + Vector3.up * (v * patch.Height) + patch.Normal * (0.003f * shortest);
                    comesOut = !castle.Inside(on, scratch);
                }
            if (comesOut) { counts.Add("FAIL back comes out"); counts.Add("FAIL back " + style); }
            return showsFailed ? HiddenBy(patch, box, start, length, shortest, castle, scratch) + ", shows " + Mathf.RoundToInt(share * 100f) + "%, front stands " + (haveFace ? stand.ToString("F3") : "n/a") + " past the face, face distance " + (haveFace ? (Vector3.Distance(faceHit, new Vector3(point3.x, patch.Centre.y, point3.z)) / shortest).ToString("F2") : "n/a") + " shortest edges, oracle face normal (" + faceNormal.x.ToString("F2") + "," + faceNormal.z.ToString("F2") + ")" : null;
        }

        // Diagnosis of a patch that fails Shows, sample by sample: the ray start lies inside a solid (named by the mesh an upward ray leaves
        // through), or a mesh is hit before the patch (named, with how far in front of the patch front it stands, in shortest edges).
        private static string HiddenBy(FacePatch patch, List<Vector3> box, float start, float length, float shortest, FaceIndex castle,
            List<(float T, Vector3 Normal)> scratch)
        {
            var reasons = new SortedDictionary<string, int>(StringComparer.Ordinal);
            void Count(string reason) { reasons.TryGetValue(reason, out int n); reasons[reason] = n + 1; }
            for (int i = 0; i < FaceGrid; i++)
                for (int j = 0; j < FaceGrid; j++)
                {
                    (float u, float v) = FaceSample(i, j, 1f);
                    Vector3 origin = patch.Front + patch.Tangent * (u * patch.Width) + Vector3.up * (v * patch.Height) + patch.Normal * start;
                    float tPatch = FirstHit(box, origin, -patch.Normal, length);
                    string blocker = castle.NearestSource(origin, -patch.Normal, length, out float tCastle);
                    if (castle.Inside(origin, scratch))
                        Count("start inside " + (castle.NearestSource(origin, Vector3.up, 3f, out _) ?? "?"));
                    else if (tCastle <= tPatch)
                        Count("blocked by " + blocker + " " + (Mathf.Round((start - tCastle) / shortest / 0.05f) * 0.05f).ToString("F2") + " in front");
                    else Count("shows");
                }
            return "hidden by [" + string.Join("; ", reasons.Select(pair => pair.Value + " " + pair.Key)) + "]";
        }

        private static void TestRim(FacePatch rim, FacePatch patch, Vector3 point3, float shortest, FaceIndex castle, string style,
            List<(float T, Vector3 Normal)> scratch, FaceCounts counts)
        {
            List<Vector3> box = BoxTriangles(rim.Part);
            bool haveFace = OracleFace(castle, new Vector3(point3.x, rim.Centre.y, point3.z), rim.Normal, shortest, scratch, out Vector3 faceHit, out Vector3 faceNormal);
            float start = RayStart(rim, haveFace, faceHit, shortest), length = start + rim.Depth + 0.05f;
            counts.Add("rims");
            int border = 0, shown = 0;
            for (int i = 0; i < FaceGrid; i++)
                for (int j = 0; j < FaceGrid; j++)
                {
                    (float u, float v) = FaceSample(i, j, 1f);
                    float across = u * rim.Width, up = v * rim.Height;
                    if (Mathf.Abs(across) <= patch.Width * 0.5f && Mathf.Abs(up) <= patch.Height * 0.5f) continue;
                    border++;
                    Vector3 origin = rim.Front + rim.Tangent * across + Vector3.up * up + rim.Normal * start;
                    float tRim = FirstHit(box, origin, -rim.Normal, length);
                    castle.Nearest(origin, -rim.Normal, length, scratch, out float tCastle, out _);
                    if (tRim < tCastle && !castle.Inside(origin, scratch)) shown++;
                }
            if (border == 0 || shown < FaceRimShows * border) { counts.Add("FAIL rim shows"); counts.Add("FAIL rim shows " + style); }
            float rimStand = haveFace ? Vector3.Dot(rim.Front - faceHit, faceNormal) : float.NaN, patchStand = haveFace ? Vector3.Dot(patch.Front - faceHit, faceNormal) : float.NaN;
            if (!haveFace || rimStand < 0f || rimStand > patchStand) { counts.Add("FAIL rim front not between face and patch front"); counts.Add("FAIL rim front " + style); }
        }

        private static void TestShard(Transform part, float blockTop, FaceIndex castle, List<(float T, Vector3 Normal)> scratch, FaceCounts counts)
        {
            counts.Add("shards");
            Mesh mesh = part.GetComponent<MeshFilter>().sharedMesh;
            Bounds b = mesh.bounds;
            Vector3 foot = part.TransformPoint(new Vector3(b.center.x, b.min.y, b.center.z));
            if (!castle.Inside(foot, scratch)) counts.Add("FAIL shard foot outside the block");
            bool pokes = false;
            foreach (Vector3 corner in new[] { b.min, b.max, new Vector3(b.min.x, b.max.y, b.min.z), new Vector3(b.max.x, b.max.y, b.min.z), new Vector3(b.min.x, b.max.y, b.max.z), new Vector3(b.max.x, b.max.y, b.max.z) })
            {
                Vector3 world = part.TransformPoint(corner);
                if (world.y > blockTop + 0.002f && castle.Inside(world, scratch)) pokes = true;
            }
            if (pokes) counts.Add("FAIL shard pokes into a roof or neighbour");
        }

        // The boards: the regular and warped fixtures, then the generated boards.
        private static IEnumerable<Sample> FaceFixtures()
        {
            foreach (bool warped in new[] { false, true })
            {
                foreach (Sample sample in Samples().Where(each => each.Name.EndsWith(warped ? "-warped" : "-regular"))) yield return sample;
                foreach (string kind in new[] { "beside", "onwalls", "tower" }) yield return StyleSample(kind, warped);
                if (!warped) { Sample plain = PlainHouseSample(); plain.Name = "plain-house-regular"; yield return plain; }
            }
        }

        // The game's irregular, stepped board from a fixed seed with wandering walls and districts of houses (every point of a small ball of the board).
        private static Sample GeneratedFaceSample(int seed)
        {
            const int walls = 14, wallPoints = 11, maximumBlocks = 4, districts = 8, districtRadius = 2;
            GridData grid = GridGenerator.Generate(new GridSettings { Seed = seed, TerrainEnabled = true }, Vector2Int.zero);
            int count = grid.Vertices.Count;
            var castle = new VertexCastleState(grid, new QuadTopology(grid), new BuildSettings(), KeepId, count / 2);
            var random = new System.Random(seed);
            for (int wall = 0; wall < walls; wall++)
            {
                int at = random.Next(count), height = random.Next(1, maximumBlocks + 1);
                for (int step = 0; step < wallPoints; step++)
                {
                    castle.ApplyEdits(Enumerable.Range(0, height).Select(level => VertexEdit.Place(new VertexAddress(at, level), BlockId, wall % 4)));
                    int[] around = castle.Topology.GetVertexNeighbors(at);
                    at = around[random.Next(around.Length)];
                }
            }
            for (int district = 0; district < districts; district++)
            {
                int centre = random.Next(count), height = random.Next(1, 4);
                var ball = new HashSet<int> { centre };
                var frontier = new List<int> { centre };
                for (int hop = 0; hop < districtRadius; hop++)
                {
                    var next = new List<int>();
                    foreach (int point in frontier)
                        foreach (int neighbour in castle.Topology.GetVertexNeighbors(point))
                            if (ball.Add(neighbour)) next.Add(neighbour);
                    frontier = next;
                }
                castle.ApplyEdits(ball.OrderBy(point => point).SelectMany(point => Enumerable.Range(0, height).Select(level => VertexEdit.Place(new VertexAddress(point, level), BlockId, district % 4))).ToList());
            }
            castle.SetBatter(GameBatter());
            return new Sample { Name = "generated-" + seed, Grid = grid, Castle = castle };
        }

        private static IEnumerable<Sample> FaceSeeds(string which)
        {
            foreach (int seed in new[] { 5, 7, 11 })
                if (which == "seeds" || which == "all" || which == "seed" + seed) yield return GeneratedFaceSample(seed);
        }

        // One board: every wall and house block, Chip and Crack, eight directions. Returns the counts.
        private static FaceCounts FaceBoard(Sample sample, DualWallModuleSet set, SiegeLookSettings look)
        {
            var counts = new FaceCounts();
            FaceDistances.Clear();
            FaceClock.Restart(); FaceDraw.Reset(); FaceFinder.Reset(); FaceTests.Reset();
            int blocksDone = 0, blocksTotal = sample.Castle.Blocks.Count();
            VertexCastleState castle = sample.Castle;
            float height = new BuildSettings().BlockHeight, standOut = look.Damage.patch_stand_out;
            DualCastleView view = BindHouseView(sample, set);
            var rig = new DamageRig(sample, view, look);
            var index = new FaceIndex();
            AddTriangles(index, view, set);
            counts.Add("castle triangles", index.Triangles);
            Dictionary<VertexAddress, HouseStyle> styles = ViewStyles(view);
            var scratch = new List<(float T, Vector3 Normal)>();
            var own = new List<Vector3>();
            var nearby = new List<Vector3>();
            var faces = new List<BlockFaceFinder.Face>();
            var skipped = new int[4];
            bool logs = Debug.unityLogger.logEnabled;
            Debug.unityLogger.logEnabled = false;
            try
            {
                foreach (VertexAddress block in castle.Blocks.Select(entry => entry.Key).OrderBy(each => each.VertexIndex).ThenBy(each => each.Level))
                {
                    if (++blocksDone % 20 == 0 && FaceProgress.Length > 0) File.AppendAllText(FaceProgress, $"{sample.Name}: block {blocksDone} of {blocksTotal}, {FaceClock.Elapsed.TotalSeconds:F0} s (draw {FaceDraw.Elapsed.TotalSeconds:F0} s, finder {FaceFinder.Elapsed.TotalSeconds:F0} s, oracle {FaceTests.Elapsed.TotalSeconds:F0} s)\n");
                    CellShape shape = castle.Classify(block);
                    if (shape != CellShape.Wall && shape != CellShape.House) { counts.Add("blocks left out: " + shape); continue; }
                    string style = shape == CellShape.Wall ? "wall" : styles.TryGetValue(block, out HouseStyle found) ? found.ToString().ToLowerInvariant() : "house";
                    counts.Add("blocks " + style);
                    Vector2 point = sample.Grid.Vertices[block.VertexIndex];
                    float shortest = float.PositiveInfinity;
                    foreach (int neighbour in castle.Topology.GetVertexNeighbors(block.VertexIndex)) shortest = Mathf.Min(shortest, Vector2.Distance(point, sample.Grid.Vertices[neighbour]));
                    float bottom = castle.GroundLevel(block.VertexIndex) * sample.Grid.TerrainLevelHeight + block.Level * height;
                    bool border = castle.Topology.IsBorderVertex(block.VertexIndex);
                    int vertex = block.VertexIndex;
                    var edgeFinder = new BlockFaceFinder((origin, direction) =>
                    {
                        if (!border) return true;
                        Vector2 inside = origin + direction * (0.05f * shortest);
                        return castle.Topology.GetVertexQuads(vertex).Any(quad => QuadMath.ContainsPoint(sample.Grid, quad, inside));
                    });
                    own.Clear(); nearby.Clear();
                    view.CollectBlockTriangles(block, own);
                    view.CollectCastleTriangles(point, 2f * shortest, nearby);
                    counts.Add("block triangles", own.Count / 3);
                    bool framed = style == "framed";
                    foreach (float dealt in new[] { FaceChip, FaceCrack })
                    {
                        bool crack = dealt == FaceCrack;
                        Quiet(() => rig.Health.Damage(block, (dealt - (1f - rig.Health.FractionAt(block))) * rig.Health.MaxHealthOf(block)));
                        float markHeight = bottom + height * (crack ? look.Damage.crack_patch_lift : look.Damage.chip_patch_lift);
                        for (int d = 0; d < FaceDirections; d++)
                        {
                            float angle = d * 360f / FaceDirections * Mathf.Deg2Rad;
                            var from = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                            rig.AttackFrom(block.VertexIndex, from);
                            string tier = crack ? "crack" : "chip";
                            counts.Add("draws " + tier);
                            // What the rule expects (the finder is asked here, never by the oracle).
                            faces.Clear();
                            Array.Clear(skipped, 0, skipped.Length);
                            FaceFinder.Start();
                            edgeFinder.Which(own, nearby, point, markHeight, from, crack, shortest, look.Damage.patch_width * shortest, faces, skipped);
                            FaceFinder.Stop();
                            counts.Add("marks expected " + tier, faces.Count);
                            counts.Add("marks skipped, no face " + tier, skipped[(int)BlockFaceFinder.Skip.NoFace]);
                            counts.Add("marks skipped, face not free " + tier, skipped[(int)BlockFaceFinder.Skip.NotFree]);
                            counts.Add("marks skipped at the board edge " + tier, skipped[(int)BlockFaceFinder.Skip.BoardEdge]);
                            foreach (BlockFaceFinder.Face expectedFace in faces)
                            {
                                bool agrees = OracleFace(index, new Vector3(point.x, markHeight, point.y), new Vector3(expectedFace.Direction.x, 0f, expectedFace.Direction.y), shortest, scratch, out Vector3 oracleHit, out _) && Vector3.Distance(oracleHit, expectedFace.Point) <= FaceSurfaceTolerance * shortest;
                                counts.Add(agrees ? "finder face = oracle ray face (within 0.01)" : "finder face differs from the oracle ray face");
                                if (!agrees && FaceDisagreements.Length < 200000) FaceDisagreements.AppendLine("DISAGREE " + sample.Name + " point " + block.VertexIndex + "@" + block.Level + " " + style + " " + tier + " ray " + Mathf.Round(Mathf.Atan2(expectedFace.Direction.y, expectedFace.Direction.x) * Mathf.Rad2Deg) + " deg: finder face at " + (Vector3.Distance(expectedFace.Point, new Vector3(point.x, markHeight, point.y)) / shortest).ToString("F3") + " shortest edges, normal (" + expectedFace.Normal.x.ToString("F2") + "," + expectedFace.Normal.y.ToString("F2") + "); oracle ray face at " + (Vector3.Distance(oracleHit, new Vector3(point.x, markHeight, point.y)) / shortest).ToString("F3") + " (0 = none)");
                            }
                            FaceDraw.Start();
                            GameObject root = rig.Draw(block);
                            FaceDraw.Stop();
                            FaceTests.Start();
                            try
                            {
                                List<MeshFilter> parts = root.GetComponentsInChildren<MeshFilter>(true).ToList();
                                var patches = new List<FacePatch>();
                                foreach (MeshFilter part in parts.Where(each => each.name == "Kiln Core patch")) patches.Add(FrameOfBox(part.transform, point));
                                counts.Add("marks drawn " + tier, patches.Count);
                                var point3 = new Vector3(point.x, 0f, point.y);
                                // The marks tested are the drawn ones that stand on a side where the rule expects a face. Today's placement also draws
                                // patches on sides with no face (it never looks); those are counted as drawn, not tested. Each expected face is matched to the
                                // drawn patch whose normal is nearest its ray; the oracle itself never sees the finder.
                                var tested = new SortedSet<int>();
                                var diagonal = new HashSet<int>();
                                foreach (BlockFaceFinder.Face expectedFace in faces)
                                {
                                    int nearest = -1;
                                    for (int p = 0; p < patches.Count; p++)
                                        if (nearest < 0 || Vector3.Dot(patches[p].Normal, new Vector3(expectedFace.Direction.x, 0f, expectedFace.Direction.y)) > Vector3.Dot(patches[nearest].Normal, new Vector3(expectedFace.Direction.x, 0f, expectedFace.Direction.y))) nearest = p;
                                    if (nearest >= 0 && tested.Add(nearest) && Vector3.Dot(patches[nearest].Normal, new Vector3(expectedFace.Direction.x, 0f, expectedFace.Direction.y)) < 0.99f) diagonal.Add(nearest);
                                }
                                foreach (int p in tested)
                                {
                                    bool axis = !diagonal.Contains(p);
                                    string detail = TestPatch(patches[p], point3, shortest, standOut, framed, index, style, tier + (axis ? ", ray along the patch axis" : ", ray 45 degrees off the patch axis"), scratch, counts);
                                    if (!axis) continue;
                                    counts.Add("AC-2 axis patches");
                                    if (detail == null) continue;
                                    counts.Add("AC-2 axis Shows fails");
                                    int[] around = castle.Topology.GetVertexNeighbors(vertex);
                                    Vector2 patchNormal = new Vector2(patches[p].Normal.x, patches[p].Normal.z);
                                    if (!sample.Name.StartsWith("generated") && FaceAxisFailures.Length < 200000)
                                        FaceAxisFailures.AppendLine("AXISFAIL " + sample.Name + " point " + block.VertexIndex + "@" + block.Level + " " + style + " " + tier + " attack " + (d * 45) + " deg, patch normal (" + patchNormal.x.ToString("F2") + "," + patchNormal.y.ToString("F2") + "), " + detail + ", neighbours occupied at this level " + around.Count(next => castle.Contains(new VertexAddress(next, block.Level))) + " of " + around.Length + ", one of them beyond the patch " + around.Any(next => Vector2.Dot((sample.Grid.Vertices[next] - point).normalized, patchNormal) > 0.7f && castle.Contains(new VertexAddress(next, block.Level))));
                                }
                                foreach (MeshFilter part in parts.Where(each => each.name == "Crack rim"))
                                {
                                    FacePatch rim = FrameOfBox(part.transform, point);
                                    int partner = Enumerable.Range(0, patches.Count).OrderBy(each => (patches[each].Centre - rim.Centre).sqrMagnitude).First();
                                    if (tested.Contains(partner)) TestRim(rim, patches[partner], point3, shortest, index, style, scratch, counts);
                                }
                                if (faces.Any(each => Vector2.Dot(each.Direction, from) > 0.99f))
                                    foreach (MeshFilter part in parts.Where(each => each.name == "Kiln Core shard")) TestShard(part.transform, bottom + height, index, scratch, counts);
                            }
                            finally { FaceTests.Stop(); UnityEngine.Object.DestroyImmediate(root); }
                        }
                    }
                    rig.Health.ResetAll();
                }
            }
            finally
            {
                Debug.unityLogger.logEnabled = logs;
                rig.Release();
                Release(view);
            }
            FaceNote = FaceDistanceNote(sample.Name, counts.Get("patches"));
            return counts;
        }

        // The lines that carry the count of marks tested; two runs must give the same ones.
        private static readonly string[] FaceCountKeys = { "blocks", "draws", "marks expected", "marks drawn", "marks skipped", "patches", "rims", "shards", "castle triangles", "block triangles" };

        private static string FaceCountLine(FaceCounts counts) =>
            string.Join("; ", counts.All.Where(pair => FaceCountKeys.Any(key => pair.Key.StartsWith(key))).Select(pair => pair.Key + "=" + pair.Value));

        private static void FaceLog(string board, FaceCounts counts)
        {
            Log.AppendLine("BOARD " + board);
            foreach (KeyValuePair<string, int> pair in counts.All)
            {
                if (pair.Key.StartsWith("sum shows")) continue;
                Log.AppendLine("  " + pair.Key + ": " + pair.Value);
            }
            int patches = counts.Get("patches");
            if (patches > 0)
            {
                Log.AppendLine($"  mean share of the patch that shows: {counts.Get("sum shows x1000") / 1000f / patches:P1}; patches failing Shows: {counts.Get("FAIL shows")} ({counts.Get("FAIL shows") / (float)patches:P1}); with no sample showing: {counts.Get("hidden (no sample shows the patch)")} ({counts.Get("hidden (no sample shows the patch)") / (float)patches:P1})");
                foreach (string style in new[] { "wall", "plaster", "stone", "framed" })
                {
                    int n = counts.Get("patches " + style);
                    if (n > 0) Log.AppendLine($"  {style}: {n} patches, fail Shows {counts.Get("FAIL shows " + style)} ({counts.Get("FAIL shows " + style) / (float)n:P1}), hidden {counts.Get("hidden " + style)}, fail stand-out {counts.Get("FAIL stand-out " + style)}, mean shows {counts.Get("sum shows x1000 " + style) / 1000f / n:P1}");
                }
            }
            bool pass = counts.All.All(pair => !pair.Key.StartsWith("FAIL ") || pair.Value == 0);
            Log.AppendLine("  VERDICT " + board + ": " + (pass ? "PASS" : "FAIL"));
            int axisPatches = counts.Get("AC-2 axis patches"), axisFails = counts.Get("AC-2 axis Shows fails");
            Log.AppendLine($"  AC-2 Shows on axis attacks: {axisPatches} patches, {axisFails} fail ({(axisPatches > 0 ? axisFails * 100f / axisPatches : 0f):F1}%) {(axisFails == 0 ? "PASS" : "FAIL")}");
        }

        /// <summary>
        /// Story 050 slice 1: run the oracle and the fixed count on the fixtures and the generated boards, on the placement the code has now, and log it to the file
        /// after <c>-validationPath</c>. A failing oracle does not throw: on the old placement it is meant to fail on the generated boards.
        /// </summary>
        public static void RunDamageFaceOnly()
        {
            Log.Clear();
            _failures = 0;
            string output = Argument("-validationPath"), which = OptionalArgument("-oracleBoards") ?? "all";
            FaceProgress = output + ".progress";
            File.WriteAllText(FaceProgress, "");
            File.WriteAllText(output + ".axis", ""); File.WriteAllText(output + ".disagree", "");
            int runs = int.Parse(OptionalArgument("-oracleRuns") ?? "1");
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output)));
            var set = UnityEditor.AssetDatabase.LoadAssetAtPath<DualWallModuleSet>(SetPath);
            set.InvalidateCache();
            SiegeLookSettings look = SiegeLookSettings.Parse(File.ReadAllText(SiegeLookPath));
            Log.AppendLine($"Story 050 slice 1 oracle {DateTime.Now:yyyy-MM-dd HH:mm}: boards {which}, runs {runs}, patch_centre {look.Damage.patch_centre}, patch_depth {look.Damage.patch_depth}, patch_stand_out {look.Damage.patch_stand_out}");
            var firstRun = new Dictionary<string, string>();
            bool same = true;
            for (int run = 1; run <= runs; run++)
            {
                Log.AppendLine("RUN " + run);
                var totals = new Dictionary<string, FaceCounts>();
                var boards = new List<Sample>();
                if (which == "fixtures" || which == "all") boards.AddRange(FaceFixtures());
                boards.AddRange(FaceSeeds(which));
                foreach (Sample sample in boards)
                {
                    FaceCounts counts = FaceBoard(sample, set, look);
                    string group = sample.Name.StartsWith("generated") ? sample.Name : sample.Name.EndsWith("-warped") ? "fixtures-warped" : "fixtures-regular";
                    if (run == 1 || run == runs) { FaceLog(sample.Name, counts); Log.AppendLine(FaceNote); }
                    string line = FaceCountLine(counts);
                    if (run == 1) firstRun[sample.Name] = line;
                    else if (!firstRun.TryGetValue(sample.Name, out string before) || before != line) { same = false; Log.AppendLine("COUNT DIFFERS on " + sample.Name + ": run 1 " + (before ?? "-") + " run " + run + " " + line); }
                    if (!totals.TryGetValue(group, out FaceCounts total)) totals.Add(group, total = new FaceCounts());
                    total.Merge(counts);
                    Log.AppendLine($"COUNT run {run} {sample.Name}: {line}");
                    File.WriteAllText(output, Log.ToString());
                    if (run == 1) { File.AppendAllText(output + ".axis", FaceAxisFailures.ToString()); File.AppendAllText(output + ".disagree", FaceDisagreements.ToString()); }
                    FaceAxisFailures.Clear(); FaceDisagreements.Clear();
                }
                foreach (KeyValuePair<string, FaceCounts> total in totals) FaceLog("GROUP " + total.Key + " (run " + run + ")", total.Value);
            }
            Log.AppendLine(runs > 1 ? "COUNT OF MARKS TESTED " + (same ? "IDENTICAL" : "DIFFERENT") + " ACROSS " + runs + " RUNS" : "COUNT RUNS: 1 (not compared)");
            File.WriteAllText(output, Log.ToString());
        }
    }
}
