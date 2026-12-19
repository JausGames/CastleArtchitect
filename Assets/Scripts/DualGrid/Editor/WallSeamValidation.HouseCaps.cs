using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace CastleArchitect.DualGrid.Editor
{
    public static partial class WallSeamValidation
    {
        // An independent straight-face oracle: samples the outermost actual mesh vertex at each
        // authored row/column and compares it with the specified linear .05 bevel and endpoint ramp.
        private static bool HouseCapProfileMatches(WallModule piece,bool top,int code,Vector2 size)
        {
            bool next=(code & 1)!=0;
            int feature=next?4096:8192,start=next?128:1024,end=next?256:512;
            foreach(float along in new[]{0f,0.08f,0.24f,0.76f,0.92f,1f})
            foreach(float y in piece.Vertices.Select(p=>p.y).Distinct())
            {
                var row=piece.Vertices.Where(p=>Mathf.Abs(p.y-y)<1e-5f && Mathf.Abs((next?p.z:1f-p.x)-along)<1e-5f).ToArray();
                if(row.Length==0)return false;
                float actual=row.Max(p=>next?p.x:p.z);
                float ramp0=(code & start)!=0?1f:Mathf.Clamp01((along-0.08f)/0.16f);
                float ramp1=(code & end)!=0?1f:Mathf.Clamp01((1f-along-0.08f)/0.16f);
                float depth=(code & feature)==0?0f:size.x*Mathf.Clamp01(1f-(top?1f-y:y)/size.y)*Mathf.Min(ramp0,ramp1);
                if(Mathf.Abs(actual-(1f-depth))>2e-5f)return false;
            }
            return true;
        }

        private static bool HouseCapCompactAndNormals(WallModule piece)
        {
            var unique=new HashSet<(Vector3,Vector3)>();var used=new HashSet<int>();
            for(int i=0;i<piece.Vertices.Length;i++)if(!unique.Add((piece.Vertices[i],piece.Normals[i])))return false;
            for(int t=0;t<piece.Triangles.Length;t+=3)
            {
                var a=piece.Vertices[piece.Triangles[t]];var b=piece.Vertices[piece.Triangles[t+1]];var c=piece.Vertices[piece.Triangles[t+2]];
                var cross=Vector3.Cross(b-a,c-a);if(cross.sqrMagnitude<1e-16f)return false;
                for(int j=0;j<3;j++)
                {
                    int index=piece.Triangles[t+j];used.Add(index);
                    if(Mathf.Abs(piece.Normals[index].magnitude-1f)>1e-5f || Vector3.Dot(cross.normalized,piece.Normals[index])<0.99999f)return false;
                }
            }
            return used.Count==piece.Vertices.Length;
        }

        private static bool HouseCapCornerMatches(WallModule piece,bool top,int code,Vector2 size)
        {
            foreach(float y in piece.Vertices.Select(p=>p.y).Distinct())
            {
                float distance=top?1f-y:y;
                float cut=(code & 4)==0?0f:size.x*((code & 16384)!=0?1f:Mathf.Clamp01(distance/(1f/3f)));
                float bevel=size.x*Mathf.Clamp01(1f-distance/size.y);
                float n=(code & 4096)==0?0f:bevel*((code & 256)!=0?1f:Mathf.Clamp01((cut-0.08f)/0.16f));
                float p=(code & 8192)==0?0f:bevel*((code & 1024)!=0?1f:Mathf.Clamp01((cut-0.08f)/0.16f));
                float diagonal=Mathf.Max(0f,cut-(2f-Mathf.Sqrt(2f))*(n+p)*0.5f);
                foreach(var expected in new[]{new Vector3(1f-n,y,1f-p-diagonal),new Vector3(1f-n-diagonal,y,1f-p)})
                    if(!piece.Vertices.Any(v=>(v-expected).sqrMagnitude<1e-10f))return false;
            }
            return true;
        }

        /// <summary>Validate imported cap sources and actual selector variants, including endpoint profiles, winding, closure, cache and fault proofs.</summary>
        public static void ValidateHouseCaps()
        {
            Log.Clear();_failures=0;
            var kit=AssetDatabase.LoadAssetAtPath<DualHousePieceSet>("Assets/Data/DualModules/HousePieces.asset");
            Check("house cap kit linked",true,kit!=null && kit.IsUsable);
            if(kit==null || !kit.IsUsable)throw new InvalidOperationException("House cap kit missing");
            foreach(bool top in new[]{false,true})
            {
                var size=kit.CapProfile(top);
                Check("house cap canonical depth .05 "+top,true,Mathf.Abs(size.x*0.5f-0.05f)<1e-5f);
                Check("house cap canonical height .05 "+top,true,Mathf.Abs(size.y*0.36f-0.05f)<1e-5f);
                foreach(int basic in new[]{1,2})foreach(bool feature in new[]{false,true})foreach(int ends in Enumerable.Range(0,4))
                {
                    int code=basic | (basic==1?24:96);
                    if(feature)code|=basic==1?4096:8192;
                    if((ends & 1)!=0)code|=basic==1?128:1024;
                    if((ends & 2)!=0)code|=basic==1?256:512;
                    var piece=kit.GetPiece(top,code);
                    Check($"house cap straight profile {top} {code:X4}",true,HouseCapProfileMatches(piece,top,code,size));
                    if(feature)
                    {
                        Check($"house cap planted wrong endpoint flag {top} {code:X4}",false,HouseCapProfileMatches(piece,top,code^(basic==1?128:1024),size));
                        var flat=piece.Vertices.Select(p=>basic==1?new Vector3(p.x>0.5f?1f:p.x,p.y,p.z):new Vector3(p.x,p.y,p.z>0.5f?1f:p.z)).ToArray();
                        Check($"house cap planted flattened bevel {top} {code:X4}",false,HouseCapProfileMatches(new WallModule(flat,piece.Normals,piece.Triangles),top,code,size));
                    }
                }
            }
            int variants=0,maxTriangles=0;
            foreach(int slot in WallPieceSelector.RequiredSlots())
            {
                bool top=slot>=DualWallModuleSet.TopFlag;int code=slot & (DualWallModuleSet.CodeCount-1);
                var piece=kit.GetPiece(top,code);if(piece==null)continue;
                bool covered=(code & 2048)!=0;
                Check($"house cap closure {top} {code:X4}",true,DualWallModuleSet.CheckClosure(piece.Vertices,piece.Triangles,code,top,200,out string error));
                if(error!=null)Log.AppendLine(error);
                if(covered)Check($"house cap covered source unchanged {top} {code:X4}",true,ReferenceEquals(piece,kit.GetSourcePiece(top,code)));
                else if((code & 7)!=0)
                {
                    Check($"house cap exact compact positions/normals {top} {code:X4}",true,HouseCapCompactAndNormals(piece));
                    if((code & 3)==3)
                    {
                        Check($"house cap corner profile {top} {code:X4}",true,HouseCapCornerMatches(piece,top,code,kit.CapProfile(top)));
                        if((code & 4)!=0)
                            Check($"house cap planted corner continuation flag {top} {code:X4}",false,HouseCapCornerMatches(piece,top,code^16384,kit.CapProfile(top)));
                    }
                }
                Check($"house cap cached {top} {code:X4}",true,ReferenceEquals(piece,kit.GetPiece(top,code)));
                maxTriangles=Math.Max(maxTriangles,piece.Triangles.Length/3);variants++;
            }
            foreach(int slot in DualHousePieceSet.RequiredSlots())
            {
                bool top=slot>=DualWallModuleSet.TopFlag;int code=slot & (DualWallModuleSet.CodeCount-1);
                var source=kit.GetSourcePiece(top,code);
                Check($"house raw cap source closure {slot}",true,DualWallModuleSet.CheckClosure(source.Vertices,source.Triangles,code,top,200,out _));
            }
            var fault=kit.GetPiece(true,1|24|4096|128|256);
            var flipped=(int[])fault.Triangles.Clone();(flipped[0],flipped[1])=(flipped[1],flipped[0]);
            Check("house cap planted flipped face",false,DualWallModuleSet.CheckClosure(fault.Vertices,flipped,1,true,200,out _));
            Check("house cap planted doubled face",false,DualWallModuleSet.CheckClosure(fault.Vertices,fault.Triangles.Concat(fault.Triangles.Take(3)).ToArray(),1,true,200,out _));
            bool hole=false;
            for(int face=0;face<fault.Triangles.Length && !hole;face+=3)
                hole=!DualWallModuleSet.CheckClosure(fault.Vertices,fault.Triangles.Take(face).Concat(fault.Triangles.Skip(face+3)).ToArray(),1,true,200,out _);
            Check("house cap planted missing triangle",true,hole);
            var duplicate=new WallModule(fault.Vertices.Concat(new[]{fault.Vertices[0]}).ToArray(),fault.Normals.Concat(new[]{fault.Normals[0]}).ToArray(),fault.Triangles);
            Check("house cap planted duplicate indexed vertex",false,HouseCapCompactAndNormals(duplicate));
            var before=kit.GetSourcePiece(false,1);kit.InvalidateCache();
            Check("house cap source cache invalidated",false,ReferenceEquals(before,kit.GetSourcePiece(false,1)));
            var sheet=kit.SidePiece(0);
            Check("house covered side remains flat for gable and neck",true,sheet.Vertices.All(p=>Mathf.Abs(p.x-1f)<1e-5f));
            Log.AppendLine($"HOUSE-CAPS selector variants={variants}; maximum triangles={maxTriangles}; source slots={DualHousePieceSet.RequiredSlots().Count()}; full-castle seams are checked by the fit oracle separately");
            Log.AppendLine(_failures==0?"RESULT PASS":"RESULT FAIL "+_failures);
            string output=OptionalArgument("-validationPath")??"production/qa/evidence/story-047-bevelled-houses/house-caps.log";
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output)));File.WriteAllText(output,Log.ToString());
            if(_failures>0)throw new InvalidOperationException("House cap validation failed, see "+output);
        }
    }
}
