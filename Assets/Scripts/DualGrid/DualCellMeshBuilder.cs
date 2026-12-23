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
        /// <summary>Opt-in diagnostic of actual house surface dispatches; null during normal rendering.</summary>
        public static HouseFaceAudit ActiveHouseAudit;

        /// <summary>
        /// Story 048 house styles of one cell. Bit q is quarter q. Stone is a whole stone storey (level 0 under a stone-based level 1, the house's
        /// own plaster piece in the stone material); Plinth is a plaster storey with a stone plinth and ledge under its window sills.
        /// The lists receive the plinth and ledge attachments of the cell (drawn in the wall's stone material); null lists drop them.
        /// </summary>
        public sealed class HouseStyleInputs
        {
            /// <summary>Quarters drawn as a full stone storey.</summary>
            public int Stone;
            /// <summary>Stone quarters with another house storey above: they get a stone ledge on top.</summary>
            public int Ledge;
            /// <summary>Quarters whose house block above or below is a stone storey: a wall beside it carries its course on into it (rework 4d).</summary>
            public int StoneAbove, StoneBelow;
            /// <summary>Ledge attachment mesh lists.</summary>
            public List<Vector3> LedgeVertices, LedgeNormals;
            /// <summary>Ledge attachment triangles.</summary>
            public List<int> LedgeTriangles;
        }

        /// <summary>Emitted house surfaces, including procedural closures missed by quarter-selection counts.</summary>
        public sealed class HouseFaceAudit
        {
            /// <summary>One actual dispatch and its emitted index range.</summary>
            public sealed class Emission
            {
                /// <summary>Surface family and authored provenance.</summary>
                public string Kind;
                /// <summary>True only when the vertices came from an authored piece.</summary>
                public bool Authored;
                /// <summary>Destination indices and range, for missing-face fault checks.</summary>
                public List<int> Indices;
                /// <summary>First index and emitted index count.</summary>
                public int Start, Count;
                /// <summary>Owning house quarter.</summary>
                public int Quarter;
            }
            /// <summary>Surface dispatch records from real output.</summary>
            public readonly List<Emission> Emissions=new List<Emission>();
            internal void Record(int quarter,string kind,bool authored,List<int> indices,int start)
            {if(indices.Count>start)Emissions.Add(new Emission{Quarter=quarter,Kind=kind,Authored=authored,Indices=indices.GetRange(start,indices.Count-start),Start=0,Count=indices.Count-start});}
        }

        /// <summary>View-owned fitting of immutable upper-storey plaster pieces, shared across storeys on the same quad.</summary>
        public sealed class HousePieceFitCache
        {
            private readonly GridData _grid;
            private readonly float _height;
            private readonly Dictionary<WallModule,WallModule[]> _pieces=new Dictionary<WallModule,WallModule[]>();
            private readonly Vector2[] _corners=new Vector2[4];
            /// <summary>Bind the cache to an immutable grid and storey height.</summary>
            public HousePieceFitCache(GridData grid,float height){_grid=grid;_height=height;}
            /// <summary>Discard fitted data after the canonical source changes.</summary>
            public void Clear()=>_pieces.Clear();
            internal void Append(WallModule source,int quad,int quarter,float bottom,List<Vector3> vertices,List<int> triangles,List<Vector3> normals)
            {
                if(!_pieces.TryGetValue(source,out var slots))_pieces[source]=slots=new WallModule[_grid.Quads.Count*4];
                int slot=quad*4+quarter;var fitted=slots[slot];
                if(fitted==null)
                {
                    for(int i=0;i<4;i++)_corners[i]=_grid.Vertices[_grid.Quads[quad][i]];
                    var v=new List<Vector3>();var n=new List<Vector3>();var t=new List<int>();
                    AppendModule(source,_corners,quarter,0f,_height,v,t,n);
                    fitted=new WallModule(v.ToArray(),n.ToArray(),t.ToArray());slots[slot]=fitted;
                }
                int start=vertices.Count;
                // Keep the original bottom + canonicalY * height expression: the JIT can fuse it, so adding a
                // pre-rounded fitted Y would differ by one float ULP at some nonintegral terrain floors.
                for(int i=0;i<fitted.Vertices.Length;i++)
                {var p=fitted.Vertices[i];vertices.Add(new Vector3(p.x,bottom+source.Vertices[i].y*_height,p.z));}
                if(normals!=null)normals.AddRange(fitted.Normals);
                foreach(int index in fitted.Triangles)triangles.Add(start+index);
            }
        }
        // Where a neck ends on the line from the tower's point (0) to the edge midpoint (1): deep inside the octagon, never seen.
        private const float NeckEnd = 0.02f;

        // How far a raised neck's underside rises there, in world units: just enough that it does not lie on the block under the tower.
        private const float NeckRise = 0.005f;

        /// <summary>
        /// The tower quarters of a cell and the necks that join walls and houses to them (story 045). A tower is an octagon column that
        /// <see cref="DualCastleView"/> draws round its point, so the cell leaves its quarter empty apart from necks. A neck is the half of
        /// the tower's quarter next to one occupied neighbour: the triangle from their shared half-midline almost to the tower's point, in the
        /// neighbour's material and height, which ends inside the octagon. Neck bit <c>2 * q + s</c> belongs to tower quarter q; s is 0
        /// for the neck from its next neighbour and 1 for the one from its previous neighbour.
        /// </summary>
        public struct TowerQuarters
        {
            /// <summary>Bit q set when quarter q holds no block the cell draws: a tower drawn as a column, or only necks.</summary>
            public int Quarters;

            /// <summary>The necks of this level.</summary>
            public int Necks;

            /// <summary>The neck goes on in the level above, so it has no roof.</summary>
            public int NecksAbove;

            /// <summary>The neck goes on in the level below, so it has no underside.</summary>
            public int NecksBelow;

            /// <summary>The neighbour stands on other ground, so its top can be level with the tower's: the neck's roof dips toward its end.</summary>
            public int Dipped;

            /// <summary>The tower stands on a block here: the neck's underside rises toward its end, so it does not lie on that block's top.</summary>
            public int Raised;

            /// <summary>Whether two cells have the same towers and necks.</summary>
            public bool Equals(TowerQuarters other) => Quarters == other.Quarters && Necks == other.Necks && NecksAbove == other.NecksAbove &&
                NecksBelow == other.NecksBelow && Dipped == other.Dipped && Raised == other.Raised;
        }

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
        /// <param name="towers">Quarters of <paramref name="mask"/> that are drawn elsewhere as tower columns, and their necks (story 045).</param>
        /// <param name="neckDip">How far a dipped neck's roof falls at the neck's end, in world units.</param>
        public static void Build(Vector2[] corners, DualCellMask mask, int borderSides, float levelHeight, int level,
            float[] groundHeights, List<Vector3> vertices, List<int>[] quarterTriangles, DualWallModuleSet modules,
            int wallQuarters, List<Vector3> normals, List<int> roofTriangles = null, int aboveWalls = 0, int belowWalls = 0,
            TowerQuarters towers = default, float neckDip = 0f, int houseQuarters = 0, List<int> timberTriangles = null, int housesAbove = 0, int housesBelow = 0, List<Vector3> timberVertices = null,List<Vector3> timberNormals = null,HousePieceFitCache houseFits=null,int quadIndex=0,IReadOnlyList<Vector2>[] houseOccupancy=null,HouseStyleInputs styles=null)
        {
            bool authoredOn = modules != null && modules.IsUsable;
            DualHousePieceSet houseSet=authoredOn ? modules.Houses : null;
            // The authored walls' course groove has one fixed world depth on every cell: that of the house kit's groove wedge (story 048 rework 4h).
            GrooveFit grooveFit=houseSet!=null && houseSet.HasStyleKit && houseSet.GrooveDepth>0f ? new GrooveFit(houseSet.GrooveDepth,houseSet.GrooveWidth,houseSet.ReferenceQuarter) : null;
            // Story 048: stone bases need the authored house kit and no terrain-step slabs; otherwise the cell is drawn as before.
            HouseStyleInputs styleIn = houseOccupancy == null && houseSet != null && houseSet.HasStyleKit && styles != null ? styles : null;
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

            void Triangle(List<int> triangles, Vector3 a, Vector3 b, Vector3 c)
            {
                int start = vertices.Count;
                vertices.Add(a); vertices.Add(b); vertices.Add(c);
                if (normals != null) for (int i = 0; i < 3; i++) normals.Add(Vector3.zero);
                triangles.Add(start); triangles.Add(start + 1); triangles.Add(start + 2);
            }

            bool House(int quarter) => (houseQuarters & (1<<quarter))!=0;
            void Record(int quarter,string kind,bool authored,List<int> indices,int start)
            {if(House(quarter))ActiveHouseAudit?.Record(quarter,kind,authored,indices,start);}

            // Border closures reuse the authored cap rows. Canonical clipping/rotation happens before the
            // same wall fitter; the border lip and horizontal cap therefore have identical endpoints.
            WallModule BorderSide(bool upper,bool exposed)
            {
                int code=DualWallModuleSet.NextBit | (exposed?DualWallModuleSet.NextFeatureBit:DualWallModuleSet.CoveredBit);
                var source=houseSet.GetPiece(upper,code);var indices=new List<int>();
                for(int t=0;t<source.Triangles.Length;t+=3)
                {
                    int a=source.Triangles[t],b=source.Triangles[t+1],c=source.Triangles[t+2];
                    if(Vector3.Cross(source.Vertices[b]-source.Vertices[a],source.Vertices[c]-source.Vertices[a]).x<=1e-9f)continue;
                    indices.Add(a);indices.Add(b);indices.Add(c);
                }
                var sideSource=new WallModule(source.Vertices,source.Normals,indices.ToArray());
                var profile=houseSet.CapProfile(upper);
                return profile.x>1e-5f?SplitHouseSide(sideSource,profile.x):sideSource;
            }
            void HouseHalf(bool upper,int code,int quarter,float bottom,float height,List<int> indices)
            {
                var source=houseSet.GetPiece(upper,code);
                bool nextBorder=Border(borderSides,quarter),previousBorder=Border(borderSides,(quarter+3)%4);
                if(nextBorder || previousBorder)
                    source=HouseBorderCap(houseSet,source,upper,nextBorder,previousBorder,
                        (code & DualWallModuleSet.CoveredBit)==0 && (upper || level>0));
                AppendModule(source,corners,quarter,bottom,height,vertices,indices,normals);
            }

            // A vertical face along a quarter's counter-clockwise boundary edge a -> b, from y0 up to y1.
            void Wall(int quarter, Vector2 a, Vector2 b, float y0, float y1,int side)
            {
                var indices=quarterTriangles[quarter];int start=indices.Count;
                bool house=House(quarter) && houseSet!=null;
                if(house && side>=2)
                {
                    for(int half=0;half<2;half++)
                    {
                        bool upper=half!=0,exposed=upper?!DualCellMask.Has(mask.Above,quarter):level>0 && !DualCellMask.Has(mask.Below,quarter);
                        var source=BorderSide(upper,exposed);
                        AppendHousePatch(source,corners,quarter,v=>side==2?new Vector3(v.z,y0+v.y*(y1-y0),1f-v.x):new Vector3(1f-v.x,y0+v.y*(y1-y0),1f-v.z),
                            vertices,indices,normals);
                    }
                }
                else if(house)AppendModule(houseSet.SidePiece(side),corners,quarter,y0,y1-y0,vertices,indices,normals);
                else Face(indices, Point(a, y0), Point(a, y1), Point(b, y1), Point(b, y0));
                Record(quarter,side>=2?"border":"side/terrain",house,indices,start);
            }

            // The half-midline a -> b between a quarter and its neighbour `other`.
            void Side(int quarter, int other, Vector2 a, Vector2 b, bool authored)
            {
                float bottom = Bottom(quarter), top = bottom + levelHeight;
                int side=other==(quarter+1)%4?0:1;
                // Story 045: a neck carries on from here, or no tower stands beside this side at its height.
                int neck = 1 << (other * 2 + (quarter == (other + 1) % 4 ? 0 : 1));
                if ((towers.Necks & neck) != 0) return;
                if(houseOccupancy!=null && houseSet!=null && House(quarter) && (towers.Quarters & (1<<other))==0)return; // physical slabs close exactly the exposed intervals
                if ((towers.Quarters >> other & 1) != 0)
                {
                    Wall(quarter, a, b, bottom, top,side);
                    return;
                }
                if (!DualCellMask.Has(mask.Here, other))
                {
                    if (!authored) Wall(quarter, a, b, bottom, top,side); // an authored module closes this side itself
                    return;
                }
                // Both occupied: only a ground step leaves a gap, closed by the quarter that stands higher / lower.
                float otherBottom = Bottom(other), otherTop = otherBottom + levelHeight;
                if (top > otherTop) Wall(quarter, a, b, houseSet!=null && House(quarter)?Mathf.Max(bottom,otherTop):otherTop, top,side);
                if (bottom < otherBottom) Wall(quarter, a, b, bottom, houseSet!=null && House(quarter)?Mathf.Min(top,otherBottom):otherBottom,side);
            }

            // Story 045: the necks of a tower quarter, each a prism on the triangle of an edge midpoint, the centre and the neck's end, a
            // point on the quad edge near the tower's corner, so that necks from opposite sides do not touch.
            void Necks(int tower)
            {
                int both = towers.Necks >> (tower * 2) & 3, above = towers.NecksAbove >> (tower * 2) & 3, below = towers.NecksBelow >> (tower * 2) & 3;
                int next = (tower + 1) % 4, previous = (tower + 3) % 4;
                Vector2 corner = QuadMath.UnitCorner(tower), centre = QuadMath.UnitCentre;
                Vector2 End(int side) => Vector2.Lerp(corner, QuadMath.UnitEdgeMidpoint(side == 0 ? tower : previous), NeckEnd);
                // The heights at a neck's end: an open roof dips there and an open underside rises where the tower stands on a block.
                float Roof(int side) => Bottom(side == 0 ? next : previous) + levelHeight - (((towers.Dipped >> (tower * 2) & ~above) >> side & 1) != 0 ? neckDip : 0f);
                float Underside(int side) => Bottom(side == 0 ? next : previous) + (((towers.Raised >> (tower * 2) & ~below) >> side & 1) != 0 ? NeckRise : 0f);

                // Neck boundaries are straight physical segments, including on warped grids. An affine canonical
                // cage keeps source intermediate samples on those segments, rather than curving a diagonal through
                // the cell's bilinear map. All final vertices/normals still go through the shared wall fitter.
                Vector2 cageOrigin=QuadMath.Bilinear(corners,corner);
                Vector2 cageX=QuadMath.Bilinear(corners,QuadMath.UnitEdgeMidpoint(tower))-cageOrigin;
                Vector2 cageZ=new Vector2(-cageX.y,cageX.x);
                Vector2[] cage={cageOrigin,cageOrigin+2f*cageX,cageOrigin+2f*(cageX+cageZ),cageOrigin+2f*cageZ};
                Vector3 Canonical(Vector2 physical,float y)
                {
                    Vector2 delta=physical-cageOrigin;
                    return new Vector3(Vector2.Dot(delta,cageX)/cageX.sqrMagnitude,y,Vector2.Dot(delta,cageZ)/cageZ.sqrMagnitude);
                }
                void NeckFace(int owner,List<int> indices,Vector2 a,float aBottom,float aTop,Vector2 b,float bBottom,float bTop)
                {
                    if(!House(owner) || houseSet==null)
                    {Face(indices,Point(a,aBottom),Point(a,aTop),Point(b,bTop),Point(b,bBottom));return;}
                    Vector2 physicalA=QuadMath.Bilinear(corners,a),physicalB=QuadMath.Bilinear(corners,b);
                    AppendHousePatch(houseSet.SidePiece(0),cage,0,v=>Canonical(Vector2.Lerp(physicalA,physicalB,v.z),
                        Mathf.Lerp(Mathf.Lerp(aBottom,bBottom,v.z),Mathf.Lerp(aTop,bTop,v.z),v.y)),vertices,indices,normals);
                }
                void NeckTriangle(int owner,List<int> indices,bool top,Vector2 a,float ay,Vector2 b,float by,Vector2 c,float cy)
                {
                    if(!House(owner) || houseSet==null)
                    {Triangle(indices,Point(a,ay),Point(b,by),Point(c,cy));return;}
                    Vector2 physicalA=QuadMath.Bilinear(corners,a),physicalB=QuadMath.Bilinear(corners,b),physicalC=QuadMath.Bilinear(corners,c);
                    // A cap-only authored square collapses one edge onto a triangle vertex. The collapsed source
                    // triangle is removed before the unchanged wall fitter sees it.
                    AppendHousePatch(houseSet.GetPiece(top,0),cage,0,v=>
                    {
                        float x=v.x,z=top?1f-v.z:v.z;
                        return Canonical(Vector2.Lerp(physicalA,Vector2.Lerp(physicalB,physicalC,z),x),Mathf.Lerp(ay,Mathf.Lerp(by,cy,z),x));
                    },vertices,indices,normals);
                }

                // Two necks at one height fill the quarter together: a third prism closes the wedge between them, and no face stands inside.
                bool joined = both == 3 && Bottom(next) == Bottom(previous);
                for (int side = 0; side < 2; side++)
                {
                    if ((both >> side & 1) == 0) continue;
                    int owner = side == 0 ? next : previous, edge = side == 0 ? tower : previous;
                    float bottom = Bottom(owner), top = bottom + levelHeight;
                    Vector2 middle = QuadMath.UnitEdgeMidpoint(edge), end = End(side);
                    // Counter-clockwise from above: the neck's end, then these two.
                    Vector2 first = side == 0 ? middle : centre, second = side == 0 ? centre : middle;
                    List<int> triangles = quarterTriangles[owner];
                    int neckStart=triangles.Count;
                    int roofStart=roofTriangles?.Count??0;
                    bool border = Border(borderSides, edge);
                    if ((above >> side & 1) == 0) NeckTriangle(owner,roofTriangles ?? triangles,true,end,Roof(side),second,top,first,top);
                    if ((below >> side & 1) == 0) NeckTriangle(owner,triangles,false,end,Underside(side),first,bottom,second,bottom);
                    // The sides from the end to `first` and from `second` back to it: one on the quad edge, one facing the open.
                    if (side == 0 ? border : !joined)
                        NeckFace(owner,triangles,end,Underside(side),Roof(side),first,bottom,top);
                    if (side == 0 ? !joined : border)
                        NeckFace(owner,triangles,second,bottom,top,end,Underside(side),Roof(side));
                    Record(owner,"tower neck",houseSet!=null && House(owner),triangles,neckStart);
                    if(roofTriangles!=null)Record(owner,"tower neck roof",houseSet!=null && House(owner),roofTriangles,roofStart);
                }
                if (!joined) return;
                List<int> wedge = quarterTriangles[next];
                int wedgeStart=wedge.Count,wedgeRoofStart=roofTriangles?.Count??0;
                float foot = Bottom(next), head = foot + levelHeight;
                if (above != 3) NeckTriangle(next,roofTriangles ?? wedge,true,End(0),Roof(0),End(1),Roof(1),centre,head);
                if (below != 3) NeckTriangle(next,wedge,false,End(0),Underside(0),centre,foot,End(1),Underside(1));
                NeckFace(next,wedge,End(1),Underside(1),Roof(1),End(0),Underside(0),Roof(0));
                Record(next,"tower neck wedge",houseSet!=null && House(next),wedge,wedgeStart);
                if(roofTriangles!=null)Record(next,"tower neck wedge roof",houseSet!=null && House(next),roofTriangles,wedgeRoofStart);
            }

            // Story 042: each wall quarter takes a bottom and a top piece chosen from its neighbours; -1 stays procedural.
            int[] pieceCodes = null, bottomCodes = null;
            if (authoredOn && wallQuarters != 0)
            {
                pieceCodes = new int[4];
                bottomCodes = new int[4];
                // Stone course features stop at plaster: occupancy still includes both families, but feature continuation does not.
                // Story 048 rework 4d: a stone house carries the wall's course on, so for the wall's feature and end flags only, stone house
                // quarters count as wall (their own pieces come from the house selection below).
                int stoneHere = styleIn != null ? styleIn.Stone & houseQuarters : 0, stoneUp = styleIn != null ? styleIn.StoneAbove & housesAbove : 0,
                    stoneDown = styleIn != null ? styleIn.StoneBelow & housesBelow : 0;
                WallPieceSelector.Select(mask, wallQuarters & ~(houseQuarters & ~stoneHere), aboveWalls & ~(housesAbove & ~stoneUp), belowWalls & ~(housesBelow & ~stoneDown),
                    level, borderSides, groundHeights, pieceCodes, bottomCodes);
                if(houseQuarters != 0 && houseSet != null)
                {
                    var houseTop=new int[4];var houseBottom=new int[4];
                    // Plaster shares the existing silhouette/cap endpoint rules. Only the source family differs:
                    // the house kit removes stone courses while preserving exposed-cap feature/end flags.
                    WallPieceSelector.Select(mask,houseQuarters,housesAbove,housesBelow,level,borderSides,groundHeights,houseTop,houseBottom);
                    for(int q=0;q<4;q++)if((houseQuarters & (1<<q))!=0 && DualCellMask.Has(mask.Here,q))
                    {pieceCodes[q]=houseTop[q];bottomCodes[q]=houseBottom[q];}
                }
            }

            for (int quarter = 0; quarter < 4; quarter++)
            {
                if (!DualCellMask.Has(mask.Here, quarter)) continue;
                if ((towers.Necks >> (quarter * 2) & 3) != 0) Necks(quarter);
                if ((towers.Quarters >> quarter & 1) != 0) continue;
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
                    int pieceStart=quarterTriangles[quarter].Count;
                    int ownBit = 1 << quarter;
                    // Story 048 (rework): a stone storey is the house's own plaster piece drawn in the stone material (the cell gives
                    // it the stone key), so it keeps the house outline and corners. A plinth quarter is plaster with a stone plinth.
                    bool stoneFull = styleIn != null && (styleIn.Stone & ownBit) != 0, ledge = styleIn != null && (styleIn.Ledge & ownBit) != 0;
                    bool house = (houseQuarters & ownBit) != 0 && houseSet != null;
                    if(house && houseOccupancy!=null)
                    {
                        // Neighbour spans come from different float arithmetic (ground+(level+1)*h versus
                        // ground+level*h+h), so equal heights can differ by an ulp. Boundaries within SlabSnap of
                        // our own bottom or top, or of each other, are the same height: snapping keeps head==top
                        // exact so the storey mask still decides our own continuation, and no sliver slab appears.
                        const float SlabSnap=1e-5f;
                        var boundaries=new List<float>{bottom,top};
                        for(int other=0;other<4;other++)if(other!=quarter && (towers.Quarters & (1<<other))==0)
                            foreach(var span in houseOccupancy[other])
                            {
                                if(span.x>bottom+SlabSnap && span.x<top-SlabSnap)boundaries.Add(span.x);
                                if(span.y>bottom+SlabSnap && span.y<top-SlabSnap)boundaries.Add(span.y);
                            }
                        boundaries.Sort();
                        for(int i=boundaries.Count-2;i>0;i--)if(boundaries[i+1]-boundaries[i]<SlabSnap)boundaries.RemoveAt(i);
                        bool Filled(int other,float y)
                        {
                            if((towers.Quarters & (1<<other))!=0)return DualCellMask.Has(mask.Here,other);
                            foreach(var span in houseOccupancy[other])if(y>=span.x && y<span.y)return true;
                            return false;
                        }
                        for(int slab=0;slab<boundaries.Count-1;slab++)
                        {
                            float foot=boundaries[slab],head=boundaries[slab+1];if(head-foot<1e-6f)continue;
                            float middle=(foot+head)*0.5f;
                            byte Occupied(float y)
                            {
                                byte occupied=0;
                                for(int q=0;q<4;q++)if(q==quarter ? y>=bottom && y<top : Filled(q,y))occupied|=(byte)(1<<q);
                                return occupied;
                            }
                            byte here=Occupied(middle),above=Occupied(head+SlabSnap),below=Occupied(foot-SlabSnap);
                            // Our own continuation is determined by the real storey mask at its outer ends.
                            if(head==top && DualCellMask.Has(mask.Above,quarter))above|=(byte)(1<<quarter);
                            if(foot==bottom && DualCellMask.Has(mask.Below,quarter))below|=(byte)(1<<quarter);
                            var slabTop=new int[4];var slabBottom=new int[4];
                            WallPieceSelector.Select(new DualCellMask(here,above,below),houseQuarters & here,
                                houseQuarters & above,houseQuarters & below,level,borderSides,null,slabTop,slabBottom);
                            int lower=slabBottom[quarter],upper=slabTop[quarter];
                            HouseHalf(false,lower,quarter,foot,head-foot,quarterTriangles[quarter]);
                            HouseHalf(true,upper,quarter,foot,head-foot,quarterTriangles[quarter]);
                        }
                    }
                    else if(house && level>0 && houseFits!=null && !Border(borderSides,quarter) && !Border(borderSides,previous))
                    {
                        houseFits.Append(houseSet.GetPiece(false,bottomCodes[quarter]),quadIndex,quarter,bottom,vertices,quarterTriangles[quarter],normals);
                        houseFits.Append(houseSet.GetPiece(true,pieceCodes[quarter]),quadIndex,quarter,bottom,vertices,quarterTriangles[quarter],normals);
                    }
                    else
                    {
                        if(house)
                        {HouseHalf(false,bottomCodes[quarter],quarter,bottom,levelHeight,quarterTriangles[quarter]);HouseHalf(true,pieceCodes[quarter],quarter,bottom,levelHeight,quarterTriangles[quarter]);}
                        else
                        {
                            AppendWallModule(modules.GetPiece(false,bottomCodes[quarter]),corners,quarter,bottom,levelHeight,vertices,quarterTriangles[quarter],normals,grooveFit);
                            AppendWallModule(modules.GetPiece(true,pieceCodes[quarter]),corners,quarter,bottom,levelHeight,vertices,quarterTriangles[quarter],normals,grooveFit);
                        }
                    }
                    if(stoneFull && houseSet.HasStyleKit && normals!=null && houseOccupancy==null)
                    {
                        // The castle wall's course groove continues over the house's stone storey at the wall's heights: half way up each
                        // level, and at the joint with a stone storey below (story 048 rework 4).
                        bool joint=level>0 && ((housesBelow | belowWalls) & ownBit)!=0;
                        bool jointAbove=(housesAbove & ownBit)!=0 && !ledge; // the stone storey above cuts the upper half of that joint groove
                        var centres=new List<float>{bottom+levelHeight*0.5f};if(joint)centres.Add(bottom);if(jointAbove)centres.Add(top);
                        // Where a face ends at the quarter centre against something that does not carry the groove on (a corner that is
                        // not this quarter's own convex corner, or a wall), the groove tapers to nothing over its own width, as the wall
                        // pieces' groove ends do. A face that runs straight on into the next stone quarter, and the edge end of every face
                        // (it runs on into the same block's quarter of the next cell), keep the full groove.
                        float taperLength=houseSet.GrooveWidth;
                        bool convex=(pieceCodes[quarter] & 4)!=0 && (pieceCodes[quarter] & 3)==3;
                        // A face runs on at the quarter centre into a stone house quarter, or into a castle wall quarter that carries the same course.
                        bool Continues(int other)=>((styleIn.Stone>>other)&1)!=0 || (((wallQuarters>>other)&1)!=0 && ((houseQuarters>>other)&1)==0);
                        bool underNext=(pieceCodes[quarter] & 1)!=0 && !convex && !(DualCellMask.Has(mask.Here,(quarter+2)%4)==false && Continues((quarter+3)%4));
                        bool underPrevious=(pieceCodes[quarter] & 2)!=0 && !convex && !(DualCellMask.Has(mask.Here,(quarter+2)%4)==false && Continues((quarter+1)%4));
                        Vector2 grooveOrigin=QuadMath.UnitCorner(quarter),grooveAx=QuadMath.UnitEdgeMidpoint(quarter)-grooveOrigin,grooveAz=QuadMath.UnitEdgeMidpoint((quarter+3)%4)-grooveOrigin;
                        Vector2 GroovePoint(float x,float z)=>QuadMath.Bilinear(corners,grooveOrigin+x*grooveAx+z*grooveAz);
                        Vector2 grooveCentre=GroovePoint(1,1);
                        Vector2 towardNext=(GroovePoint(1,0)-grooveCentre).normalized,towardPrevious=(GroovePoint(0,1)-grooveCentre).normalized;
                        Vector2 nextNormal=((GroovePoint(1,0)+grooveCentre)*0.5f-GroovePoint(0,0));nextNormal-=towardNext*Vector2.Dot(nextNormal,towardNext);nextNormal.Normalize();
                        Vector2 previousNormal=((GroovePoint(0,1)+grooveCentre)*0.5f-GroovePoint(0,0));previousNormal-=towardPrevious*Vector2.Dot(previousNormal,towardPrevious);previousNormal.Normalize();
                        // A joint groove (bottom or top of the storey) is cut in a face only where the face runs on into the stone storey below
                        // or above: when the neighbouring quarter is filled there, that storey has no such face (its roof or floor meets this one).
                        float nearBottom=levelHeight*0.25f;
                        bool jointNext=!DualCellMask.Has(mask.Below,next),jointPrevious=!DualCellMask.Has(mask.Below,previous);
                        bool topNext=!DualCellMask.Has(mask.Above,next),topPrevious=!DualCellMask.Has(mask.Above,previous);
                        // At the edge end of a face the neighbouring cell's face may bend away by a little (warped grids). Both cells move that
                        // end point along the direction of the quad edge they share, and blend to their own face normal over a short run.
                        Vector2 edgeNext=(corners[next]-corners[quarter]).normalized,edgePrevious=(corners[previous]-corners[quarter]).normalized;
                        Vector2 midNext=GroovePoint(1,0),midPrevious=GroovePoint(0,1);
                        Vector3? Shared(Vector3 at,Vector3 flat)
                        {
                            Vector2 normal=new Vector2(flat.x,flat.z),p=new Vector2(at.x,at.z);
                            bool onNext=Vector2.Dot(normal,nextNormal)>0.7f,onPrevious=Vector2.Dot(normal,previousNormal)>0.7f;
                            if(!onNext && !onPrevious)return null;
                            Vector2 edge=onNext?edgeNext:edgePrevious,mid=onNext?midNext:midPrevious,away=onNext?towardNext:towardPrevious;
                            if(Vector2.Dot(edge,normal)<0f)edge=-edge;
                            float blend=Mathf.Clamp01(Vector2.Dot(p-mid,-away)/(grooveCentre-mid).magnitude); // linear along the whole face, as the wall pieces
                            Vector2 mixed=Vector2.Lerp(edge,normal,blend);
                            return new Vector3(mixed.x,0f,mixed.y);
                        }
                        float Reach(Vector3 at,Vector3 flat,float band)
                        {
                            Vector2 normal=new Vector2(flat.x,flat.z);Vector2 offset=new Vector2(at.x,at.z)-grooveCentre;
                            bool onNext=Vector2.Dot(normal,nextNormal)>FaceMatch,onPrevious=Vector2.Dot(normal,previousNormal)>FaceMatch;
                            bool bottomJoint=Mathf.Abs(band-bottom)<nearBottom,topJoint=Mathf.Abs(band-top)<nearBottom;
                            if(bottomJoint && ((onNext && !jointNext) || (onPrevious && !jointPrevious)))return 0f;
                            if(topJoint && ((onNext && !topNext) || (onPrevious && !topPrevious)))return 0f;
                            if(onNext && underNext)return Mathf.Clamp01(Vector2.Dot(offset,towardNext)/taperLength);
                            if(onPrevious && underPrevious)return Mathf.Clamp01(Vector2.Dot(offset,towardPrevious)/taperLength);
                            return 1f;
                        }
                        HouseCourseGrooves.Cut(vertices,normals,quarterTriangles[quarter],pieceStart,centres,houseSet.GrooveWidth,houseSet.GrooveDepth,Reach,Shared);
                    }
                    Record(quarter,"quarter pieces",house,quarterTriangles[quarter],pieceStart);
                    if(house && timberTriangles!=null && !stoneFull)
                        AppendHouseTimber(houseSet,pieceCodes[quarter],bottomCodes[quarter],corners,quarter,bottom,levelHeight,timberVertices??vertices,timberTriangles,timberNormals??normals);
                    if(stoneFull && styleIn.LedgeTriangles!=null)
                    {
                        // Stone corner blocks up the house's convex corners, and the ledge on top where the next storey starts (story 048).
                        AppendHouseQuoins(houseSet,pieceCodes[quarter],corners,quarter,bottom,levelHeight-(ledge?houseSet.LedgeHeight:0f),styleIn);
                        if(ledge)AppendHouseStoneBand(houseSet.Ledge,houseSet.LedgeEndBevel,houseSet.LedgeStandout,pieceCodes[quarter],corners,quarter,top-houseSet.LedgeHeight*0.5f,styleIn);
                    }
                }
                else
                {
                    int capStart=quarterTriangles[quarter].Count,roofStart=roofTriangles?.Count??0;
                    if (!DualCellMask.Has(mask.Above, quarter))
                        Face(roofTriangles ?? quarterTriangles[quarter], Point(corner, top), Point(previousMid, top),
                            Point(centre, top), Point(nextMid, top));
                    if (!DualCellMask.Has(mask.Below, quarter))
                        Face(quarterTriangles[quarter], Point(corner, bottom), Point(nextMid, bottom), Point(centre, bottom), Point(previousMid, bottom));
                    Record(quarter,"horizontal cap",false,quarterTriangles[quarter],capStart);
                    if(roofTriangles!=null)Record(quarter,"cut cap",false,roofTriangles,roofStart);
                }

                Side(quarter, next, nextMid, centre, authored);
                Side(quarter, previous, centre, previousMid, authored);
                if (Border(borderSides, quarter)) Wall(quarter, corner, nextMid, bottom, top,2);
                if (Border(borderSides, previous)) Wall(quarter, previousMid, corner, bottom, top,3);
            }
        }

        // Canonical welding uses the generator's 1e-6 remove-doubles precision. A warped bilinear cage
        // requires matching samples on both sides of a seam, even when the
        // corresponding canonical edge is straight. Match the cap's additional depth-plane samples.
        private static WallModule SplitHouseSide(WallModule source,float depth)
        {
            depth=Mathf.Round(depth*1000000f)/1000000f;
            var vertices=new List<Vector3>();var normals=new List<Vector3>();var triangles=new List<int>();
            List<Vector3> Clip(List<Vector3> polygon,float plane,bool low)
            {
                var result=new List<Vector3>();
                for(int i=0;i<polygon.Count;i++)
                {
                    var a=polygon[i];var b=polygon[(i+1)%polygon.Count];float da=a.z-plane,db=b.z-plane;
                    bool inside=low?da<=0f:da>=0f,other=low?db<=0f:db>=0f;
                    if(inside)result.Add(a);
                    if(inside!=other){var point=Vector3.LerpUnclamped(a,b,da/(da-db));point.z=plane;result.Add(point);}
                }
                for(int i=result.Count-1;i>0;i--)if((result[i]-result[i-1]).sqrMagnitude<1e-12f)result.RemoveAt(i);
                if(result.Count>1 && (result[0]-result[result.Count-1]).sqrMagnitude<1e-12f)result.RemoveAt(result.Count-1);
                return result;
            }
            for(int t=0;t<source.Triangles.Length;t+=3)
            {
                var parts=new List<List<Vector3>>{new List<Vector3>{source.Vertices[source.Triangles[t]],source.Vertices[source.Triangles[t+1]],source.Vertices[source.Triangles[t+2]]}};
                foreach(float plane in new[]{depth,1f-depth})
                {
                    var split=new List<List<Vector3>>();
                    foreach(var part in parts)
                    {
                        float min=float.MaxValue,max=float.MinValue;foreach(var p in part){min=Mathf.Min(min,p.z);max=Mathf.Max(max,p.z);}
                        if(min<plane && max>plane){split.Add(Clip(part,plane,true));split.Add(Clip(part,plane,false));}else split.Add(part);
                    }
                    parts=split;
                }
                foreach(var part in parts)for(int i=1;i<part.Count-1;i++)
                {
                    var a=part[0];var b=part[i];var c=part[i+1];var cross=Vector3.Cross(b-a,c-a);if((a-b).sqrMagnitude<1e-12f || (b-c).sqrMagnitude<1e-12f || (c-a).sqrMagnitude<1e-12f ||
                        cross.sqrMagnitude<1e-12f*Mathf.Max((a-b).sqrMagnitude,Mathf.Max((b-c).sqrMagnitude,(c-a).sqrMagnitude)))continue;
                    foreach(var p in new[]{a,b,c}){triangles.Add(vertices.Count);vertices.Add(p);normals.Add(cross.normalized);}
                }
            }
            return new WallModule(vertices.ToArray(),normals.ToArray(),triangles.ToArray());
        }

        // Subdivide horizontal authored cap triangles at the source profile samples before moving their
        // border ring inward. Interior cap vertices stay on their original plane; no world-space fitter is added.
        private static WallModule HouseBorderCap(DualHousePieceSet set,WallModule source,bool top,bool nextBorder,bool previousBorder,bool enabled)
        {
            var profile=set.CapProfile(top);if(profile.x<1e-5f)return source;
            float Sample(float value)=>Mathf.Round(value*1000000f)/1000000f;
            var samples=new SortedSet<float>{0f,1f,Sample(profile.x),Sample(1f-profile.x)};
            foreach(var p in set.GetSourcePiece(top,1).Vertices){samples.Add(Sample(p.z));samples.Add(Sample(1f-p.z));}
            var vertices=new List<Vector3>();var normals=new List<Vector3>();var triangles=new List<int>();
            void Emit(List<Vector3> polygon)
            {
                Vector3 Move(Vector3 p)
                {
                    if(!enabled)return p;
                    float x=p.x,z=p.z;
                    if(previousBorder && x<profile.x)x+=set.EndInset(top,p.y,z,false,false)*(1f-x/profile.x);
                    if(nextBorder && z<profile.x)z+=set.EndInset(top,p.y,p.x,false,false)*(1f-z/profile.x);
                    return new Vector3(x,p.y,z);
                }
                for(int i=1;i<polygon.Count-1;i++)
                {
                    var a=Move(polygon[0]);var b=Move(polygon[i]);var c=Move(polygon[i+1]);var cross=Vector3.Cross(b-a,c-a);
                    if((a-b).sqrMagnitude<1e-12f || (b-c).sqrMagnitude<1e-12f || (c-a).sqrMagnitude<1e-12f ||
                        cross.sqrMagnitude<1e-12f*Mathf.Max((a-b).sqrMagnitude,Mathf.Max((b-c).sqrMagnitude,(c-a).sqrMagnitude)))continue;
                    foreach(var p in new[]{a,b,c}){triangles.Add(vertices.Count);vertices.Add(p);normals.Add(cross.normalized);}
                }
            }
            List<Vector3> Clip(List<Vector3> polygon,float plane,int axis,bool low)
            {
                var result=new List<Vector3>();
                for(int i=0;i<polygon.Count;i++)
                {
                    var a=polygon[i];var b=polygon[(i+1)%polygon.Count];float da=a[axis]-plane,db=b[axis]-plane;
                    bool inside=low?da<=0f:da>=0f,other=low?db<=0f:db>=0f;
                    if(inside)result.Add(a);
                    if(inside!=other){var point=Vector3.LerpUnclamped(a,b,da/(da-db));point[axis]=plane;result.Add(point);}
                }
                for(int i=result.Count-1;i>0;i--)if((result[i]-result[i-1]).sqrMagnitude<1e-12f)result.RemoveAt(i);
                if(result.Count>1 && (result[0]-result[result.Count-1]).sqrMagnitude<1e-12f)result.RemoveAt(result.Count-1);
                return result;
            }
            for(int t=0;t<source.Triangles.Length;t+=3)
            {
                var polygon=new List<Vector3>{source.Vertices[source.Triangles[t]],source.Vertices[source.Triangles[t+1]],source.Vertices[source.Triangles[t+2]]};
                // Split both owners of every source edge before the bilinear fit. Splitting only the
                // horizontal owner bends its new world samples away from the adjacent front edge.
                var polygons=new List<List<Vector3>>{polygon};
                foreach(int axis in new[]{0,2})foreach(float plane in samples)
                {
                    if(plane<=0f || plane>=1f)continue;
                    var split=new List<List<Vector3>>();
                    foreach(var part in polygons)
                    {
                        float min=float.MaxValue,max=float.MinValue;foreach(var p in part){min=Mathf.Min(min,p[axis]);max=Mathf.Max(max,p[axis]);}
                        if(min<plane && max>plane){split.Add(Clip(part,plane,axis,true));split.Add(Clip(part,plane,axis,false));}else split.Add(part);
                    }
                    polygons=split;
                }
                foreach(var part in polygons)Emit(part);
            }
            return new WallModule(vertices.ToArray(),normals.ToArray(),triangles.ToArray());
        }

        /// <summary>Project an authored patch in canonical quarter space, then use the existing wall fitter for world deformation.</summary>
        internal static void AppendHousePatch(WallModule source,Vector2[] corners,int quarter,System.Func<Vector3,Vector3> project,
            List<Vector3> vertices,List<int> triangles,List<Vector3> normals)
        {
            var mapped=new Vector3[source.Vertices.Length];
            for(int i=0;i<mapped.Length;i++)mapped[i]=project(source.Vertices[i]);
            var v=new List<Vector3>();var n=new List<Vector3>();var t=new List<int>();
            for(int i=0;i<source.Triangles.Length;i+=3)
            {
                Vector3 a=mapped[source.Triangles[i]],b=mapped[source.Triangles[i+1]],c=mapped[source.Triangles[i+2]];
                Vector3 cross=Vector3.Cross(b-a,c-a);
                if(cross.sqrMagnitude<1e-14f)continue;
                int start=v.Count;v.Add(a);v.Add(b);v.Add(c);
                for(int j=0;j<3;j++){n.Add(cross.normalized);t.Add(start+j);}
            }
            AppendModule(new WallModule(v.ToArray(),n.ToArray(),t.ToArray()),corners,quarter,0f,1f,vertices,triangles,normals);
        }

        // A shared bevelled timber box supplies both posts and storey bands. Its edge distances stay in world units,
        // shrinking only when the narrow feature cannot carry the whole authored bevel.
        private static void AppendHouseTimber(DualHousePieceSet set, int topCode, int bottomCode, Vector2[] corners, int quarter,
            float bottom, float height, List<Vector3> vertices, List<int> triangles, List<Vector3> normals, bool bands = true)
        {
            WallModule timber = set.Timber;
            Vector2 origin=QuadMath.UnitCorner(quarter), ax=QuadMath.UnitEdgeMidpoint(quarter)-origin,
                az=QuadMath.UnitEdgeMidpoint((quarter+3)%4)-origin;
            Vector2 At(float x,float z) => QuadMath.Bilinear(corners,origin+x*ax+z*az);
            Vector2 centre=At(1,1);
            void Box(Vector2 flat, Vector2 along, float width, float depth, float y, float tall, bool flatEnds=false)
            {
                AppendHouseBox(timber,new Vector3(flat.x,y,flat.y),along,width,depth,tall,vertices,triangles,normals,flatEnds);
            }

            void Band(Vector2 edge)
            {
                Vector2 along=(centre-edge).normalized;
                // The quarter's solid is toward its point; the band is displaced toward the empty face.
                Vector2 normal=(centre+edge)*0.5f-At(0,0);normal-=along*Vector2.Dot(normal,along);normal.Normalize();
                if(bands && (bottomCode & DualWallModuleSet.CoveredBit)!=0)
                    Box((centre+edge)*0.5f+normal*set.PostRise,along,Vector2.Distance(edge,centre),set.PostRise*2f,
                        bottom+set.BandHeight*0.5f,set.BandHeight,true);
            }
            if((topCode & 1)!=0) Band(At(1,0));
            if((topCode & 2)!=0) Band(At(0,1));
            if((topCode & 4)!=0)
            {
                Vector2 direction=(centre-At(0,0)).normalized;
                Box(centre+direction*set.PostRise, (At(1,0)-centre).normalized,set.PostWidth,set.PostWidth,
                    bottom+height*0.5f,height);
            }
        }

        /// <summary>
        /// Story 048: place a unit-length authored beam or ledge from <paramref name="from"/> to <paramref name="to"/>. Its x runs along,
        /// z points out of the wall along <paramref name="outward"/> (a horizontal direction, square to the beam) and y across.
        /// Only the length is stretched, with the end bevels kept, so the beam's width and stand-out are the authored ones at any angle.
        /// </summary>
        internal static void AppendBeam(WallModule piece,float endBevel,Vector3 from,Vector3 to,Vector2 outward,
            List<Vector3> vertices,List<int> triangles,List<Vector3> normals)
        {
            Vector3 axis=to-from;float length=axis.magnitude;if(length<1e-4f)return;
            Vector3 x=axis/length,z=new Vector3(outward.x,0f,outward.y),y=Vector3.Cross(z,x).normalized;
            Vector3 middle=(from+to)*0.5f;int start=vertices.Count;float half=length*0.5f;
            for(int i=0;i<piece.Vertices.Length;i++)
            {
                Vector3 v=piece.Vertices[i],n=piece.Normals[i];
                float along=Mathf.Sign(v.x)*(half-(0.5f-Mathf.Abs(v.x)));
                vertices.Add(middle+x*along+y*v.y+z*v.z);
                if(normals!=null)normals.Add((x*n.x+y*n.y+z*n.z).normalized);
            }
            foreach(int index in piece.Triangles)triangles.Add(start+index);
        }

        // Story 048: stone corner blocks (quoins) up a convex corner of a stone storey. Courses alternate: a long block on one face and a
        // short one on the other, then swapped, as in laid stone. The courses are spread evenly over the height they get. Lengths are the
        // set's tuning (<see cref="DualHousePieceSet.QuoinLong"/>, <see cref="DualHousePieceSet.QuoinShort"/>), measured along the face from the corner.
        private static void AppendHouseQuoins(DualHousePieceSet set,int topCode,Vector2[] corners,int quarter,float bottom,float height,HouseStyleInputs styleIn)
        {
            if((topCode & 4)==0 || (topCode & 3)!=3 || set.Quoin==null)return;
            Vector2 origin=QuadMath.UnitCorner(quarter), ax=QuadMath.UnitEdgeMidpoint(quarter)-origin,
                az=QuadMath.UnitEdgeMidpoint((quarter+3)%4)-origin;
            Vector2 At(float x,float z) => QuadMath.Bilinear(corners,origin+x*ax+z*az);
            Vector2 centre=At(1,1);
            int courses=Mathf.Max(1,Mathf.RoundToInt(height/set.QuoinHeight));float spacing=height/courses;float standout=set.QuoinStandout;
            for(int course=0;course<courses;course++)
            {
                float y=bottom+(course+0.5f)*spacing;
                for(int face=0;face<2;face++)
                {
                    Vector2 edge=face==0?At(1,0):At(0,1);
                    Vector2 along=(centre-edge).normalized;
                    Vector2 normal=(centre+edge)*0.5f-At(0,0);normal-=along*Vector2.Dot(normal,along);normal.Normalize();
                    float length=((course+face)%2==0?set.QuoinLong:set.QuoinShort)+standout;
                    Vector2 b=centre+along*standout,a=b-along*length;
                    AppendBeam(set.Quoin,set.QuoinEndBevel,new Vector3(a.x,y,a.y),new Vector3(b.x,y,b.y),normal,styleIn.LedgeVertices,styleIn.LedgeTriangles,styleIn.LedgeNormals);
                }
            }
        }

        // Story 048: the stone ledge along each exposed face of a quarter at height y, where plaster starts on the stone. The ends
        // overlap the neighbouring ledge by the bevel length, and a convex corner's ledges run past each other by their stand-out.
        private static void AppendHouseStoneBand(WallModule piece,float endBevel,float standout,int topCode,Vector2[] corners,int quarter,float y,HouseStyleInputs styleIn)
        {
            Vector2 origin=QuadMath.UnitCorner(quarter), ax=QuadMath.UnitEdgeMidpoint(quarter)-origin,
                az=QuadMath.UnitEdgeMidpoint((quarter+3)%4)-origin;
            Vector2 At(float x,float z) => QuadMath.Bilinear(corners,origin+x*ax+z*az);
            Vector2 centre=At(1,1);
            bool corner=(topCode & 4)!=0;
            void Face(Vector2 edge)
            {
                Vector2 along=(centre-edge).normalized;
                Vector2 normal=(centre+edge)*0.5f-At(0,0);normal-=along*Vector2.Dot(normal,along);normal.Normalize();
                Vector2 a=edge-along*endBevel,b=centre+along*(corner?standout:0f);
                AppendBeam(piece,endBevel,new Vector3(a.x,y,a.y),new Vector3(b.x,y,b.y),normal,styleIn.LedgeVertices,styleIn.LedgeTriangles,styleIn.LedgeNormals);
            }
            if((topCode & 1)!=0)Face(At(1,0));
            if((topCode & 2)!=0)Face(At(0,1));
        }

        /// <summary>Shared feature-preserving box fit for authored house timber and opening frames.</summary>
        internal static void AppendHouseBox(WallModule timber,Vector3 centre,Vector2 along,float width,float depth,float tall,
            List<Vector3> vertices,List<int> triangles,List<Vector3> normals,bool flatEnds=false)
        {
            Vector2 flat=new Vector2(centre.x,centre.z);float y=centre.y;
                Vector2 across=new Vector2(-along.y,along.x);
                int start=vertices.Count;
                float bevelLimit=Mathf.Min(Mathf.Min(width,depth),tall)*0.25f;
                float Fit(float v,float size) => Mathf.Sign(v)*(size*0.5f-Mathf.Min(0.5f-Mathf.Abs(v),bevelLimit));
                for(int i=0;i<timber.Vertices.Length;i++)
                {
                    Vector3 v=timber.Vertices[i], n=timber.Normals[i];
                    // Consecutive bands butt on a flat end plane; their longitudinal bevel continues through the join.
                    // Flattening the authored end ring onto its cap removes the row of quarter-length notches.
                    float x=flatEnds ? Mathf.Sign(v.x)*width*0.5f : Fit(v.x,width);
                    if(flatEnds && Mathf.Abs(n.x)>0.001f) n=new Vector3(Mathf.Sign(n.x),0f,0f);
                    Vector2 p=flat+along*x+across*Fit(v.z,depth);
                    vertices.Add(new Vector3(p.x,y+Fit(v.y,tall),p.y));
                    if(normals!=null) normals.Add(new Vector3(along.x*n.x+across.x*n.z,n.y,along.y*n.x+across.y*n.z).normalized);
                }
                foreach(int i in timber.Triangles) triangles.Add(start+i);
        }

        // Spec rule 3: module (x, z) runs along corner -> nextMid and corner -> previousMid, y is one level. Normals use the
        // inverse transpose of the mapping's Jacobian, so they follow the deformation (the y scale is the level height).
        internal static void AppendModule(WallModule module, Vector2[] corners, int quarter, float bottom,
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

        /// <summary>Fixed world groove of the authored wall pieces (story 048 rework 4h): depth and width in world units, and the reference quarter width the pieces were authored for.</summary>
        internal sealed class GrooveFit
        {
            public readonly float Depth, Width, ReferenceQuarter;
            public GrooveFit(float depth, float width, float referenceQuarter) { Depth = depth; Width = width; ReferenceQuarter = referenceQuarter; }
            /// <summary>The module-space depth of the pieces' course groove: the groove tag divided by this is the groove fraction (0 to 1).</summary>
            public float ModuleDepth => Depth / ReferenceQuarter;
        }

        /// <summary>
        /// <see cref="AppendModule"/>, then the groove of the piece moved to the fixed world depth of <paramref name="fit"/>. A groove vertex goes to
        /// the mapped position it would have without the groove (its tag says where that is), minus the fixed depth times its groove fraction along
        /// the quad-edge direction at the cell-edge end of the face, blending to the face normal over the groove width, so two cells that meet
        /// move a shared vertex alike. The slope normals of the groove triangles are rebuilt flat from the new plane.
        /// </summary>
        internal static void AppendWallModule(WallModule module, Vector2[] corners, int quarter, float bottom, float levelHeight,
            List<Vector3> vertices, List<int> triangles, List<Vector3> normals, GrooveFit fit)
        {
            int start = vertices.Count, triangleStart = triangles.Count;
            AppendModule(module, corners, quarter, bottom, levelHeight, vertices, triangles, normals);
            if (fit == null || module == null || module.Groove == null || fit.Depth <= 0f || fit.ReferenceQuarter <= 0f) return;
            Vector2 corner = QuadMath.UnitCorner(quarter);
            Vector2 alongNext = QuadMath.UnitEdgeMidpoint(quarter) - corner;
            Vector2 alongPrevious = QuadMath.UnitEdgeMidpoint((quarter + 3) % 4) - corner;
            Vector2 At(float x, float z) => QuadMath.Bilinear(corners, corner + x * alongNext + z * alongPrevious);
            Vector2 centre = At(1f, 1f);
            Vector2 towardNext = (At(1f, 0f) - centre).normalized, towardPrevious = (At(0f, 1f) - centre).normalized;
            Vector2 nextNormal = (At(1f, 0f) + centre) * 0.5f - At(0f, 0f); nextNormal -= towardNext * Vector2.Dot(nextNormal, towardNext); nextNormal.Normalize();
            Vector2 previousNormal = (At(0f, 1f) + centre) * 0.5f - At(0f, 0f); previousNormal -= towardPrevious * Vector2.Dot(previousNormal, towardPrevious); previousNormal.Normalize();
            Vector2 edgeNext = (corners[(quarter + 1) % 4] - corners[quarter]).normalized, edgePrevious = (corners[(quarter + 3) % 4] - corners[quarter]).normalized;
            if (Vector2.Dot(edgeNext, nextNormal) < 0f) edgeNext = -edgeNext;
            if (Vector2.Dot(edgePrevious, previousNormal) < 0f) edgePrevious = -edgePrevious;
            float moduleDepth = fit.ModuleDepth;
            for (int i = 0; i < module.Vertices.Length; i++)
            {
                Vector2 tag = module.Groove[i];
                if (tag.x == 0f && tag.y == 0f) continue;
                Vector3 m = module.Vertices[i];
                // A vertex's tag can hold a small second component along the face (the corner bevel follows the groove). Only the components
                // that are a real share of the larger one are applied as groove; the small one stays as it is, so the vertex keeps to the line
                // of its face and tips that a neighbour joins with a longer edge stay on that line.
                float major = Mathf.Max(Mathf.Abs(tag.x), Mathf.Abs(tag.y));
                float tagX = Mathf.Abs(tag.x) >= GrooveComponentShare * major ? tag.x : 0f, tagZ = Mathf.Abs(tag.y) >= GrooveComponentShare * major ? tag.y : 0f;
                Vector2 moved = At(m.x + tagX, m.z + tagZ);
                float fractionNext = tagX / moduleDepth, fractionPrevious = tagZ / moduleDepth;
                Vector2 push = Vector2.zero;
                // The move is linear along the whole face: the quad-edge direction at the cell-edge end, the face normal at the centre end
                // (module z runs edge to centre on the next face, module x on the previous face). With the groove fraction constant along a
                // face, the tips stay on one straight line.
                if (tagX != 0f)
                    push += fractionNext * Vector2.Lerp(edgeNext, nextNormal, Mathf.Clamp01(m.z + tagZ));
                if (tagZ != 0f)
                    push += fractionPrevious * Vector2.Lerp(edgePrevious, previousNormal, Mathf.Clamp01(m.x + tagX));
                moved -= push * fit.Depth;
                vertices[start + i] = new Vector3(moved.x, vertices[start + i].y, moved.y);
            }
            if (normals == null) return;
            for (int t = triangleStart; t + 2 < triangles.Count; t += 3)
            {
                int a = triangles[t], b = triangles[t + 1], c = triangles[t + 2];
                if (module.Groove[a - start] == Vector2.zero && module.Groove[b - start] == Vector2.zero && module.Groove[c - start] == Vector2.zero) continue;
                Vector3 flat = Vector3.Cross(vertices[b] - vertices[a], vertices[c] - vertices[a]);
                if (flat.sqrMagnitude < 1e-16f) continue;
                flat.Normalize();
                normals[a] = normals[b] = normals[c] = flat;
            }
        }

        // Smallest cosine between a vertex normal and a quarter face normal for the vertex to count as lying on that face. A corner bevel (about 45 degrees) lies on both faces; a plain face is far from the other one even on a warped grid.
        private const float FaceMatch = 0.55f;
        // Smallest share of the larger tag component that counts as groove (see AppendWallModule).
        private const float GrooveComponentShare = 0.5f;

        private static bool Border(int borderSides, int side) => (borderSides >> side & 1) != 0;
    }
}
