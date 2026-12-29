using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CastleArchitect.Building;
using CastleArchitect.Grid;
using CastleArchitect.Siege;
using CastleArchitect.View;
using UnityEngine;

namespace CastleArchitect.DualGrid.Editor
{
    /// <summary>
    /// Story 050: the oracle for damage marks on wall and house faces (<c>production/epics/castle-architect/story-050-damage-marks-on-faces.md</c>,
    /// approach item 2) and the fixed count of marks it tests. Run with <c>-executeMethod CastleArchitect.DualGrid.Editor.WallSeamValidation.RunDamageFaceOnly</c>
    /// and <c>-validationPath</c>; optional <c>-oracleBoards fixtures|seeds|all</c>, <c>-oracleOnly name,name</c> (only those boards), <c>-oraclePoints n,n</c> (only the blocks at those grid points; <c>houses</c>: only house blocks) and <c>-oracleRuns n</c> (the count of marks tested is compared across the runs) and <c>-oracleWalls off</c> (the authored walls off: the dual-mesh fallback, AC-7).
    /// <para>
    /// The oracle does NOT call <see cref="BlockFaceFinder"/>. It reads the drawn mark boxes and the castle meshes as the castle view draws them
    /// (cells, tower columns, flares, gatehouses, access pieces and house timber; the marks are separate objects, so they are already "removed").
    /// For each patch it casts a 9 by 9 grid of rays from outside along the patch's own normal. Where it needs the face position (stand-out) it uses its own
    /// ray rule, independent of the finder: a horizontal ray from the grid point at the patch's height toward the patch's centre, taking the first
    /// outward-facing castle triangle beyond 0.02 shortest edges, with that triangle's horizontal normal. On the old axis placement that ray is the axis
    /// the old placement used. The patch's own normal is the box's forward axis, made horizontal: the placement points it out of the face (slice 2; in
    /// slice 1 it was the horizontal axis most along the vector from the grid point to the box, which a box turned to a slanted face can defeat).
    /// </para>
    /// <para>
    /// Interpretations the story leaves open, fixed here and listed in the slice report: rays start <see cref="FaceRayStart"/> shortest edges in front of
    /// the face, the free-face clearance (owner decision 2026-12-23; it was 0.30 in front of the patch front);
    /// every distance the story gives in shortest edges is measured in shortest edges of the block's point; a patch fails a check when any of its samples
    /// fails it (Shows excepted, which is a share).
    /// </para>
    /// </summary>
    public static partial class WallSeamValidation
    {
        private const int FaceGrid = 9;
        private const float FaceRayStart = 0.10f; // ray start: the free-face clearance of the rule, measured from the face
        private const float FaceShows = 0.90f, FaceShowsFramed = 0.75f, FaceRimShows = 0.5f;
        private const float FaceSurfaceTolerance = 0.01f, FaceStandTolerance = 0.01f, FaceFloating = 0.06f;
        private const float FaceNearPoint = 0.02f, FaceChip = 0.45f, FaceCrack = 0.8f, FaceParallelDegrees = 3f;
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
            private readonly List<long> _walk = new List<long>();

            // The bins a ray passes through, in order: its points a quarter of a bin apart, and where one step changes both x and z, the two bins at
            // that corner too (a diagonal ray can cross the corner of a bin between two points; story 050 found faces missed there).
            private List<long> Walk(Vector3 origin, Vector3 direction, float maxT)
            {
                _walk.Clear();
                float step = Bin * 0.25f;
                int steps = Mathf.CeilToInt(maxT / step);
                int lastX = int.MinValue, lastZ = int.MinValue;
                for (int s = 0; s <= steps; s++)
                {
                    Vector3 p = origin + direction * Mathf.Min(maxT, s * step);
                    int x = Mathf.FloorToInt(p.x / Bin), z = Mathf.FloorToInt(p.z / Bin);
                    if (x == lastX && z == lastZ) continue;
                    if (lastX != int.MinValue && x != lastX && z != lastZ) { _walk.Add(Key(x, lastZ)); _walk.Add(Key(lastX, z)); }
                    _walk.Add(Key(x, z));
                    lastX = x; lastZ = z;
                }
                return _walk;
            }

