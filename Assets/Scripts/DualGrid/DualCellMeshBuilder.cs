using System.Collections.Generic;
using CastleArchitect.Grid;
using UnityEngine;

namespace CastleArchitect.DualGrid
{
    /// <summary>
    /// Procedural geometry of one dual cell (story 031, ground heights and per-quarter output story 034). The quad is
    /// split at its bilinear midlines into four quarters, quarter i around corner i. A quarter is a solid prism when
    /// corner i is in <c>Here</c>. Faces are emitted only on the boundary of the occupied quarters, so any occupancy gives
    /// a closed surface:
    /// <list type="bullet">
    /// <item>a roof where the corner is not in <c>Above</c>;</item>
    /// <item>an underside where the corner is not in <c>Below</c> (also on level 0, which closes the mass on the ground);</item>
    /// <item>a wall on each half-midline (edge midpoint to centre) toward an empty neighbouring quarter, or a step wall
    /// when both quarters are occupied but their ground heights differ;</item>
    /// <item>a wall on the grid border where the quad edge has no neighbour.</item>
    /// </list>
    /// A quad edge shared with a neighbour never gets a face: the neighbour's quarter at the same vertex has the same
    /// occupancy. Pieces are built in the unit square and mapped by <see cref="QuadMath.Bilinear"/>, so walls stay
    /// vertical. Triangles wind clockwise seen from outside (Unity's front face).
    /// </summary>
    public static class DualCellMeshBuilder
    {
        /// <summary>
        /// Append the cell's faces to <paramref name="vertices"/> and <paramref name="triangles"/> on flat ground, with four
        /// unshared vertices per face.
        /// </summary>
        /// <param name="corners">The quad's four corners in canonical counter-clockwise order (XZ).</param>
        /// <param name="mask">Occupied corners here, above and below.</param>
        /// <param name="borderSides">Bit s set when the quad edge from corner s to s + 1 has no neighbouring quad.</param>
        /// <param name="levelHeight">World height of one level.</param>
        /// <param name="level">The cell's level; its floor is at <c>level * levelHeight</c>.</param>
        /// <param name="vertices">Receives the face vertices.</param>
        /// <param name="triangles">Receives the face triangles.</param>
        public static void Build(Vector2[] corners, DualCellMask mask, int borderSides, float levelHeight, int level,
            List<Vector3> vertices, List<int> triangles) =>
            Build(corners, mask, borderSides, levelHeight, level, null, vertices,
                new[] { triangles, triangles, triangles, triangles });

        /// <summary>
        /// As the flat overload, but each corner's level 0 floor sits at <paramref name="groundHeights"/> (world y, one per
        /// canonical corner; null for flat) and each face's triangles go to the list of the quarter that owns it, so a
        /// view can give each quarter its own sub-mesh.
        /// </summary>
        /// <param name="groundHeights">World height of level 0 at each corner, or null for zero.</param>
        /// <param name="quarterTriangles">Four lists, indexed by quarter; entries may be the same list.</param>
        public static void Build(Vector2[] corners, DualCellMask mask, int borderSides, float levelHeight, int level,
            float[] groundHeights, List<Vector3> vertices, List<int>[] quarterTriangles) =>
            Build(corners, mask, borderSides, levelHeight, level, groundHeights, vertices, quarterTriangles, null, 0, null);

