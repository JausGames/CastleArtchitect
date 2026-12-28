using System;
using System.Collections.Generic;
using CastleArchitect.View;
using UnityEngine;

namespace CastleArchitect.Siege
{
    /// <summary>
    /// Finds the face of a wall or house block that a damage mark belongs on (story 050, <c>production/epics/castle-architect/story-050-damage-marks-on-faces.md</c>,
    /// "The rule"). A plain class with no scene objects: it reads triangle lists, so a check can call it on a castle without the siege running.
    /// The definitions below are fixed for the whole story and are quoted as written there; a change to any of them needs the owner's approval
    /// and a new count of faces tested.
    /// <list type="bullet">
    /// <item><b>Block:</b> a wall or house block at a grid point and level, as <c>HealthDamageView</c> marks it today.</item>
    /// <item><b>Face of a block:</b> where a horizontal ray from inside the block, at the mark's height, first leaves the block's own solid for air. Hits
    /// within 0.02 shortest edges of the grid point are ignored (fact 2), unless the face there has open air in front (owner, 2026-12-27). The ray starts at
    /// the grid point, not at the quarter outline (fact 3), and only the triangles drawn for this block count (fact 5).</item>
    /// <item><b>Free face:</b> a face with no castle geometry within 0.10 shortest edges in front of it, along its normal. Geometry the face itself stands
    /// proud with by less than <c>patch_stand_out</c> (a lip the patch front covers, such as a groove 0.006 deep) does not count (owner decision 2026-12-24).</item>
    /// <item><b>Which face:</b> the attacked face is the free face hit by the ray toward the attacker (the side <c>GuessedSide</c> and <c>FaceOf</c> pick today).
    /// A chip's second patch is the free face hit by the opposite ray. A crack's four patches come from rays at that direction and every 90°
    /// after it. Two rays landing within one patch width on the same face give one patch.</item>
    /// <item><b>Normal:</b> the face's horizontal normal at the hit, read from the hit triangle, not the ray direction.</item>
    /// <item><b>Fit along the face</b> (owner decision 2026-12-24, "Yes, fit and skip"): the patch, with its rim on a crack, slides along its face from the hit,
    /// in steps of 0.02 shortest edges up to 0.5 each way, to the nearest spot where all of it sits on the face and the face is free. "Sits on the face":
    /// over a 9 by 9 grid of the patch (owner, 2026-12-28: the code has used 9 by 9 since slice 2; it was 5 by 3), the surface behind lies no more than
    /// <c>patch_stand_out</c> in front of the face and no more than 0.03 behind it (so corners it would hang past, and frames standing out farther than the
    /// patch, fail it). The patch centre stays over the block's own triangles. A side where no spot fits gets no mark and is logged as "no room" (or "not
    /// free" when the face is not free where the ray hit it). Patch size does not change, except a crack's on a house, which shrinks to fit (owner,
    /// 2026-12-27).</item>
    /// </list>
    /// A point with no cell outward gets no face on that side (fact 6), unless the block's own face is really there and free (story 050, approach item 4).
    /// In the code: <see cref="IgnoreNearPoint"/>, <see cref="FreeReach"/>, <see cref="FitStep"/>, <see cref="FitReach"/>, <see cref="FitAcross"/> by
    /// <see cref="FitUp"/>, <see cref="OnFaceDepth"/>, <see cref="Skip.NoRoom"/> and <see cref="Skip.NotFree"/>; window panes count as castle geometry.
    /// </summary>
    internal sealed class BlockFaceFinder
    {
        /// <summary>Why a side has no mark; <see cref="None"/> when it has a face.</summary>
        internal enum Skip { None, NoFace, NotFree, BoardEdge, NoRoom }

        /// <summary>How many values <see cref="Skip"/> has, for arrays indexed by it.</summary>
        internal const int SkipCount = 5;

        /// <summary>
        /// A size a patch may be drawn at, in the units of the triangles: the patch, how much its rim adds to both its width and its height (0 without a
        /// rim), and how far its centre goes above the mark's height. A patch is fitted at the size it is drawn, never under
        /// <see cref="CastleVisualStyle.MinFeature"/>.
        /// </summary>
        internal readonly struct PatchSize
        {
            public readonly float Width, Height, Rim, Raise;

            public PatchSize(float width, float height, float rim = 0f, float raise = 0f)
            {
                Width = width;
                Height = height;
                Rim = rim;
                Raise = raise;
            }

            /// <summary>The width that has to fit, with the rim.</summary>
            public float FitWidth => Mathf.Max(Width + Rim, CastleVisualStyle.MinFeature);

            /// <summary>The height that has to fit, with the rim.</summary>
            public float FitHeight => Mathf.Max(Height + Rim, CastleVisualStyle.MinFeature);
        }

        /// <summary>A face found: where the patch centre goes on it (in the space of the triangles) and its horizontal unit normal (x, z).</summary>
        internal readonly struct Face
        {
            /// <summary>The patch centre on the face, after the fit along the face.</summary>
            public readonly Vector3 Point;
            public readonly Vector2 Normal;
            /// <summary>The direction of the ray that found the face.</summary>
            public readonly Vector2 Direction;
            /// <summary>Where the ray hit the face, before the fit.</summary>
            public readonly Vector3 Hit;
            /// <summary>How deep the castle is behind the face over the whole patch, in the units of the triangles: a patch buried deeper comes out of the
            /// back of a thin wall. <see cref="float.PositiveInfinity"/> when not measured.</summary>
            public readonly float Room;
            /// <summary>The size the patch fits at here (<see cref="Which"/>).</summary>
            public readonly PatchSize Size;

            public Face(Vector3 point, Vector2 normal, Vector2 direction) : this(point, normal, direction, point) { }

            public Face(Vector3 point, Vector2 normal, Vector2 direction, Vector3 hit, float room = float.PositiveInfinity, PatchSize size = default)
            {
                Size = size;
                Point = point;
                Normal = normal;
                Direction = direction;
                Hit = hit;
                Room = room;
            }
        }

