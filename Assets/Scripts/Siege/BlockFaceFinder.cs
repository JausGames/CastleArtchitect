using System;
using System.Collections.Generic;
using UnityEngine;

namespace CastleArchitect.Siege
{
    /// <summary>
    /// Finds the face of a wall or house block that a damage mark belongs on (story 050, <c>production/epics/castle-architect/story-050-damage-marks-on-faces.md</c>,
    /// "The rule"). A plain class with no scene objects: it reads triangle lists, so a check can call it on a castle without the siege running.
    /// The definitions below are fixed for the whole story and are quoted as written there; a change to any of them needs the owner's approval
    /// and a new count of faces tested.
    /// <list type="bullet">
    /// <item><b>Block:</b> a wall or house block at a grid point and level, as <see cref="HealthDamageView"/> marks it today.</item>
    /// <item><b>Face of a block:</b> where a horizontal ray from inside the block, at the mark's height, first leaves the block's own solid for air. Hits
    /// within 0.02 shortest edges of the grid point are ignored (fact 2). The ray starts at the grid point, not at the quarter outline (fact 3),
    /// and only the triangles drawn for this block count (fact 5).</item>
    /// <item><b>Free face:</b> a face with no castle geometry within 0.10 shortest edges in front of it, along its normal.</item>
    /// <item><b>Which face:</b> the attacked face is the free face hit by the ray toward the attacker (the side <c>GuessedSide</c> and <c>FaceOf</c> pick today).
    /// A chip's second patch is the free face hit by the opposite ray. A crack's four patches come from rays at that direction and every 90°
    /// after it. Two rays landing within one patch width on the same face give one patch.</item>
    /// <item><b>Normal:</b> the face's horizontal normal at the hit, read from the hit triangle, not the ray direction.</item>
    /// </list>
    /// A point with no cell outward gets no face on that side (fact 6), unless the block's own face is really there and free (story 050, approach item 4).
    /// </summary>
    internal sealed class BlockFaceFinder
    {
        /// <summary>Why a side has no mark; <see cref="None"/> when it has a face.</summary>
        internal enum Skip { None, NoFace, NotFree, BoardEdge }

        /// <summary>A face found: a point on it (in the space of the triangles) and its horizontal unit normal (x, z).</summary>
        internal readonly struct Face
        {
            public readonly Vector3 Point;
            public readonly Vector2 Normal;
            /// <summary>The direction of the ray that found the face.</summary>
            public readonly Vector2 Direction;

            public Face(Vector3 point, Vector2 normal, Vector2 direction)
            {
                Point = point;
                Normal = normal;
                Direction = direction;
            }
        }

        /// <summary>What a ray found, or why it found nothing.</summary>
        internal struct Found
        {
            public Face Face;
            public Skip Skipped;
            public Vector2 Direction;
        }

        /// <summary>Hits this close to the grid point, in shortest edges, are ignored: cell meshes hold faces at the point itself (fact 2).</summary>
        internal const float IgnoreNearPoint = 0.02f;

        /// <summary>How far in front of a face, in shortest edges, castle geometry makes it not free.</summary>
        internal const float FreeReach = 0.10f;

        /// <summary>Where the free-face ray starts in front of the face, in shortest edges, so the face's own triangles are not hit.</summary>
        internal const float FreeStart = 0.002f;

        /// <summary>Two faces count as one when their normals are within this many degrees of each other (the tolerance of story 050 AC-4).</summary>
        internal const float SameFaceDegrees = 3f;

        private readonly List<(float T, Vector3 Normal)> _hits = new List<(float, Vector3)>();
        private readonly Func<Vector2, Vector2, bool> _hasCellToward;

        /// <param name="hasCellToward">Whether the board has a cell from a grid point toward a direction; only asked when no face was hit.</param>
        internal BlockFaceFinder(Func<Vector2, Vector2, bool> hasCellToward)
        {
            _hasCellToward = hasCellToward;
        }

