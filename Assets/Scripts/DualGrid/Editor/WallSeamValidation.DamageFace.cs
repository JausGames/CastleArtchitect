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
    /// and <c>-validationPath</c>; optional <c>-oracleBoards fixtures|seeds|all</c>, <c>-oracleOnly name,name</c> (only those boards), <c>-oraclePoints n,n</c> (only the blocks at those grid points; <c>houses</c>: only house blocks) and <c>-oracleRuns n</c> (the count of marks tested is compared across the runs).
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

            /// <summary>TEMPORARY (story 050 diagnosis): the hits of a ray tested against every triangle, nearest first, as "t leaving|entering source".</summary>
            public string AllHitsNote(Vector3 origin, Vector3 direction, float maxT, float shortest)
            {
                var all = new List<(float T, bool Leaving, string Source)>();
                for (int id = 0; id < _tris.Count / 3; id++)
                    if (Triangle(_tris[id * 3], _tris[id * 3 + 1], _tris[id * 3 + 2], origin, direction, maxT, out float t, out Vector3 n))
                        all.Add((t, Vector3.Dot(n, direction) > 0f, _source[id]));
                all.Sort((a, b) => a.T.CompareTo(b.T));
                return string.Join("; ", all.Take(6).Select(h => (h.T / shortest).ToString("F3") + (h.Leaving ? " out " : " in ") + h.Source));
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
        private static string LastLevels = "";

        // TEMPORARY (story 050 diagnosis): the StoneLevel grid cast against the triangles the finder was given, from the centre hit.
        private static string NearbyLevels(List<Vector3> triangles, FacePatch patch, Vector3 faceHit, Vector3 faceNormal, float shortest)
        {
            var tangent = new Vector3(-faceNormal.z, 0f, faceNormal.x);
            float reach = FaceRayStart * shortest;
            var levels = new List<float>();
            int misses = 0;
            for (int i = 0; i < FaceGrid; i++)
                for (int j = 0; j < FaceGrid; j++)
                {
                    (float u, float v) = FaceSample(i, j, 1f);
                    Vector3 origin = faceHit + tangent * (u * patch.Width) + Vector3.up * (v * patch.Height) + faceNormal * reach;
                    float best = float.PositiveInfinity; Vector3 bestN = Vector3.zero;
                    for (int k = 0; k + 2 < triangles.Count; k += 3)
                        if (Triangle(triangles[k], triangles[k + 1], triangles[k + 2], origin, -faceNormal, reach + 0.05f * shortest, out float t, out Vector3 n) && t < best) { best = t; bestN = n; }
                    if (float.IsInfinity(best) || Vector3.Dot(bestN, faceNormal) <= 0f) { misses++; continue; }
                    levels.Add(reach - best);
                }
            if (levels.Count == 0) return "none";
            levels.Sort();
            return levels.Count + " (" + misses + " missed) [" + string.Join(" ", new[] { 0, levels.Count / 4, levels.Count / 2, levels.Count * 3 / 4, levels.Count - 1 }.Select(k => (levels[k] / shortest).ToString("F3"))) + "]";
        }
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
            LastLevels = levels.Count + " [" + string.Join(" ", new[] { 0, levels.Count / 4, levels.Count / 2, levels.Count * 3 / 4, levels.Count - 1 }.Select(k => (levels[k] / shortest).ToString("F3"))) + "]"; // TEMPORARY diagnosis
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
        // Slice 2 diagnosis: what makes a face not free (".notfree"), and which checks each failing patch fails (".fails").
        private static readonly System.Text.StringBuilder FaceNotFree = new System.Text.StringBuilder(), FacePatchFails = new System.Text.StringBuilder();

        private static int _profiles;
        // Diagnosis: the floating samples of the patch TestPatch saw last.
        private static readonly System.Text.StringBuilder FloatDetail = new System.Text.StringBuilder();
        private static string LastFloatNote = "";

        // The kind of mesh a FaceIndex source names: its first word ("cell", "towers", "batters", "gatehouses", "accessObjects", "house").
        private static string SourceKind(string source) => source == null ? "nothing" : source.Split(' ')[0];

        // Diagnosis of the sides the finder skipped as not free: for each, the 3 by 3 free-check samples over the patch, what each one meets first
        // within the clearance (or that it starts inside a solid), counted by row of the patch (v = -0.5 bottom, 0 middle, 0.5 top).
        private static void DiagnoseNotFree(BlockFaceFinder finder, List<Vector3> own, List<Vector3> nearby, Vector2 point, float markHeight, Vector2 from,
            bool crack, float shortest, float width, float tall, FaceIndex index, List<(float T, Vector3 Normal)> scratch, FaceCounts counts, string where)
        {
            int rays = crack ? 4 : 2;
            for (int r = 0; r < rays; r++)
            {
                Vector2 direction = Quaternion.Euler(0f, 0f, (crack ? 90f : 180f) * r) * (Vector3)from;
                BlockFaceFinder.Found found = finder.Find(own, nearby, point, markHeight, direction, shortest, width, tall);
                if (found.Skipped != BlockFaceFinder.Skip.NotFree) continue;
                var normal = new Vector3(found.Face.Normal.x, 0f, found.Face.Normal.y);
                var across = new Vector3(-found.Face.Normal.y, 0f, found.Face.Normal.x);
                var line = new System.Text.StringBuilder();
                for (int j = 0; j < BlockFaceFinder.FreeSamples; j++)
                    for (int i = 0; i < BlockFaceFinder.FreeSamples; i++)
                    {
                        float u = (float)i / (BlockFaceFinder.FreeSamples - 1) - 0.5f, v = (float)j / (BlockFaceFinder.FreeSamples - 1) - 0.5f;
                        Vector3 start = found.Face.Point + across * (u * width) + Vector3.up * (v * tall) + normal * (BlockFaceFinder.FreeStart * shortest);
                        string verdict;
                        if (index.Inside(start, scratch)) verdict = "starts inside " + SourceKind(index.NearestSource(start, Vector3.up, 3f, out _));
                        else
                        {
                            string blocker = index.NearestSource(start, normal, (BlockFaceFinder.FreeReach - BlockFaceFinder.FreeStart) * shortest, out float t);
                            verdict = blocker == null ? "clear" : "meets " + SourceKind(blocker) + " at " + (Mathf.Round((t / shortest + BlockFaceFinder.FreeStart) / 0.01f) * 0.01f).ToString("F2");
                        }
                        counts.Add("not free sample v=" + v.ToString("+0.0;-0.0;0.0") + " " + System.Text.RegularExpressions.Regex.Replace(verdict, " at .*", ""));
                        line.Append(" [" + u.ToString("+0.0;-0.0;0.0") + "," + v.ToString("+0.0;-0.0;0.0") + "] " + verdict + ";");
                    }
                // The block's own face along this ray at every twentieth of the block height, from its bottom (the first 60 sides only).
                string profile = "";
                if (_profiles++ < 60)
                {
                    var steps = new List<string>();
                    for (int k = -10; k <= 10; k++)
                    {
                        float h = markHeight + k * 0.05f * tall / (crack ? 0.6f : 0.3f);
                        BlockFaceFinder.Found at = finder.Find(own, nearby, point, h, direction, shortest, 0f, 0f);
                        steps.Add(at.Skipped == BlockFaceFinder.Skip.NoFace || at.Skipped == BlockFaceFinder.Skip.BoardEdge ? "-" : (Vector3.Distance(at.Face.Point, new Vector3(point.x, h, point.y)) / shortest).ToString("F3"));
                    }
                    profile = " PROFILE (mark height -0.5 to +0.5 block in 0.05 steps): " + string.Join(" ", steps);
                }
                if (FaceNotFree.Length < 400000) FaceNotFree.AppendLine("NOTFREE " + where + " ray " + Mathf.Round(Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg) + " deg, face at " + (Vector3.Distance(found.Face.Point, new Vector3(point.x, markHeight, point.y)) / shortest).ToString("F3") + ", normal (" + found.Face.Normal.x.ToString("F2") + "," + found.Face.Normal.y.ToString("F2") + "):" + line + profile);
            }
        }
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
                        if (tCastle - tPatch > FaceFloating * shortest) { floating++; if (FloatDetail.Length < 600) FloatDetail.Append(" [" + u.ToString("+0.00;-0.00;0.00") + "," + v.ToString("+0.00;-0.00;0.00") + "] castle " + (float.IsInfinity(tCastle) ? "none" : ((tCastle - tPatch) / shortest).ToString("F3")) + " behind the front;"); }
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
            LastFloatNote = FloatDetail.Length > 0 ? ", floating samples (of " + shown + " shown):" + FloatDetail : ""; FloatDetail.Clear();

            // Sits on the face: the stand-out of the front from the stone under the patch (StoneLevel). The surface beside the patch is not tested
            // (owner decision 2026-12-27: grooves, corners and wall ends beside a patch failed 99.9% of good ones).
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
                        // TEMPORARY (story 050 diagnosis)
                        if (FacePatchFails.Length < 400000)
                            FacePatchFails.AppendLine("BACKRAY sample " + i + "," + j + " back to face: " + castle.AllHitsNote(on, patch.Normal, patch.Depth + 0.05f, shortest) + " | farther in: " + castle.AllHitsNote(on, -patch.Normal, 2f, shortest) +
                                " | up: " + castle.AllHitsNote(on, Vector3.up, 3f, shortest) + " | up 2: " + castle.AllHitsNote(on, new Vector3(0.37f, 0.9f, 0.21f).normalized, 3f, shortest) +
                                " | up 3: " + castle.AllHitsNote(on, new Vector3(-0.29f, 0.88f, 0.38f).normalized, 3f, shortest) + " | down: " + castle.AllHitsNote(on, Vector3.down, 3f, shortest));
                    }
                }
            // Planted fault: a back moved 0.05 past the far side of the stone behind it. Unless another solid holds that place it is in the open, and the
            // clause added to the test must not accept it.
            if (castle.Nearest(back + patch.Normal * (0.003f * shortest), -patch.Normal, 3f, scratch, out float farT, out Vector3 farNormal) && Vector3.Dot(farNormal, -patch.Normal) > 0f)
            {
                Vector3 beyond = back - patch.Normal * (farT + 0.05f * shortest);
                bool open = !castle.InsideBehindFace(beyond, scratch);
                counts.Add(open ? "planted back in the open" : "planted back lands in another solid");
                if (open) counts.Add(castle.SolidAlong(beyond, patch.Normal, scratch) ? "FAIL planted back in the open accepted" : "planted back in the open caught");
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

        // TEMPORARY (story 050 diagnosis): how far the finder's own face point for the patch stands off the oracle's face, and its room behind.
        private static string ExpectedNote(List<BlockFaceFinder.Face> faces, FacePatch patch, Vector3 oracleHit, Vector3 oracleNormal, float shortest)
        {
            BlockFaceFinder.Face near = faces.OrderBy(each => (new Vector3(each.Point.x, patch.Front.y, each.Point.z) - patch.Front).sqrMagnitude).First();
            return ", finder point stands " + (Vector3.Dot(near.Point - oracleHit, oracleNormal) / shortest).ToString("F3") + " off the oracle face, room " + (near.Room / shortest).ToString("F3");
        }

        private static int _rimRays;
        private static bool OnlyHouses; // -oraclePoints houses: only the house blocks
        private static HashSet<int> OnlyPoints; // -oraclePoints 48,800: only the blocks at these grid points, for a short recheck; null = all
        private static string FaceWhere = ""; // TEMPORARY (story 050 diagnosis): the board, point and tier of the rim under test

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
                var covers = new SortedDictionary<string, int>(StringComparer.Ordinal);
                for (int i = 0; i < FaceGrid; i++)
                    for (int j = 0; j < FaceGrid; j++)
                    {
                        (float u, float v) = FaceSample(i, j, 1f);
                        float across = u * rim.Width, up = v * rim.Height;
                        if (Mathf.Abs(across) <= patch.Width * 0.5f && Mathf.Abs(up) <= patch.Height * 0.5f) continue;
                        Vector3 origin = rim.Front + rim.Tangent * across + Vector3.up * up + rim.Normal * start;
                        float tRim = FirstHit(box, origin, -rim.Normal, length);
                        string source = castle.NearestSource(origin, -rim.Normal, length, out float tCastle);
                        string key = tRim < tCastle ? (castle.Inside(origin, scratch) ? "start inside" : "shows") : (source ?? "?") + " " + ((start - tCastle) / shortest).ToString("F3") + " in front, rim " + (float.IsInfinity(tRim) ? "missed" : ((start - tRim) / shortest).ToString("F3")) + " at u " + (across / rim.Width).ToString("F2") + " v " + (up / rim.Height).ToString("F2");
                        covers.TryGetValue(key, out int n); covers[key] = n + 1;
                    }
                if (FacePatchFails.Length < 400000)
                    FacePatchFails.AppendLine("RIMFAIL " + FaceWhere + ": shown " + shown + " of " + border + ", rim front stands " + (haveFace ? (Vector3.Dot(rim.Front - faceHit, faceNormal) / shortest).ToString("F3") : "n/a") + "; " + string.Join("; ", covers.Select(pair => pair.Value + " " + pair.Key)));
            }
            if ((border == 0 || shown < FaceRimShows * border) && _rimRays++ < 30)
            {
                // TEMPORARY (story 050 diagnosis): every hit along the face ray and along the rays at the middle of the rim's top row and left column.
                Vector3 top = rim.Front + Vector3.up * (rim.Height * 0.44f) + rim.Normal * start, left = rim.Front - rim.Tangent * (rim.Width * 0.44f) + rim.Normal * start;
                FacePatchFails.AppendLine("  RIMRAY face from point: " + castle.AllHitsNote(new Vector3(point3.x, rim.Centre.y, point3.z), TowardPatch(patch, point3), 4f, shortest) +
                    " | rim front at t " + (Vector3.Dot(rim.Front - new Vector3(point3.x, rim.Centre.y, point3.z), TowardPatch(patch, point3)) / shortest).ToString("F3") +
                    " | top row from rim front +" + (start / shortest).ToString("F3") + ": " + castle.AllHitsNote(top, -rim.Normal, length, shortest) +
                    " | left column: " + castle.AllHitsNote(left, -rim.Normal, length, shortest) + " | rim normal " + rim.Normal.ToString("F3") + " face normal " + faceNormal.ToString("F3") +
                    " | rim size " + (rim.Width / shortest).ToString("F3") + "x" + (rim.Height / shortest).ToString("F3") + " patch " + (patch.Width / shortest).ToString("F3") + "x" + (patch.Height / shortest).ToString("F3"));
            }
            float rimStand = haveFace ? Vector3.Dot(rim.Front - faceHit, faceNormal) : float.NaN, patchStand = haveFace ? Vector3.Dot(patch.Front - faceHit, faceNormal) : float.NaN;
            if (!haveFace || rimStand < 0f || rimStand > patchStand) { counts.Add("FAIL rim front not between face and patch front"); counts.Add("FAIL rim front " + style); }
        }

        private static void TestShard(Transform part, float blockTop, FaceIndex castle, List<(float T, Vector3 Normal)> scratch, FaceCounts counts, List<Vector3> nearby, float shortest)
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
                    // TEMPORARY (story 050 diagnosis)
                    if (FacePatchFails.Length < 800000)
                        FacePatchFails.AppendLine("SHARDFAIL " + FaceWhere + ": corner " + (world.y - blockTop).ToString("F3") + " over the block top; up: " + castle.AllHitsNote(world, Vector3.up, 2f, 1f) +
                            " | down: " + castle.AllHitsNote(world, Vector3.down, 2f, 1f) + " | +x: " + castle.AllHitsNote(world, Vector3.right, 2f, 1f) + " | -x: " + castle.AllHitsNote(world, Vector3.left, 2f, 1f) +
                            " | +z: " + castle.AllHitsNote(world, Vector3.forward, 2f, 1f) + " | view InsideOf(3 shortest) " + BlockFaceFinder.InsideOf(nearby, world, 3f * shortest) +
                            " InsideOf(3) " + BlockFaceFinder.InsideOf(nearby, world, 3f) + ", shortest " + shortest.ToString("F3") + ", nearby triangles " + nearby.Count / 3 + ", corner (" + world.x.ToString("F3") + "," + world.y.ToString("F3") + "," + world.z.ToString("F3") + "), shard at " + part.position.ToString("F3") + " local " + part.localPosition.ToString("F3") + " parent " + part.parent.position.ToString("F3"));
                }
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
            counts.Add("window pane triangles", FaceWindows.Count / 3);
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
                    }, look.Damage.patch_stand_out, look.Damage.patch_depth - look.Damage.patch_stand_out, shape == CellShape.House ? windows : null);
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
                            HealthDamageView.PatchSizes(look.Damage, crack, shape == CellShape.House, shortest, height, sizes);
                            float fitWidth = sizes[0].FitWidth, fitHeight = sizes[0].FitHeight;
                            edgeFinder.Which(own, nearby, point, markHeight, from, crack, shortest, sizes, faces, skipped);
                            FaceFinder.Stop();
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
                            if (style != "wall" && FacePatchFails.Length < 400000)
                                FacePatchFails.AppendLine("SIDES " + sample.Name + " point " + block.VertexIndex + "@" + block.Level + " " + style + " " + tier + " attack " + (d * 45) + " shortest " + shortest.ToString("F3") + " fit " + fitWidth.ToString("F3") + "x" + fitHeight.ToString("F3") + " own triangles " + own.Count / 3 + ": drawn " + faces.Count + ", no face " + skipped[(int)BlockFaceFinder.Skip.NoFace] + ", not free " + skipped[(int)BlockFaceFinder.Skip.NotFree] + ", no room " + skipped[(int)BlockFaceFinder.Skip.NoRoom] +
                                    " | ray toward the attack: " + index.AllHitsNote(new Vector3(point.x, markHeight, point.y), new Vector3(from.x, 0f, from.y), 2f * shortest, shortest));
                            counts.Add("marks skipped, face not free " + tier, skipped[(int)BlockFaceFinder.Skip.NotFree]);
                            counts.Add("marks skipped at the board edge " + tier, skipped[(int)BlockFaceFinder.Skip.BoardEdge]);
                            counts.Add("marks skipped, no room on the face " + tier, skipped[(int)BlockFaceFinder.Skip.NoRoom]);
                            if (skipped[(int)BlockFaceFinder.Skip.NotFree] > 0)
                                DiagnoseNotFree(edgeFinder, own, nearby, point, markHeight, from, crack, shortest, look.Damage.patch_width * shortest,
                                    height * (crack ? look.Damage.crack_patch_height : look.Damage.chip_patch_height), index, scratch, counts,
                                    sample.Name + " point " + block.VertexIndex + "@" + block.Level + " " + style + " " + tier + " attack " + (d * 45) + " deg");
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
                                var point3 = new Vector3(point.x, 0f, point.y);
                                // The marks tested are the drawn ones that stand on a side where the rule expects a face. The old placement also drew
                                // patches on sides with no face (it never looked); those count as drawn, not tested, and fail AC-5. Each expected face is
                                // matched to the drawn patch nearest the face point (slice 1 matched by the normal nearest the ray, which a turned patch defeats);
                                // the oracle itself never sees the finder.
                                var tested = new SortedSet<int>();
                                var diagonal = new HashSet<int>();
                                foreach (BlockFaceFinder.Face expectedFace in faces)
                                {
                                    int nearest = -1;
                                    for (int p = 0; p < patches.Count; p++)
                                        if (nearest < 0 || (patches[p].Front - expectedFace.Point).sqrMagnitude < (patches[nearest].Front - expectedFace.Point).sqrMagnitude) nearest = p;
                                    if (nearest >= 0 && tested.Add(nearest) && Vector3.Dot(patches[nearest].Normal, new Vector3(expectedFace.Direction.x, 0f, expectedFace.Direction.y)) < 0.99f) diagonal.Add(nearest);
                                }
                                if (patches.Count > tested.Count) { counts.Add("FAIL patch drawn where the rule expects no face", patches.Count - tested.Count); counts.Add("FAIL no face " + style, patches.Count - tested.Count); }
                                foreach (int p in tested)
                                {
                                    bool axis = !diagonal.Contains(p);
                                    var failsBefore = counts.All.Where(pair => pair.Key.StartsWith("FAIL ")).ToDictionary(pair => pair.Key, pair => pair.Value);
                                    string detail = TestPatch(patches[p], point3, shortest, standOut, framed, index, style, tier + (axis ? ", ray along the patch axis" : ", ray 45 degrees off the patch axis"), scratch, counts);
                                    if (OverWindow(patches[p], shortest)) { counts.Add("FAIL patch over a window pane"); counts.Add("FAIL window " + style); }
                                    List<string> failed = counts.All.Where(pair => pair.Key.StartsWith("FAIL ") && !pair.Key.EndsWith(" " + style) && (!failsBefore.TryGetValue(pair.Key, out int was) || was != pair.Value)).Select(pair => pair.Key.Substring(5)).ToList();
                                    if (failed.Count > 0 && FacePatchFails.Length < 400000)
                                    {
                                        bool haveFace = FaceBehind(index, patches[p], patches[p].Centre.y, point3, shortest, scratch, out Vector3 oracleHit, out Vector3 oracleNormal);
                                        string levelNote = "";
                                        if (haveFace) { Vector3 centreHit = oracleHit; oracleHit = StoneLevel(index, patches[p], oracleHit, oracleNormal, shortest, scratch); levelNote = ", stone level " + (Vector3.Dot(oracleHit - centreHit, oracleNormal) / shortest).ToString("F3") + " past the centre hit, levels " + LastLevels + ", finder input levels " + NearbyLevels(nearby, patches[p], centreHit, oracleNormal, shortest) + ", finder fit size " + (fitWidth / shortest).ToString("F3") + " drawn " + (patches[p].Width / shortest).ToString("F3") + "x" + (patches[p].Height / shortest).ToString("F3");
                                            if (faces.Count > 0)
                                            {
                                                BlockFaceFinder.Face nearFace = faces.OrderBy(each => (new Vector3(each.Point.x, patches[p].Front.y, each.Point.z) - patches[p].Front).sqrMagnitude).First();
                                                var tangentNote = new Vector3(-oracleNormal.z, 0f, oracleNormal.x);
                                                levelNote += ", finder face offset across " + (Vector3.Dot(nearFace.Point - centreHit, tangentNote) / shortest).ToString("F3") + " up " + ((nearFace.Point.y - centreHit.y) / shortest).ToString("F3") +
                                                    ", levels at the finder face " + NearbyLevels(nearby, patches[p], nearFace.Point, oracleNormal, shortest) + ", finder face normal " + nearFace.Normal.ToString("F3") + " faces " + faces.Count;
                                            }
                                        }
                                        FacePatchFails.AppendLine("PATCHFAIL " + sample.Name + " point " + block.VertexIndex + "@" + block.Level + " " + style + " " + tier + " attack " + (d * 45) + " deg: " + string.Join(", ", failed) +
                                            "; patch normal (" + patches[p].Normal.x.ToString("F2") + "," + patches[p].Normal.z.ToString("F2") + ") oracle face " + (haveFace ? "at " + (Vector3.Distance(oracleHit, new Vector3(point.x, patches[p].Centre.y, point.y)) / shortest).ToString("F3") + " normal (" + oracleNormal.x.ToString("F2") + "," + oracleNormal.z.ToString("F2") + ") angle " + Vector3.Angle(patches[p].Normal, oracleNormal).ToString("F1") + ", front stands " + (Vector3.Dot(patches[p].Front - oracleHit, oracleNormal) / shortest).ToString("F3") : "none") +
                                            ", depth " + (patches[p].Depth / shortest).ToString("F2") + LastFloatNote + (detail != null ? ", " + detail : "") +
                                            (haveFace && faces.Count > 0 ? ExpectedNote(faces, patches[p], oracleHit, oracleNormal, shortest) : "") + levelNote);
                                    if (failed.Count > 0 && FacePatchFails.Length < 400000 && (failed.Contains("stand-out") || failed.Contains("front not parallel to the face")))
                                    {
                                        Vector3 rayFrom = new Vector3(point.x, patches[p].Centre.y, point.y), rayAlong = TowardPatch(patches[p], point3);
                                        index.Hits(rayFrom, rayAlong, 3f * shortest, scratch);
                                        FacePatchFails.AppendLine("  RAY from (" + rayFrom.x.ToString("F3") + "," + rayFrom.y.ToString("F3") + "," + rayFrom.z.ToString("F3") + ") along (" + rayAlong.x.ToString("F3") + "," + rayAlong.z.ToString("F3") + "), patch centre (" + patches[p].Centre.x.ToString("F3") + "," + patches[p].Centre.y.ToString("F3") + "," + patches[p].Centre.z.ToString("F3") + "); bins: " +
                                            string.Join("; ", scratch.Take(6).Select(h => (h.T / shortest).ToString("F3") + (Vector3.Dot(h.Normal, rayAlong) > 0f ? " out" : " in"))) + " | all: " + index.AllHitsNote(rayFrom, rayAlong, 3f * shortest, shortest));
                                    }
                                    }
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
                                    FaceWhere = sample.Name + " point " + block.VertexIndex + "@" + block.Level + " " + style + " " + tier;
                                    if (tested.Contains(partner)) TestRim(rim, patches[partner], point3, shortest, index, style, scratch, counts);
                                }
                                if (faces.Any(each => Vector2.Dot(each.Direction, from) > 0.99f))
                                    foreach (MeshFilter part in parts.Where(each => each.name == "Kiln Core shard")) TestShard(part.transform, bottom + height, index, scratch, counts, nearby, shortest);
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
            File.WriteAllText(output + ".axis", ""); File.WriteAllText(output + ".disagree", ""); File.WriteAllText(output + ".notfree", ""); File.WriteAllText(output + ".fails", "");
            int runs = int.Parse(OptionalArgument("-oracleRuns") ?? "1");
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output)));
            var set = UnityEditor.AssetDatabase.LoadAssetAtPath<DualWallModuleSet>(SetPath);
            set.InvalidateCache();
            SiegeLookSettings look = SiegeLookSettings.Parse(File.ReadAllText(SiegeLookPath));
            Log.AppendLine($"Story 050 oracle {DateTime.Now:yyyy-MM-dd HH:mm}: boards {which}, runs {runs}, patch_centre {look.Damage.patch_centre}, patch_depth {look.Damage.patch_depth}, patch_stand_out {look.Damage.patch_stand_out}");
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
                    if (run == 1) { File.AppendAllText(output + ".axis", FaceAxisFailures.ToString()); File.AppendAllText(output + ".disagree", FaceDisagreements.ToString()); File.AppendAllText(output + ".notfree", FaceNotFree.ToString()); File.AppendAllText(output + ".fails", FacePatchFails.ToString()); }
                    FaceAxisFailures.Clear(); FaceDisagreements.Clear(); FaceNotFree.Clear(); FacePatchFails.Clear();
                }
                foreach (KeyValuePair<string, FaceCounts> total in totals) FaceLog("GROUP " + total.Key + " (run " + run + ")", total.Value);
            }
            Log.AppendLine(runs > 1 ? "COUNT OF MARKS TESTED " + (same ? "IDENTICAL" : "DIFFERENT") + " ACROSS " + runs + " RUNS" : "COUNT RUNS: 1 (not compared)");
            File.WriteAllText(output, Log.ToString());
        }
    }
}