        /// <summary>What a ray found, or why it found nothing.</summary>
        internal struct Found
        {
            public Face Face;
            public Skip Skipped;
            public Vector2 Direction;
        }

        /// <summary>Hits this close to the grid point, in shortest edges, are ignored: cell meshes hold faces at the point itself (fact 2). A face there with
        /// open air in front is found on its own (<see cref="NearFace"/>).</summary>
        internal const float IgnoreNearPoint = 0.02f;

        // A face through the grid point: the rays that look for it start this far behind the point (a ray from the point itself can fall either side of the
        // face), at the point and this far to each side (a ray through the corner the triangles share can miss them all); the face must look this much the
        // way of the ray; and this far in front of it, past any frame a free face allows, there must be open air. In shortest edges.
        private const float NearBack = 0.25f, NearAside = 0.05f, NearFacing = 0.2f, NearOpen = 0.12f;
        private readonly List<(float T, Vector3 Normal)> _nearHits = new List<(float, Vector3)>();

        /// <summary>How far in front of a face, in shortest edges, castle geometry makes it not free.</summary>
        internal const float FreeReach = 0.10f;

        /// <summary>Where the free-face ray starts in front of the face, in shortest edges, so the face's own triangles are not hit.</summary>
        internal const float FreeStart = 0.002f;

        /// <summary>Two faces count as one when their normals are within this many degrees of each other (the tolerance of story 050 AC-4).</summary>
        internal const float SameFaceDegrees = 3f;

        /// <summary>The free check samples the patch area on a grid this many rays across and up (story 050 slice 2: one ray from the face centre missed
        /// stairs reaching inside the clearance at the patch).</summary>
        internal const int FreeSamples = 3;

        /// <summary>The fit tries patch centres this far apart along the face, in shortest edges.</summary>
        internal const float FitStep = 0.02f;

        /// <summary>The farthest the fit slides a patch from the ray's hit, each way along the face, in shortest edges.</summary>
        internal const float FitReach = 0.5f;

        /// <summary>A fit sample sits on the face when the surface behind it lies at most this far behind the face, in shortest edges, and no more than the
        /// lip in front of it. Kept under 0.06 less the stand-out, so a patch hanging past a corner (0.036 behind on the 45° corner faces) does not fit.</summary>
        internal const float OnFaceDepth = 0.03f;

        /// <summary>The fit samples the patch (with its rim) on a grid this many rays across and this many up, edges included.</summary>
        internal const int FitAcross = 9, FitUp = 9;

        /// <summary>
        /// How far inside the wall's far side the back of a thinned patch stays, in shortest edges. A side whose room behind cannot hold the thinnest box
        /// the view draws (<see cref="CastleVisualStyle.MinFeature"/>) with its front at the stand-out and its back this far in is skipped as no room.
        /// </summary>
        internal const float RoomMargin = 0.01f;

        private readonly List<(float T, Vector3 Normal)> _hits = new List<(float, Vector3)>();
        private readonly List<(float T, Vector3 Normal)> _freeHits = new List<(float, Vector3)>(); // its own list: IsFree runs inside Find's loop over _hits
        private readonly List<float> _sitDepths = new List<float>(); // Sits: how far behind the face each sample's surface lies
        private readonly Func<Vector2, Vector2, bool> _hasCellToward;
        private readonly float _lip;
        private readonly float _buried;
        private readonly IReadOnlyList<Vector3> _windows;

        /// <param name="hasCellToward">Whether the board has a cell from a grid point toward a direction; only asked when no face was hit.</param>
        /// <param name="lip">In shortest edges: a free-check sample that starts inside geometry it leaves within this distance of the face is on a lip
        /// the patch front covers, so that geometry does not make the face not free. Pass <c>patch_stand_out</c> (owner decision 2026-12-24: a groove
        /// 0.006 deep at mid-height made the crack faces of walls not free, though a patch standing 0.025 out covers it). Entering geometry still counts
        /// anywhere within the clearance.</param>
        /// <param name="buried">In shortest edges: how deep the patch is buried behind the face.</param>
        /// <param name="windows">The triangles of window panes: a patch over one is never free, so it slides onto the wall beside the window or is
        /// skipped (story 050, found at the look gate: a small crack patch fitted on the pane inside a window's frame).</param>
        internal BlockFaceFinder(Func<Vector2, Vector2, bool> hasCellToward, float lip = 0f, float buried = 1f, IReadOnlyList<Vector3> windows = null)
        {
            _windows = windows;
            _hasCellToward = hasCellToward;
            _lip = Mathf.Max(0f, lip);
            _buried = Mathf.Max(0f, buried);
        }

