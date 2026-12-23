using System;
using System.IO;
using System.Linq;
using CastleArchitect.Building;
using UnityEditor;
using UnityEngine;
namespace CastleArchitect.DualGrid.Editor
{
    public static partial class WallSeamValidation
    {
        private static System.Collections.Generic.Dictionary<string,string> HouseDrawn(DualCastleView view)
        {
            var drawn=Drawn(view);
            if(view.HouseTimberMesh!=null && view.HouseTimberMesh.vertexCount>0) drawn["merged house timber"]=HashOf(view.HouseTimberMesh);
            if(view.HouseOpeningTimberMesh!=null && view.HouseOpeningTimberMesh.vertexCount>0)drawn["house opening timber"]=HashOf(view.HouseOpeningTimberMesh);
            if(view.HouseWindowMesh!=null && view.HouseWindowMesh.vertexCount>0)drawn["house window glass"]=HashOf(view.HouseWindowMesh);
            return drawn;
        }
        private static bool MixedPlasterJoin(DualWallModuleSet set, bool plantedStoneContinuation)
        {
            var vertices=new System.Collections.Generic.List<Vector3>();
            var triangles=Enumerable.Range(0,4).Select(_=>new System.Collections.Generic.List<int>()).ToArray();
            var normals=new System.Collections.Generic.List<Vector3>();
            DualCellMeshBuilder.Build(new[]{new Vector2(0,0),new Vector2(2,0),new Vector2(2,2),new Vector2(0,2)},
                new DualCellMask(9,9,9),0,0.36f,1,null,vertices,triangles,set,9,normals,null,9,9,
                default,0f,plantedStoneContinuation?0:8,null,8,8);
            // Along the visible wall's continuation into plaster, every vertex on z=1 belongs to flat x=1.
            // A stone groove incorrectly allowed to continue ends at x<1 and opens this interface.
            var joining=triangles[0].Distinct().Select(index=>vertices[index]).Where(v=>Mathf.Abs(v.z-1f)<1e-5f && v.x>0.8f).ToArray();
            return joining.Length>0 && joining.All(v=>Mathf.Abs(v.x-1f)<1e-5f);
        }

        /// <summary>Run only the tower damage checks (a quick look at AC-5), to the file after <c>-validationPath</c>.</summary>
        public static void RunDamageOnly()
        {
            Log.Clear();_failures=0;
            CheckTowerDamage(AssetDatabase.LoadAssetAtPath<DualWallModuleSet>(SetPath));
            Log.AppendLine(_failures==0 ? "RESULT PASS" : "RESULT FAIL " + _failures);
            File.WriteAllText(Argument("-validationPath"),Log.ToString());
        }

        /// <summary>Audit historical wall-detail hashes, preserving exact authored-off and unchanged authored-on keys.</summary>
        public static void ValidateHistoricalHouseReferences()
        {
            Log.Clear();_failures=0;
            CheckDetailReferences(AssetDatabase.LoadAssetAtPath<DualWallModuleSet>(SetPath));
            string output=Argument("-validationPath");
            Log.AppendLine(_failures==0 ? "RESULT PASS" : "RESULT FAIL " + _failures);
            File.WriteAllText(output,Log.ToString());
            if(_failures>0) throw new InvalidOperationException("Historical reference audit failed, see " + output);
        }

