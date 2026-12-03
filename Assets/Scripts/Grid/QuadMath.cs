using System.Collections.Generic;
using UnityEngine;

namespace CastleArchitect.Grid
{
    /// <summary>
    /// Planar helpers for one grid quad: point containment and the bilinear unit-square mapping (u along corner 0 to 1,
    /// w along corner 0 to 3). Corner order is the canonical counter-clockwise order of <see cref="GridData.Quads"/>.
    /// </summary>
    public static class QuadMath
    {
        /// <summary>Centre of the unit square, where the two bilinear midlines cross.</summary>
        public static readonly Vector2 UnitCentre = new Vector2(0.5f, 0.5f);

        private static readonly Vector2[] UnitCorners =
            { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) };

        /// <summary>Whether a point lies inside a convex quad (edges included, with a small tolerance).</summary>
        public static bool ContainsPoint(GridData grid, int quadIndex, Vector2 point)
        {
            int[] quad = grid.Quads[quadIndex];
            for (int i = 0; i < 4; i++)
            {
                Vector2 a = grid.Vertices[quad[i]], b = grid.Vertices[quad[(i + 1) % 4]];
                Vector2 edge = b - a, relative = point - a;
                if (edge.x * relative.y - edge.y * relative.x < -0.0001f) return false;
            }
            return true;
        }

        /// <summary>Unit-square position of corner <paramref name="corner"/> (0-3).</summary>
        public static Vector2 UnitCorner(int corner) => UnitCorners[corner];

        /// <summary>Unit-square midpoint of the edge from corner <paramref name="side"/> to the next corner.</summary>
        public static Vector2 UnitEdgeMidpoint(int side) =>
            (UnitCorners[side] + UnitCorners[(side + 1) % 4]) * 0.5f;

        /// <summary>Map a unit-square point to the quad by bilinear interpolation of its four corners.</summary>
        public static Vector2 Bilinear(IReadOnlyList<Vector2> corners, Vector2 uv) =>
            (1f - uv.x) * (1f - uv.y) * corners[0] + uv.x * (1f - uv.y) * corners[1] +
            uv.x * uv.y * corners[2] + (1f - uv.x) * uv.y * corners[3];

        /// <summary>
        /// The unit-square (u, w) whose bilinear image is <paramref name="point"/>, clamped to [0, 1]. Solves the
        /// quadratic in the stable form, so a parallelogram (where the quadratic term vanishes) needs no special case.
        /// </summary>
        public static Vector2 InverseBilinear(IReadOnlyList<Vector2> corners, Vector2 point)
        {
            Vector2 e = corners[1] - corners[0];
            Vector2 f = corners[3] - corners[0];
            Vector2 g = corners[0] - corners[1] + corners[2] - corners[3];
            Vector2 h = point - corners[0];

            float k2 = Cross(g, f);
            float k1 = Cross(e, f) + Cross(h, g);
            float k0 = Cross(h, e);

            float root = Mathf.Sqrt(Mathf.Max(0f, k1 * k1 - 4f * k0 * k2));
            float q = -0.5f * (k1 + (k1 >= 0f ? root : -root));
            float first = q != 0f && k2 != 0f ? q / k2 : float.PositiveInfinity;
            float second = q != 0f ? k0 / q : 0f;
            float w = Overshoot(first) <= Overshoot(second) ? first : second;
            w = Mathf.Clamp01(w);

            Vector2 across = e + g * w;
            float u = Vector2.Dot(h - f * w, across) / Vector2.Dot(across, across);
            return new Vector2(Mathf.Clamp01(u), w);
        }

        /// <summary>
        /// Index (0-3) of the corner nearest to the unit-square point. A point equidistant from two corners (on a
        /// midline) resolves to the lower index.
        /// </summary>
        public static int NearestCorner(float u, float w)
        {
            var point = new Vector2(u, w);
            int best = 0;
            float bestDistance = float.PositiveInfinity;
            for (int i = 0; i < 4; i++)
            {
                float distance = (UnitCorners[i] - point).sqrMagnitude;
                if (distance >= bestDistance) continue;
                best = i;
                bestDistance = distance;
            }
            return best;
        }

        private static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;

        private static float Overshoot(float value) => Mathf.Max(0f, -value, value - 1f);
    }
}