        /// <summary>
        /// The face hit by a ray from <paramref name="point"/> along <paramref name="direction"/> at <paramref name="height"/>.
        /// <paramref name="own"/> holds the triangles drawn for the block (corner triples), <paramref name="castle"/> the triangles of the castle round it.
        /// The face is free when no castle geometry lies within <see cref="FreeReach"/> in front of it anywhere over the patch it would carry,
        /// <paramref name="patchWidth"/> across and <paramref name="patchHeight"/> tall, centred on the hit.
        /// </summary>
        internal Found Find(IReadOnlyList<Vector3> own, IReadOnlyList<Vector3> castle, Vector2 point, float height, Vector2 direction, float shortest,
            float patchWidth, float patchHeight)
        {
            Index(castle); // the castle list is refilled block by block, so its bins are built afresh
            return FindIndexed(own, castle, point, height, direction, shortest, patchWidth, patchHeight);
        }

        // Find, with the castle's bins already built.
        private Found FindIndexed(IReadOnlyList<Vector3> own, IReadOnlyList<Vector3> castle, Vector2 point, float height, Vector2 direction, float shortest,
            float patchWidth, float patchHeight)
        {
            var result = new Found { Direction = direction };
            Vector3 origin = new Vector3(point.x, height, point.y), along = new Vector3(direction.x, 0f, direction.y);
            // A wall through the grid point comes first; where no patch fits on it, the ray goes on to the block's next face, as it always did.
            bool near = NearFace(own, castle, origin, along, direction, shortest, out Face through);
            Skip nearSkipped = Skip.None;
            if (near)
            {
                nearSkipped = Place(own, castle, origin, through, shortest, patchWidth, patchHeight, true, out Face placed);
                if (nearSkipped == Skip.None) { result.Face = placed; return result; }
            }
            _hits.Clear();
            Cast(own, origin, along, float.PositiveInfinity, _hits);
            _hits.Sort((a, b) => a.T.CompareTo(b.T));
            foreach ((float t, Vector3 normal) in _hits)
            {
                if (t < IgnoreNearPoint * shortest || Vector3.Dot(normal, along) <= 0f) continue; // too near the point, or the ray enters a solid
                var flat = new Vector2(normal.x, normal.z);
                if (flat.sqrMagnitude < 1e-8f) break;
                var face = new Face(origin + along * t, flat.normalized, direction);
                result.Skipped = Place(own, castle, origin, face, shortest, patchWidth, patchHeight, false, out result.Face);
                return result;
            }
            if (near) { result.Face = through; result.Skipped = nearSkipped; return result; }
            result.Skipped = _hasCellToward == null || _hasCellToward(point, direction) ? Skip.NoFace : Skip.BoardEdge;
            return result;
        }

        // Fits the patch on a face: None and the face with its patch centre and room, or why it has no place and the face as hit.
        private Skip Place(IReadOnlyList<Vector3> own, IReadOnlyList<Vector3> castle, Vector3 origin, Face face, float shortest, float patchWidth, float patchHeight,
            bool near, out Face placed)
        {
            bool freeAtHit = IsFree(castle, face, shortest, patchWidth, patchHeight);
            bool fits = Fit(own, castle, origin, face, shortest, patchWidth, patchHeight, freeAtHit, near, out Face fitted);
            float room = fits ? RoomBehind(castle, fitted, shortest, patchWidth, patchHeight, _buried * shortest) : 0f;
            if (fits && room + (_lip - RoomMargin) * shortest >= CastleVisualStyle.MinFeature)
            {
                placed = new Face(fitted.Point, fitted.Normal, fitted.Direction, fitted.Hit, room);
                return Skip.None;
            }
            placed = face;
            return fits || freeAtHit ? Skip.NoRoom : Skip.NotFree;
        }

        // The block's own face through the grid point that looks most the way of the ray, if it has open air in front (owner decision 2026-12-27). The faces
        // cell meshes hold inside the castle at a point (fact 2) have solid in front of them and stay ignored.
        private bool NearFace(IReadOnlyList<Vector3> own, IReadOnlyList<Vector3> castle, Vector3 origin, Vector3 along, Vector2 direction, float shortest, out Face face)
        {
            face = default;
            bool found = false;
            float best = NearFacing;
            var aside = new Vector3(-along.z, 0f, along.x);
            for (int i = -1; i <= 1; i++)
            {
                _nearHits.Clear();
                Cast(own, origin + aside * (i * NearAside * shortest) - along * (NearBack * shortest), along, 2f * NearBack * shortest, _nearHits);
                foreach ((float t, Vector3 normal) in _nearHits)
                {
                    var flat = new Vector2(normal.x, normal.z);
                    if (flat.sqrMagnitude < 1e-8f) continue;
                    flat.Normalize();
                    var outward = new Vector3(flat.x, 0f, flat.y);
                    float facing = Vector3.Dot(outward, along);
                    if (facing <= best) continue;
                    Vector3 hit = origin + aside * (i * NearAside * shortest) + along * (t - NearBack * shortest);
                    float past = Vector3.Dot(hit - origin, outward);
                    if (Mathf.Abs(past) >= IgnoreNearPoint * shortest) continue; // not through the point
                    if (!OpenAt(castle, hit + outward * (NearOpen * shortest), outward, shortest)) continue;
                    best = facing;
                    face = new Face(origin + outward * past, flat, direction);
                    found = true;
                }
            }
            return found;
        }

