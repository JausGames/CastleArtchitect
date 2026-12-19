using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CastleArchitect.Grid;
using UnityEditor;
using UnityEngine;

namespace CastleArchitect.DualGrid.Editor
{
    public static partial class WallSeamValidation
    {
        private struct ExpectedHouseSheet
        {
            public int Quarter;
            public Vector2 A,B;
            public float Bottom,Top;
        }

        // Independent physical rectangle oracle: neither the source-side transform nor AppendModule is used.
        private static bool HouseSheetsMatch(List<Vector3> vertices,DualCellMeshBuilder.HouseFaceAudit audit,List<ExpectedHouseSheet> expected)
        {
            var actual=audit.Emissions.Where(e=>e.Kind=="border" || e.Kind=="side/terrain").ToList();
            if(actual.Count!=expected.Count || actual.Any(e=>!e.Authored || e.Count==0 || e.Start+e.Count>e.Indices.Count))return false;
            foreach(var sheet in expected)
            {
                Vector2 delta=sheet.B-sheet.A;float width=delta.magnitude;
                Vector3 outward=new Vector3(delta.y,0,-delta.x).normalized;
                bool OnSheet(Vector3 p)
                {
                    Vector2 flat=new Vector2(p.x,p.z)-sheet.A;
                    float along=Vector2.Dot(flat,delta)/delta.sqrMagnitude;
                    return Mathf.Abs(flat.x*delta.y-flat.y*delta.x)<1e-4f && along>=-1e-4f && along<=1.0001f && p.y>=sheet.Bottom-1e-4f && p.y<=sheet.Top+1e-4f;
                }
                int matched=actual.FindIndex(e=>e.Quarter==sheet.Quarter && Enumerable.Range(e.Start,e.Count).All(i=>OnSheet(vertices[e.Indices[i]])));
                if(matched<0)return false;
                var emission=actual[matched];actual.RemoveAt(matched);float area=0;
                for(int t=emission.Start;t<emission.Start+emission.Count;t+=3)
                {
                    Vector3 a=vertices[emission.Indices[t]],b=vertices[emission.Indices[t+1]],c=vertices[emission.Indices[t+2]];
                    Vector3 cross=Vector3.Cross(b-a,c-a);
                    if(cross.sqrMagnitude<1e-14f || Vector3.Dot(cross.normalized,outward)<0.999f)return false;
                    area+=cross.magnitude*0.5f;
                }
                if(Mathf.Abs(area-width*(sheet.Top-sheet.Bottom))>1e-4f)return false;
            }
            return actual.Count==0;
        }