        private static Sample OpeningSample(bool warped,int levels)
        {
            var grid=SquareGrid(warped,null);var castle=new VertexCastleState(grid,new QuadTopology(grid),new BuildSettings(),KeepId,V(0,10));
            var edits=new System.Collections.Generic.List<VertexEdit>();
            for(int y=3;y<=6;y++)for(int x=3;x<=6;x++)edits.AddRange(Column(x,y,0,1));
            for(int y=4;y<=5;y++)for(int x=4;x<=5;x++)edits.AddRange(Column(x,y,1,levels));
            castle.ApplyEdits(edits);return new Sample{Name="openings-"+levels+(warped?"-warped":"-regular"),Grid=grid,Castle=castle};
        }
        // Independent contact oracle: sample the physical door foot against actual neighbouring wall-top quarter polygons.
        // It reads neither the opening rule's merged support intervals nor its selected Walkway field.
        private static bool DoorFootSupported(Sample sample,HouseFacade face,float halfWidth)
        {
            Vector2 along=(face.B-face.A).normalized;float height=new BuildSettings().BlockHeight;
            bool Inside(Vector2 point,Vector2[] polygon)
            {
                for(int i=0;i<polygon.Length;i++)
                {Vector2 edge=polygon[(i+1)%polygon.Length]-polygon[i],d=point-polygon[i];if(edge.x*d.y-edge.y*d.x < -1e-5f)return false;}
                return true;
            }
            for(int step=0;step<=16;step++)
            {
                Vector2 probe=face.DoorCentre+along*Mathf.Lerp(-halfWidth,halfWidth,step/16f)+face.Normal*0.01f;
                bool supported=false;
                foreach(var run in sample.Castle.Access.Runs)
                    foreach(int walk in run.Walkways)
                    {
                        if(Mathf.Abs(sample.Castle.GroundLevel(walk)*sample.Grid.TerrainLevelHeight+(run.Level+1)*height-face.Floor)>1e-4f)continue;
                        foreach(int quad in sample.Castle.Topology.GetVertexQuads(walk))
                        {
                            var ids=sample.Grid.Quads[quad];int q=System.Array.IndexOf(ids,walk);Vector2 p=sample.Grid.Vertices[walk],centre=Vector2.zero;
                            foreach(int id in ids)centre+=sample.Grid.Vertices[id]*0.25f;
                            if(Inside(probe,new[]{p,(p+sample.Grid.Vertices[ids[(q+1)%4]])*0.5f,centre,(p+sample.Grid.Vertices[ids[(q+3)%4]])*0.5f}))supported=true;
                        }
                    }
                if(!supported)return false;
            }
            return true;
        }
        private static string FacadeSignature(System.Collections.Generic.IReadOnlyList<HouseFacade> faces)=>string.Join(";",faces.Select(f=>$"{f.Group}/{f.Point}/{f.Level}/{f.Floor:R}/{f.A}/{f.B}/{f.Kind}/{f.Reason}/{f.Walkway}/{f.DoorCentre}"));
        /// <summary>Validate slice-two geometry, deterministic planning, supported doors, phase and real incremental rebuilding.</summary>
        public static void ValidateHouseOpenings()
        {
            Log.Clear();_failures=0;
            var set=AssetDatabase.LoadAssetAtPath<DualWallModuleSet>(SetPath);var kit=set.Houses;
            var glow=AssetDatabase.LoadAssetAtPath<Material>("Assets/Scripts/Siege/DecorGlow.mat");
            int window=Enumerable.Range(0,3).Sum(part=>kit.WindowPart(part).Triangles.Length/3);
            int door=kit.Timber.Triangles.Length/3*3+kit.DoorPlank.Triangles.Length/3*2;
            Check("window all canonical subsets <=150 triangles",true,window<=150);Check("door fitted frame and two planks <=200 triangles",true,door<=200);
            Log.AppendLine($"INFO opening triangles window={window} door={door}");
            for(int part=0;part<3;part++)
            {
                var piece=kit.WindowPart(part);var used=piece.Triangles.Distinct().Select(i=>piece.Vertices[i]).ToArray();
                Log.AppendLine($"INFO window part={part} triangles={piece.Triangles.Length/3} x={used.Min(v=>v.x):F4}..{used.Max(v=>v.x):F4} y={used.Min(v=>v.y):F4}..{used.Max(v=>v.y):F4} z={used.Min(v=>v.z):F4}..{used.Max(v=>v.z):F4}");
            }
            foreach(int levels in new[]{2,3,5})foreach(bool warped in new[]{false,true})
            {
                var sample=OpeningSample(warped,levels);var live=BindHouseView(sample,set);
                string TorchSignature(DecorSet decor)=>string.Join(";",decor.Torches.Select(torch=>$"{torch.Vertex}/{torch.Level}/{torch.Gate}/{torch.Outward}"));
                Check(sample.Name+" torch-only query exactly equals full decor torch subset",TorchSignature(DecorRule.Compute(sample.Castle,sample.Grid,_houseDecorLook)),TorchSignature(DecorRule.ComputeTorches(sample.Castle,sample.Grid,_houseDecorLook)));
                string signature=FacadeSignature(live.HouseFacades);var fresh=BindHouseView(sample,set);
                Check(sample.Name+" deterministic face plan",signature,FacadeSignature(fresh.HouseFacades));Release(fresh);
                var visible=live.HouseFacades.Where(f=>f.Kind!="blank").ToList();
                Check(sample.Name+" visible windows exist",true,visible.Any(f=>f.Kind=="window"||f.Kind=="shuttered"));
                Check(sample.Name+" one door at most per 3D house group",true,visible.Where(f=>f.Kind=="door").GroupBy(f=>f.Group).All(g=>g.Count()==1));
                Check(sample.Name+" positive wall-walk fixture has one door",1,visible.Count(f=>f.Kind=="door"));
                foreach(var face in live.HouseFacades)
                {
                    Log.AppendLine($"FACE {sample.Name} group={face.Group} point={face.Point} level={face.Level} floor={face.Floor:F3} width={face.Width:F3} {face.Kind}: {face.Reason}");
                    if(face.Kind=="door")
                    {
                        bool support=sample.Castle.Access.TryGetRun(face.Walkway,out var run) && Mathf.Abs(sample.Castle.GroundLevel(face.Walkway)*sample.Grid.TerrainLevelHeight+(run.Level+1)*new BuildSettings().BlockHeight-face.Floor)<1e-4f;
                        Check(sample.Name+" door foot on real wall top",true,support);
                        Check(sample.Name+" whole door width supported by real wall-top polygons",true,DoorFootSupported(sample,face,kit.Openings.DoorSize.x*0.5f+kit.Openings.Frame));
                        sample.Castle.ApplyEdits(new[]{VertexEdit.Remove(new VertexAddress(face.Walkway,run.Level))});
                        Check(sample.Name+" planted unsupported wall-top gap rejected",false,DoorFootSupported(sample,face,kit.Openings.DoorSize.x*0.5f+kit.Openings.Frame));
                        sample.Castle.Undo();
                        float savedFloor=face.Floor;face.Floor+=0.1f;
                        Check(sample.Name+" planted raised door foot rejected",false,DoorFootSupported(sample,face,kit.Openings.DoorSize.x*0.5f+kit.Openings.Frame));
                        face.Floor=savedFloor;
                    }
                    else if(face.Kind!="blank")
                    {
                        bool Fits(float width)=>width>=face.OpeningHalf*2f+kit.Openings.EndClearance*2f-1e-5f;
                        Check(sample.Name+" opening stays inside one flat stretch",true,Fits(face.Width));
                        Check(sample.Name+" planted too-short face rejected",false,Fits(face.OpeningHalf));
                    }
                }
                Color torchBefore=glow.GetColor("_EmissionColor");
                live.SetHouseLook(glow,_houseDecorLook,null,true);Check(sample.Name+" Test windows lit",true,live.HouseWindowsLit);
                var glassRenderer=live.GetComponentsInChildren<MeshFilter>(true).First(f=>f.sharedMesh==live.HouseWindowMesh).GetComponent<Renderer>();
                var properties=new MaterialPropertyBlock();glassRenderer.GetPropertyBlock(properties);
                Vector4 expected=(Vector4)(torchBefore*kit.Openings.Glow);
                bool EffectiveEmission()=>glassRenderer.sharedMaterial==glow && (properties.GetVector("_EmissionColor")-expected).sqrMagnitude<1e-10f;
                Check(sample.Name+" effective Test emission keeps torch linear HDR vector",true,EffectiveEmission());
                properties.SetColor("_EmissionColor",(Color)expected);glassRenderer.SetPropertyBlock(properties);glassRenderer.GetPropertyBlock(properties);
                Check(sample.Name+" planted double-gamma SetColor detected",false,EffectiveEmission());
                var restoredProperties=new MaterialPropertyBlock();restoredProperties.SetVector("_EmissionColor",expected);
                glassRenderer.SetPropertyBlock(restoredProperties);properties.Clear();glassRenderer.GetPropertyBlock(properties);
                Check(sample.Name+" restored HDR emission oracle",true,EffectiveEmission());
                Check(sample.Name+" shared torch material unchanged",torchBefore,glow.GetColor("_EmissionColor"));
                live.SetHouseLook(glow,_houseDecorLook,null,false);Check(sample.Name+" Build/Review windows dark",false,live.HouseWindowsLit);
                glassRenderer.GetPropertyBlock(properties);
                Check(sample.Name+" dark glass has no Test emission override",Vector4.zero,properties.GetVector("_EmissionColor"));
                var edit=new VertexAddress(V(4,4),levels);
                sample.Castle.ApplyEdits(new[]{VertexEdit.Place(edit,BlockId,2)});
                void Parity(string action)
                {
                    var rebuilt=BindHouseView(sample,set);rebuilt.Cutaway.Set(live.Cutaway.HiddenAbove);
                    Check(sample.Name+" "+action+" openings/live equal rebuild",true,SameGateDrawn(HouseDrawn(rebuilt),HouseDrawn(live)));
                    var roofs=(DualHouseRoofView)typeof(DualCastleView).GetField("_houseRoofs",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).GetValue(live);
                    var pure=DualHouseOpeningRule.Compute(sample.Grid,sample.Castle,new BuildSettings().BlockHeight,kit.Openings,
                        DecorRule.ComputeTorches(sample.Castle,sample.Grid,_houseDecorLook),(face,lo,hi)=>roofs.CoversOpening(face,lo,hi,face.OpeningHalf));
                    Check(sample.Name+" "+action+" incremental candidates equal independent pure plan",FacadeSignature(pure),FacadeSignature(live.HouseFacades));
                    if(pure.Count>0)
                    {
                        string wanted=FacadeSignature(pure);pure.RemoveAt(0);
                        Check(sample.Name+" "+action+" planted stale missing facade rejected",false,wanted==FacadeSignature(pure));
                    }
                    Release(rebuilt);
                }
                Parity("place");sample.Castle.Undo();Parity("undo");sample.Castle.Redo();Parity("redo");
                live.Cutaway.Set(1);Parity("cut");live.Cutaway.Set(int.MaxValue);Parity("uncut");
                Release(live);
            }
            string output=Argument("-validationPath");Log.AppendLine(_failures==0?"RESULT PASS":"RESULT FAIL "+_failures);File.WriteAllText(output,Log.ToString());
            if(_failures>0)throw new InvalidOperationException("House opening validation failed, see "+output);
        }