        // Open air: outside by the upward rays, and the ray on outward does not leave a solid first (a surface inside a house mesh can mislead the upward rays).
        private bool OpenAt(IReadOnlyList<Vector3> castle, Vector3 at, Vector3 outward, float shortest)
        {
            if (Inside(castle, at, shortest)) return false;
            _freeHits.Clear();
            Cast(castle, at, outward, 3f * shortest, _freeHits);
            float first = float.PositiveInfinity;
            Vector3 normal = Vector3.zero;
            foreach ((float t, Vector3 n) in _freeHits)
                if (t < first) { first = t; normal = n; }
            return float.IsInfinity(first) || Vector3.Dot(normal, outward) <= 0f;
        }

        /// <summary>
        /// The faces of one mark: a chip has the ray toward <paramref name="from"/> and the opposite one, a crack four rays 90° apart starting at
        /// <paramref name="from"/>. Skipped sides are counted by reason in <paramref name="skipped"/> (indexed by <see cref="Skip"/>). Two rays that land within
        /// a patch width of each other on the same face give one face. <paramref name="sizes"/> are the sizes the patch may be drawn at, best first: each side
        /// takes the first that fits (owner decision 2026-12-27, "shrink to fit", for cracks on houses). A side where none fits is counted by the reason the
        /// first gave.
        /// </summary>
        internal void Which(IReadOnlyList<Vector3> own, IReadOnlyList<Vector3> castle, Vector2 point, float height, Vector2 from, bool crack,
            float shortest, IReadOnlyList<PatchSize> sizes, List<Face> faces, int[] skipped)
        {
            Index(castle);
            int rays = crack ? 4 : 2;
            float step = crack ? 90f : 180f;
            for (int i = 0; i < rays; i++)
            {
                Vector2 direction = Quaternion.Euler(0f, 0f, step * i) * (Vector3)from;
                Skip why = Skip.None;
                Face face = default;
                bool placed = false;
                for (int k = 0; k < sizes.Count && !placed; k++)
                {
                    Found found = FindIndexed(own, castle, point, height + sizes[k].Raise, direction, shortest, sizes[k].FitWidth, sizes[k].FitHeight);
                    if (k == 0) why = found.Skipped;
                    placed = found.Skipped == Skip.None;
                    if (placed) face = new Face(found.Face.Point, found.Face.Normal, found.Face.Direction, found.Face.Hit, found.Face.Room, sizes[k]);
                }
                if (!placed) { skipped[(int)why]++; continue; }
                bool same = false;
                foreach (Face other in faces)
                    same |= Vector3.Distance(other.Point, face.Point) < Mathf.Max(other.Size.FitWidth, face.Size.FitWidth) && Vector2.Angle(other.Normal, face.Normal) < SameFaceDegrees;
                if (!same) faces.Add(face);
            }
        }

        // The fit along the face: centres from the hit outward, alternating sides, until the patch sits on the face and is free there. A side stops once
        // the centre leaves the block's own triangles.
        private bool Fit(IReadOnlyList<Vector3> own, IReadOnlyList<Vector3> castle, Vector3 origin, Face hit, float shortest, float patchWidth, float patchHeight,
            bool freeAtHit, bool near, out Face fitted)
        {
            var across = new Vector3(-hit.Normal.y, 0f, hit.Normal.x);
            int steps = Mathf.RoundToInt(FitReach / FitStep);
            bool plusDone = false, minusDone = false;
            for (int k = 0; k <= 2 * steps && !(plusDone && minusDone); k++)
            {
                int n = (k + 1) / 2 * (k % 2 == 1 ? 1 : -1); // 0, 1, -1, 2, -2, ...
                if (n > 0 ? plusDone : n < 0 && minusDone) continue;
                var at = new Face(hit.Point + across * (n * FitStep * shortest), hit.Normal, hit.Direction, hit.Point);
                int sits = Sits(own, castle, at, shortest, patchWidth, patchHeight);
                if (sits == 2)
                {
                    if (n >= 0) plusDone = true;
                    if (n <= 0) minusDone = true;
                    continue;
                }
                if (sits != 0 || !(n == 0 ? freeAtHit : IsFree(castle, at, shortest, patchWidth, patchHeight))) continue;
                // Sits filled _sitDepths for this offset; Reaches does not touch it.
                if (!(near ? LeavesAt(castle, at, shortest) : Reaches(castle, origin, at, shortest, out _))) continue;
                // The patch stands on the surface most of it covers (owner decision 2026-12-26, "From the stone"): a wall's course groove under the
                // centre is a recess behind it, a timber beam across it a lip in front of it, and on a warped face it is the middle of its triangles.
                var outward = new Vector3(at.Normal.x, 0f, at.Normal.y);
                _sitDepths.Sort();
                fitted = new Face(at.Point - outward * _sitDepths[_sitDepths.Count / 2], at.Normal, at.Direction, at.Hit);
                // Measured from the stone, the patch must still sit and the face still be free (a stair can stand inside the clearance of the stone).
                if (Sits(own, castle, fitted, shortest, patchWidth, patchHeight) != 0 || !IsFree(castle, fitted, shortest, patchWidth, patchHeight)) continue;
                return true;
            }
            fitted = hit;
            return false;
        }

