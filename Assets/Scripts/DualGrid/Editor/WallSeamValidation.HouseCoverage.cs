using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using CastleArchitect.Building;
using CastleArchitect.Grid;
using UnityEditor;
using UnityEngine;

namespace CastleArchitect.DualGrid.Editor
{
    public static partial class WallSeamValidation
    {
        private static bool CoverageDispatchesValid(DualCellMeshBuilder.HouseFaceAudit audit,bool cut)
        {
            return audit.Emissions.Count>0 && audit.Emissions.All(e=>
                (e.Authored || cut && e.Kind=="cut cap") && e.Count>0 && e.Count%3==0 && e.Start==0 &&
                e.Count==e.Indices.Count && e.Indices.All(index=>index>=0) &&
                Enumerable.Range(0,e.Count/3).All(t=>e.Indices[t*3]!=e.Indices[t*3+1] && e.Indices[t*3]!=e.Indices[t*3+2] && e.Indices[t*3+1]!=e.Indices[t*3+2]));
        }
        private static DualCellMeshBuilder.HouseFaceAudit CaptureCoverage(Action action)
        {
            var previous=DualCellMeshBuilder.ActiveHouseAudit;var audit=new DualCellMeshBuilder.HouseFaceAudit();
            try{DualCellMeshBuilder.ActiveHouseAudit=audit;action();}
            finally{DualCellMeshBuilder.ActiveHouseAudit=previous;}
            return audit;
        }
        private static Sample CoverageSample(string shape,bool warped,int levels,int terrainSign=0,float terrainHeight=0.18f)
        {
            bool border=shape=="border";
            var original=SquareGrid(warped,x=>terrainSign!=0 && x>=5?terrainSign:0);
            var ctor=typeof(GridData).GetConstructor(BindingFlags.Instance|BindingFlags.NonPublic,null,
                new[]{typeof(Vector2[]),typeof(int[][]),typeof(int[]),typeof(bool[]),typeof(float)},null);
            var heights=Enumerable.Range(0,original.Quads.Count).Select(q=>terrainSign!=0 && q%(Side-1)>=5?terrainSign:0).ToArray();
            var grid=(GridData)ctor.Invoke(new object[]{original.Vertices.ToArray(),original.Quads.ToArray(),heights,null,terrainHeight});
            var castle=new VertexCastleState(grid,new QuadTopology(grid),new BuildSettings(),KeepId,V(0,10));
            var houses=new HashSet<int>();
            for(int y=3;y<=6;y++)for(int x=border?0:3;x<=(border?2:6);x++)
                if(shape!="narrow" || y==4)
                    if(shape!="L" || x==3 || y==3)
                        if(shape!="T" || x==4 || y==3)
                            if(shape!="courtyard" || x==3 || x==6 || y==3 || y==6)houses.Add(V(x,y));
            var ground=new HashSet<int>(houses);
            foreach(int point in houses)ground.UnionWith(castle.Topology.GetVertexNeighbors(point));
            var edits=ground.Select(point=>VertexEdit.Place(new VertexAddress(point,0),BlockId,0)).ToList();
            foreach(int point in houses)
            {
                int height=shape=="mixed-height" && point%Side>=5?Math.Max(2,levels-1):levels;
                for(int level=1;level<height;level++)edits.Add(VertexEdit.Place(new VertexAddress(point,level),BlockId,point%4));
            }
            // One isolated tall wall-ring column becomes an octagon tower; two adjacent tall columns remain wall.
            if(shape=="tower" || shape=="wall")
            {
                for(int level=1;level<=levels;level++)edits.Add(VertexEdit.Place(new VertexAddress(V(2,4),level),BlockId,0));
                if(shape=="wall")for(int level=1;level<=levels;level++)edits.Add(VertexEdit.Place(new VertexAddress(V(2,5),level),BlockId,0));
            }
            castle.ApplyEdits(edits);
            if(shape=="overhang")castle.TryRemove(new VertexAddress(V(3,3),1));
            return new Sample{Name=$"coverage-{shape}-{(warped?"warped":"regular")}-{levels}-terrain{terrainSign}x{terrainHeight:R}",Grid=grid,Castle=castle};
        }
        private static void CheckViewCoverage(Sample sample,DualCellMeshBuilder.HouseFaceAudit audit,string phase,bool cut=false)
        {
            int houses=sample.Castle.Blocks.Count(pair=>sample.Castle.Classify(pair.Key)==CellShape.House);
            Check(sample.Name+" "+phase+" nonempty actual House fixture",true,houses>0);
            Check(sample.Name+" "+phase+" actual emitted authored ranges valid",true,CoverageDispatchesValid(audit,cut));
            Check(sample.Name+" "+phase+" actual procedural house leftovers except cut cap",0,audit.Emissions.Count(e=>!e.Authored && !(cut && e.Kind=="cut cap")));
            Log.AppendLine($"HOUSE-COVERAGE {sample.Name} {phase} houses={houses} dispatches={audit.Emissions.Count} authored={audit.Emissions.Count(e=>e.Authored)} procedural={audit.Emissions.Count(e=>!e.Authored)} triangles={audit.Emissions.Sum(e=>e.Count/3)} families={string.Join(",",audit.Emissions.GroupBy(e=>e.Kind).Select(g=>g.Key+":"+g.Count()))}");
        }
        /// <summary>Audit actual complete-view house dispatches, including roofs, and live terrain edits against new bound views.</summary>
        public static void ValidateHouseCoverage()
        {
            Log.Clear();_failures=0;var set=AssetDatabase.LoadAssetAtPath<DualWallModuleSet>(SetPath);
            var samples=new List<Sample>();
            foreach(bool warped in new[]{false,true})
            {
                foreach(int levels in new[]{2,3,5})foreach(string shape in new[]{"narrow","compact","L","T"})samples.Add(CoverageSample(shape,warped,levels));
                foreach(string shape in new[]{"border","courtyard","mixed-height","overhang","wall","tower"})samples.Add(CoverageSample(shape,warped,3));
                foreach(int sign in new[]{-1,1})foreach(float height in new[]{0.18f,0.5f})samples.Add(CoverageSample("terrain",warped,3,sign,height));
            }
            bool faultProof=false;
            foreach(var sample in samples)
            {
                DualCastleView live=null;
                var audit=CaptureCoverage(()=>live=BindHouseView(sample,set));
                try
                {
                    CheckViewCoverage(sample,audit,"fresh");
                    if(!faultProof && audit.Emissions.Count>0)
                    {
                        var first=audit.Emissions[0];bool authored=first.Authored;first.Authored=false;
                        Check("planted actual procedural dispatch rejected",false,CoverageDispatchesValid(audit,false));first.Authored=authored;
                        int count=first.Count;first.Count-=3;Check("planted missing emitted index range rejected",false,CoverageDispatchesValid(audit,false));first.Count=count;
                        Check("planted zero-emission audit rejected",false,CoverageDispatchesValid(new DualCellMeshBuilder.HouseFaceAudit(),false));faultProof=true;
                    }
                    if(!sample.Name.Contains("-terrain-"))continue;
                    var target=new VertexAddress(V(4,4),3);
                    void Parity(string action,Action change,bool cut=false)
                    {
                        var changed=CaptureCoverage(change);CheckViewCoverage(sample,changed,action,cut);
                        DualCastleView fresh=null;var rebuilt=CaptureCoverage(()=>{fresh=BindHouseView(sample,set);fresh.Cutaway.Set(live.Cutaway.HiddenAbove);});
                        try
                        {
                            CheckViewCoverage(sample,rebuilt,action+" full",cut);
                            Check(sample.Name+" "+action+" physical live/full parity",true,SameGateDrawn(LifecycleDrawn(fresh),LifecycleDrawn(live)));
                            Check(sample.Name+" "+action+" independent facade plan parity",FacadeSignature(fresh.HouseFacades),FacadeSignature(live.HouseFacades));
                        }
                        finally{Release(fresh);}
                    }
                    Parity("place",()=>Check(sample.Name+" place accepted",true,sample.Castle.TryPlace(target,BlockId,2)));
                    Parity("remove",()=>Check(sample.Name+" removal accepted",true,sample.Castle.TryRemove(target)));
                    Parity("undo",()=>Check(sample.Name+" undo accepted",true,sample.Castle.Undo()));
                    Parity("redo",()=>Check(sample.Name+" redo accepted",true,sample.Castle.Redo()));
                    Parity("cut",()=>live.Cutaway.Set(1),true);
                    Parity("uncut",()=>live.Cutaway.Set(int.MaxValue));
                }
                finally{Release(live);}
            }
            Check("full-view fault proofs exercised",true,faultProof);
            Log.AppendLine("SCOPE actual dispatch provenance and live/full physical parity; physical seams, area and normals remain governed by the separate terrain/neck/gable/cap seam oracles. Cut-level procedural geometry is the declared story exception.");
            Log.AppendLine(_failures==0?"RESULT PASS":"RESULT FAIL "+_failures);
            string output=Argument("-validationPath");Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output)));File.WriteAllText(output,Log.ToString());
            if(_failures>0)throw new InvalidOperationException("Full view House coverage failed, see "+output);
        }
    }
}