        /// <summary>
        /// As the per-quarter overload, but a quarter in <paramref name="wallQuarters"/> takes its roof, underside and
        /// open side faces from its authored module in <paramref name="modules"/> (story 041, spec
        /// <c>authored-wall-modules-2026-12-05.md</c>) as a bottom and a top half-height piece chosen by
        /// <see cref="WallPieceSelector"/> (story 042). A quarter standing on air (story 043 slice 1), quarters of other shapes,
        /// border walls and ground-step walls stay procedural. With <paramref name="modules"/> null or
        /// <see cref="DualWallModuleSet.UseAuthoredWall"/> off the output equals the per-quarter overload's.
        /// </summary>
        /// <param name="modules">The module set, or null for the procedural look.</param>
        /// <param name="wallQuarters">Bit q set when quarter q has the Wall shape.</param>
        /// <param name="normals">
        /// When not null, receives one normal per added vertex, parallel to <paramref name="vertices"/>: the rotated authored
        /// normal for module vertices and <see cref="Vector3.zero"/> for procedural ones (the caller recalculates those).
        /// </param>
        /// <param name="aboveWalls">Bit q set when the quarter above q is drawn with wall pieces (story 043); 0 when unknown.</param>
        /// <param name="belowWalls">Bit q set when the quarter below q is drawn with wall pieces (story 043); 0 when unknown.</param>
        /// <param name="roofTriangles">
        /// When not null, receives the triangles of the procedural roofs in place of <paramref name="quarterTriangles"/>, so a
        /// view can give them their own material (the cut cap of story 025).
        /// </param>
        public static void Build(Vector2[] corners, DualCellMask mask, int borderSides, float levelHeight, int level,
            float[] groundHeights, List<Vector3> vertices, List<int>[] quarterTriangles, DualWallModuleSet modules,
            int wallQuarters, List<Vector3> normals, List<int> roofTriangles = null, int aboveWalls = 0, int belowWalls = 0)
        {
            bool authoredOn = modules != null && modules.IsUsable;
            float Bottom(int quarter) => (groundHeights != null ? groundHeights[quarter] : 0f) + level * levelHeight;

            Vector3 Point(Vector2 unit, float y)
            {
                Vector2 flat = QuadMath.Bilinear(corners, unit);
                return new Vector3(flat.x, y, flat.y);
            }

            void Face(List<int> triangles, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                int start = vertices.Count;
                vertices.Add(a); vertices.Add(b); vertices.Add(c); vertices.Add(d);
                if (normals != null) for (int i = 0; i < 4; i++) normals.Add(Vector3.zero);
                triangles.Add(start); triangles.Add(start + 1); triangles.Add(start + 2);
                triangles.Add(start); triangles.Add(start + 2); triangles.Add(start + 3);
            }

            // A vertical face along a quarter's counter-clockwise boundary edge a -> b, from y0 up to y1.
            void Wall(int quarter, Vector2 a, Vector2 b, float y0, float y1) =>
                Face(quarterTriangles[quarter], Point(a, y0), Point(a, y1), Point(b, y1), Point(b, y0));

            // The half-midline a -> b between a quarter and its neighbour `other`.
            void Side(int quarter, int other, Vector2 a, Vector2 b, bool authored)
            {
                float bottom = Bottom(quarter), top = bottom + levelHeight;
                if (!DualCellMask.Has(mask.Here, other))
                {
                    if (!authored) Wall(quarter, a, b, bottom, top); // an authored module closes this side itself
                    return;
                }
                // Both occupied: only a ground step leaves a gap, closed by the quarter that stands higher / lower.
                float otherBottom = Bottom(other), otherTop = otherBottom + levelHeight;
                if (top > otherTop) Wall(quarter, a, b, otherTop, top);
                if (bottom < otherBottom) Wall(quarter, a, b, bottom, otherBottom);
            }

            // Story 042: each wall quarter takes a bottom and a top piece chosen from its neighbours; -1 stays procedural.
            int[] pieceCodes = null, bottomCodes = null;
            if (authoredOn && wallQuarters != 0)
            {
                pieceCodes = new int[4];
                bottomCodes = new int[4];
                WallPieceSelector.Select(mask, wallQuarters, aboveWalls, belowWalls, level, borderSides, groundHeights, pieceCodes, bottomCodes);
            }

            for (int quarter = 0; quarter < 4; quarter++)
            {
                if (!DualCellMask.Has(mask.Here, quarter)) continue;
                float bottom = Bottom(quarter), top = bottom + levelHeight;
                int next = (quarter + 1) % 4, previous = (quarter + 3) % 4;
                Vector2 corner = QuadMath.UnitCorner(quarter);
                Vector2 nextMid = QuadMath.UnitEdgeMidpoint(quarter);
                Vector2 previousMid = QuadMath.UnitEdgeMidpoint(previous);
                Vector2 centre = QuadMath.UnitCentre;

                // The quarter's boundary, counter-clockwise from above: corner, nextMid, centre, previousMid.
                bool authored = pieceCodes != null && pieceCodes[quarter] >= 0;
                if (authored)
                {
                    AppendModule(modules.GetPiece(false, bottomCodes[quarter]), corners, quarter, bottom, levelHeight, vertices, quarterTriangles[quarter], normals);
                    AppendModule(modules.GetPiece(true, pieceCodes[quarter]), corners, quarter, bottom, levelHeight, vertices, quarterTriangles[quarter], normals);
                }
                else
                {
                    if (!DualCellMask.Has(mask.Above, quarter))
                        Face(roofTriangles ?? quarterTriangles[quarter], Point(corner, top), Point(previousMid, top),
                            Point(centre, top), Point(nextMid, top));
                    if (!DualCellMask.Has(mask.Below, quarter))
                        Face(quarterTriangles[quarter], Point(corner, bottom), Point(nextMid, bottom), Point(centre, bottom), Point(previousMid, bottom));
                }

                Side(quarter, next, nextMid, centre, authored);
                Side(quarter, previous, centre, previousMid, authored);
                if (Border(borderSides, quarter)) Wall(quarter, corner, nextMid, bottom, top);
                if (Border(borderSides, previous)) Wall(quarter, previousMid, corner, bottom, top);
            }
        }