        // 0: every sample of the patch sits on the face; 1: one does not (it hangs past an edge, or a frame covers it); 2: the centre is off the block's own triangles.
        private int Sits(IReadOnlyList<Vector3> own, IReadOnlyList<Vector3> castle, Face at, float shortest, float patchWidth, float patchHeight)
        {
            var along = new Vector3(at.Normal.x, 0f, at.Normal.y);
            var across = new Vector3(-at.Normal.y, 0f, at.Normal.x);
            float back = FreeReach * shortest, reach = (FreeReach + OnFaceDepth) * shortest;
            _freeHits.Clear();
            Cast(own, at.Point + along * back, -along, reach, _freeHits);
            if (_freeHits.Count == 0) return 2;
            _sitDepths.Clear();
            for (int i = 0; i < FitAcross; i++)
                for (int j = 0; j < FitUp; j++)
                {
                    float u = (float)i / (FitAcross - 1) - 0.5f, v = (float)j / (FitUp - 1) - 0.5f;
                    Vector3 start = at.Point + across * (u * patchWidth) + Vector3.up * (v * patchHeight) + along * back;
                    _freeHits.Clear();
                    Cast(castle, start, -along, reach, _freeHits);
                    float first = float.PositiveInfinity;
                    Vector3 normal = Vector3.zero;
                    foreach ((float t, Vector3 n) in _freeHits)
                        if (t < first) { first = t; normal = n; }
                    float depth = first - back; // behind the face is positive
                    // The first hit must enter a solid (a start inside one fails), no farther out than the lip and no deeper than OnFaceDepth.
                    if (float.IsInfinity(first) || Vector3.Dot(normal, along) <= 0f || depth < -_lip * shortest || depth > OnFaceDepth * shortest) return 1;
                    _sitDepths.Add(depth);
                    // A solid with no side toward the face (stairs against a wall) holds the start without the ray meeting it.
                    if (Inside(castle, start, shortest)) return 1;
                }
            return 0;
        }

        // Whether a ray from the grid point toward the patch's centre (the middle of the drawn box, half its depth behind the front) first leaves a solid
        // of the castle where it crosses the patch's own face, so the face a ray toward the patch finds is the face the patch is on. Near a corner the
        // ray toward a buried centre can leave through the next face first, and a window's stone or a frame beside the patch can take it. The side it
        // leaves through must also face the way the patch does (within SameFaceDegrees): a warped face is two triangles a few degrees apart, and the
        // checks read the patch against the triangle that ray meets.
        private bool Reaches(IReadOnlyList<Vector3> castle, Vector3 origin, Face at, float shortest, out Vector3 leaves)
        {
            leaves = at.Point;
            var along = new Vector3(at.Normal.x, 0f, at.Normal.y);
            Vector3 centre = at.Point - along * ((_buried - _lip) * 0.5f * shortest);
            Vector3 toward = centre - origin;
            toward.y = 0f;
            if (toward.sqrMagnitude < 1e-12f) return false;
            toward.Normalize();
            float facing = Vector3.Dot(toward, along);
            if (facing <= 1e-4f) return false; // the ray runs along the face or away from it
            Vector3 offset = at.Point - origin;
            offset.y = 0f;
            float onFace = Vector3.Dot(offset, along) / facing; // where the ray crosses the face's plane
            _freeHits.Clear();
            Cast(castle, origin, toward, onFace + FreeReach * shortest, _freeHits);
            float first = float.PositiveInfinity;
            Vector3 firstNormal = Vector3.zero;
            foreach ((float t, Vector3 n) in _freeHits)
                if (t >= IgnoreNearPoint * shortest && Vector3.Dot(n, toward) > 0f && t < first) { first = t; firstNormal = n; }
            if (Mathf.Abs(first - onFace) > 0.01f * shortest) return false;
            leaves = origin + toward * first;
            var flat = new Vector2(firstNormal.x, firstNormal.z);
            return flat.sqrMagnitude > 1e-8f && Vector2.Angle(flat, at.Normal) <= SameFaceDegrees;
        }

        // Reaches for a face through the grid point, where a ray from the point toward the patch runs along the wall: the ray from the middle of the buried box
        // straight out must first leave a solid at the patch's own face, through a side that faces the way the patch does.
        private bool LeavesAt(IReadOnlyList<Vector3> castle, Face at, float shortest)
        {
            var along = new Vector3(at.Normal.x, 0f, at.Normal.y);
            float behind = (_buried - _lip) * 0.5f * shortest;
            _freeHits.Clear();
            Cast(castle, at.Point - along * behind, along, behind + FreeReach * shortest, _freeHits);
            float first = float.PositiveInfinity;
            Vector3 normal = Vector3.zero;
            foreach ((float t, Vector3 n) in _freeHits)
                if (Vector3.Dot(n, along) > 0f && t < first) { first = t; normal = n; }
            var flat = new Vector2(normal.x, normal.z);
            return Mathf.Abs(first - behind) <= 0.01f * shortest && flat.sqrMagnitude > 1e-8f && Vector2.Angle(flat, at.Normal) <= SameFaceDegrees;
        }

