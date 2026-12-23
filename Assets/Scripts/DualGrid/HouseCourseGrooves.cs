using System.Collections.Generic;
using UnityEngine;

namespace CastleArchitect.DualGrid
{
    /// <summary>
    /// Story 048 (rework 4): the castle wall's horizontal course groove, cut into the house's stone storeys so that the groove runs on
    /// unbroken from the wall onto the house. The wall's groove is a V of <c>depth</c> and total <c>width</c> centred half way up each
    /// level (and at each joint between two levels). The house's plaster piece is sliced along the groove's three heights and the
    /// vertices on exposed (upright) faces are moved into the wall by the groove's profile. Width and depth come from the generated
    /// <c>HouseGroove</c> piece, which house_pieces.py takes from wall_modules.py, so both share one source.
    /// </summary>
    internal static class HouseCourseGrooves
    {
        private struct Corner { public Vector3 Position, Normal; public int Index; }
        private const float OnPlane = 1e-5f;      // heights closer than this to a slicing plane lie on it
        private const float UprightFace = 0.3f;   // a vertex normal with a larger vertical part is not on an upright face
        private const float SameFace = 0.5f;      // upright normals at one point closer than this (as a dot product) belong to one bevelled corner
        private const float PositionKey = 10000f;

        /// <summary>
        /// Cut the groove into the triangles of <paramref name="triangles"/> from <paramref name="triangleStart"/>. The groove centres are world heights.
        /// <paramref name="shared"/> gives, near the edge end of a face, the direction a lone vertex moves in: one both cells that meet there compute alike (the quad edge normal), so a bend between two cells does not open a gap. New vertices are appended to <paramref name="vertices"/> and <paramref name="normals"/>. <paramref name="reach"/> gives, for a world position and the flat normal of its face, how much of the groove reaches it (0 to 1; the third argument is the height of the groove band the point lies in): the groove tapers to nothing where its face ends against something that has no groove.
        /// </summary>
        internal static void Cut(List<Vector3> vertices, List<Vector3> normals, List<int> triangles, int triangleStart,
            IReadOnlyList<float> centres, float width, float depth, System.Func<Vector3, Vector3, float, float> reach = null, System.Func<Vector3, Vector3, Vector3?> shared = null)
        {
            if (width <= 0f || depth <= 0f || normals == null || normals.Count < vertices.Count || triangles.Count <= triangleStart) return;
            float half = width * 0.5f;
            var work = new List<Corner[]>();
            for (int i = triangleStart; i + 2 < triangles.Count; i += 3)
                work.Add(new[] { At(vertices, normals, triangles[i]), At(vertices, normals, triangles[i + 1]), At(vertices, normals, triangles[i + 2]) });
            triangles.RemoveRange(triangleStart, triangles.Count - triangleStart);
            foreach (float centre in centres)
                for (int k = -1; k <= 1; k++) work = Slice(work, centre + k * half);

            // Which triangles lie in a groove, and the upright normals meeting at each point of one.
            var bandCentre = new float[work.Count];
            var inBand = new bool[work.Count];
            var meeting = new Dictionary<(int, int, int), List<Vector3>>();
            for (int t = 0; t < work.Count; t++)
            {
                float middle = MiddleHeight(work[t]);
                foreach (float centre in centres)
                    if (Mathf.Abs(middle - centre) < half) { inBand[t] = true; bandCentre[t] = centre; }
                if (!inBand[t]) continue;
                foreach (var corner in work[t]) if (Mathf.Abs(corner.Normal.y) >= UprightFace) inBand[t] = false;
                if (!inBand[t]) continue;
                foreach (var corner in work[t])
                {
                    var key = Key(corner.Position);
                    if (!meeting.TryGetValue(key, out var list)) meeting[key] = list = new List<Vector3>();
                    list.Add(Flat(corner.Normal));
                }
            }
            for (int t = 0; t < work.Count; t++)
            {
                for (int c = 0; c < 3; c++)
                {
                    Corner corner = work[t][c];
                    int index;
                    if (!inBand[t])
                    {
                        if (corner.Index >= 0) { triangles.Add(corner.Index); continue; }
                        index = vertices.Count; vertices.Add(corner.Position); normals.Add(corner.Normal);
                    }
                    else
                    {
                        float centre = bandCentre[t];
                        float down = depth * Mathf.Max(0f, 1f - Mathf.Abs(corner.Position.y - centre) / half) * (reach == null ? 1f : reach(corner.Position, Flat(corner.Normal), centre));
                        Vector3 own = Flat(corner.Normal);
                        Vector3 direction = Direction(meeting[Key(corner.Position)], own, out float scale, out int chainSize);
                        if (chainSize == 1 && shared != null && shared(corner.Position, own) is Vector3 common) { direction = common; scale = 1f; }
                        float slope = (MiddleHeight(work[t]) > centre ? -1f : 1f) * depth / half * (reach == null ? 1f : reach(corner.Position, own, centre)); // the groove rise per unit of height
                        index = vertices.Count;
                        vertices.Add(corner.Position - direction * (down * scale));
                        normals.Add((own + Vector3.up * slope).normalized);
                    }
                    triangles.Add(index);
                }
            }
        }