        private static bool NeckSurfaceMatches(List<Vector3> actual,List<Vector3> normals,DualCellMeshBuilder.HouseFaceAudit drawn,
            List<Vector3> reference,DualCellMeshBuilder.HouseFaceAudit legacy)
        {
            var live=drawn.Emissions.Where(e=>e.Kind.StartsWith("tower neck")).ToList();
            var old=legacy.Emissions.Where(e=>e.Kind.StartsWith("tower neck")).ToList();
            if(live.Count==0 || live.Count!=old.Count || live.Any(e=>!e.Authored))return false;
            List<(Vector3 A,Vector3 B,Vector3 C)> Triangles(List<Vector3> vertices,List<DualCellMeshBuilder.HouseFaceAudit.Emission> records)
            {
                var result=new List<(Vector3,Vector3,Vector3)>();
                foreach(var e in records)for(int t=e.Start;t<e.Start+e.Count;t+=3)
                    result.Add((vertices[e.Indices[t]],vertices[e.Indices[t+1]],vertices[e.Indices[t+2]]));
                return result;
            }
            var a=Triangles(actual,live);var b=Triangles(reference,old);
            bool Covered(Vector3 point,Vector3 normal,List<(Vector3 A,Vector3 B,Vector3 C)> faces)
            {
                foreach(var face in faces)
                {
                    Vector3 u=face.B-face.A,v=face.C-face.A,w=point-face.A,n=Vector3.Cross(u,v);
                    if(n.sqrMagnitude<1e-14f || Vector3.Dot(n.normalized,normal)<0.999f || Mathf.Abs(Vector3.Dot(w,n.normalized))>1e-4f)continue;
                    float uu=Vector3.Dot(u,u),uv=Vector3.Dot(u,v),vv=Vector3.Dot(v,v),wu=Vector3.Dot(w,u),wv=Vector3.Dot(w,v),d=uu*vv-uv*uv;
                    float x=(wu*vv-wv*uv)/d,y=(wv*uu-wu*uv)/d;
                    if(x>=-1e-4f && y>=-1e-4f && x+y<=1.0001f)return true;
                }
                return false;
            }
            float areaA=0,areaB=0;
            foreach(var pair in new[]{(a,b),(b,a)})foreach(var face in pair.Item1)
            {
                Vector3 n=Vector3.Cross(face.B-face.A,face.C-face.A);
                if(n.sqrMagnitude<1e-14f)return false;
                foreach(var point in new[]{face.A,face.B,face.C,(face.A+face.B+face.C)/3f})if(!Covered(point,n.normalized,pair.Item2))return false;
            }
            foreach(var face in a)areaA+=Vector3.Cross(face.B-face.A,face.C-face.A).magnitude*0.5f;
            foreach(var face in b)areaB+=Vector3.Cross(face.B-face.A,face.C-face.A).magnitude*0.5f;
            foreach(var e in live)for(int t=e.Start;t<e.Start+e.Count;t+=3)
            {
                Vector3 normal=Vector3.Cross(actual[e.Indices[t+1]]-actual[e.Indices[t]],actual[e.Indices[t+2]]-actual[e.Indices[t]]).normalized;
                for(int j=0;j<3;j++)if(Vector3.Dot(normal,normals[e.Indices[t+j]])<0.999f)return false;
            }
            return Mathf.Abs(areaA-areaB)<1e-4f;
        }