        // The least depth of castle behind the face over the patch (FitAcross by FitUp samples): from just behind the face, inward, to the first side that
        // leaves a solid. At most one shortest edge.
        private float RoomBehind(IReadOnlyList<Vector3> castle, Face at, float shortest, float patchWidth, float patchHeight, float wanted)
        {
            var inward = new Vector3(-at.Normal.x, 0f, -at.Normal.y);
            var across = new Vector3(-at.Normal.y, 0f, at.Normal.x);
            float room = shortest, skin = 0.003f * shortest;
            for (int i = 0; i < FitAcross; i++)
                for (int j = 0; j < FitUp; j++)
                {
                    float u = (float)i / (FitAcross - 1) - 0.5f, v = (float)j / (FitUp - 1) - 0.5f;
                    Vector3 start = at.Point + across * (u * patchWidth) + Vector3.up * (v * patchHeight) + inward * skin;
                    _freeHits.Clear();
                    Cast(castle, start, inward, Mathf.Min(room, wanted), _freeHits);
                    _roomLeaves.Clear();
                    foreach ((float t, Vector3 n) in _freeHits)
                        if (Vector3.Dot(n, inward) > 0f) _roomLeaves.Add(t);
                    _roomLeaves.Sort();
                    foreach (float t in _roomLeaves)
                    {
                        if (t + skin >= room) break;
                        if (Inside(castle, start + inward * (t + 0.01f * shortest), shortest)) continue; // another solid goes on behind this side
                        room = t + skin;
                        break;
                    }
                }
            return room;
        }

        private readonly List<float> _roomLeaves = new List<float>();

        private static readonly Vector3[] InsideRays = { Vector3.up, new Vector3(0.37f, 0.9f, 0.21f).normalized, new Vector3(-0.29f, 0.88f, 0.38f).normalized };

        // Inside a solid when at least two of three rays, upward and apart, first meet a side facing away from them (the same test as the story 050 oracle).
        private bool Inside(IReadOnlyList<Vector3> castle, Vector3 at, float shortest)
        {
            int inside = 0;
            foreach (Vector3 direction in InsideRays)
            {
                _freeHits.Clear();
                Cast(castle, at, direction, 3f * shortest, _freeHits);
                float first = float.PositiveInfinity;
                Vector3 normal = Vector3.zero;
                foreach ((float t, Vector3 n) in _freeHits)
                    if (t < first) { first = t; normal = n; }
                if (!float.IsInfinity(first) && Vector3.Dot(normal, direction) > 0f) inside++;
            }
            return inside >= 2;
        }

        // Free over the patch area: a FreeSamples by FreeSamples grid of rays on the face's plane, from edge to edge of the patch.
        private bool IsFree(IReadOnlyList<Vector3> castle, Face face, float shortest, float patchWidth, float patchHeight)
        {
            var along = new Vector3(face.Normal.x, 0f, face.Normal.y);
            var across = new Vector3(-face.Normal.y, 0f, face.Normal.x);
            float reach = (FreeReach - FreeStart) * shortest;
            for (int i = 0; i < FreeSamples; i++)
                for (int j = 0; j < FreeSamples; j++)
                {
                    float u = FreeSamples == 1 ? 0f : (float)i / (FreeSamples - 1) - 0.5f, v = FreeSamples == 1 ? 0f : (float)j / (FreeSamples - 1) - 0.5f;
                    Vector3 start = face.Point + across * (u * patchWidth) + Vector3.up * (v * patchHeight) + along * (FreeStart * shortest);
                    _freeHits.Clear();
                    if (_windows != null) Cast(_windows, start - along * (FreeReach * shortest), along, 2f * FreeReach * shortest, _freeHits);
                    if (_freeHits.Count > 0) return false; // over a window pane
                    Cast(castle, start, along, reach, _freeHits);
                    foreach ((float t, Vector3 normal) in _freeHits)
                        if (Vector3.Dot(normal, along) <= 0f || t + FreeStart * shortest > _lip * shortest) return false; // entering, or leaving past the lip
                }
            return true;
        }

        private static readonly List<(float, Vector3)> AnyHits = new List<(float, Vector3)>();

        /// <summary>
        /// Story 050: whether a point lies inside the solid the triangles draw: at least two of three upward rays first meet a side facing away from them
        /// (the test of the story 050 oracle). Tests every triangle; main thread only.
        /// </summary>
        internal static bool InsideOf(IReadOnlyList<Vector3> triangles, Vector3 at, float reach)
        {
            int inside = 0;
            foreach (Vector3 direction in InsideRays)
            {
                AnyHits.Clear();
                CastAll(triangles, at, direction, reach, AnyHits);
                float first = float.PositiveInfinity;
                Vector3 normal = Vector3.zero;
                foreach ((float t, Vector3 n) in AnyHits)
                    if (t < first) { first = t; normal = n; }
                if (!float.IsInfinity(first) && Vector3.Dot(normal, direction) > 0f) inside++;
            }
            return inside >= 2;
        }

        /// <summary>Whether a ray from <paramref name="origin"/> along <paramref name="direction"/> (unit) hits any of the triangles (corner triples) within
        /// <paramref name="maxT"/>, from either side. Main thread only.</summary>
        internal static bool AnyHit(IReadOnlyList<Vector3> triangles, Vector3 origin, Vector3 direction, float maxT)
        {
            AnyHits.Clear();
            CastAll(triangles, origin, direction, maxT, AnyHits);
            return AnyHits.Count > 0;
        }

        // Every hit of a ray with the triangles (either side) up to maxT; the normal is that of the triangle's front, as Unity winds them. The castle list
        // of the current Which goes through its bins; any other list, or a ray with no end, is tested triangle by triangle.
        private void Cast(IReadOnlyList<Vector3> triangles, Vector3 origin, Vector3 direction, float maxT, List<(float, Vector3)> hits)
        {
            if (ReferenceEquals(triangles, _indexed) && !float.IsInfinity(maxT)) CastBinned(triangles, origin, direction, maxT, hits);
            else CastAll(triangles, origin, direction, maxT, hits);
        }