            public void Hits(Vector3 origin, Vector3 direction, float maxT, List<(float T, Vector3 Normal)> hits)
            {
                hits.Clear();
                _stamp++;
                float lowest = Mathf.Min(origin.y, origin.y + direction.y * maxT) - 1e-4f, highest = Mathf.Max(origin.y, origin.y + direction.y * maxT) + 1e-4f;
                foreach (long key in Walk(origin, direction, maxT))
                {
                    if (!_bins.TryGetValue(key, out List<int> list)) continue;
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
                foreach (long key in Walk(origin, direction, maxT))
                {
                    if (!_bins.TryGetValue(key, out List<int> list)) continue;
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

            private static readonly Vector3[] UpRays = { new Vector3(0f, 1f, 0f), new Vector3(0.37f, 0.9f, 0.21f).normalized, new Vector3(-0.29f, 0.88f, 0.38f).normalized };
            private const float CountReach = 20f;

            /// <summary>Whether a place lies inside the drawn solid: three skewed rays upward leave it through a back face, at least two of them.</summary>
            public bool Inside(Vector3 at, List<(float T, Vector3 Normal)> scratch)
            {
                int inside = 0;
                foreach (Vector3 direction in UpRays)
                    if (Nearest(at, direction, 3f, scratch, out _, out Vector3 normal) && Vector3.Dot(normal, direction) > 0f) inside++;
                return inside >= 2;
            }

            /// <summary>
            /// <see cref="Inside"/> for a place known to be behind a face (the back of a patch): where the first sides say outside, each ray instead counts
            /// every side it crosses on its way out of the castle (a leaving side +1, an entering side -1), and a positive sum means the start was inside.
            /// The count holds where solids overlap (stairs or a window frame set into a wall), where a ray from inside the wall first enters the
            /// overlapping solid. It is not used in open air: a mesh with no underside (a roof) adds +1 there.
            /// </summary>
            public bool InsideBehindFace(Vector3 at, List<(float T, Vector3 Normal)> scratch)
            {
                if (Inside(at, scratch)) return true;
                int inside = 0;
                foreach (Vector3 direction in UpRays)
                {
                    Hits(at, direction, CountReach, scratch);
                    int sum = 0;
                    foreach ((float _, Vector3 n) in scratch) sum += Vector3.Dot(n, direction) > 0f ? 1 : -1;
                    if (sum > 0) inside++;
                }
                return inside >= 2;
            }

            /// <summary>
            /// Whether a place behind a face has solid stone both ways along that face's normal: the ray out to the face and the ray farther in both first
            /// meet a side they leave a solid through. A back out in the air behind a thin wall fails it: its ray to the face enters the wall first. Added to
            /// <see cref="InsideBehindFace"/> by owner decision 2026-12-27: a surface inside a house mesh, facing down, misled the slanted upward rays.
            /// </summary>
            public bool SolidAlong(Vector3 at, Vector3 outward, List<(float T, Vector3 Normal)> scratch) =>
                Nearest(at, outward, CountReach, scratch, out _, out Vector3 near) && Vector3.Dot(near, outward) > 0f &&
                Nearest(at, -outward, CountReach, scratch, out _, out Vector3 far) && Vector3.Dot(far, -outward) > 0f;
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
            // A ray through the shared edge of two triangles (a face point on the seam between two cells) must hit one of them: the
            // barycentric tests take a hair of slack, or rounding can drop both.
            const float slack = 1e-5f;
            float u = Vector3.Dot(offset, p) * inverse;
            if (u < -slack || u > 1f + slack) return false;
            Vector3 q = Vector3.Cross(offset, e1);
            float v = Vector3.Dot(direction, q) * inverse;
            if (v < -slack || u + v > 1f + slack) return false;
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

        // The horizontal direction from the grid point toward a patch: the oracle's ray for the face behind it (class comment).
        // The face a patch stands on is the surface most of the patch covers (owner decision 2026-12-26, "From the stone"): the face ray's hit moves
        // along the face normal to the median level of the castle under a FaceGrid x FaceGrid grid over the patch, so a course groove under the patch's
        // centre is a recess behind the face and a timber beam across it a lip in front of it.
        private static Vector3 StoneLevel(FaceIndex castle, FacePatch patch, Vector3 faceHit, Vector3 faceNormal, float shortest, List<(float T, Vector3 Normal)> scratch)
        {
            var tangent = new Vector3(-faceNormal.z, 0f, faceNormal.x);
            float reach = FaceRayStart * shortest;
            var levels = new List<float>(FaceGrid * FaceGrid);
            // The grid lies over the patch itself: the face ray toward the patch's buried centre can cross the face well to one side of it.
            Vector3 under = patch.Front - faceNormal * Vector3.Dot(patch.Front - faceHit, faceNormal);
            for (int i = 0; i < FaceGrid; i++)
                for (int j = 0; j < FaceGrid; j++)
                {
                    (float u, float v) = FaceSample(i, j, 1f);
                    Vector3 origin = under + tangent * (u * patch.Width) + Vector3.up * (v * patch.Height) + faceNormal * reach;
                    if (castle.Nearest(origin, -faceNormal, reach + 0.05f * shortest, scratch, out float t, out Vector3 n) && Vector3.Dot(n, faceNormal) > 0f)
                        levels.Add(reach - t);
                }
            if (levels.Count == 0) return faceHit;
            levels.Sort();
            return faceHit + faceNormal * levels[levels.Count / 2];
        }

        private static Vector3 TowardPatch(FacePatch patch, Vector3 point3)
        {
            var toward = new Vector3(patch.Centre.x - point3.x, 0f, patch.Centre.z - point3.z);
            return toward.sqrMagnitude > 1e-10f ? toward.normalized : patch.Normal;
        }

        // The face behind a patch: the ray from the grid point toward the patch (OracleFace). Where the patch stands on a wall that runs through the grid point
        // itself (its front lies within the near-point distance and the stand-out of it), such a ray would run along inside the wall, so it starts at the
        // patch's own buried centre and goes straight out (owner decision 2026-12-27: such a wall counts as a face). Still castle triangles only.
        private static bool FaceBehind(FaceIndex castle, FacePatch patch, float y, Vector3 point3, float shortest, List<(float T, Vector3 Normal)> scratch, out Vector3 hit, out Vector3 normal)
        {
            Vector3 offset = patch.Front - point3;
            offset.y = 0f;
            if (Mathf.Abs(Vector3.Dot(offset, patch.Normal)) < (FaceNearPoint + 0.03f) * shortest)
                return OracleFace(castle, new Vector3(patch.Centre.x, y, patch.Centre.z), patch.Normal, shortest, scratch, out hit, out normal);
            return OracleFace(castle, new Vector3(point3.x, y, point3.z), TowardPatch(patch, point3), shortest, scratch, out hit, out normal);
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
        // The patches that fail a check, one short line each (board, block, tier, attack, checks failed), and the blocks with no mark (story 050 slice 3).
        private static readonly System.Text.StringBuilder FaceFailedPatches = new System.Text.StringBuilder(), FaceNoMark = new System.Text.StringBuilder();
        private const int FaceListCap = 200;
        private static int _failedPatchLines, _noMarkLines;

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

        // The window panes of the board, as corner triples (story 050, found at the look gate).
        private static readonly List<Vector3> FaceWindows = new List<Vector3>();

        // Whether a patch front lies over a window pane: any of the 9 by 9 rays through it meets one within the free-face clearance either way.
        private static bool OverWindow(FacePatch patch, float shortest)
        {
            float reach = FaceRayStart * shortest;
            for (int i = 0; i < FaceGrid; i++)
                for (int j = 0; j < FaceGrid; j++)
                {
                    (float u, float v) = FaceSample(i, j, 1f);
                    Vector3 on = patch.Front + patch.Tangent * (u * patch.Width) + Vector3.up * (v * patch.Height);
                    if (!float.IsInfinity(FirstHit(FaceWindows, on + patch.Normal * reach, -patch.Normal, 2f * reach))) return true;
                }
            return false;
        }

        private static IEnumerable<Vector3> WindowCorners(Mesh mesh)
        {
            Vector3[] vertices = mesh.vertices;
            return mesh.triangles.Select(corner => vertices[corner]);
        }

        // Planted fault for OverWindow: a patch of a crack's smallest size set on each pane must be seen as over a window.
        private static void PlantWindowPatches(FaceCounts counts)
        {
            for (int i = 0; i + 2 < FaceWindows.Count; i += 3)
            {
                Vector3 normal = Vector3.Cross(FaceWindows[i + 1] - FaceWindows[i], FaceWindows[i + 2] - FaceWindows[i]);
                if (new Vector2(normal.x, normal.z).magnitude < 0.9f * normal.magnitude || normal.sqrMagnitude < 1e-12f) continue; // the pane's edges
                normal.y = 0f;
                normal.Normalize();
                Vector3 middle = (FaceWindows[i] + FaceWindows[i + 1] + FaceWindows[i + 2]) / 3f;
                var planted = new FacePatch { Normal = normal, Tangent = new Vector3(-normal.z, 0f, normal.x), Front = middle + normal * 0.02f, Width = 0.1f, Height = 0.1f };
                counts.Add(OverWindow(planted, 1f) ? "planted patch on a window caught" : "FAIL planted patch on a window accepted");
            }
        }

        private static FacePatch FrameOfBox(Transform part, Vector2 point)
        {
            Vector3 axis = part.forward, other = part.right, scale = part.lossyScale;
            axis.y = 0f; other.y = 0f;
            axis.Normalize(); other.Normalize();
            float depth = scale.z, width = scale.x;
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
            (Mesh Mesh, string[] Materials)? keep = KeepDrawn(view); // story 049: the authored keep
            if (keep != null) index.Add(keep.Value.Mesh, "keep");
        }

        // Story 049: the corners of the keep's door and window slots, read from the keep's mesh by material (the panes of the keep).
        private static IEnumerable<Vector3> KeepOpeningCorners(DualCastleView view)
        {
            (Mesh Mesh, string[] Materials)? keep = KeepDrawn(view);
            if (keep == null) yield break;
            Vector3[] vertices = keep.Value.Mesh.vertices;
            for (int sub = 0; sub < keep.Value.Materials.Length; sub++)
                if (keep.Value.Materials[sub] == "Dual Tower door" || keep.Value.Materials[sub] == "Dual Portcullis")
                    foreach (int corner in keep.Value.Mesh.GetTriangles(sub)) yield return vertices[corner];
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
            bool haveFace = FaceBehind(castle, patch, patch.Centre.y, point3, shortest, scratch, out Vector3 faceHit, out Vector3 faceNormal);
            if (haveFace) faceHit = StoneLevel(castle, patch, faceHit, faceNormal, shortest, scratch);
            float start = RayStart(patch, haveFace, faceHit, shortest), length = start + patch.Depth + 0.05f;
            // AC-4: the patch front is parallel to the face the oracle found, within 3 degrees.
            if (haveFace && Vector3.Angle(patch.Normal, faceNormal) > FaceParallelDegrees) { counts.Add("FAIL front not parallel to the face"); counts.Add("FAIL parallel " + style); }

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

            // Sits on the face: the stand-out of the front from the stone under the patch (StoneLevel). The surface beside the patch is not tested
            // (owner decision 2026-12-27: grooves, corners and wall ends beside a patch failed 99.9% of good ones).
            float stand = haveFace ? Vector3.Dot(patch.Front - faceHit, faceNormal) / shortest : float.NaN;
            if (showsFailed) counts.Add("why: Shows fails, " + (!haveFace ? "the oracle ray finds no face" : stand < -0.0005f ? "patch front is behind the face (buried)" : stand > 0.1f ? "patch front stands over 0.1 past the face" : "patch front on or just past the face but covered"));
            if (!haveFace) counts.Add("no face found for a patch");
            else
            {
                if (!PlantingNow) FaceDistances.Add(Vector3.Distance(faceHit, new Vector3(point3.x, patch.Centre.y, point3.z)) / shortest);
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
                    comesOut = !castle.InsideBehindFace(on, scratch) && !castle.SolidAlong(on, patch.Normal, scratch);
                    if (comesOut)
                    {
                        string what = "";
                        foreach (Vector3 up in new[] { new Vector3(0f, 1f, 0f), new Vector3(0.37f, 0.9f, 0.21f).normalized, new Vector3(-0.29f, 0.88f, 0.38f).normalized })
                        {
                            string source = castle.NearestSource(on, up, 3f, out float upT);
                            castle.Nearest(on, up, 3f, scratch, out _, out Vector3 upNormal);
                            what += " | " + (source ?? "nothing") + (source == null ? "" : Vector3.Dot(upNormal, up) > 0f ? " leaving" : " entering") + " at " + (upT / shortest).ToString("F2");
                        }
                        counts.Add("why: back comes out, 3 up rays meet" + what);
                    }
                }
            // Planted fault: a back moved 0.05 past the far side of the stone behind it. Unless another solid holds that place it is in the open, and the
            // clause added to the test must not accept it. Not on a patch that is itself a planted fault (PlantPatchFaults).
            if (!PlantingNow && castle.Nearest(back + patch.Normal * (0.003f * shortest), -patch.Normal, 3f, scratch, out float farT, out Vector3 farNormal) && Vector3.Dot(farNormal, -patch.Normal) > 0f)
            {
                Vector3 beyond = back - patch.Normal * (farT + 0.05f * shortest);
                bool open = !castle.InsideBehindFace(beyond, scratch);
                counts.Add(open ? "planted back in the open" : "planted back lands in another solid");
                if (open) counts.Add(castle.SolidAlong(beyond, patch.Normal, scratch) ? "FAIL planted back in the open accepted" : "planted back in the open caught");
            }
            if (comesOut) { counts.Add("FAIL back comes out"); counts.Add("FAIL back " + style); }
            return showsFailed && !PlantingNow ? HiddenBy(patch, box, start, length, shortest, castle, scratch) + ", shows " + Mathf.RoundToInt(share * 100f) + "%, front stands " + (haveFace ? stand.ToString("F3") : "n/a") + " past the face, face distance " + (haveFace ? (Vector3.Distance(faceHit, new Vector3(point3.x, patch.Centre.y, point3.z)) / shortest).ToString("F2") : "n/a") + " shortest edges, oracle face normal (" + faceNormal.x.ToString("F2") + "," + faceNormal.z.ToString("F2") + ")" : null;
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

        private static bool OnlyHouses; // -oraclePoints houses: only the house blocks
        private static HashSet<int> OnlyPoints; // -oraclePoints 48,800: only the blocks at these grid points, for a short recheck; null = all
        private static string FaceWhere = ""; // the board, point and tier of the rim under test, for its failure line

        private static void TestRim(FacePatch rim, FacePatch patch, Vector3 point3, float shortest, FaceIndex castle, string style,
            List<(float T, Vector3 Normal)> scratch, FaceCounts counts)
        {
            List<Vector3> box = BoxTriangles(rim.Part);
            bool haveFace = FaceBehind(castle, patch, rim.Centre.y, point3, shortest, scratch, out Vector3 faceHit, out Vector3 faceNormal);
            if (haveFace) faceHit = StoneLevel(castle, patch, faceHit, faceNormal, shortest, scratch);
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
            if (border == 0 || shown < FaceRimShows * border)
            {
                counts.Add("FAIL rim shows"); counts.Add("FAIL rim shows " + style);
                NoteFailure("rim of " + FaceWhere + ": shown " + shown + " of " + border + ", rim front stands " + (haveFace ? (Vector3.Dot(rim.Front - faceHit, faceNormal) / shortest).ToString("F3") : "n/a"));
            }
            float rimStand = haveFace ? Vector3.Dot(rim.Front - faceHit, faceNormal) : float.NaN, patchStand = haveFace ? Vector3.Dot(patch.Front - faceHit, faceNormal) : float.NaN;
            if (!haveFace || rimStand < 0f || rimStand > patchStand) { counts.Add("FAIL rim front not between face and patch front"); counts.Add("FAIL rim front " + style); }
        }

        private static void TestShard(Transform part, float blockTop, FaceIndex castle, List<(float T, Vector3 Normal)> scratch, FaceCounts counts)
        {
            counts.Add("shards");
            Mesh mesh = part.GetComponent<MeshFilter>().sharedMesh;
            Bounds b = mesh.bounds;
            Vector3 foot = part.TransformPoint(new Vector3(b.center.x, b.min.y, b.center.z));
            if (!castle.InsideBehindFace(foot, scratch)) counts.Add("FAIL shard foot outside the block");
            bool pokes = false;
            foreach (Vector3 corner in new[] { b.min, b.max, new Vector3(b.min.x, b.max.y, b.min.z), new Vector3(b.max.x, b.max.y, b.min.z), new Vector3(b.min.x, b.max.y, b.max.z), new Vector3(b.max.x, b.max.y, b.max.z) })
            {
                Vector3 world = part.TransformPoint(corner);
                if (world.y > blockTop + 0.002f && castle.Inside(world, scratch))
                {
                    pokes = true;
                }
            }
            if (pokes) counts.Add("FAIL shard pokes into a roof or neighbour");
        }

        // Each face the rule expects is matched to the drawn patch nearest its face point; a drawn patch no face claims is drawn where the rule expects none.
        // Patches whose normal is more than about 8 degrees off the expected ray are the 45-degree ones (not counted for AC-2).
        private static void MatchPatches(List<BlockFaceFinder.Face> faces, List<FacePatch> patches, SortedSet<int> tested, HashSet<int> diagonal)
        {
            foreach (BlockFaceFinder.Face expectedFace in faces)
            {
                int nearest = -1;
                for (int p = 0; p < patches.Count; p++)
                    if (nearest < 0 || (patches[p].Front - expectedFace.Point).sqrMagnitude < (patches[nearest].Front - expectedFace.Point).sqrMagnitude) nearest = p;
                if (nearest >= 0 && tested.Add(nearest) && Vector3.Dot(patches[nearest].Normal, new Vector3(expectedFace.Direction.x, 0f, expectedFace.Direction.y)) < 0.99f) diagonal.Add(nearest);
            }
        }

        // One short line per failing patch or rim, in the log after its board; the first FaceListCap lines only (the counts carry the rest).
        private static void NoteFailure(string line)
        {
            if (_failedPatchLines++ < FaceListCap) FaceFailedPatches.AppendLine("  FAILED " + line);
        }

        // True while TestPatch tests a planted fault: it then adds nothing to the face distances, plants no back of its own and skips the hidden-by detail.
        private static bool PlantingNow;

        // Planted fault of RunDamageFaceOnly: the blocks of this style are left out of the selection, and the fixed count must change. Null: none dropped.
        private static string DropStyle;

        /// <summary>
        /// Story 050 approach item 5: planted faults in a copy of the placement. The drawn patch box is moved or turned as a faulty placement would put it,
        /// tested into a count of its own, and must fail at least one check (the box is put back after). The faults:
        /// stand-out 0 and stand-out -0.02 (the box moved back along its normal); a patch turned 30 degrees off the face; a ray that skips the first exit
        /// and lands on the next face out along the same ray (fact 5); a ray started at the quarter outline, which takes the first exit past the outline
        /// (fact 3). Where the outline lies at or past the real face, that ray finds the same face, so the fault cannot show there and is counted apart.
        /// The old axis placement at 0.42 is proven by slice 1's runs on the real old code (AC-2; owner decision 2026-12-28).
        /// </summary>
        private static void PlantPatchFaults(FacePatch patch, Sample sample, int vertex, Vector2 point, Vector3 point3, float shortest, float standOut, bool framed,
            FaceIndex castle, string style, List<(float T, Vector3 Normal)> scratch, FaceCounts counts)
        {
            Transform part = patch.Part;
            Vector3 position = part.position;
            Quaternion rotation = part.rotation;
            void Try(string name, Vector3 move, float turn)
            {
                part.position = position + move;
                part.rotation = Quaternion.AngleAxis(turn, Vector3.up) * rotation;
                var own = new FaceCounts();
                PlantingNow = true;
                try { TestPatch(FrameOfBox(part, point), point3, shortest, standOut, framed, castle, style, "planted", scratch, own); }
                finally { PlantingNow = false; part.position = position; part.rotation = rotation; }
                bool caught = own.All.Any(pair => pair.Key.StartsWith("FAIL ") && !pair.Key.StartsWith("FAIL planted") && pair.Value > 0);
                counts.Add(caught ? "planted " + name + " caught" : "FAIL planted " + name + " accepted");
            }
            Try("stand-out 0", -patch.Normal * (standOut * shortest), 0f);
            Try("stand-out -0.02", -patch.Normal * ((standOut + 0.02f) * shortest), 0f);
            Try("patch turned 30 degrees off the face", Vector3.zero, 30f);

            // The oracle's own face ray for this patch (FaceBehind), and the exits of the castle's solid along it.
            Vector3 offset = patch.Front - point3;
            offset.y = 0f;
            bool throughPoint = Mathf.Abs(Vector3.Dot(offset, patch.Normal)) < (FaceNearPoint + 0.03f) * shortest;
            Vector3 origin = throughPoint ? patch.Centre : new Vector3(point3.x, patch.Centre.y, point3.z), along = throughPoint ? patch.Normal : TowardPatch(patch, point3);
            castle.Hits(origin, along, 3f * shortest, scratch);
            var exits = scratch.Where(hit => hit.T >= FaceNearPoint * shortest && Vector3.Dot(hit.Normal, along) > 0f).Select(hit => hit.T).ToList();
            if (exits.Count == 0) { counts.Add("FAIL planted faults on a patch: the oracle ray finds no face"); return; }
            float first = exits[0], gone = 0.5f * shortest; // no further exit: the patch goes out into the air past the face
            float next = exits.Where(t => t > first + FaceNearPoint * shortest).DefaultIfEmpty(first + gone).First();
            Try("ray that skips the first exit", along * (next - first), 0f);

            if (throughPoint) { counts.Add("planted ray from the quarter outline: not tried on a wall through the grid point"); return; }
            float outline = QuarterOutline(sample, vertex, point, new Vector2(along.x, along.z), shortest);
            if (outline <= first) { counts.Add("planted ray from the quarter outline: outline at or past the face, same face"); return; }
            float pastOutline = exits.Where(t => t > outline).DefaultIfEmpty(outline + gone).First();
            Try("ray from the quarter outline", along * (pastOutline - first), 0f);
        }

        // How far a ray from a grid point runs inside the point's own quarters of its quads (the quarter outline, story 050 fact 3): a place is in the
        // point's quarter of a quad when the quad's corner nearest it in the quad's unit square is the point. Marched in steps of 0.005 shortest edges.
        private static float QuarterOutline(Sample sample, int vertex, Vector2 point, Vector2 direction, float shortest)
        {
            float step = 0.005f * shortest, t = 0f;
            var corners = new Vector2[4];
            while (t < 2f * shortest)
            {
                Vector2 at = point + direction * (t + step);
                bool inside = false;
                foreach (int quad in sample.Castle.Topology.GetVertexQuads(vertex))
                {
                    if (!QuadMath.ContainsPoint(sample.Grid, quad, at)) continue;
                    int[] ids = sample.Grid.Quads[quad];
                    for (int k = 0; k < 4; k++) corners[k] = sample.Grid.Vertices[ids[k]];
                    Vector2 uv = QuadMath.InverseBilinear(corners, at);
                    if (ids[QuadMath.NearestCorner(uv.x, uv.y)] == vertex) { inside = true; break; }
                }
                if (!inside) break;
                t += step;
            }
            return t;
        }

        /// <summary>
        /// Story 050 slice 3: a block with no mark at a tier from any of the eight directions. It is listed with the area of its own upright triangles that
        /// overlap the mark's height band and have open air in front (nothing within the free-face clearance, the place in front not inside the castle),
        /// in units of one chip patch. A block with none (an inner block of a house) is right to show no mark. Reported, not failed: a side with no free face
        /// is skipped by the rule (owner decision 2026-12-24); the owner judges the list.
        /// </summary>
        private static void NoMarkReport(string where, List<Vector3> own, float markHeight, float tall, float patchArea, float shortest, FaceIndex castle,
            List<(float T, Vector3 Normal)> scratch, FaceCounts counts, string style, string tier, int[] skips)
        {
            float open = 0f;
            int upright = 0, openTriangles = 0;
            for (int i = 0; i + 2 < own.Count; i += 3)
            {
                Vector3 a = own[i], b = own[i + 1], c = own[i + 2];
                Vector3 cross = Vector3.Cross(b - a, c - a);
                float area = cross.magnitude * 0.5f;
                if (area < 1e-9f) continue;
                var flat = new Vector3(cross.x, 0f, cross.z);
                if (flat.magnitude < 0.9f * cross.magnitude) continue; // upright only
                float low = Mathf.Min(a.y, Mathf.Min(b.y, c.y)), high = Mathf.Max(a.y, Mathf.Max(b.y, c.y));
                if (high < markHeight - tall * 0.5f || low > markHeight + tall * 0.5f) continue;
                upright++;
                flat.Normalize();
                Vector3 front = (a + b + c) / 3f + flat * (0.005f * shortest);
                if (castle.Inside(front, scratch) || castle.Nearest(front, flat, FaceRayStart * shortest, scratch, out _, out _)) continue;
                open += area;
                openTriangles++;
            }
            counts.Add("no mark " + style + " " + tier + ": blocks");
            if (open >= patchArea) counts.Add("no mark " + style + " " + tier + ": blocks with an open upright face of one chip patch or more");
            if (_noMarkLines++ < FaceListCap)
                FaceNoMark.AppendLine("  NO MARK " + where + " " + style + " " + tier + ": " + own.Count / 3 + " own triangles, " + upright + " upright at the mark height, " + openTriangles + " of them open in front, open area " + (open / patchArea).ToString("F2") + " chip patches; the finder skipped the 8 sides: " +
                    string.Join(", ", new[] { BlockFaceFinder.Skip.NoFace, BlockFaceFinder.Skip.NotFree, BlockFaceFinder.Skip.BoardEdge, BlockFaceFinder.Skip.NoRoom }.Where(why => skips[(int)why] > 0).Select(why => why + " " + skips[(int)why])));
        }

        // The boards: the regular and warped fixtures, then the generated boards.
        private static IEnumerable<Sample> FaceFixtures()
        {
            foreach (bool warped in new[] { false, true })
            {
                foreach (Sample sample in Samples().Where(each => each.Name.EndsWith(warped ? "-warped" : "-regular"))) yield return sample;
                foreach (string kind in new[] { "beside", "onwalls", "tower" }) yield return StyleSample(kind, warped);
                if (!warped) { Sample plain = PlainHouseSample(); plain.Name = "plain-house-regular"; yield return plain; }
                // Story 049: the authored keep at 1 and 3 storeys, alone, beside a house and facing a gate.
                foreach (Sample keep in KeepSquareSamples().Where(each => each.Name.EndsWith(warped ? "-warped" : "-regular") &&
                    (each.Name.StartsWith("keep-alone") || each.Name.StartsWith("keep-house") || each.Name.StartsWith("keep-gate"))))
                    foreach (int storeys in new[] { 1, 3 })
                    {
                        Sample staged = KeepSquareSamples().First(each => each.Name == keep.Name);
                        staged.Name = keep.Name + "-storeys" + storeys;
                        yield return staged;
                    }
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
            if (sample.Name.Contains("-storeys")) view.SetKeepLayout(KeepLayoutOf(int.Parse(sample.Name.Substring(sample.Name.IndexOf("-storeys") + 8, 1)))); // story 049
            // The finder and the oracle read the castle in the view's space and the marks in world space: they agree only while the view sits at identity.
            if (!view.transform.localToWorldMatrix.isIdentity) throw new InvalidOperationException("Story 050 oracle: the castle view's transform is not identity on " + sample.Name);
            var rig = new DamageRig(sample, view, look);
            var index = new FaceIndex();
            AddTriangles(index, view, set);
            counts.Add("castle triangles", index.Triangles);
            Dictionary<VertexAddress, HouseStyle> styles = ViewStyles(view);
            var scratch = new List<(float T, Vector3 Normal)>();
            var own = new List<Vector3>();
            var nearby = new List<Vector3>();
            var faces = new List<BlockFaceFinder.Face>();
            var skipped = new int[BlockFaceFinder.SkipCount];
            var sizes = new List<BlockFaceFinder.PatchSize>();
            var windows = new List<Vector3>();
            view.CollectWindowTriangles(windows);
            // The oracle reads the panes from the mesh itself, not from the collector the view uses.
            FaceWindows.Clear();
            if (view.HouseWindowMesh != null) FaceWindows.AddRange(WindowCorners(view.HouseWindowMesh));
            FaceWindows.AddRange(KeepOpeningCorners(view));
            counts.Add("window pane triangles", FaceWindows.Count / 3);
            var keepOpenings = new List<Vector3>();
            view.CollectKeepTriangles(castle.KeepVertex, keepOpenings, true);
            PlantWindowPatches(counts);
            bool logs = Debug.unityLogger.logEnabled;
            Debug.unityLogger.logEnabled = false;
            try
            {
                foreach (VertexAddress block in castle.Blocks.Select(entry => entry.Key).OrderBy(each => each.VertexIndex).ThenBy(each => each.Level))
                {
                    if (++blocksDone % 20 == 0 && FaceProgress.Length > 0) File.AppendAllText(FaceProgress, $"{sample.Name}: block {blocksDone} of {blocksTotal}, {FaceClock.Elapsed.TotalSeconds:F0} s (draw {FaceDraw.Elapsed.TotalSeconds:F0} s, finder {FaceFinder.Elapsed.TotalSeconds:F0} s, oracle {FaceTests.Elapsed.TotalSeconds:F0} s)\n");
                    if (OnlyPoints != null && !OnlyPoints.Contains(block.VertexIndex)) continue;
                    CellShape shape = castle.Classify(block);
                    if (OnlyHouses && shape != CellShape.House) continue;
                    bool keepBlock = shape == CellShape.Keep && view.DrawsAuthoredKeep; // story 049
                    if (shape != CellShape.Wall && shape != CellShape.House && !keepBlock) { counts.Add("blocks left out: " + shape); continue; }
                    string style = keepBlock ? "keep" : shape == CellShape.Wall ? "wall" : styles.TryGetValue(block, out HouseStyle found) ? found.ToString().ToLowerInvariant() : "house";
                    if (style == DropStyle) continue; // planted fault: one block type dropped from the selection (RunDamageFaceOnly)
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
                    }, look.Damage.patch_stand_out, look.Damage.patch_depth - look.Damage.patch_stand_out, shape == CellShape.House ? windows : keepBlock ? keepOpenings : null);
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
                        int drawnAtTier = 0;
                        var skipsAtTier = new int[skipped.Length];
                        bool patchPlanted = false, edgePlanted = false;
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
                            HealthDamageView.PatchSizes(look.Damage, crack, shape == CellShape.House || keepBlock, shortest, height, sizes);
                            float fitWidth = sizes[0].FitWidth, fitHeight = sizes[0].FitHeight;
                            edgeFinder.Which(own, nearby, point, markHeight, from, crack, shortest, sizes, faces, skipped);
                            FaceFinder.Stop();
                            for (int k = 0; k < skipped.Length; k++) skipsAtTier[k] += skipped[k];
                            counts.Add("marks expected " + tier, faces.Count);
                            counts.Add("marks skipped, no face " + tier, skipped[(int)BlockFaceFinder.Skip.NoFace]);
                            // By style, or a style whose every side is skipped passes unseen: a skipped side is no failure (story 050, found at the look gate).
                            counts.Add("sides " + style + " " + tier + " drawn", faces.Count);
                            foreach (BlockFaceFinder.Face each in faces)
                            {
                                if (sizes.Count > 1) counts.Add("sides " + style + " " + tier + " drawn at size " + sizes.FindIndex(size => size.Height == each.Size.Height && size.Rim == each.Size.Rim && size.Raise == each.Size.Raise));
                                if (Mathf.Abs(Vector2.Dot(new Vector2(each.Hit.x, each.Hit.z) - point, each.Normal)) < FaceNearPoint * shortest) counts.Add("sides " + style + " " + tier + " drawn on a wall through the grid point");
                            }
                            foreach (BlockFaceFinder.Skip why in new[] { BlockFaceFinder.Skip.NoFace, BlockFaceFinder.Skip.NotFree, BlockFaceFinder.Skip.BoardEdge, BlockFaceFinder.Skip.NoRoom })
                                counts.Add("sides " + style + " " + tier + " skipped " + why, skipped[(int)why]);
                            counts.Add("marks skipped, face not free " + tier, skipped[(int)BlockFaceFinder.Skip.NotFree]);
                            counts.Add("marks skipped at the board edge " + tier, skipped[(int)BlockFaceFinder.Skip.BoardEdge]);
                            counts.Add("marks skipped, no room on the face " + tier, skipped[(int)BlockFaceFinder.Skip.NoRoom]);
                            foreach (BlockFaceFinder.Face expectedFace in faces)
                            {
                                bool agrees = OracleFace(index, new Vector3(point.x, expectedFace.Hit.y, point.y), new Vector3(expectedFace.Direction.x, 0f, expectedFace.Direction.y), shortest, scratch, out Vector3 oracleHit, out _) && Vector3.Distance(oracleHit, expectedFace.Hit) <= FaceSurfaceTolerance * shortest;
                                counts.Add(agrees ? "finder face = oracle ray face (within 0.01)" : "finder face differs from the oracle ray face");
                                if (!agrees && FaceDisagreements.Length < 200000) FaceDisagreements.AppendLine("DISAGREE " + sample.Name + " point " + block.VertexIndex + "@" + block.Level + " " + style + " " + tier + " ray " + Mathf.Round(Mathf.Atan2(expectedFace.Direction.y, expectedFace.Direction.x) * Mathf.Rad2Deg) + " deg: finder face at " + (Vector3.Distance(expectedFace.Point, new Vector3(point.x, markHeight, point.y)) / shortest).ToString("F3") + " shortest edges (hit " + (Vector3.Distance(expectedFace.Hit, new Vector3(point.x, markHeight, point.y)) / shortest).ToString("F3") + "), normal (" + expectedFace.Normal.x.ToString("F2") + "," + expectedFace.Normal.y.ToString("F2") + "); oracle ray face at " + (Vector3.Distance(oracleHit, new Vector3(point.x, markHeight, point.y)) / shortest).ToString("F3") + " (0 = none)");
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
                                drawnAtTier += patches.Count;
                                var point3 = new Vector3(point.x, 0f, point.y);
                                // The marks tested are the drawn ones that stand on a side where the rule expects a face. The old placement also drew
                                // patches on sides with no face (it never looked); those count as drawn, not tested, and fail AC-5. Each expected face is
                                // matched to the drawn patch nearest the face point (slice 1 matched by the normal nearest the ray, which a turned patch defeats);
                                // the oracle itself never sees the finder.
                                var tested = new SortedSet<int>();
                                var diagonal = new HashSet<int>();
                                MatchPatches(faces, patches, tested, diagonal);
                                if (patches.Count > tested.Count) { counts.Add("FAIL patch drawn where the rule expects no face", patches.Count - tested.Count); counts.Add("FAIL no face " + style, patches.Count - tested.Count); }
                                foreach (int p in tested)
                                {
                                    bool axis = !diagonal.Contains(p);
                                    var failsBefore = counts.All.Where(pair => pair.Key.StartsWith("FAIL ")).ToDictionary(pair => pair.Key, pair => pair.Value);
                                    string detail = TestPatch(patches[p], point3, shortest, standOut, framed, index, style, tier + (axis ? ", ray along the patch axis" : ", ray 45 degrees off the patch axis"), scratch, counts);
                                    if (OverWindow(patches[p], shortest)) { counts.Add("FAIL patch over a window pane"); counts.Add("FAIL window " + style); }
                                    List<string> failed = counts.All.Where(pair => pair.Key.StartsWith("FAIL ") && !pair.Key.EndsWith(" " + style) && (!failsBefore.TryGetValue(pair.Key, out int was) || was != pair.Value)).Select(pair => pair.Key.Substring(5)).ToList();
                                    if (failed.Count > 0) NoteFailure(sample.Name + " point " + block.VertexIndex + "@" + block.Level + " " + style + " " + tier + " attack " + (d * 45) + " deg: " + string.Join(", ", failed));
                                    if (!axis) continue;
                                    counts.Add("AC-2 axis patches");
                                    if (detail == null) continue;
                                    counts.Add("AC-2 axis Shows fails");
                                    int[] around = castle.Topology.GetVertexNeighbors(vertex);
                                    Vector2 patchNormal = new Vector2(patches[p].Normal.x, patches[p].Normal.z);
                                    if (!sample.Name.StartsWith("generated") && FaceAxisFailures.Length < 200000)
                                        FaceAxisFailures.AppendLine("AXISFAIL " + sample.Name + " point " + block.VertexIndex + "@" + block.Level + " " + style + " " + tier + " attack " + (d * 45) + " deg, patch normal (" + patchNormal.x.ToString("F2") + "," + patchNormal.y.ToString("F2") + "), " + detail + ", neighbours occupied at this level " + around.Count(next => castle.Contains(new VertexAddress(next, block.Level))) + " of " + around.Length + ", one of them beyond the patch " + around.Any(next => Vector2.Dot((sample.Grid.Vertices[next] - point).normalized, patchNormal) > 0.7f && castle.Contains(new VertexAddress(next, block.Level))));
                                }
                                // Planted faults (approach item 5): the first patch tested on each block and tier, moved or turned as a faulty placement
                                // would put it; and once per block and tier with a side skipped at the board edge, a patch drawn on that side.
                                if (!patchPlanted && tested.Count > 0)
                                {
                                    patchPlanted = true;
                                    PlantPatchFaults(patches[tested.Min], sample, vertex, point, point3, shortest, standOut, framed, index, style, scratch, counts);
                                }
                                if (!edgePlanted && skipped[(int)BlockFaceFinder.Skip.BoardEdge] > 0)
                                {
                                    edgePlanted = true;
                                    Vector2? edgeRay = null;
                                    for (int r = 0; r < (crack ? 4 : 2) && edgeRay == null; r++)
                                    {
                                        Vector2 direction = Quaternion.Euler(0f, 0f, (crack ? 90f : 180f) * r) * (Vector3)from;
                                        if (edgeFinder.Find(own, nearby, point, markHeight + sizes[0].Raise, direction, shortest, fitWidth, fitHeight).Skipped == BlockFaceFinder.Skip.BoardEdge) edgeRay = direction;
                                    }
                                    if (edgeRay == null) counts.Add("FAIL planted board-edge patch: no board-edge side found again");
                                    else
                                    {
                                        var outward = new Vector3(edgeRay.Value.x, 0f, edgeRay.Value.y);
                                        var withEdge = new List<FacePatch>(patches) { new FacePatch { Normal = outward, Tangent = new Vector3(-outward.z, 0f, outward.x), Front = new Vector3(point.x, markHeight, point.y) + outward * (0.5f * shortest) } };
                                        var edgeTested = new SortedSet<int>();
                                        MatchPatches(faces, withEdge, edgeTested, new HashSet<int>());
                                        counts.Add(withEdge.Count > edgeTested.Count ? "planted patch at a board-edge side with no face caught" : "FAIL planted patch at a board-edge side with no face accepted");
                                    }
                                }
                                foreach (MeshFilter part in parts.Where(each => each.name == "Crack rim"))
                                {
                                    FacePatch rim = FrameOfBox(part.transform, point);
                                    int partner = Enumerable.Range(0, patches.Count).OrderBy(each => (patches[each].Centre - rim.Centre).sqrMagnitude).First();
                                    FaceWhere = sample.Name + " point " + block.VertexIndex + "@" + block.Level + " " + style + " " + tier;
                                    if (tested.Contains(partner)) TestRim(rim, patches[partner], point3, shortest, index, style, scratch, counts);
                                }
                                if (faces.Any(each => Vector2.Dot(each.Direction, from) > 0.99f))
                                    foreach (MeshFilter part in parts.Where(each => each.name == "Kiln Core shard")) TestShard(part.transform, bottom + height, index, scratch, counts);
                            }
                            finally { FaceTests.Stop(); UnityEngine.Object.DestroyImmediate(root); }
                        }
                        if (drawnAtTier == 0)
                        {
                            float chipTall = height * look.Damage.chip_patch_height;
                            NoMarkReport(sample.Name + " point " + block.VertexIndex + "@" + block.Level, own, markHeight, chipTall, look.Damage.patch_width * shortest * chipTall, shortest, index, scratch, counts, style, crack ? "crack" : "chip", skipsAtTier);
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
            var authored = UnityEditor.AssetDatabase.LoadAssetAtPath<DualWallModuleSet>(SetPath);
            authored.InvalidateCache();
            // AC-7: with the authored walls off the view draws the dual-mesh fallback, as story 048's walls-off check does.
            bool wallsOff = OptionalArgument("-oracleWalls") == "off";
            DualWallModuleSet set = wallsOff ? Clone(authored, (code, top, mesh) => mesh, false) : authored;
            SiegeLookSettings look = SiegeLookSettings.Parse(File.ReadAllText(SiegeLookPath));
            Log.AppendLine($"Story 050 oracle {DateTime.Now:yyyy-MM-dd HH:mm}: boards {which}, runs {runs}, authored walls {(wallsOff ? "OFF (dual-mesh fallback)" : "on")}, patch_centre {look.Damage.patch_centre}, patch_depth {look.Damage.patch_depth}, patch_stand_out {look.Damage.patch_stand_out}");
            bool dropTried = false;
            try
            {
                var firstRun = new Dictionary<string, string>();
                bool same = true;
                for (int run = 1; run <= runs; run++)
                {
                    Log.AppendLine("RUN " + run);
                    var totals = new Dictionary<string, FaceCounts>();
                    var boards = new List<Sample>();
                    if (which == "fixtures" || which == "all") boards.AddRange(FaceFixtures());
                    boards.AddRange(FaceSeeds(which));
                    string points = OptionalArgument("-oraclePoints");
                    OnlyHouses = points == "houses";
                    OnlyPoints = string.IsNullOrEmpty(points) || OnlyHouses ? null : new HashSet<int>(points.Split(',').Select(int.Parse));
                    string only = OptionalArgument("-oracleOnly");
                    if (!string.IsNullOrEmpty(only)) { var names = new HashSet<string>(only.Split(',')); boards.RemoveAll(each => !names.Contains(each.Name)); }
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
                        if (run == 1 || run == runs)
                        {
                            Log.AppendLine($"FAILED PATCHES on {sample.Name}: {_failedPatchLines}{(_failedPatchLines > FaceListCap ? $" (the first {FaceListCap} listed)" : "")}");
                            Log.Append(FaceFailedPatches);
                            Log.AppendLine($"NO MARK on {sample.Name}: {_noMarkLines} block tiers{(_noMarkLines > FaceListCap ? $" (the first {FaceListCap} listed)" : "")}");
                            Log.Append(FaceNoMark);
                        }
                        if (run == 1) { File.AppendAllText(output + ".axis", FaceAxisFailures.ToString()); File.AppendAllText(output + ".disagree", FaceDisagreements.ToString()); }
                        FaceAxisFailures.Clear(); FaceDisagreements.Clear(); FaceFailedPatches.Clear(); FaceNoMark.Clear();
                        _failedPatchLines = 0; _noMarkLines = 0;
                        // Planted fault (approach item 5): one block type dropped from the selection must change the fixed count. Tried once, on the first
                        // fixture with two styles or more, dropping its style with the fewest blocks; a run with no such fixture says so.
                        if (run == 1 && !dropTried && !sample.Name.StartsWith("generated"))
                        {
                            List<KeyValuePair<string, int>> styleCounts = counts.All.Where(pair => pair.Key.StartsWith("blocks ") && !pair.Key.StartsWith("blocks left out") && pair.Value > 0).ToList();
                            if (styleCounts.Count >= 2)
                            {
                                dropTried = true;
                                string drop = styleCounts.OrderBy(pair => pair.Value).First().Key.Substring("blocks ".Length);
                                DropStyle = drop;
                                string dropped;
                                try { dropped = FaceCountLine(FaceBoard(sample, set, look)); }
                                finally { DropStyle = null; FaceAxisFailures.Clear(); FaceDisagreements.Clear(); FaceFailedPatches.Clear(); FaceNoMark.Clear(); _failedPatchLines = 0; _noMarkLines = 0; }
                                Log.AppendLine($"PLANTED block type dropped from the selection ({drop} on {sample.Name}): count {(dropped != line ? "changed, caught" : "UNCHANGED, FAIL")}: {dropped}");
                            }
                        }
                    }
                    foreach (KeyValuePair<string, FaceCounts> total in totals) FaceLog("GROUP " + total.Key + " (run " + run + ")", total.Value);
                }
                if (!dropTried) Log.AppendLine("PLANTED block type dropped from the selection: NOT RUN (no fixture board with two styles in this run)");
                Log.AppendLine(runs > 1 ? "COUNT OF MARKS TESTED " + (same ? "IDENTICAL" : "DIFFERENT") + " ACROSS " + runs + " RUNS" : "COUNT RUNS: 1 (not compared)");
                File.WriteAllText(output, Log.ToString());
            }
            finally { if (wallsOff) UnityEngine.Object.DestroyImmediate(set); }
        }
    }
}