        /// <summary>Compare authored roof decoration with the independent legacy roof path.</summary>
        public static void ValidateHouseRoofBevels()
        {
            Log.Clear();_failures=0;
            var kit=AssetDatabase.LoadAssetAtPath<DualWallModuleSet>(SetPath).Houses;
            var template=new Material(Shader.Find("Universal Render Pipeline/Lit"));
            foreach(bool warped in new[]{false,true})foreach(string shape in new[]{"compact","L","T","narrow"})
            {
                var grid=SquareGrid(warped,null);var castle=new VertexCastleState(grid,new QuadTopology(grid),new BuildSettings(),KeepId,V(0,10));
                var houses=new System.Collections.Generic.HashSet<int>();
                for(int y=3;y<=6;y++)for(int x=3;x<=6;x++)
                    if(shape=="compact" || shape=="L" && (x==3||y==3) || shape=="T" && (x==4||y==3) || shape=="narrow" && y==3)houses.Add(V(x,y));
                var ground=new System.Collections.Generic.HashSet<int>(houses);
                foreach(int point in houses)ground.UnionWith(castle.Topology.GetVertexNeighbors(point));
                castle.ApplyEdits(ground.Select(point=>VertexEdit.Place(new VertexAddress(point,0),BlockId,0)).Concat(houses.Select(point=>VertexEdit.Place(new VertexAddress(point,1),BlockId,0))));
                var oldRoot=new GameObject("Legacy roof oracle");var newRoot=new GameObject("Authored roof oracle");
                var legacy=new DualHouseRoofView(grid,castle,oldRoot.transform,template,new DualHouseRoofTuning(),0.36f);
                var authored=new DualHouseRoofView(grid,castle,newRoot.transform,template,new DualHouseRoofTuning(),0.36f,null,()=>kit);
                legacy.Rebuild(int.MaxValue,new System.Collections.Generic.HashSet<int>());
                var audit=new DualCellMeshBuilder.HouseFaceAudit();var previousAudit=DualCellMeshBuilder.ActiveHouseAudit;
                try{DualCellMeshBuilder.ActiveHouseAudit=audit;authored.Rebuild(int.MaxValue,new System.Collections.Generic.HashSet<int>());}
                finally{DualCellMeshBuilder.ActiveHouseAudit=previousAudit;}
                var oldSurfaces=RoofKeyTriangles(oldRoot,0,3);oldSurfaces.AddRange(RoofKeyTriangles(oldRoot,8,11));
                var newSurfaces=RoofKeyTriangles(newRoot,0,3);newSurfaces.AddRange(RoofKeyTriangles(newRoot,8,11));
                string label="roof bevel "+shape+(warped?" warped":" regular");
                Check(label+" roof surfaces and valleys exact legacy",true,oldSurfaces.SequenceEqual(newSurfaces));
                var oldGables=RoofKeyTriangles(oldRoot,4,7);var newGables=RoofKeyTriangles(newRoot,4,7);
                Check(label+" authored gable area coverage normals and winding equal legacy",true,SameGableSurface(oldGables,newGables));
                bool Provenance()=>audit.Emissions.Where(e=>e.Kind=="gable").Sum(e=>e.Count)==newGables.Count && audit.Emissions.Where(e=>e.Kind=="gable").All(e=>e.Authored);
                Check(label+" actual gable emissions all authored with complete index coverage",true,Provenance());
                if(newGables.Count>0)
                {
                    var first=audit.Emissions.First(e=>e.Kind=="gable");first.Authored=false;
                    Check(label+" planted procedural gable dispatch detected",false,Provenance());first.Authored=true;
                    var missing=new System.Collections.Generic.List<Vector3>(newGables);missing.RemoveRange(0,3);
                    Check(label+" planted missing gable triangle detected",false,SameGableSurface(oldGables,missing));
                }
                var oldChimneys=RoofKeyTriangles(oldRoot,12,12);var newChimneys=RoofKeyTriangles(newRoot,12,12);
                Check(label+" chimney count centres burial and original tops preserved",true,ChimneysMatchLegacy(oldChimneys,newChimneys,kit.Timber.Triangles.Length*2));
                var shifted=new System.Collections.Generic.List<Vector3>(newChimneys);shifted[0]+=Vector3.right;
                Check(label+" planted shifted chimney rejected",false,ChimneysMatchLegacy(oldChimneys,shifted,kit.Timber.Triangles.Length*2));
                Check(label+" planted missing chimney rejected",false,ChimneysMatchLegacy(oldChimneys,new System.Collections.Generic.List<Vector3>(),kit.Timber.Triangles.Length*2));
                Check(label+" nondegenerate outward authored decoration",true,RoofDecorationSound(newRoot));
                bool planted=false;
                foreach(var filter in newRoot.GetComponentsInChildren<MeshFilter>())
                {
                    var mesh=filter.sharedMesh;var materials=filter.GetComponent<MeshRenderer>().sharedMaterials;
                    for(int sub=0;sub<mesh.subMeshCount && !planted;sub++)if(materials[sub].name=="Dual house roof 13")
                    {
                        var indices=mesh.GetTriangles(sub);if(indices.Length==0)continue;
                        (indices[0],indices[1])=(indices[1],indices[0]);mesh.SetTriangles(indices,sub,false);
                        Check(label+" planted flipped rim detected",false,RoofDecorationSound(newRoot));
                        (indices[0],indices[1])=(indices[1],indices[0]);mesh.SetTriangles(indices,sub,false);planted=true;
                    }
                }
                Check(label+" planted rim test exercised",true,planted);
                if(oldSurfaces.Count>0){newSurfaces[0]+=Vector3.up*0.01f;Check(label+" planted roof shape change rejected",false,oldSurfaces.SequenceEqual(newSurfaces));}
                legacy.Dispose();authored.Dispose();UnityEngine.Object.DestroyImmediate(oldRoot);UnityEngine.Object.DestroyImmediate(newRoot);
            }
            UnityEngine.Object.DestroyImmediate(template);
            string output=Argument("-validationPath");Log.AppendLine(_failures==0?"RESULT PASS":"RESULT FAIL "+_failures);File.WriteAllText(output,Log.ToString());
            if(_failures>0)throw new InvalidOperationException("House roof bevel validation failed, see "+output);
        }
        // Independent physical surface oracle: both directions must cover every triangle corner/centroid,
        // with equal total area and outward winding. Unlike a raw index hash this permits authored tessellation.
        private static bool SameGableSurface(System.Collections.Generic.List<Vector3> expected,System.Collections.Generic.List<Vector3> actual)
        {
            float Area(System.Collections.Generic.List<Vector3> stream)
            {float area=0f;for(int t=0;t<stream.Count;t+=3)area+=Vector3.Cross(stream[t+1]-stream[t],stream[t+2]-stream[t]).magnitude*0.5f;return area;}
            bool On(Vector3 p,System.Collections.Generic.List<Vector3> surface,Vector3 facing)
            {
                for(int t=0;t<surface.Count;t+=3)
                {
                    Vector3 a=surface[t],ab=surface[t+1]-a,ac=surface[t+2]-a,n=Vector3.Cross(ab,ac);float length=n.magnitude;
                    if(length<1e-9f || Mathf.Abs(Vector3.Dot(p-a,n))/length>1e-5f || Vector3.Dot(n,facing)<=0f)continue;
                    float aa=Vector3.Dot(ab,ab),bb=Vector3.Dot(ac,ac),cross=Vector3.Dot(ab,ac),den=aa*bb-cross*cross;
                    if(den<=1e-16f)continue;float pa=Vector3.Dot(p-a,ab),pb=Vector3.Dot(p-a,ac);
                    float u=(pa*bb-pb*cross)/den,v=(pb*aa-pa*cross)/den;
                    if(u>=-1e-4f && v>=-1e-4f && u+v<=1.0001f)return true;
                }
                return false;
            }
            bool Covered(System.Collections.Generic.List<Vector3> source,System.Collections.Generic.List<Vector3> target)
            {
                for(int t=0;t<source.Count;t+=3)
                {
                    var a=source[t];var b=source[t+1];var c=source[t+2];var n=Vector3.Cross(b-a,c-a);
                    if(n.sqrMagnitude<1e-16f || !On(a,target,n) || !On(b,target,n) || !On(c,target,n) || !On((a+b+c)/3f,target,n))return false;
                }
                return true;
            }
            return Mathf.Abs(Area(expected)-Area(actual))<1e-4f && Covered(expected,actual) && Covered(actual,expected);
        }