        // Story 050 (speed): the castle round a block holds thousands of triangles and the fit casts thousands of short rays, so the castle list is put
        // in bins of the ground plane once per Which. A ray tests the triangles of every bin its segment's box covers (no bin is skipped), each once.
        // AC-9: the bins are one flat grid, and each triangle's corner, edges and box are stored when it is binned; a ray skips a triangle whose box
        // misses the box of its segment (no such triangle can be hit) and tests the rest as Hit does, in the same order, with the same numbers.
        private const float BinSize = 0.25f, BinMargin = 1e-4f;
        private const int MaxBins = 1 << 22; // past this, the castle list is not binned (every ray then tests every triangle)
        private IReadOnlyList<Vector3> _indexed;
        private int _binX0, _binZ0, _binsWide, _binsDeep;
        private int[] _binStart = new int[0], _binIds = new int[0], _binFill = new int[0];
        private Vector3[] _corner = new Vector3[0], _edge1 = new Vector3[0], _edge2 = new Vector3[0];
        private float[] _lowX = new float[0], _highX = new float[0], _lowY = new float[0], _highY = new float[0], _lowZ = new float[0], _highZ = new float[0];
        private int[] _firstBinX = new int[0], _lastBinX = new int[0], _firstBinZ = new int[0], _lastBinZ = new int[0];
        private int[] _seen = new int[0];
        private int _stamp;

        private static void Grow<T>(ref T[] array, int count)
        {
            if (array.Length < count) array = new T[count + 1024];
        }

        private void Index(IReadOnlyList<Vector3> castle)
        {
            _indexed = null;
            int count = castle.Count / 3;
            if (_stamp > int.MaxValue - 1000000) { System.Array.Clear(_seen, 0, _seen.Length); _stamp = 0; } // a finder kept for many searches
            Grow(ref _seen, count); Grow(ref _corner, count); Grow(ref _edge1, count); Grow(ref _edge2, count);
            Grow(ref _lowX, count); Grow(ref _highX, count); Grow(ref _lowY, count); Grow(ref _highY, count); Grow(ref _lowZ, count); Grow(ref _highZ, count);
            Grow(ref _firstBinX, count); Grow(ref _lastBinX, count); Grow(ref _firstBinZ, count); Grow(ref _lastBinZ, count);
            int x0 = int.MaxValue, x1 = int.MinValue, z0 = int.MaxValue, z1 = int.MinValue;
            for (int id = 0; id < count; id++)
            {
                Vector3 a = castle[id * 3], b = castle[id * 3 + 1], c = castle[id * 3 + 2];
                _corner[id] = a; _edge1[id] = b - a; _edge2[id] = c - a;
                _lowX[id] = Mathf.Min(a.x, Mathf.Min(b.x, c.x)); _highX[id] = Mathf.Max(a.x, Mathf.Max(b.x, c.x));
                _lowY[id] = Mathf.Min(a.y, Mathf.Min(b.y, c.y)); _highY[id] = Mathf.Max(a.y, Mathf.Max(b.y, c.y));
                _lowZ[id] = Mathf.Min(a.z, Mathf.Min(b.z, c.z)); _highZ[id] = Mathf.Max(a.z, Mathf.Max(b.z, c.z));
                _firstBinX[id] = Mathf.FloorToInt(_lowX[id] / BinSize); _lastBinX[id] = Mathf.FloorToInt(_highX[id] / BinSize);
                _firstBinZ[id] = Mathf.FloorToInt(_lowZ[id] / BinSize); _lastBinZ[id] = Mathf.FloorToInt(_highZ[id] / BinSize);
                x0 = Mathf.Min(x0, _firstBinX[id]); x1 = Mathf.Max(x1, _lastBinX[id]);
                z0 = Mathf.Min(z0, _firstBinZ[id]); z1 = Mathf.Max(z1, _lastBinZ[id]);
            }
            if (count == 0 || (long)(x1 - x0 + 1) * (z1 - z0 + 1) > MaxBins) return;
            _binX0 = x0; _binZ0 = z0; _binsWide = x1 - x0 + 1; _binsDeep = z1 - z0 + 1;
            int bins = _binsWide * _binsDeep;
            Grow(ref _binStart, bins + 1); Grow(ref _binFill, bins);
            System.Array.Clear(_binStart, 0, bins + 1);
            int entries = 0;
            for (int id = 0; id < count; id++)
                for (int x = _firstBinX[id]; x <= _lastBinX[id]; x++)
                    for (int z = _firstBinZ[id]; z <= _lastBinZ[id]; z++) { _binStart[(x - x0) * _binsDeep + (z - z0) + 1]++; entries++; }
            for (int bin = 0; bin < bins; bin++) _binStart[bin + 1] += _binStart[bin];
            Grow(ref _binIds, entries);
            System.Array.Copy(_binStart, _binFill, bins);
            for (int id = 0; id < count; id++) // ids go into each bin in rising order, as the bins of a dictionary of lists held them
                for (int x = _firstBinX[id]; x <= _lastBinX[id]; x++)
                    for (int z = _firstBinZ[id]; z <= _lastBinZ[id]; z++) _binIds[_binFill[(x - x0) * _binsDeep + (z - z0)]++] = id;
            _indexed = castle;
        }