        /// <summary>
        /// The face hit by a ray from <paramref name="point"/> along <paramref name="direction"/> at <paramref name="height"/>.
        /// <paramref name="own"/> holds the triangles drawn for the block (corner triples), <paramref name="castle"/> the triangles of the castle round it.
        /// </summary>
        internal Found Find(IReadOnlyList<Vector3> own, IReadOnlyList<Vector3> castle, Vector2 point, float height, Vector2 direction, float shortest)
        {
            var result = new Found { Direction = direction };
            Vector3 origin = new Vector3(point.x, height, point.y), along = new Vector3(direction.x, 0f, direction.y);
            _hits.Clear();
            Cast(own, origin, along, float.PositiveInfinity, _hits);
            _hits.Sort((a, b) => a.T.CompareTo(b.T));
            foreach ((float t, Vector3 normal) in _hits)
            {
                if (t < IgnoreNearPoint * shortest || Vector3.Dot(normal, along) <= 0f) continue; // too near the point, or the ray enters a solid
                var flat = new Vector2(normal.x, normal.z);
                if (flat.sqrMagnitude < 1e-8f) break;
                var face = new Face(origin + along * t, flat.normalized, direction);
                result.Face = face;
                result.Skipped = IsFree(castle, face, shortest) ? Skip.None : Skip.NotFree;
                return result;
            }
            result.Skipped = _hasCellToward == null || _hasCellToward(point, direction) ? Skip.NoFace : Skip.BoardEdge;
            return result;
        }

        /// <summary>
        /// The faces of one mark: a chip has the ray toward <paramref name="from"/> and the opposite one, a crack four rays 90° apart starting at
        /// <paramref name="from"/>. Skipped sides are counted by reason in <paramref name="skipped"/> (indexed by <see cref="Skip"/>). Two rays that land within
        /// <paramref name="patchWidth"/> of each other on the same face give one face.
        /// </summary>
        internal void Which(IReadOnlyList<Vector3> own, IReadOnlyList<Vector3> castle, Vector2 point, float height, Vector2 from, bool crack,
            float shortest, float patchWidth, List<Face> faces, int[] skipped)
        {
            int rays = crack ? 4 : 2;
            float step = crack ? 90f : 180f;
            for (int i = 0; i < rays; i++)
            {
                Vector2 direction = Quaternion.Euler(0f, 0f, step * i) * (Vector3)from;
                Found found = Find(own, castle, point, height, direction, shortest);
                if (found.Skipped != Skip.None) { skipped[(int)found.Skipped]++; continue; }
                bool same = false;
                foreach (Face other in faces)
                    same |= Vector3.Distance(other.Point, found.Face.Point) < patchWidth && Vector2.Angle(other.Normal, found.Face.Normal) < SameFaceDegrees;
                if (!same) faces.Add(found.Face);
            }
        }

        private bool IsFree(IReadOnlyList<Vector3> castle, Face face, float shortest)
        {
            var along = new Vector3(face.Normal.x, 0f, face.Normal.y);
            Vector3 start = face.Point + along * (FreeStart * shortest);
            float reach = (FreeReach - FreeStart) * shortest;
            _hits.Clear();
            Cast(castle, start, along, reach, _hits);
            return _hits.Count == 0;
        }

        // Every hit of a ray with the triangles (either side) up to maxT; the normal is that of the triangle's front, as Unity winds them.
        private static void Cast(IReadOnlyList<Vector3> triangles, Vector3 origin, Vector3 direction, float maxT, List<(float, Vector3)> hits)
        {
            for (int i = 0; i + 2 < triangles.Count; i += 3)
            {
                Vector3 a = triangles[i], edge1 = triangles[i + 1] - a, edge2 = triangles[i + 2] - a;
                Vector3 p = Vector3.Cross(direction, edge2);
                float det = Vector3.Dot(edge1, p);
                if (Mathf.Abs(det) < 1e-12f) continue;
                float inverse = 1f / det;
                Vector3 offset = origin - a;
                float u = Vector3.Dot(offset, p) * inverse;
                if (u < 0f || u > 1f) continue;
                Vector3 q = Vector3.Cross(offset, edge1);
                float v = Vector3.Dot(direction, q) * inverse;
                if (v < 0f || u + v > 1f) continue;
                float t = Vector3.Dot(edge2, q) * inverse;
                if (t < 0f || t > maxT) continue;
                Vector3 normal = Vector3.Cross(edge1, edge2);
                if (normal.sqrMagnitude < 1e-16f) continue;
                hits.Add((t, normal.normalized));
            }
        }
    }
}