        private static bool ChimneysMatchLegacy(System.Collections.Generic.List<Vector3> oldChimneys,System.Collections.Generic.List<Vector3> newChimneys,int perChimney)
        {
            bool chimneyMatch=oldChimneys.Count%30==0;var matched=new System.Collections.Generic.HashSet<int>();
            for(int first=0;first<oldChimneys.Count;first+=30)
            {
                var points=oldChimneys.Skip(first).Take(30).ToArray();
                var bounds=new Bounds(points[0],Vector3.zero);foreach(var point in points)bounds.Encapsulate(point);
                float half=bounds.size.x*0.5f;
                var near=newChimneys.Select((point,index)=>(point,index)).Where(item=>Mathf.Abs(item.point.x-bounds.center.x)<=half*1.251f && Mathf.Abs(item.point.z-bounds.center.z)<=half*1.251f && item.point.y>=bounds.min.y-1e-5f && item.point.y<=bounds.max.y+1e-5f).ToArray();
                chimneyMatch &= near.Length==perChimney && Mathf.Abs(near.Min(item=>item.point.y)-bounds.min.y)<1e-5f && Mathf.Abs(near.Max(item=>item.point.y)-bounds.max.y)<1e-5f;
                foreach(var item in near)matched.Add(item.index);
            }
            return oldChimneys.Count>0 && chimneyMatch && matched.Count==newChimneys.Count;
        }
        private static bool RoofDecorationSound(GameObject root)
        {
            int kinds=0;
            foreach(var filter in root.GetComponentsInChildren<MeshFilter>())
            {
                var mesh=filter.sharedMesh;var vertices=mesh.vertices;var normals=mesh.normals;var materials=filter.GetComponent<MeshRenderer>().sharedMaterials;
                for(int sub=0;sub<mesh.subMeshCount;sub++)if(materials[sub].name=="Dual house roof 12"||materials[sub].name=="Dual house roof 13")
                {var indices=mesh.GetTriangles(sub);if(indices.Length>0)kinds|=materials[sub].name=="Dual house roof 12"?1:2;for(int t=0;t<indices.Length;t+=3)
                {int a=indices[t],b=indices[t+1],c=indices[t+2];var cross=Vector3.Cross(vertices[b]-vertices[a],vertices[c]-vertices[a]);
                    if(cross.sqrMagnitude<1e-16f || Vector3.Dot(cross,normals[a]+normals[b]+normals[c])<=0f)return false;}}
            }
            return kinds==3;
        }
        private static System.Collections.Generic.List<Vector3> RoofKeyTriangles(GameObject root,int from,int to)
        {
            var result=new System.Collections.Generic.List<Vector3>();
            foreach(var filter in root.GetComponentsInChildren<MeshFilter>())
            {
                var mesh=filter.sharedMesh;var vertices=mesh.vertices;var materials=filter.GetComponent<MeshRenderer>().sharedMaterials;
                for(int sub=0;sub<mesh.subMeshCount;sub++)for(int key=from;key<=to;key++)if(materials[sub].name=="Dual house roof "+key)
                    foreach(int index in mesh.GetTriangles(sub))result.Add(vertices[index]);
            }
            return result;
        }