        private void CastBinned(IReadOnlyList<Vector3> triangles, Vector3 origin, Vector3 direction, float maxT, List<(float, Vector3)> hits)
        {
            Vector3 end = origin + direction * maxT;
            float lowest = Mathf.Min(origin.y, end.y) - BinMargin, highest = Mathf.Max(origin.y, end.y) + BinMargin;
            float left = Mathf.Min(origin.x, end.x) - BinMargin, right = Mathf.Max(origin.x, end.x) + BinMargin;
            float near = Mathf.Min(origin.z, end.z) - BinMargin, far = Mathf.Max(origin.z, end.z) + BinMargin;
            int x0 = Mathf.Max(Mathf.FloorToInt(left / BinSize), _binX0), x1 = Mathf.Min(Mathf.FloorToInt(right / BinSize), _binX0 + _binsWide - 1);
            int z0 = Mathf.Max(Mathf.FloorToInt(near / BinSize), _binZ0), z1 = Mathf.Min(Mathf.FloorToInt(far / BinSize), _binZ0 + _binsDeep - 1);
            _stamp++;
            for (int x = x0; x <= x1; x++)
                for (int z = z0; z <= z1; z++)
                {
                    if (!Crosses(origin, end, x, z)) continue; // the segment misses this bin, so none of its hits lies in it
                    int bin = (x - _binX0) * _binsDeep + (z - _binZ0);
                    for (int entry = _binStart[bin], last = _binStart[bin + 1]; entry < last; entry++)
                    {
                        int id = _binIds[entry];
                        if (_seen[id] == _stamp || _highY[id] < lowest || _lowY[id] > highest) continue;
                        _seen[id] = _stamp;
                        if (_highX[id] < left || _lowX[id] > right || _highZ[id] < near || _lowZ[id] > far) continue; // the segment cannot reach it
                        HitStored(_corner[id], _edge1[id], _edge2[id], origin, direction, maxT, hits);
                    }
                }
        }

        // Whether the ground-plane shadow of the segment from origin to end passes through bin (x, z), widened by BinMargin on every side.
        private static bool Crosses(Vector3 origin, Vector3 end, int x, int z)
        {
            float enter = 0f, leave = 1f;
            return Slab(origin.x, end.x - origin.x, x * BinSize - BinMargin, (x + 1) * BinSize + BinMargin, ref enter, ref leave)
                && Slab(origin.z, end.z - origin.z, z * BinSize - BinMargin, (z + 1) * BinSize + BinMargin, ref enter, ref leave);
        }

        private static bool Slab(float start, float delta, float low, float high, ref float enter, ref float leave)
        {
            if (Mathf.Abs(delta) < 1e-12f) return start >= low && start <= high;
            float a = (low - start) / delta, b = (high - start) / delta;
            if (a > b) { float swap = a; a = b; b = swap; }
            enter = Mathf.Max(enter, a); leave = Mathf.Min(leave, b);
            return enter <= leave;
        }

        // Hit, with the triangle's edges already taken (b - a and c - a, as Hit takes them).
        private static void HitStored(Vector3 a, Vector3 edge1, Vector3 edge2, Vector3 origin, Vector3 direction, float maxT, List<(float, Vector3)> hits)
        {
                Vector3 p = Vector3.Cross(direction, edge2);
                float det = Vector3.Dot(edge1, p);
                if (Mathf.Abs(det) < 1e-12f) return;
                float inverse = 1f / det;
                Vector3 offset = origin - a;
                float u = Vector3.Dot(offset, p) * inverse;
                if (u < 0f || u > 1f) return;
                Vector3 q = Vector3.Cross(offset, edge1);
                float v = Vector3.Dot(direction, q) * inverse;
                if (v < 0f || u + v > 1f) return;
                float t = Vector3.Dot(edge2, q) * inverse;
                if (t < 0f || t > maxT) return;
                Vector3 normal = Vector3.Cross(edge1, edge2);
                if (normal.sqrMagnitude < 1e-16f) return;
                hits.Add((t, normal.normalized));
        }

        private static void CastAll(IReadOnlyList<Vector3> triangles, Vector3 origin, Vector3 direction, float maxT, List<(float, Vector3)> hits)
        {
            for (int i = 0; i + 2 < triangles.Count; i += 3) Hit(triangles[i], triangles[i + 1], triangles[i + 2], origin, direction, maxT, hits);
        }

        private static void Hit(Vector3 a, Vector3 b, Vector3 c, Vector3 origin, Vector3 direction, float maxT, List<(float, Vector3)> hits)
        {
                Vector3 edge1 = b - a, edge2 = c - a;
                Vector3 p = Vector3.Cross(direction, edge2);
                float det = Vector3.Dot(edge1, p);
                if (Mathf.Abs(det) < 1e-12f) return;
                float inverse = 1f / det;
                Vector3 offset = origin - a;
                float u = Vector3.Dot(offset, p) * inverse;
                if (u < 0f || u > 1f) return;
                Vector3 q = Vector3.Cross(offset, edge1);
                float v = Vector3.Dot(direction, q) * inverse;
                if (v < 0f || u + v > 1f) return;
                float t = Vector3.Dot(edge2, q) * inverse;
                if (t < 0f || t > maxT) return;
                Vector3 normal = Vector3.Cross(edge1, edge2);
                if (normal.sqrMagnitude < 1e-16f) return;
                hits.Add((t, normal.normalized));
        }
    }
}
