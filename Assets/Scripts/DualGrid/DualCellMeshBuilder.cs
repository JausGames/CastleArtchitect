using System.Collections.Generic;
using CastleArchitect.Grid;
using UnityEngine;

namespace CastleArchitect.DualGrid
{
    /// <summary>
    /// Procedural geometry of one dual cell (story 031). The quad is split at its bilinear midlines into four quarters,
    /// quarter i around corner i. A quarter is a solid prism when corner i is in <c>Here</c>. Faces are emitted only on
    /// the boundary of the occupied quarters, so any occupancy gives a closed surface:
    /// <list type="bullet">
    /// <item>a roof where the corner is not in <c>Above</c>;</item>
    /// <item>an underside where the corner is not in <c>Below</c> (also on level 0, which closes the mass on the ground);</item>
    /// <item>a wall on each half-midline (edge midpoint to centre) toward an empty neighbouring quarter;</item>
    /// <item>a wall on the grid border where the quad edge has no neighbour.</item>
    /// </list>
    /// A quad edge shared with a neighbour never gets a face: the neighbour's quarter at the same vertex has the same
    /// occupancy. Pieces are built in the unit square and mapped by <see cref="QuadMath.Bilinear"/>, so walls stay
    /// vertical. Triangles wind clockwise seen from outside (Unity's front face).
    /// </summary>
    public static class DualCellMeshBuilder
    {
        /// <summary>
        /// Append the cell's faces to <paramref name="vertices"/> and <paramref name="triangles"/>, with four unshared
        /// vertices per face.
        /// </summary>
        /// <param name="corners">The quad's four corners in canonical counter-clockwise order (XZ).</param>
        /// <param name="mask">Occupied corners here, above and below.</param>
        /// <param name="borderSides">Bit s set when the quad edge from corner s to s + 1 has no neighbouring quad.</param>
        /// <param name="levelHeight">World height of one level.</param>
        /// <param name="level">The cell's level; its floor is at <c>level * levelHeight</c>.</param>
        public static void Build(Vector2[] corners, DualCellMask mask, int borderSides, float levelHeight, int level,
            List<Vector3> vertices, List<int> triangles)
        {
            float bottom = level * levelHeight;
            float top = bottom + levelHeight;

            Vector3 Point(Vector2 unit, float y)
            {
                Vector2 flat = QuadMath.Bilinear(corners, unit);
                return new Vector3(flat.x, y, flat.y);
            }

            void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                int start = vertices.Count;
                vertices.Add(a); vertices.Add(b); vertices.Add(c); vertices.Add(d);
                triangles.Add(start); triangles.Add(start + 1); triangles.Add(start + 2);
                triangles.Add(start); triangles.Add(start + 2); triangles.Add(start + 3);
            }

            // A vertical face along a quarter's counter-clockwise boundary edge a -> b.
            void Wall(Vector2 a, Vector2 b) =>
                Face(Point(a, bottom), Point(a, top), Point(b, top), Point(b, bottom));

            for (int quarter = 0; quarter < 4; quarter++)
            {
                if (!DualCellMask.Has(mask.Here, quarter)) continue;
                int next = (quarter + 1) % 4, previous = (quarter + 3) % 4;
                Vector2 corner = QuadMath.UnitCorner(quarter);
                Vector2 nextMid = QuadMath.UnitEdgeMidpoint(quarter);
                Vector2 previousMid = QuadMath.UnitEdgeMidpoint(previous);
                Vector2 centre = QuadMath.UnitCentre;

                // The quarter's boundary, counter-clockwise from above: corner, nextMid, centre, previousMid.
                if (!DualCellMask.Has(mask.Above, quarter))
                    Face(Point(corner, top), Point(previousMid, top), Point(centre, top), Point(nextMid, top));
                if (!DualCellMask.Has(mask.Below, quarter))
                    Face(Point(corner, bottom), Point(nextMid, bottom), Point(centre, bottom), Point(previousMid, bottom));

                if (!DualCellMask.Has(mask.Here, next)) Wall(nextMid, centre);
                if (!DualCellMask.Has(mask.Here, previous)) Wall(centre, previousMid);
                if (Border(borderSides, quarter)) Wall(corner, nextMid);
                if (Border(borderSides, previous)) Wall(previousMid, corner);
            }
        }

        private static bool Border(int borderSides, int side) => (borderSides >> side & 1) != 0;
    }
}