        // Independent source-fitter oracle for the compact upper-storey cache. The reference invokes the unchanged
        // private fitter directly, so a wrong cache floor, quad, quarter, module or normal cannot agree by construction.
        // Identification proof: the groove-free position of every tagged vertex of the course groove tip row (y = 0.5) (its x and z plus the tag) is where an untagged vertex of the same
        // piece stands (the groove's edge rows are not moved by it). Returns the number of tagged vertices that fail this.
        private static int UngroovedMisses(WallModule module)
        {
            int misses=0;
            for(int i=0;i<module.Vertices.Length;i++)
            {
                Vector2 tag=module.Groove[i];if(tag==Vector2.zero || Mathf.Abs(module.Vertices[i].y-0.5f)>1e-4f)continue; // the course groove tip row: the corner bevel does not vary between it and its edge rows
                Vector3 m=module.Vertices[i];bool found=false;
                for(int j=0;j<module.Vertices.Length && !found;j++)
                    if(module.Groove[j]==Vector2.zero && Mathf.Abs(module.Vertices[j].x-(m.x+tag.x))<1e-4f && Mathf.Abs(module.Vertices[j].z-(m.z+tag.y))<1e-4f)found=true;
                if(!found)misses++;
            }
            return misses;
        }

        // Story 048 rework 4h: the groove of every authored wall piece, moved to its fixed world depth, must not move any vertex at the reference
        // quarter width (the pieces' own mapping already has that depth there), and a planted wrong tag must be caught.
        private static void CheckGrooveFit(DualWallModuleSet set)
        {
            var kit=set.Houses;if(kit==null||!kit.HasStyleKit){Check("groove fit: house kit with groove wedge",true,false);return;}
            var fit=new DualCellMeshBuilder.GrooveFit(kit.GrooveDepth,kit.GrooveWidth,kit.ReferenceQuarter);
            var square=new[]{new Vector2(0f,0f),new Vector2(1f,0f),new Vector2(1f,1f),new Vector2(0f,1f)};
            int pieces=0,tagged=0;float worst=0f,worstNormal=1f;WallModule plantedSource=null;
            foreach(bool top in new[]{false,true})for(int code=0;code<DualWallModuleSet.CodeCount;code++)
            {
                var module=set.GetPiece(top,code);if(module==null)continue;pieces++;
                if(module.Groove==null)continue;tagged++;if(plantedSource==null && module.Groove.Any(tag=>tag.x>0.005f && tag.y==0f))plantedSource=module;
                for(int quarter=0;quarter<4;quarter++)
                {
                    var v0=new System.Collections.Generic.List<Vector3>();var t0=new System.Collections.Generic.List<int>();var n0=new System.Collections.Generic.List<Vector3>();
                    var v1=new System.Collections.Generic.List<Vector3>();var t1=new System.Collections.Generic.List<int>();var n1=new System.Collections.Generic.List<Vector3>();
                    DualCellMeshBuilder.AppendModule(module,square,quarter,0f,0.36f,v0,t0,n0);
                    DualCellMeshBuilder.AppendWallModule(module,square,quarter,0f,0.36f,v1,t1,n1,fit);
                    for(int i=0;i<v0.Count;i++){worst=Mathf.Max(worst,(v0[i]-v1[i]).magnitude);worstNormal=Mathf.Min(worstNormal,Vector3.Dot(n0[i],n1[i]));}
                }
            }
            Check("groove fit: wall pieces read (with a groove tag)",true,pieces>100 && tagged>100);
            Check("groove fit: no vertex moves at the reference quarter width (worst "+worst.ToString("F6")+")",true,worst<2e-4f);
            Check("groove fit: slope normals agree at the reference quarter width (worst cosine "+worstNormal.ToString("F5")+")",true,worstNormal>0.999f);
            int misses=0;foreach(bool top in new[]{false,true})for(int code=0;code<DualWallModuleSet.CodeCount;code++){var module=set.GetPiece(top,code);if(module!=null && module.Groove!=null)misses+=UngroovedMisses(module);}
            Check("groove fit: every tagged vertex's groove-free position is an untagged vertex of its piece (misses "+misses+")",0,misses);
            if(plantedSource!=null)
            {
                var wrong=new WallModule(plantedSource.Vertices,plantedSource.Normals,plantedSource.Triangles,plantedSource.Groove.Select(tag=>tag*1.5f).ToArray());
                Check("groove fit: a planted wrong tag (scaled by 1.5) is caught",true,UngroovedMisses(wrong)>0);
            }
        }