        // Spec rule 3: module (x, z) runs along corner -> nextMid and corner -> previousMid, y is one level. Normals use the
        // inverse transpose of the mapping's Jacobian, so they follow the deformation (the y scale is the level height).
        private static void AppendModule(WallModule module, Vector2[] corners, int quarter, float bottom,
            float levelHeight, List<Vector3> vertices, List<int> triangles, List<Vector3> normals)
        {
            Vector2 corner = QuadMath.UnitCorner(quarter);
            Vector2 alongNext = QuadMath.UnitEdgeMidpoint(quarter) - corner;
            Vector2 alongPrevious = QuadMath.UnitEdgeMidpoint((quarter + 3) % 4) - corner;
            int start = vertices.Count;
            for (int i = 0; i < module.Vertices.Length; i++)
            {
                Vector3 m = module.Vertices[i];
                Vector2 unit = corner + m.x * alongNext + m.z * alongPrevious;
                Vector2 flat = QuadMath.Bilinear(corners, unit);
                vertices.Add(new Vector3(flat.x, bottom + m.y * levelHeight, flat.y));
                if (normals == null) continue;

                float u = unit.x, w = unit.y;
                Vector2 du = (1f - w) * (corners[1] - corners[0]) + w * (corners[2] - corners[3]);
                Vector2 dw = (1f - u) * (corners[3] - corners[0]) + u * (corners[2] - corners[1]);
                Vector2 jx = du * alongNext.x + dw * alongNext.y;
                Vector2 jz = du * alongPrevious.x + dw * alongPrevious.y;
                float det = jx.x * jz.y - jz.x * jx.y;
                Vector3 n = module.Normals[i];
                Vector3 world = Mathf.Abs(det) < 1e-12f
                    ? n
                    : new Vector3((jz.y * n.x - jx.y * n.z) / det, n.y / levelHeight, (-jz.x * n.x + jx.x * n.z) / det);
                normals.Add(world.normalized);
            }
            for (int i = 0; i < module.Triangles.Length; i++) triangles.Add(start + module.Triangles[i]);
        }

        private static bool Border(int borderSides, int side) => (borderSides >> side & 1) != 0;
    }
}
