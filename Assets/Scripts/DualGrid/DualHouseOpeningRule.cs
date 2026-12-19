using System;
using System.Collections.Generic;
using System.Linq;
using CastleArchitect.Building;
using CastleArchitect.Grid;
using UnityEngine;
namespace CastleArchitect.DualGrid
{
    /// <summary>Modelled dimensions and clearance of story 047 openings, in world units.</summary>
    [Serializable]
    public sealed class HouseOpeningTuning
    {
        /// <summary>Clear glass width, inside the timber frame.</summary>
        public float WindowWidth=0.12f;
        /// <summary>Clear glass height.</summary>
        public float WindowHeight=0.15f;
        /// <summary>Timber frame and shutter minimum feature.</summary>
        public float Frame=0.05f;
        /// <summary>Space reserved at each end of a flat stretch for posts and bevels.</summary>
        public float EndClearance=0.055f;
        /// <summary>Height of the bottom of the glass above its floor.</summary>
        public float WindowLift=0.11f;
        /// <summary>Clear door dimensions, inside the frame.</summary>
        public Vector2 DoorSize=new Vector2(0.14f,0.24f);
        /// <summary>Near-collinear segments still count as a bend beyond this angle.</summary>
        public float FlatAngle=0.1f;
        /// <summary>Fraction of torch emission used by house glass.</summary>
        [Range(0f,1f)] public float Glow=0.5f;
    }
    /// <summary>Original flat wall interval, preserving which outside point physically supports a door.</summary>
    public readonly struct HouseFacadeSpan
    {
        /// <summary>Endpoints and outside neighbour of this original interval.</summary>
        public readonly Vector2 A,B;
        /// <summary>The neighbouring wall point, or -1 on the border.</summary>
        public readonly int Outside;
        /// <summary>Create one interval of the facade.</summary>
        public HouseFacadeSpan(Vector2 a,Vector2 b,int outside){A=a;B=b;Outside=outside;}
    }
    /// <summary>Derived facade stretch. A/B wind with the solid on their left, like the roof outline.</summary>
    public sealed class HouseFacade
    {
        /// <summary>Endpoints of the unbent wall stretch.</summary>
        public Vector2 A,B;
        /// <summary>World height of the storey floor.</summary>
        public float Floor;
        /// <summary>Connected house group, representative point, and logical storey.</summary>
        public int Group,Point,Level;
        /// <summary>Blocks on the solid side and points on the outside of this stretch.</summary>
        public readonly List<VertexAddress> Owners=new List<VertexAddress>();
        /// <summary>Neighbour points on the outside of this stretch.</summary>
        public readonly List<int> Outside=new List<int>();
        /// <summary>Original intervals, retained through collinear merging for support tests.</summary>
        public readonly List<HouseFacadeSpan> Spans=new List<HouseFacadeSpan>();
        /// <summary>Door centre within a genuinely supported interval, instead of the full facade midpoint.</summary>
        public Vector2 DoorCentre;
        /// <summary>Half-width of the actual chosen window variant, including frames/shutters.</summary>
        public float OpeningHalf;
        /// <summary>Blank, window, shuttered, or door.</summary>
        public string Kind="blank",Reason="covered";
        internal string CandidateKind,CandidateReason;
        /// <summary>The selected wall-walk for a door, or -1.</summary>
        public int Walkway=-1;
        /// <summary>Whether the candidate door walk is reachable.</summary>
        public bool Reachable;
        /// <summary>Length in world units.</summary>
        public float Width=>Vector2.Distance(A,B);
        /// <summary>The outward wall normal.</summary>
        public Vector2 Normal { get {var d=(B-A).normalized;return new Vector2(d.y,-d.x);} }
    }
    /// <summary>Current floor candidate cache; invalidation is supplied by actual changed occupancy, roof bounds and reservations.</summary>
    internal sealed class HouseFacadeCache
    {
        internal readonly Dictionary<float,List<HouseFacade>> Floors=new Dictionary<float,List<HouseFacade>>();
        internal readonly Dictionary<float,ulong> Membership=new Dictionary<float,ulong>();
        internal readonly HashSet<float> Invalid=new HashSet<float>();
        internal int ReusedFloors,RebuiltFloors;
        internal void Clear(){Floors.Clear();Membership.Clear();Invalid.Clear();}
    }
    /// <summary>Pure deterministic house facades and one door per connected group of House blocks. Never edits the castle.</summary>
    public static class DualHouseOpeningRule
    {
        /// <summary>Plan against blocks, derived access and decor. RoofEnvelope is the existing maximum roof rise in world units.</summary>
        public static List<HouseFacade> Compute(GridData grid,VertexCastleState castle,float levelHeight,
            HouseOpeningTuning tuning,DecorSet decor,Func<HouseFacade,float,float,bool> roofBlocked=null,Func<VertexAddress,CellShape> classify=null)
            => ComputeCached(grid,castle,levelHeight,tuning,decor,roofBlocked,classify,null);
        internal static List<HouseFacade> ComputeCached(GridData grid,VertexCastleState castle,float levelHeight,
            HouseOpeningTuning tuning,DecorSet decor,Func<HouseFacade,float,float,bool> roofBlocked,Func<VertexAddress,CellShape> classify,HouseFacadeCache cache,float[] boundGround=null,int[] boundGroups=null)
        {
            classify ??= castle.Classify;
            int points=castle.Topology.VertexCount,levels=castle.LevelCap;
            var ground=boundGround;
            if(ground==null){ground=new float[points];for(int p=0;p<points;p++)ground[p]=castle.GroundLevel(p)*grid.TerrainLevelHeight;}
            bool Solid(VertexAddress at)=>castle.Contains(at) || castle.IsColumn(at);
            var houses=new List<VertexAddress>();foreach(var block in castle.Blocks)if(classify(block.Key)==CellShape.House)houses.Add(block.Key);
            houses.Sort((a,b)=>a.VertexIndex==b.VertexIndex?a.Level.CompareTo(b.Level):a.VertexIndex.CompareTo(b.VertexIndex));
            // Dense point/storey membership replaces repeated address hashing during the same deterministic BFS.
            // Zero means not a House, -1 unvisited, and positive values are component index plus one.
            var groups=boundGroups ?? new int[points*levels];if(boundGroups!=null)Array.Clear(groups,0,groups.Length);int Index(VertexAddress at)=>at.VertexIndex*levels+at.Level;
            foreach(var at in houses)groups[Index(at)]=-1;
            int group=0;
            foreach(var first in houses)
            {
                if(groups[Index(first)]!=-1)continue;
                var pending=new Queue<VertexAddress>();pending.Enqueue(first);groups[Index(first)]=group+1;
                while(pending.Count>0)
                {
                    var at=pending.Dequeue();
                    void Visit(VertexAddress next)
                    {
                        if(next.Level<0 || next.Level>=levels)return;
                        int index=Index(next);if(groups[index]!=-1)return;
                        groups[index]=group+1;pending.Enqueue(next);
                    }
                    foreach(int next in castle.Topology.GetVertexNeighbors(at.VertexIndex))Visit(new VertexAddress(next,at.Level));
                    Visit(new VertexAddress(at.VertexIndex,at.Level-1));Visit(new VertexAddress(at.VertexIndex,at.Level+1));
                }
                group++;
            }
            if(cache!=null){cache.ReusedFloors=0;cache.RebuiltFloors=0;}
            var retained=new List<HouseFacade>();var rebuildFloors=new HashSet<float>();
            foreach(var floor in houses.GroupBy(at=>ground[at.VertexIndex]+at.Level*levelHeight))
            {
                ulong membership=14695981039346656037UL;foreach(var at in floor)membership=unchecked((membership^(uint)at.GetHashCode()^(uint)(groups[Index(at)]-1))*1099511628211UL);
                if(cache!=null && !cache.Invalid.Contains(floor.Key) && cache.Floors.TryGetValue(floor.Key,out var previous) && cache.Membership[floor.Key]==membership)
                {
                    cache.ReusedFloors++;
                    foreach(var face in previous){face.Kind=face.CandidateKind;face.Reason=face.CandidateReason;retained.Add(face);}
                }
                else
                {
                    rebuildFloors.Add(floor.Key);if(cache!=null)cache.RebuiltFloors++;
                    if(cache!=null){cache.Floors[floor.Key]=new List<HouseFacade>();cache.Membership[floor.Key]=membership;}
                }
            }
            var faces=new List<HouseFacade>();
            float Ground(int p)=>ground[p];
            bool CoveredStorey(int outside,float floor)
            {
                int level=Mathf.FloorToInt((floor-Ground(outside))/levelHeight+1e-5f);
                var block=new VertexAddress(outside,level);
                return level>=0 && Solid(block) && Ground(outside)+level*levelHeight<=floor+1e-5f && Ground(outside)+(level+1)*levelHeight>=floor+levelHeight-1e-5f;
            }
            foreach(var at in houses)
            {
                float floorY=ground[at.VertexIndex]+at.Level*levelHeight;
                if(!rebuildFloors.Contains(floorY))continue;
                // Every internal half-face uses one grid-edge neighbour. When all of those neighbours cover
                // this physical storey, Add would emit nothing. Border faces still need their original extraction.
                bool fullyCovered=!castle.Topology.IsBorderVertex(at.VertexIndex);
                if(fullyCovered)foreach(int outside in castle.Topology.GetVertexNeighbors(at.VertexIndex))
                    if(!CoveredStorey(outside,floorY)){fullyCovered=false;break;}
                if(fullyCovered)continue;
                // QuadTopology's constructor appends incident quads in its ascending q loop, so no sort is needed.
                foreach(int quad in castle.Topology.GetVertexQuads(at.VertexIndex))
                {
                    var ids=grid.Quads[quad];int q=Array.IndexOf(ids,at.VertexIndex),next=(q+1)%4,previous=(q+3)%4;
                    Vector2 centre=Vector2.zero;foreach(int p in ids)centre+=grid.Vertices[p]*0.25f;
                    Vector2 point=grid.Vertices[at.VertexIndex],midNext=(point+grid.Vertices[ids[next]])*0.5f,
                        midPrevious=(point+grid.Vertices[ids[previous]])*0.5f;
                    void Add(Vector2 a,Vector2 b,int outside)
                    {
                        if((b-a).sqrMagnitude<1e-10f)return;
                        float floor=Ground(at.VertexIndex)+at.Level*levelHeight;
                        if(outside>=0 && CoveredStorey(outside,floor))return;
                        var face=new HouseFacade{A=a,B=b,Group=groups[Index(at)]-1,Point=at.VertexIndex,Level=at.Level,Floor=Ground(at.VertexIndex)+at.Level*levelHeight};
                        face.Owners.Add(at);face.Outside.Add(outside);face.Spans.Add(new HouseFacadeSpan(a,b,outside));faces.Add(face);
                    }
                    Add(midNext,centre,ids[next]);Add(centre,midPrevious,ids[previous]);
                    if(castle.Topology.GetNeighbor(quad,q)<0)Add(point,midNext,-1);
                    if(castle.Topology.GetNeighbor(quad,previous)<0)Add(midPrevious,point,-1);
                }
            }
            // Look up only adjoining endpoints; unrelated facades never enter the collinearity comparison.
            var starts=new Dictionary<(int,Vector3Int),List<HouseFacade>>();var ends=new Dictionary<(int,Vector3Int),List<HouseFacade>>();
            (int,Vector3Int) Key(HouseFacade f,Vector2 p)=>(f.Group,new Vector3Int(Mathf.RoundToInt(p.x*100000f),Mathf.RoundToInt(f.Floor*100000f),Mathf.RoundToInt(p.y*100000f)));
            foreach(var f in faces)
            {
                var start=Key(f,f.A);var end=Key(f,f.B);
                if(!starts.TryGetValue(start,out var atStart))starts[start]=atStart=new List<HouseFacade>();atStart.Add(f);
                if(!ends.TryGetValue(end,out var atEnd))ends[end]=atEnd=new List<HouseFacade>();atEnd.Add(f);
            }
            var consumed=new HashSet<HouseFacade>();var merged=new List<HouseFacade>();float flatDot=Mathf.Cos(tuning.FlatAngle*Mathf.Deg2Rad);
            foreach(var first in faces)
            {
                if(!consumed.Add(first))continue;
                void Extend(bool forward)
                {
                    while((forward?starts:ends).TryGetValue(Key(first,forward?first.B:first.A),out var candidates))
                    {
                        var next=candidates.FirstOrDefault(f=>!consumed.Contains(f) && Vector2.Dot((first.B-first.A).normalized,(f.B-f.A).normalized)>=flatDot);
                        if(next==null)break;consumed.Add(next);
                        if(forward)first.B=next.B;else first.A=next.A;
                        first.Point=Math.Min(first.Point,next.Point);first.Level=Math.Min(first.Level,next.Level);
                        first.Owners.AddRange(next.Owners);first.Outside.AddRange(next.Outside);first.Spans.AddRange(next.Spans);
                    }
                }
                Extend(true);Extend(false);merged.Add(first);
            }
            faces=merged;
            // Reserve physical spans once, rather than recomputing torch positions and access heights for every facade.
            var reservations=new List<(Vector2 Point,float Low,float High,float Half)>();
            foreach(var stair in castle.Stairs)reservations.Add((grid.Vertices[stair.Point],Ground(stair.Point),Ground(stair.Point)+stair.Rise*levelHeight,tuning.Frame));
            if(decor!=null)foreach(var torch in decor.Torches)
            {
                if(!castle.Contains(new VertexAddress(torch.Vertex,torch.Level)))continue;
                Vector2 foot=grid.Vertices[torch.Vertex];float y=Ground(torch.Vertex)+(torch.Gate>=0?0.45f:torch.Level+1)*levelHeight;
                if(torch.Gate>=0)
                {
                    var neighbors=castle.Topology.GetVertexNeighbors(torch.Vertex);float edge=0f;
                    foreach(int next in neighbors)edge+=Vector2.Distance(foot,grid.Vertices[next]);
                    if(neighbors.Length>0)edge/=neighbors.Length;foot+=torch.Outward*(edge*0.5f+0.03f);
                }
                reservations.Add((foot,y,y+levelHeight*0.28f+0.07f+0.13f,0.085f*0.5f));
            }
            foreach(var run in castle.Access.Runs)foreach(var door in run.Doors)
            {float y=Ground(door.Walkway)+(run.Level+1)*levelHeight;reservations.Add(((grid.Vertices[door.Tower]+grid.Vertices[door.Walkway])*0.5f,y,y+0.24f,0.14f));}
            foreach(var face in faces)
            {
                Vector2 centre=(face.A+face.B)*0.5f;
                float available=face.Width-2f*tuning.EndClearance;
                face.OpeningHalf=tuning.WindowWidth*0.5f+(available>=tuning.WindowWidth+4f*tuning.Frame?2f:1f)*tuning.Frame;
                float low=face.Floor+tuning.WindowLift-tuning.Frame,high=face.Floor+tuning.WindowLift+tuning.WindowHeight+tuning.Frame;
                string reason=null;
                foreach(int outside in face.Outside.Distinct().Where(p=>p>=0))
                {
                    for(int l=Math.Max(0,Mathf.FloorToInt((low-Ground(outside))/levelHeight));l<=Math.Min(castle.LevelCap-1,Mathf.FloorToInt((high-Ground(outside))/levelHeight));l++)
                    if(Solid(new VertexAddress(outside,l)))
                    {
                        float bottom=Ground(outside)+l*levelHeight,top=bottom+levelHeight;
                        if(bottom<high && top>low) {reason=classify(new VertexAddress(outside,l)).ToString().ToLowerInvariant();break;}

                    }
                    if(reason!=null)break;
                }
                if(reason==null && roofBlocked!=null && roofBlocked(face,low,high))reason="roof";
                bool Reserved(float bottom,float top,float halfWidth)
                {
                    foreach(var reservation in reservations)
                        if(reservation.Low<top && reservation.High>bottom && (reservation.Point-centre).sqrMagnitude<(halfWidth+reservation.Half)*(halfWidth+reservation.Half))return true;
                    return false;
                }
                if(reason==null && Reserved(low,high,face.OpeningHalf))reason="reserved decor/access";
                if(high>face.Floor+levelHeight-tuning.Frame*0.5f)reason="storey height";
                if(reason==null)
                {
                    float room=face.Width-2f*tuning.EndClearance;
                    face.Kind=room>=tuning.WindowWidth+4f*tuning.Frame?"shuttered":room>=tuning.WindowWidth+2f*tuning.Frame?"window":"blank";
                    face.Reason=face.Kind=="blank"?"narrow":"clear";
                }
                else face.Reason=reason;
                // Adjacent wall tops at the same physical height form one supporting interval. The opening may cross
                // their internal joint, but may not cross an unsupported gap or the end of the facade.
                if(face.Width>=tuning.DoorSize.x+2f*tuning.Frame+2f*tuning.EndClearance)
                {
                    Vector2 along=(face.B-face.A).normalized;float half=tuning.DoorSize.x*0.5f+tuning.Frame;
                    var spans=new List<(float Start,float End,int Point,bool Reachable)>();
                    foreach(var span in face.Spans)
                        if(span.Outside>=0 && castle.Access.TryGetRun(span.Outside,out var run) &&
                            Mathf.Abs(Ground(span.Outside)+(run.Level+1)*levelHeight-face.Floor)<1e-4f)
                            spans.Add((Vector2.Dot(span.A-face.A,along),Vector2.Dot(span.B-face.A,along),span.Outside,run.Reachable));
                    spans=spans.OrderBy(span=>span.Start).ThenBy(span=>span.Point).ToList();
                    for(int i=0;i<spans.Count;i++)
                    {
                        int first=i;float start=spans[i].Start,end=spans[i].End;
                        while(i+1<spans.Count && spans[i+1].Start<=end+1e-5f){i++;end=Mathf.Max(end,spans[i].End);}
                        float min=Mathf.Max(start+half,tuning.EndClearance+half),max=Mathf.Min(end-half,face.Width-tuning.EndClearance-half);
                        if(max<min)continue;
                        foreach(var span in spans.Skip(first).Take(i-first+1).OrderByDescending(span=>span.Reachable).ThenBy(span=>span.Point))
                        {
                            float lo=Mathf.Max(min,span.Start),hi=Mathf.Min(max,span.End);if(hi<lo)continue;
                            Vector2 doorCentre=face.A+along*Mathf.Clamp(face.Width*0.5f,lo,hi);
                            Vector2 savedCentre=centre;centre=doorCentre;
                            var doorFace=new HouseFacade{A=doorCentre-along*half,B=doorCentre+along*half,Floor=face.Floor,OpeningHalf=half};
                            bool blocked=Reserved(face.Floor,face.Floor+tuning.DoorSize.y+tuning.Frame,half) ||
                                (roofBlocked!=null && roofBlocked(doorFace,face.Floor,face.Floor+tuning.DoorSize.y+tuning.Frame));
                            centre=savedCentre;if(blocked)continue;
                            if(face.Walkway<0 || span.Reachable && !face.Reachable || span.Reachable==face.Reachable && span.Point<face.Walkway)
                            {face.Walkway=span.Point;face.Reachable=span.Reachable;face.DoorCentre=doorCentre;}
                        }
                    }
                }

            }
            if(cache!=null)
            {
                foreach(var face in faces){face.CandidateKind=face.Kind;face.CandidateReason=face.Reason;cache.Floors[face.Floor].Add(face);}
                cache.Invalid.Clear();
                var active=new HashSet<float>(houses.Select(at=>ground[at.VertexIndex]+at.Level*levelHeight));
                foreach(float floor in cache.Floors.Keys.ToArray())if(!active.Contains(floor)){cache.Floors.Remove(floor);cache.Membership.Remove(floor);}
            }
            faces.AddRange(retained);
            foreach(var house in faces.GroupBy(face=>face.Group))
            {
                var chosen=house.Where(face=>face.Walkway>=0).OrderByDescending(face=>face.Reachable).ThenByDescending(face=>face.Width)
                    .ThenBy(face=>face.Point).ThenBy(face=>face.Level).ThenBy(face=>face.A.x).ThenBy(face=>face.A.y).FirstOrDefault();
                if(chosen!=null){chosen.Kind="door";chosen.Reason="wall-walk";}
            }
            return faces.OrderBy(f=>f.Group).ThenBy(f=>f.Point).ThenBy(f=>f.Level).ThenBy(f=>f.A.x).ThenBy(f=>f.A.y).ToList();
        }
    }
}