        private static void CheckHouseFitCache(DualHousePieceSet kit)
        {
            var original=typeof(DualCellMeshBuilder).GetMethod("AppendModule",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Static);
            foreach(bool warped in new[]{false,true})
            {
                var grid=SquareGrid(warped,null);var cache=new DualCellMeshBuilder.HousePieceFitCache(grid,0.36f);
                foreach(int quad in new[]{0,grid.Quads.Count/2})for(int quarter=0;quarter<4;quarter++)
                {
                    bool same=true,plantedDetected=false;
                    var corners=grid.Quads[quad].Select(point=>grid.Vertices[point]).ToArray();
                    foreach(int slot in DualHousePieceSet.RequiredSlots())foreach(float floor in new[]{0.36f,0.83f,1.8f})
                    {
                        var module=kit.GetPiece(slot>=DualWallModuleSet.TopFlag,slot & (DualWallModuleSet.CodeCount-1));
                        var expectedV=new System.Collections.Generic.List<Vector3>();var expectedN=new System.Collections.Generic.List<Vector3>();var expectedT=new System.Collections.Generic.List<int>();
                        original.Invoke(null,new object[]{module,corners,quarter,floor,0.36f,expectedV,expectedT,expectedN});
                        var actualV=new System.Collections.Generic.List<Vector3>();var actualN=new System.Collections.Generic.List<Vector3>();var actualT=new System.Collections.Generic.List<int>();
                        cache.Append(module,quad,quarter,floor,actualV,actualT,actualN);
                        bool equal=expectedV.SequenceEqual(actualV) && expectedN.SequenceEqual(actualN) && expectedT.SequenceEqual(actualT);
                        if(same && !equal)
                        {
                            int vi=Enumerable.Range(0,expectedV.Count).FirstOrDefault(index=>!expectedV[index].Equals(actualV[index]));
                            Log.AppendLine($"FIT DIAGNOSTIC warped={warped} quad={quad} quarter={quarter} slot={slot} floor={floor:R} vertsEqual={expectedV.SequenceEqual(actualV)} normalsEqual={expectedN.SequenceEqual(actualN)} trianglesEqual={expectedT.SequenceEqual(actualT)} vertex={vi} expected={expectedV[vi]:F9} actual={actualV[vi]:F9}");
                        }
                        same &= equal;
                        if(actualV.Count>0){actualV[0]+=Vector3.up*0.36f;plantedDetected |= !expectedV.SequenceEqual(actualV);}
                    }
                    string label="house fit cache "+(warped?"warped":"regular")+" quad "+quad+" quarter "+quarter;
                    Check(label+" all source codes and positive floors equal original fitter",true,same);
                    Check(label+" planted wrong floor detected",true,plantedDetected);
                }
                cache.Clear();
            }
        }