        /// <summary>Compare actual authored tower necks with independently emitted legacy physical surfaces, including slopes and fault proofs.</summary>
        public static void ValidateHouseNecks()
        {
            Log.Clear();_failures=0;var set=AssetDatabase.LoadAssetAtPath<DualWallModuleSet>(SetPath);
            var saved=DualCellMeshBuilder.ActiveHouseAudit;
            try
            {
                foreach(bool warped in new[]{false,true})foreach(int levels in new[]{2,3,5})foreach(int tower in Enumerable.Range(0,4))foreach(int both in new[]{1,2,3})foreach(int step in new[]{-1,0,1})
                {
                    var corners=warped?new[]{new Vector2(0.13f,-0.1f),new Vector2(1.8f,0.12f),new Vector2(2.2f,1.9f),new Vector2(-0.2f,2.1f)}:
                        new[]{Vector2.zero,new Vector2(2,0),new Vector2(2,2),new Vector2(0,2)};
                    float[] ground=new float[4];ground[(tower+1)%4]=step*0.18f;
                    var towers=new DualCellMeshBuilder.TowerQuarters{Quarters=1<<tower,Necks=both<<(tower*2),Dipped=both<<(tower*2),Raised=both<<(tower*2)};
                    int houses=15 & ~(1<<tower);
                    var liveVertices=new List<Vector3>();var oldVertices=new List<Vector3>();var normals=new List<Vector3>();
                    var liveIndices=Enumerable.Range(0,4).Select(_=>new List<int>()).ToArray();var oldIndices=Enumerable.Range(0,4).Select(_=>new List<int>()).ToArray();
                    var drawn=new DualCellMeshBuilder.HouseFaceAudit();var legacy=new DualCellMeshBuilder.HouseFaceAudit();
                    DualCellMeshBuilder.ActiveHouseAudit=drawn;
                    DualCellMeshBuilder.Build(corners,new DualCellMask(15,15,15),15,0.36f,levels-1,ground,liveVertices,liveIndices,set,15,normals,null,15,15,towers,0.08f,houses,null,houses,houses);
                    DualCellMeshBuilder.ActiveHouseAudit=legacy;
                    DualCellMeshBuilder.Build(corners,new DualCellMask(15,15,15),15,0.36f,levels-1,ground,oldVertices,oldIndices,null,15,null,null,15,15,towers,0.08f,houses,null,houses,houses);
                    string label=$"house neck {(warped?"warped":"regular")} levels={levels} tower={tower} necks={both} step={step}";
                    Check(label+" physical area, perimeter, orientation and normals match legacy",true,NeckSurfaceMatches(liveVertices,normals,drawn,oldVertices,legacy));
                    Check(label+" actual procedural leftovers",0,drawn.Emissions.Count(e=>e.Kind.StartsWith("tower neck") && !e.Authored));
                    var first=drawn.Emissions.First(e=>e.Kind.StartsWith("tower neck"));first.Authored=false;
                    Check(label+" planted procedural neck detected",false,NeckSurfaceMatches(liveVertices,normals,drawn,oldVertices,legacy));first.Authored=true;
                    int before=first.Count;first.Count-=3;
                    Check(label+" planted missing neck triangle detected",false,NeckSurfaceMatches(liveVertices,normals,drawn,oldVertices,legacy));first.Count=before;
                    int index=first.Indices[0];first.Indices[0]=first.Indices[1];
                    Check(label+" planted degenerate neck detected",false,NeckSurfaceMatches(liveVertices,normals,drawn,oldVertices,legacy));first.Indices[0]=index;
                    Log.AppendLine($"HOUSE-NECK {label} authored={drawn.Emissions.Count(e=>e.Kind.StartsWith("tower neck"))} procedural=0");
                }
            }
            finally {DualCellMeshBuilder.ActiveHouseAudit=saved;}
            Log.AppendLine(_failures==0?"RESULT PASS":"RESULT FAIL "+_failures);
            string output=OptionalArgument("-validationPath")??"production/qa/evidence/story-047-bevelled-houses/house-necks.log";
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output)));File.WriteAllText(output,Log.ToString());
            if(_failures>0)throw new InvalidOperationException("House neck validation failed, see "+output);
        }

        private static bool TerrainStackMatches(List<Vector3> vertices,List<Vector3> normals,DualCellMeshBuilder.HouseFaceAudit audit,List<ExpectedHouseSheet> expected,bool diagnostic=false)
        {
            float[] areas=new float[expected.Count];
            foreach(var emission in audit.Emissions)
            {
                if(!emission.Authored){if(diagnostic)Log.AppendLine($"TERRAIN FAILURE provenance q={emission.Quarter} kind={emission.Kind}");return false;}
                for(int t=emission.Start;t<emission.Start+emission.Count;t+=3)
                {
                    Vector3 a=vertices[emission.Indices[t]],b=vertices[emission.Indices[t+1]],c=vertices[emission.Indices[t+2]],cross=Vector3.Cross(b-a,c-a);
                    string Detail()=>$"q={emission.Quarter} kind={emission.Kind} triangle={t} a={a:F9} b={b:F9} c={c:F9} crossSq={cross.sqrMagnitude:R} normals={normals[emission.Indices[t]]:F9}/{normals[emission.Indices[t+1]]:F9}/{normals[emission.Indices[t+2]]:F9}";
                    if(cross.sqrMagnitude<1e-14f){if(diagnostic)Log.AppendLine("TERRAIN FAILURE degenerate "+Detail());return false;}
                    for(int j=0;j<3;j++)if(Vector3.Dot(cross.normalized,normals[emission.Indices[t+j]])<0.999f){if(diagnostic)Log.AppendLine("TERRAIN FAILURE normal "+Detail());return false;}
                    int match=expected.FindIndex(sheet=>
                    {
                        if(sheet.Quarter!=emission.Quarter)return false;
                        Vector2 delta=sheet.B-sheet.A;Vector3 normal=new Vector3(delta.y,0,-delta.x).normalized;
                        if(Vector3.Dot(normal,cross.normalized)<0.999f)return false;
                        foreach(var p in new[]{a,b,c})
                        {
                            Vector2 flat=new Vector2(p.x,p.z)-sheet.A;float along=Vector2.Dot(flat,delta)/delta.sqrMagnitude;
                            if(Mathf.Abs(flat.x*delta.y-flat.y*delta.x)>1e-4f || along< -1e-4f || along>1.0001f || p.y<sheet.Bottom-1e-4f || p.y>sheet.Top+1e-4f)return false;
                        }
                        return true;
                    });
                    if(match<0)
                    {
                        if(diagnostic)
                        {
                            Log.AppendLine("TERRAIN FAILURE no physical rectangle "+Detail());
                            foreach(var sheet in expected.Where(e=>e.Quarter==emission.Quarter))Log.AppendLine($"TERRAIN EXPECT q={sheet.Quarter} a={sheet.A:F9} b={sheet.B:F9} bottom={sheet.Bottom:R} top={sheet.Top:R}");
                        }
                        return false;
                    }
                    areas[match]+=cross.magnitude*0.5f;
                }
            }
            for(int i=0;i<areas.Length;i++)if(Mathf.Abs(areas[i]-Vector2.Distance(expected[i].A,expected[i].B)*(expected[i].Top-expected[i].Bottom))>1e-4f)
            {
                if(diagnostic)Log.AppendLine($"TERRAIN FAILURE area rectangle={i} actual={areas[i]:R} expected={Vector2.Distance(expected[i].A,expected[i].B)*(expected[i].Top-expected[i].Bottom):R} q={expected[i].Quarter} a={expected[i].A:F9} b={expected[i].B:F9} bottom={expected[i].Bottom:R} top={expected[i].Top:R}");
                return false;
            }
            return true;
        }

        /// <summary>Audit full physical house stacks across integer and fractional ground shifts, rejecting hidden cross-level faces and missing faces.</summary>
        public static void ValidateHouseTerrainStacks()
        {
            Log.Clear();_failures=0;var set=AssetDatabase.LoadAssetAtPath<DualWallModuleSet>(SetPath);var saved=DualCellMeshBuilder.ActiveHouseAudit;
            try
            {
                foreach(bool warped in new[]{false,true})foreach(int levels in new[]{2,3,5})foreach(float unit in new[]{0.18f,0.36f,0.5f})foreach(int step in new[]{-3,-2,-1,1,2,3})
                {
                    Vector2[] corners=warped?new[]{new Vector2(0.13f,-0.1f),new Vector2(1.8f,0.12f),new Vector2(2.2f,1.9f),new Vector2(-0.2f,2.1f)}:
                        new[]{Vector2.zero,new Vector2(2,0),new Vector2(2,2),new Vector2(0,2)};
                    float[] ground={0,step*unit,step*unit,0};const float height=0.36f;
                    var occupancy=new IReadOnlyList<Vector2>[4];for(int q=0;q<4;q++)occupancy[q]=new[]{new Vector2(ground[q],ground[q]+levels*height)};
                    var vertices=new List<Vector3>();var normals=new List<Vector3>();var audit=new DualCellMeshBuilder.HouseFaceAudit();
                    DualCellMeshBuilder.ActiveHouseAudit=audit;
                    for(int level=0;level<levels;level++)
                        DualCellMeshBuilder.Build(corners,new DualCellMask(15,15,15),0,height,level,ground,vertices,Enumerable.Range(0,4).Select(_=>new List<int>()).ToArray(),set,15,normals,null,15,15,default,0,15,null,15,15,null,null,null,0,occupancy);
                    var expected=new List<ExpectedHouseSheet>();
                    for(int q=0;q<4;q++)foreach(int other in new[]{(q+1)%4,(q+3)%4})
                    {
                        Vector2 a=other==(q+1)%4?QuadMath.UnitEdgeMidpoint(q):QuadMath.UnitCentre;
                        Vector2 b=other==(q+1)%4?QuadMath.UnitCentre:QuadMath.UnitEdgeMidpoint((q+3)%4);
                        void Add(float bottom,float top)
                        {if(top-bottom>1e-6f)expected.Add(new ExpectedHouseSheet{Quarter=q,A=QuadMath.Bilinear(corners,a),B=QuadMath.Bilinear(corners,b),Bottom=bottom,Top=top});}
                        Add(ground[q],Mathf.Min(ground[q]+levels*height,ground[other]));
                        Add(Mathf.Max(ground[q],ground[other]+levels*height),ground[q]+levels*height);
                    }
                    string label=$"terrain stack {(warped?"warped":"regular")} levels={levels} terrainUnit={unit} step={step}";
                    Check(label+" exposed world union area, orientation, normals; no hidden or doubled house face",true,TerrainStackMatches(vertices,normals,audit,expected,true));
                    Check(label+" nonempty physical coverage fixture",true,expected.Count>0 && audit.Emissions.Count>0);
                    Check(label+" procedural leftovers",0,audit.Emissions.Count(e=>!e.Authored));
                    var first=audit.Emissions[0];int count=first.Count;first.Count-=3;
                    Check(label+" planted missing physical triangle rejected",false,TerrainStackMatches(vertices,normals,audit,expected));first.Count=count;
                    var doubled=new DualCellMeshBuilder.HouseFaceAudit.Emission{Kind=first.Kind,Authored=true,Quarter=first.Quarter,Indices=new List<int>(first.Indices),Start=first.Start,Count=first.Count};
                    audit.Emissions.Add(doubled);Check(label+" planted doubled hidden/overlapping triangle range rejected",false,TerrainStackMatches(vertices,normals,audit,expected));audit.Emissions.RemoveAt(audit.Emissions.Count-1);
                    first.Authored=false;Check(label+" planted procedural fallback rejected",false,TerrainStackMatches(vertices,normals,audit,expected));first.Authored=true;
                    Log.AppendLine($"HOUSE-TERRAIN {label} actualAuthoredDispatches={audit.Emissions.Count} procedural=0 expectedExposedRectangles={expected.Count}");
                }
            }
            finally {DualCellMeshBuilder.ActiveHouseAudit=saved;}
            Log.AppendLine(_failures==0?"RESULT PASS":"RESULT FAIL "+_failures);
            string output=OptionalArgument("-validationPath")??"production/qa/evidence/story-047-bevelled-houses/house-terrain-stacks.log";
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output)));File.WriteAllText(output,Log.ToString());
            if(_failures>0)throw new InvalidOperationException("House terrain stack validation failed, see "+output);
        }

        // Independent world-space edge oracle. Split at every collinear emitted vertex so valid
        // tessellation joins are accepted, while every atomic segment still needs two opposing owners.
        private static bool ClosedHouseSurface(List<Vector3> vertices,List<int> indices,bool diagnostic=false)
        {
            var points=new List<Vector3>();
            foreach(int index in indices)if(!points.Any(p=>(p-vertices[index]).sqrMagnitude<1e-12f))points.Add(vertices[index]);
            // Match genuine float-rounding equivalents geometrically; rounding to decimal buckets can
            // put two copies of the same fitted endpoint on opposite sides of a bucket boundary.
            string Key(Vector3 p)
            {
                int index=points.FindIndex(q=>(q-p).sqrMagnitude<1e-12f);
                return index>=0?index.ToString():$"{p.x:R},{p.y:R},{p.z:R}";
            }
            var edges=new Dictionary<string,(int Count,int Balance)>();
            for(int t=0;t<indices.Count;t+=3)
            {
                var a=vertices[indices[t]];var b=vertices[indices[t+1]];var c=vertices[indices[t+2]];
                if(Vector3.Cross(b-a,c-a).sqrMagnitude<1e-14f){if(diagnostic)Log.AppendLine($"CAP DEGENERATE t={t} a={a:F7} b={b:F7} c={c:F7}");return false;}
                for(int side=0;side<3;side++)
                {
                    var start=vertices[indices[t+side]];var end=vertices[indices[t+(side+1)%3]];var delta=end-start;
                    var stops=new SortedSet<float>{0f,1f};
                    foreach(var p in points)
                    {
                        float along=Vector3.Dot(p-start,delta)/delta.sqrMagnitude;
                        if(along>1e-5f && along<0.99999f && (p-start-along*delta).sqrMagnitude<1e-10f)stops.Add(along);
                    }
                    var samples=stops.ToArray();
                    for(int i=0;i<samples.Length-1;i++)
                    {
                        string x=Key(start+delta*samples[i]),y=Key(start+delta*samples[i+1]);if(x==y)continue;
                        bool forward=string.CompareOrdinal(x,y)<0;string key=forward?x+"/"+y:y+"/"+x;
                        edges.TryGetValue(key,out var entry);edges[key]=(entry.Count+1,entry.Balance+(forward?1:-1));
                    }
                }
            }
            if(diagnostic)foreach(var edge in edges.Where(e=>e.Value.Count!=2 || e.Value.Balance!=0).Take(20))Log.AppendLine($"CAP OPEN {edge.Key} owners={edge.Value.Count} balance={edge.Value.Balance} " + string.Join(" -> ",edge.Key.Split('/').Select(k=>int.TryParse(k,out int n) && n<points.Count?points[n].ToString("F7"):k)));
            return edges.Count>0 && edges.Values.All(e=>e.Count==2 && e.Balance==0);
        }

        /// <summary>Verify the emitted cap and border shell is closed on regular and warped cells, including capless basic-zero sources.</summary>
        public static void ValidateHouseBorderCaps()
        {
            Log.Clear();_failures=0;var set=AssetDatabase.LoadAssetAtPath<DualWallModuleSet>(SetPath);var saved=DualCellMeshBuilder.ActiveHouseAudit;
            try
            {
                foreach(bool warped in new[]{false,true})foreach(int level in new[]{0,1})foreach(int q in new[]{0,1,2,3})foreach(int bits in new[]{1<<q,15})
                {
                    if(bits==15 && q!=0)continue; // one identical full-cell fixture per level and grid
                    Vector2[] corners=warped?new[]{new Vector2(0.13f,-0.1f),new Vector2(1.8f,0.12f),new Vector2(2.2f,1.9f),new Vector2(-0.2f,2.1f)}:
                        new[]{Vector2.zero,new Vector2(2,0),new Vector2(2,2),new Vector2(0,2)};
                    var vertices=new List<Vector3>();var normals=new List<Vector3>();var indices=new List<int>();
                    var audit=new DualCellMeshBuilder.HouseFaceAudit();DualCellMeshBuilder.ActiveHouseAudit=audit;
                    var lists=new[]{indices,indices,indices,indices};
                    DualCellMeshBuilder.Build(corners,new DualCellMask((byte)bits,0,0),15,0.36f,level,null,vertices,lists,set,bits,normals,null,0,0,default,0,bits);
                    string label=$"closed border cap {(warped?"warped":"regular")} level={level} quarter={q} mask={bits}";
                    Check(label+" all emitted atomic edges have two opposite owners",true,ClosedHouseSurface(vertices,indices,true));
                    Check(label+" authored provenance",0,audit.Emissions.Count(e=>!e.Authored));
                    int last=indices.Count-3;var removed=indices.GetRange(last,3);indices.RemoveRange(last,3);
                    Check(label+" missing triangle fault rejected",false,ClosedHouseSurface(vertices,indices));indices.AddRange(removed);
                    indices.AddRange(removed);Check(label+" duplicate triangle fault rejected",false,ClosedHouseSurface(vertices,indices));indices.RemoveRange(last+3,3);
                    int old=indices[0];indices[0]=indices[1];indices[1]=old;
                    Check(label+" reversed triangle fault rejected",false,ClosedHouseSurface(vertices,indices));
                }
                foreach(bool warped in new[]{false,true})foreach(float step in new[]{0.18f,0.5f})
                {
                    Vector2[] corners=warped?new[]{new Vector2(0.13f,-0.1f),new Vector2(1.8f,0.12f),new Vector2(2.2f,1.9f),new Vector2(-0.2f,2.1f)}:
                        new[]{Vector2.zero,new Vector2(2,0),new Vector2(2,2),new Vector2(0,2)};
                    const float height=0.36f;float[] ground={0f,step,step,0f};
                    var occupancy=new IReadOnlyList<Vector2>[4];for(int q=0;q<4;q++)occupancy[q]=new[]{new Vector2(ground[q]+height,ground[q]+2f*height)};
                    var vertices=new List<Vector3>();var normals=new List<Vector3>();var indices=new List<int>();
                    var audit=new DualCellMeshBuilder.HouseFaceAudit();DualCellMeshBuilder.ActiveHouseAudit=audit;
                    DualCellMeshBuilder.Build(corners,new DualCellMask(15,0,0),15,height,1,ground,vertices,new[]{indices,indices,indices,indices},set,15,normals,null,0,0,default,0,15,null,0,0,null,null,null,0,occupancy);
                    string label=$"closed fractional exposed border {(warped?"warped":"regular")} step={step}";
                    Check(label+" all emitted atomic edges have two opposite owners",true,ClosedHouseSurface(vertices,indices,true));
                    Check(label+" authored provenance",0,audit.Emissions.Count(e=>!e.Authored));
                    int last=indices.Count-3;var removed=indices.GetRange(last,3);indices.RemoveRange(last,3);
                    Check(label+" missing triangle fault rejected",false,ClosedHouseSurface(vertices,indices));indices.AddRange(removed);
                    indices.AddRange(removed);Check(label+" duplicate triangle fault rejected",false,ClosedHouseSurface(vertices,indices));indices.RemoveRange(last+3,3);
                    int old=indices[0];indices[0]=indices[1];indices[1]=old;
                    Check(label+" reversed triangle fault rejected",false,ClosedHouseSurface(vertices,indices));
                }
            }
            finally {DualCellMeshBuilder.ActiveHouseAudit=saved;}
            Log.AppendLine(_failures==0?"RESULT PASS":"RESULT FAIL "+_failures);
            string output=OptionalArgument("-validationPath")??"production/qa/evidence/story-047-bevelled-houses/house-border-caps.log";
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output)));File.WriteAllText(output,Log.ToString());
            if(_failures>0)throw new InvalidOperationException("House border cap validation failed, see "+output);
        }

        /// <summary>Focused first fit milestone: actual authored border/terrain sheets on regular and warped cells, with fault proofs.</summary>
        public static void ValidateHouseFit()
        {
            Log.Clear();_failures=0;
            var set=AssetDatabase.LoadAssetAtPath<DualWallModuleSet>(SetPath);
            Check("house kit usable for side reuse",true,set.Houses!=null);
            var saved=DualCellMeshBuilder.ActiveHouseAudit;
            try
            {
                foreach(bool warped in new[]{false,true})foreach(int levels in new[]{2,3,5})foreach(int step in new[]{-2,-1,0,1,2})
                {
                    var corners=warped?new[]{new Vector2(0.13f,-0.1f),new Vector2(1.8f,0.12f),new Vector2(2.2f,1.9f),new Vector2(-0.2f,2.1f)}:
                        new[]{Vector2.zero,new Vector2(2,0),new Vector2(2,2),new Vector2(0,2)};
                    float height=new CastleArchitect.Building.BuildSettings().BlockHeight;
                    float terrain=step*CastleArchitect.Grid.GridData.DefaultTerrainLevelHeight;
                    float[] ground={0,terrain,terrain,0};
                    for(int level=0;level<levels;level++)
                    {
                        string label=$"house fit {(warped?"warped":"regular")} levels={levels} step={step} level={level}";
                        var expected=new List<ExpectedHouseSheet>();
                        Vector2 At(Vector2 unit)=>QuadMath.Bilinear(corners,unit);
                        void Add(int q,Vector2 a,Vector2 b,float bottom,float top)
                        {expected.Add(new ExpectedHouseSheet{Quarter=q,A=At(a),B=At(b),Bottom=bottom,Top=top});}
                        for(int q=0;q<4;q++)
                        {
                            float bottom=ground[q]+level*height,top=bottom+height;
                            Vector2 corner=QuadMath.UnitCorner(q),next=QuadMath.UnitEdgeMidpoint(q),previous=QuadMath.UnitEdgeMidpoint((q+3)%4);
                            Add(q,corner,next,bottom,top);Add(q,previous,corner,bottom,top);
                            foreach(int other in new[]{(q+1)%4,(q+3)%4})
                            {
                                Vector2 a=other==(q+1)%4?next:QuadMath.UnitCentre,b=other==(q+1)%4?QuadMath.UnitCentre:previous;
                                float otherBottom=ground[other]+level*height,otherTop=otherBottom+height;
                                if(top>otherTop)Add(q,a,b,Mathf.Max(bottom,otherTop),top);
                                if(bottom<otherBottom)Add(q,a,b,bottom,Mathf.Min(top,otherBottom));
                            }
                        }
                        var vertices=new List<Vector3>();var indices=Enumerable.Range(0,4).Select(_=>new List<int>()).ToArray();var normals=new List<Vector3>();
                        var audit=new DualCellMeshBuilder.HouseFaceAudit();DualCellMeshBuilder.ActiveHouseAudit=audit;
                        DualCellMeshBuilder.Build(corners,new DualCellMask(15,15,15),15,height,level,ground,vertices,indices,set,15,normals,null,15,15,default,0,15,null,15,15);
                        Check(label+" actual sheet area, endpoints, heights, winding and coverage",true,HouseSheetsMatch(vertices,audit,expected));
                        Check(label+" actual emitted procedural house faces",0,audit.Emissions.Count(e=>!e.Authored));
                        Log.AppendLine($"HOUSE-FACES {label} authoredDispatches={audit.Emissions.Count(e=>e.Authored)} proceduralDispatches={audit.Emissions.Count(e=>!e.Authored)} triangles={audit.Emissions.Sum(e=>e.Count/3)}");
                        var first=audit.Emissions.First(e=>e.Kind=="border");first.Authored=false;
                        Check(label+" planted procedural fallback rejected",false,HouseSheetsMatch(vertices,audit,expected));first.Authored=true;
                        int savedCount=first.Count;first.Count-=3;
                        Check(label+" planted missing triangle rejected",false,HouseSheetsMatch(vertices,audit,expected));first.Count=savedCount;
                        int savedIndex=first.Indices[first.Start];first.Indices[first.Start]=first.Indices[first.Start+1];
                        Check(label+" planted degenerate triangle rejected",false,HouseSheetsMatch(vertices,audit,expected));first.Indices[first.Start]=savedIndex;
                    }
                }
            }
            finally {DualCellMeshBuilder.ActiveHouseAudit=saved;}
            Log.AppendLine("SCOPE border/terrain milestone only; actual audit also records tower neck and procedural horizontal cap dispatches for the next milestone.");
            Log.AppendLine(_failures==0?"RESULT PASS":"RESULT FAIL "+_failures);
            string output=OptionalArgument("-validationPath")??"production/qa/evidence/story-047-bevelled-houses/house-fit.log";
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output)));File.WriteAllText(output,Log.ToString());
            if(_failures>0)throw new InvalidOperationException("House fit validation failed, see "+output);
        }
    }
}