        private static float MiddleHeight(Corner[] triangle) => (triangle[0].Position.y + triangle[1].Position.y + triangle[2].Position.y) / 3f;

        private static Corner At(List<Vector3> vertices, List<Vector3> normals, int index) =>
            new Corner { Position = vertices[index], Normal = normals[index], Index = index };

        private static Vector3 Flat(Vector3 normal) { normal.y = 0f; return normal.sqrMagnitude < 1e-8f ? Vector3.forward : normal.normalized; }

        private static (int, int, int) Key(Vector3 p) =>
            (Mathf.RoundToInt(p.x * PositionKey), Mathf.RoundToInt(p.y * PositionKey), Mathf.RoundToInt(p.z * PositionKey));

        // The direction a point moves into the wall: the mean of the normals that join this point's normal through a chain of near
        // neighbours (a bevelled corner), so that every vertex of the chain moves to one place. Scale restores the depth across the mitre.
        private static Vector3 Direction(List<Vector3> normals, Vector3 own, out float scale, out int chainSize)
        {
            var chain = new List<Vector3> { own };
            bool grew = true;
            while (grew)
            {
                grew = false;
                foreach (var candidate in normals)
                {
                    bool member = false;
                    foreach (var known in chain) if (Vector3.Dot(known, candidate) > 1f - 1e-4f) member = true;
                    if (member) continue;
                    foreach (var known in chain)
                        if (Vector3.Dot(known, candidate) > SameFace) { chain.Add(candidate); grew = true; break; }
                }
            }
            chainSize = chain.Count;
            Vector3 sum = Vector3.zero;
            foreach (var n in chain) sum += n;
            Vector3 direction = sum.sqrMagnitude < 1e-8f ? own : sum.normalized;
            float least = 1f;
            foreach (var n in chain) least = Mathf.Min(least, Vector3.Dot(direction, n));
            scale = 1f / Mathf.Max(least, SameFace);
            return direction;
        }

        private static List<Corner[]> Slice(List<Corner[]> triangles, float plane)
        {
            var result = new List<Corner[]>(triangles.Count + 8);
            foreach (var triangle in triangles)
            {
                bool above = false, below = false;
                foreach (var corner in triangle)
                {
                    if (corner.Position.y > plane + OnPlane) above = true;
                    else if (corner.Position.y < plane - OnPlane) below = true;
                }
                if (!(above && below)) { result.Add(triangle); continue; }
                Emit(Clip(triangle, plane, true), result);
                Emit(Clip(triangle, plane, false), result);
            }
            return result;
        }

        private static void Emit(List<Corner> polygon, List<Corner[]> result)
        {
            for (int i = 1; i + 1 < polygon.Count; i++)
            {
                if (Vector3.Cross(polygon[i].Position - polygon[0].Position, polygon[i + 1].Position - polygon[0].Position).sqrMagnitude < 1e-12f) continue;
                result.Add(new[] { polygon[0], polygon[i], polygon[i + 1] });
            }
        }

        private static List<Corner> Clip(Corner[] triangle, float plane, bool keepAbove)
        {
            var polygon = new List<Corner>(4);
            float sign = keepAbove ? 1f : -1f;
            for (int i = 0; i < 3; i++)
            {
                Corner a = triangle[i], b = triangle[(i + 1) % 3];
                float da = (a.Position.y - plane) * sign, db = (b.Position.y - plane) * sign;
                if (da >= -OnPlane) polygon.Add(a);
                if ((da > OnPlane && db < -OnPlane) || (da < -OnPlane && db > OnPlane))
                {
                    float t = da / (da - db);
                    polygon.Add(new Corner { Position = Vector3.Lerp(a.Position, b.Position, t), Normal = Vector3.Lerp(a.Normal, b.Normal, t).normalized, Index = -1 });
                }
            }
            return polygon;
        }
    }
}