        // Story 048 rework 4e fixtures. Level 0: a 5x5 block of points (3..7) whose inner 3x3 (4..6) are houses and whose ring are walls.
        // beside: the house stands three levels high with a four-high wall column beside it, faces flush with the house's.
        // onwalls: as beside without the wall, but level 0 has a hole under the house so level 1 stands partly on wall blocks.
        // tower: the house has one point of one level only, and a tower three levels high stands beside that point.
        private static Sample StyleSample(string kind,bool warped)
        {
            var grid=SquareGrid(warped,null);var castle=new VertexCastleState(grid,new QuadTopology(grid),new BuildSettings(),KeepId,V(0,10));
            var edits=new System.Collections.Generic.List<VertexEdit>();
            for(int y=3;y<=7;y++)for(int x=3;x<=7;x++)
            {
                if(kind=="onwalls" && x==6 && y==5)continue;
                edits.AddRange(Column(x,y,0,1));
            }
            for(int y=4;y<=6;y++)for(int x=4;x<=6;x++)
            {
                if(kind=="tower" && y==6)continue;
                edits.AddRange(Column(x,y,1,3));
            }
            if(kind=="beside")for(int y=4;y<=6;y++)edits.AddRange(Column(7,y,1,4));
            if(kind=="tower")edits.AddRange(Column(5,7,1,4));
            castle.ApplyEdits(edits);
            return new Sample{Name="style-"+kind+(warped?"-warped":"-regular"),Grid=grid,Castle=castle};
        }

        // The groove rows on both sides of the junction between the house face and the wall face of the "beside" fixture (cell 6..7 x 3..4,
        // level 1): world height and depth behind the face plane of every vertex near three stations along the face.
        private static void LogJunctionGrooves(Sample sample,DualWallModuleSet set)
        {
            var view=BindHouseView(sample,set);
            var cells=CastleMeshes(view,set,out var copies);
            Vector2 a=sample.Grid.Vertices[V(6,3)],b=sample.Grid.Vertices[V(7,3)],c=sample.Grid.Vertices[V(7,4)],d=sample.Grid.Vertices[V(6,4)];
            Vector2 m1=(a+d)*0.5f,m2=(b+c)*0.5f,centre=(a+b+c+d)*0.25f;
            Vector2 along=(m2-m1).normalized,outward=new Vector2(along.y,-along.x);
            if(Vector2.Dot(outward,(a+b)*0.5f-centre)<0f)outward=-outward;
            float level1=new BuildSettings().BlockHeight;
            foreach((string name,Vector2 station) in new[]{("house side",Vector2.Lerp(m1,centre,0.5f)),("junction",centre),("wall side",Vector2.Lerp(centre,m2,0.5f))})
            {
                var rows=new System.Collections.Generic.SortedDictionary<int,float>();
                foreach(var cell in cells)foreach(Vector3 p in cell.Value.vertices)
                {
                    Vector2 at=new Vector2(p.x,p.z);
                    if(Mathf.Abs(Vector2.Dot(at-station,along))>0.006f || Mathf.Abs(Vector2.Dot(at-station,outward))>0.05f || p.y<level1 || p.y>level1*2f)continue;
                    float depth=-Vector2.Dot(at-station,outward);
                    int key=Mathf.RoundToInt(p.y*10000f);
                    if(!rows.TryGetValue(key,out float old) || depth>old)rows[key]=depth;
                }
                Log.AppendLine("GROOVE "+sample.Name+" "+name+": "+string.Join(" ",rows.Select(row=>"y="+(row.Key/10000f).ToString("F4")+" depth="+row.Value.ToString("F4"))));
            }
            foreach(var copy in copies)UnityEngine.Object.DestroyImmediate(copy);
            Release(view);
        }

        /// <summary>Slice-one checks only: plaster topology, planted holes, seams and real incremental rebuilding.</summary>
        public static void RunHousesOnly()
        {
            Log.Clear();_failures=0;
            string output=OptionalArgument("-validationPath") ?? "production/qa/evidence/story-047-bevelled-houses/validation.log";
            var set=AssetDatabase.LoadAssetAtPath<DualWallModuleSet>(SetPath);
            Check("house kit usable",true,set.Houses!=null);
            CheckHouseFitCache(set.Houses);
            CheckGrooveFit(set);
            ValidateHouseStyles(set);
            CheckHouseFraming(set);
            CheckHouseDamage(set);
            Check("mixed stone/plaster straight interface is flat and sealed",true,MixedPlasterJoin(set,false));
            Check("planted stone groove continuation into plaster detected",false,MixedPlasterJoin(set,true));
            var timber=set.Houses.Timber;
            var translated=timber.Vertices.Select(v=>v+Vector3.one*0.5f).ToArray();
            // Full closed unit box fits the wall closure contract for an uncovered top/bottom only after y remap.
            var half=translated.Select(v=>new Vector3(v.x,v.y*0.5f,v.z)).ToArray();
            Check("isolated timber closed topology and winding",true,DualWallModuleSet.CheckClosure(half,timber.Triangles,3|80,false,200,out _));
            var flipped=(int[])timber.Triangles.Clone();(flipped[0],flipped[1])=(flipped[1],flipped[0]);
            Check("planted timber flipped face detected",false,DualWallModuleSet.CheckClosure(half,flipped,3|80,false,200,out _));
            foreach(int slot in DualHousePieceSet.RequiredSlots())
            {
                bool top=slot>=DualWallModuleSet.TopFlag;int code=slot & (DualWallModuleSet.CodeCount-1);
                var piece=set.Houses.GetPiece(top,code);
                var entries=new SerializedObject(set.Houses).FindProperty("_entries");
                for(int entry=0;entry<entries.arraySize;entry++)
                {
                    var data=entries.GetArrayElementAtIndex(entry);if(data.FindPropertyRelative("Slot").intValue!=slot)continue;
                    var raw=(Mesh)data.FindPropertyRelative("Mesh").objectReferenceValue;var rawVertices=raw.vertices;var rawNormals=raw.normals;var rawTriangles=raw.triangles;
                    var source=set.Houses.GetSourcePiece(top,code);
                    bool preserved=rawTriangles.Length==source.Triangles.Length;
                    for(int t=0;t<rawTriangles.Length && preserved;t++)preserved &= rawVertices[rawTriangles[t]].Equals(source.Vertices[source.Triangles[t]]) && rawNormals[rawTriangles[t]].Equals(source.Normals[source.Triangles[t]]);
                    Check("house piece "+slot+" indexed source expanded triangles/normals exact FBX",true,preserved);
                    Log.AppendLine("HOUSE-INDEX slot="+slot+" raw="+rawVertices.Length+" indexed="+source.Vertices.Length);break;
                }
                Check("house piece "+slot+" topology",true,DualWallModuleSet.CheckClosure(piece.Vertices,piece.Triangles,code,top,200,out _));
                // A missing face must open a boundary away from the legal joining planes.
                bool faultDetected=false;
                for(int face=0;face<piece.Triangles.Length;face+=3)
                {
                    var broken=piece.Triangles.Take(face).Concat(piece.Triangles.Skip(face+3)).ToArray();
                    if(!DualWallModuleSet.CheckClosure(piece.Vertices,broken,code,top,200,out _)) {faultDetected=true;break;}
                }
                // Cap-only pieces lie wholly on a legal plane; removing their cap is covered by the full-castle seam oracle instead.
                if(piece.Triangles.Length>6) Check("house piece "+slot+" planted hole detected",true,faultDetected);
            }
            foreach(int levels in new[]{2,3,5}) foreach(bool warped in new[]{false,true})
            {
                var sample=HousePerformanceRing(levels,warped);sample.Name="house-"+levels+(warped?"-warped":"-regular");
                CheckSampleSeams(sample,set);
                var live=BindHouseView(sample,set);
                var target=new VertexAddress(V(3,3),levels);
                sample.Castle.ApplyEdits(new[]{VertexEdit.Place(target,BlockId,2)});
                var fresh=BindHouseView(sample,set);
                var wanted=HouseDrawn(fresh);var actual=HouseDrawn(live);
                Check(sample.Name+" live placement equals rebuild",true,SameGateDrawn(wanted,actual));
                if(actual.Count>0) { actual.Remove(actual.Keys.First()); Check(sample.Name+" planted missing cell detected",false,SameGateDrawn(wanted,actual)); }
                Release(fresh);Release(live);
            }
            // Story 048 rework 4e: stone houses beside and on wall blocks, beside a tower; open edges against the procedural baseline.
            foreach(bool warped in new[]{false,true}) foreach(string kind in new[]{"beside","onwalls","tower"})
            {
                var styled=StyleSample(kind,warped);
                CheckSampleSeams(styled,set);
                var styles=HouseStyleRule.Compute(styled.Castle);
                Check(styled.Name+" has stone house blocks",true,styles.Values.Any(style=>style==HouseStyle.Stone));
                if(kind=="beside") LogJunctionGrooves(styled,set);
            }
            Log.AppendLine("SCOPE slice1 only: openings, glow, roof bevels, full fit and evidence await owner wall look gate. Border and terrain-step side faces retain procedural wall-builder closure pending full coverage slice.");
            Log.AppendLine(_failures==0?"RESULT PASS":"RESULT FAIL "+_failures);
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output)));File.WriteAllText(output,Log.ToString());
            if(_failures>0) throw new InvalidOperationException("House wall validation failed, see "+output);
        }
    }
}
