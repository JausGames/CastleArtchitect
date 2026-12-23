using System;
using System.Collections.Generic;
using System.Linq;
using CastleArchitect.Building;
using CastleArchitect.Grid;
using CastleArchitect.Siege;
using UnityEngine;
namespace CastleArchitect.DualGrid
{
    /// <summary>Two castle-wide opening batches. Planning is pure; phase changes only switch the glass material.</summary>
    internal sealed class DualHouseOpeningView
    {
        private readonly GridData _grid;
        private readonly VertexCastleState _castle;
        private readonly Transform _parent;
        private readonly Material _timber,_dark,_stone;
        private readonly float _height;
        private readonly float[] _ground;
        private readonly int[] _componentGroups;
        private WallModule _windowSource,_timberSource;
        private readonly DualHouseRoofView _roofs;
        private readonly Func<VertexAddress,CellShape> _classify;
        private readonly float _roofEnvelope;
        private GameObject _woodObject,_glassObject,_stoneObject;
        private Mesh _woodMesh,_glassMesh,_stoneMesh;
        private Material _glow;
        private SiegeLookSettings.DecorLook _decorLook;
        private Func<DecorSet> _frozenDecor;
        private bool _lit,_dirty=true;
        private int _cut=int.MinValue;
        private DualHousePieceSet _set;
        private sealed class FittedOpening
        {
            public string Kind;
            public Vector2 DoorCentre;
            public WallModule Wood,Glass,Stone;
        }
        private readonly Dictionary<(string Kind,Vector2 Middle,Vector2 Along,float Floor),FittedOpening> _openingGeometry=new Dictionary<(string,Vector2,Vector2,float),FittedOpening>();
        // Story 048 AC-10: the timber of a framed facade, fitted once per facade and kept like the openings (same reasons to clear it).
        private readonly Dictionary<(Vector2 A,Vector2 B,float Floor,float Half,Vector2 Centre,int Flags,float Height),WallModule> _frameGeometry=new Dictionary<(Vector2,Vector2,float,float,Vector2,int,float),WallModule>();
        private readonly List<Vector3> _frameVertices=new List<Vector3>(),_frameNormals=new List<Vector3>();private readonly List<int> _frameTriangles=new List<int>();
        private (float Lift,Vector2 Door,float Frame,Vector2 Window,float Clearance,float FlatAngle) _geometrySettings;
        private List<(string Kind,Vector2 Middle,Vector2 Along,float Floor)> _batchPoses;
        private List<(Vector2 A,Vector2 B,float Floor,float Half,Vector2 Centre,int Flags)> _batchFrames;
        /// <summary>Story 048: the style of a house block, or null when it is not a house block. Set by the castle view.</summary>
        public Func<VertexAddress,HouseStyle?> StyleOf;
        private bool _batchReused;
        private readonly HouseFacadeCache _candidates=new HouseFacadeCache();
        private HashSet<VertexAddress> _occupied=new HashSet<VertexAddress>();
        private HashSet<VertexAddress> _occupiedScratch=new HashSet<VertexAddress>();
        private Dictionary<int,Bounds> _oldRoofs=new Dictionary<int,Bounds>();
        private readonly Dictionary<VertexAddress,CellShape> _planShapes=new Dictionary<VertexAddress,CellShape>();
        private ulong _reservationHash;
        private bool _cacheReady;
        private List<HouseFacade> _faces=new List<HouseFacade>();
        private double _decorMs,_ruleMs,_roofMs,_geometryMs,_uploadMs;
        /// <summary>Measured stage costs of the last real rebuild; formatting occurs only when diagnostics read it.</summary>
        public string Timings=>$"decor={_decorMs:F4} rule={_ruleMs:F4} roof={_roofMs:F4} geometry={_geometryMs:F4} upload={_uploadMs:F4} floors-reused={_candidates.ReusedFloors} floors-rebuilt={_candidates.RebuiltFloors} batch-reused={(_batchReused?1:0)}";
        /// <summary>Current deterministic facade plan, including blank reasons.</summary>
        public IReadOnlyList<HouseFacade> Faces=>_faces;
        /// <summary>Current merged frame/door surface.</summary>
        public Mesh TimberMesh=>_woodMesh;
        /// <summary>Current merged dark or emissive glass surface.</summary>
        public Mesh GlassMesh=>_glassMesh;
        /// <summary>Current merged stone surrounds of windows and doors on stone storeys (story 048).</summary>
        public Mesh StoneMesh=>_stoneMesh;
        /// <summary>Whether glass is using its Test material.</summary>
        public bool Lit=>_lit && _glow!=null && _glassMesh!=null && _glassMesh.vertexCount>0;
        public DualHouseOpeningView(GridData grid,VertexCastleState castle,Transform parent,Material timber,Material dark,
            float height,DualHouseRoofView roofs,float roofEnvelope,Func<VertexAddress,CellShape> classify,Material stone=null)
        {
            _grid=grid;_castle=castle;_parent=parent;_timber=timber;_dark=dark;_stone=stone;_height=height;_roofs=roofs;_roofEnvelope=roofEnvelope;_classify=classify;
            _ground=new float[castle.Topology.VertexCount];
            _componentGroups=new int[_ground.Length*castle.LevelCap];
            for(int point=0;point<_ground.Length;point++)_ground[point]=castle.GroundLevel(point)*grid.TerrainLevelHeight;
        }
        /// <summary>Follow the same Test flag and flame material as torches.</summary>
        public void Configure(Material glow,SiegeLookSettings.DecorLook decorLook,Func<DecorSet> frozenDecor,bool lit)
        {
            _candidates.Clear();_cacheReady=false;_openingGeometry.Clear();_frameGeometry.Clear();_batchPoses=null;
            _decorLook=decorLook;_frozenDecor=frozenDecor;_lit=lit;_dirty=true;
            if(glow!=null)_glow=glow;
            RefreshMaterial();
        }
        private void RefreshMaterial()
        {
            if(_glassObject==null)return;
            var renderer=_glassObject.GetComponent<MeshRenderer>();renderer.sharedMaterial=_lit && _glow!=null?_glow:_dark;
            var properties=new MaterialPropertyBlock();
            if(_lit && _glow!=null && _set!=null && _glow.HasProperty("_EmissionColor"))properties.SetVector("_EmissionColor",(Vector4)(_torchEmission*_set.Openings.Glow));
            renderer.SetPropertyBlock(properties);
        }

        private Color _torchEmission=Color.white;
        /// <summary>Record the unmodified torch emission once, without changing its shared asset.</summary>
        public void SetTorchEmission(Material glow)
        {if(glow!=null && glow.HasProperty("_EmissionColor"))_torchEmission=glow.GetColor("_EmissionColor");}
        /// <summary>Replan after castle edits, restore/load/destruction, or rebuild just the visible batch after a cut.</summary>
        public void Rebuild(DualHousePieceSet set,int cut,bool changed)
        {
            WallModule windowSource=set?.WindowPart(0),timberSource=set?.Timber;
            bool sourceChanged=!ReferenceEquals(windowSource,_windowSource)||!ReferenceEquals(timberSource,_timberSource);
            (float Lift,Vector2 Door,float Frame,Vector2 Window,float Clearance,float FlatAngle) settings=set==null?default:
                (set.Openings.WindowLift,set.Openings.DoorSize,set.Openings.Frame,new Vector2(set.Openings.WindowWidth,set.Openings.WindowHeight),set.Openings.EndClearance,set.Openings.FlatAngle);
            bool dimensionsChanged=!_geometrySettings.Equals(settings);
            bool plan=changed || _dirty || _set!=set || _cut!=cut || sourceChanged || dimensionsChanged;
            if(!plan && _cut==cut){RefreshMaterial();return;}
            if(_set!=set || _cut!=cut || sourceChanged || dimensionsChanged)
            {_candidates.Clear();_cacheReady=false;_openingGeometry.Clear();_frameGeometry.Clear();_batchPoses=null;}
            _geometrySettings=settings;
            _windowSource=windowSource;_timberSource=timberSource;
            _set=set;_cut=cut;_dirty=false;
            if(set==null || set.WindowPart(0)==null)
            {_faces.Clear();_batchPoses=null;Clear(_woodObject,_woodMesh);Clear(_glassObject,_glassMesh);Clear(_stoneObject,_stoneMesh);return;}
            _decorMs=_ruleMs=_roofMs=_geometryMs=_uploadMs=0;_batchReused=false;
            var stage=System.Diagnostics.Stopwatch.StartNew();
            if(plan)
            {
                DecorSet decor=_frozenDecor!=null?_frozenDecor():null;
                if(decor==null && _decorLook!=null)decor=DecorRule.ComputeTorches(_castle,_grid,_decorLook,_classify);
                _decorMs=stage.Elapsed.TotalMilliseconds;stage.Restart();
                UpdateCandidateInvalidation(decor);
                float half=set.Openings.WindowWidth*0.5f+2f*set.Openings.Frame;
                _faces=DualHouseOpeningRule.ComputeCached(_grid,_castle,_height,set.Openings,decor,
                    (face,low,high)=>
                    {
                        long before=System.Diagnostics.Stopwatch.GetTimestamp();
                        bool covered=_roofs.CoversOpening(face,low,high,face.OpeningHalf>0?face.OpeningHalf:half);
                        _roofMs+=(System.Diagnostics.Stopwatch.GetTimestamp()-before)*1000.0/System.Diagnostics.Stopwatch.Frequency;
                        return covered;
                    },PlanShape,_candidates,_ground,_componentGroups);
                _ruleMs=stage.Elapsed.TotalMilliseconds-_roofMs;
            }
            stage.Restart();
            var poses=new List<(string Kind,Vector2 Middle,Vector2 Along,float Floor)>();
            foreach(var face in _faces)
                if(face.Kind!="blank" && face.Level<cut)
                    poses.Add((face.Kind+(OnStone(face,set)?StoneSuffix:""),face.Kind=="door"?face.DoorCentre:(face.A+face.B)*0.5f,(face.A-face.B).normalized,face.Floor));
            // Fresh planning can retain identical batches. Null forces the initial empty clear and every
            // source, dimension, cut or Configure change; comparison preserves the complete visible order.
            // Story 048: the timber framing of framed storeys, planned on the same facades. A restyle or a changed facade changes this list.
            var frames=new List<(Vector2 A,Vector2 B,float Floor,float Half,Vector2 Centre,int Flags)>();
            if(set.HasStyleKit && StyleOf!=null)
                foreach(var face in _faces)
                {
                    if(face.Level>=cut)continue;
                    bool framed=false,above=false;
                    foreach(var owner in face.Owners)
                    {
                        if(StyleOf(owner)==HouseStyle.Framed)framed=true;
                        if(StyleOf(new VertexAddress(owner.VertexIndex,owner.Level+1))!=null)above=true;
                    }
                    if(!framed)continue;
                    bool opening=face.Kind!="blank";bool door=face.Kind=="door";
                    frames.Add((face.A,face.B,face.Floor,opening?(door?set.Openings.DoorSize.x*0.5f+set.Openings.Frame:face.OpeningHalf):0f,
                        door?face.DoorCentre:(face.A+face.B)*0.5f,(above?0:1)|(opening?2:0)));
                }
            if(_batchPoses!=null && _batchPoses.SequenceEqual(poses) && _batchFrames!=null && _batchFrames.SequenceEqual(frames))
            {
                _batchReused=true;_geometryMs=stage.Elapsed.TotalMilliseconds;
                stage.Restart();RefreshMaterial();_uploadMs=stage.Elapsed.TotalMilliseconds;return;
            }
            var vertices=new List<Vector3>();var normals=new List<Vector3>();var wood=new List<int>();
            var glassVertices=new List<Vector3>();var glassNormals=new List<Vector3>();var glass=new List<int>();
            var stoneVertices=new List<Vector3>();var stoneNormals=new List<Vector3>();var stone=new List<int>();
            void Rigid(WallModule piece,Vector3 centre,Vector2 along,Vector2 outward,List<Vector3> v,List<Vector3> n,List<int> t)
            {
                int start=v.Count;
                for(int index=0;index<piece.Vertices.Length;index++)
                {
                    Vector3 p=piece.Vertices[index],normal=piece.Normals[index];
                    v.Add(centre+new Vector3(along.x*p.x+outward.x*p.z,p.y,along.y*p.x+outward.y*p.z));
                    n.Add(new Vector3(along.x*normal.x+outward.x*normal.z,normal.y,along.y*normal.x+outward.y*normal.z));
                }
                foreach(int index in piece.Triangles)t.Add(start+index);
            }
            void Append(WallModule piece,List<Vector3> v,List<Vector3> n,List<int> t)
            {int start=v.Count;v.AddRange(piece.Vertices);n.AddRange(piece.Normals);foreach(int index in piece.Triangles)t.Add(start+index);}
            var active=new HashSet<(string Kind,Vector2 Middle,Vector2 Along,float Floor)>();
            int poseIndex=0;
            foreach(var face in _faces)
            {
                if(face.Kind=="blank" || face.Level>=cut)continue;
                var geometryKey=poses[poseIndex++];active.Add(geometryKey);
                Vector2 middle=geometryKey.Middle,along=geometryKey.Along,outward=face.Normal;
                if(!_openingGeometry.TryGetValue(geometryKey,out var fitted))
                {
                    var faceVertices=new List<Vector3>();var faceNormals=new List<Vector3>();var faceWood=new List<int>();
                    var faceGlassVertices=new List<Vector3>();var faceGlassNormals=new List<Vector3>();var faceGlass=new List<int>();
                    var faceStoneVertices=new List<Vector3>();var faceStoneNormals=new List<Vector3>();var faceStone=new List<int>();bool onStone=geometryKey.Kind.EndsWith(StoneSuffix);
                Vector3 centre=new Vector3(middle.x,face.Floor+set.Openings.WindowLift,middle.y);
                if(face.Kind=="door")
                {
                    float w=set.Openings.DoorSize.x,h=set.Openings.DoorSize.y,f=set.Openings.Frame;
                    centre.y=face.Floor;
                    // On a stone storey the surround (jambs and lintel) is stone and the planks stay timber (story 048).
                    void Box(float x,float y,float width,float height,bool plank=false)
                    {
                        Vector3 p=centre+new Vector3(along.x*x+outward.x*0.03f,y,along.y*x+outward.y*0.03f);
                        bool toStone=onStone && !plank;
                        DualCellMeshBuilder.AppendHouseBox(plank?set.DoorPlank:set.Timber,p,along,width,f,height,toStone?faceStoneVertices:faceVertices,toStone?faceStone:faceWood,toStone?faceStoneNormals:faceNormals);
                    }
                    Box(-w*0.25f,h*0.5f,w*0.5f-0.003f,h,true);Box(w*0.25f,h*0.5f,w*0.5f-0.003f,h,true);Box(-(w+f)*0.5f,(h+f)*0.5f,f,h+f);
                    Box((w+f)*0.5f,(h+f)*0.5f,f,h+f);Box(0,h+f*0.5f,w,f);
                }
                else if(onStone && set.StoneWindowPart(0)!=null)
                {
                    // A smaller, deep-set stone window at the same anchor as the plaster storey's (story 048): stone surround, dark pane.
                    Rigid(set.StoneWindowPart(0),centre,along,outward,faceStoneVertices,faceStoneNormals,faceStone);
                    Rigid(set.StoneWindowPart(1),centre,along,outward,faceGlassVertices,faceGlassNormals,faceGlass);
                }
                else
                {
                    Rigid(set.WindowPart(0),centre,along,outward,faceVertices,faceNormals,faceWood);
                    if(face.Kind=="shuttered")Rigid(set.WindowPart(1),centre,along,outward,faceVertices,faceNormals,faceWood);
                    Rigid(set.WindowPart(2),centre,along,outward,faceGlassVertices,faceGlassNormals,faceGlass);
                }

                    fitted=new FittedOpening{Kind=face.Kind,DoorCentre=face.DoorCentre,
                        Wood=new WallModule(faceVertices.ToArray(),faceNormals.ToArray(),faceWood.ToArray()),
                        Glass=new WallModule(faceGlassVertices.ToArray(),faceGlassNormals.ToArray(),faceGlass.ToArray()),
                        Stone=new WallModule(faceStoneVertices.ToArray(),faceStoneNormals.ToArray(),faceStone.ToArray())};
                    _openingGeometry[geometryKey]=fitted;
                }
                Append(fitted.Wood,vertices,normals,wood);Append(fitted.Glass,glassVertices,glassNormals,glass);Append(fitted.Stone,stoneVertices,stoneNormals,stone);
            }
            // Retain a bounded history for undo/redo and repeated physical poses. Source or dimension changes
            // clear it above; candidate ownership and group identities do not affect a rigid opening's geometry.
            if(_openingGeometry.Count>512)
                foreach(var old in _openingGeometry.Keys.ToArray())if(!active.Contains(old))_openingGeometry.Remove(old);
            if(_frameGeometry.Count>512)_frameGeometry.Clear();
            foreach(var frame in frames)
            {
                var frameKey=(frame.A,frame.B,frame.Floor,frame.Half,frame.Centre,frame.Flags,_height);
                if(!_frameGeometry.TryGetValue(frameKey,out var fittedFrame))
                {
                    _frameVertices.Clear();_frameNormals.Clear();_frameTriangles.Clear();
                    AppendFrame(set,frame,_frameVertices,_frameNormals,_frameTriangles);
                    fittedFrame=new WallModule(_frameVertices.ToArray(),_frameNormals.ToArray(),_frameTriangles.ToArray());
                    _frameGeometry[frameKey]=fittedFrame;
                }
                Append(fittedFrame,vertices,normals,wood);
            }
            _geometryMs=stage.Elapsed.TotalMilliseconds;stage.Restart();
            SetBatch(ref _woodObject,ref _woodMesh,"House opening timber",_timber,vertices,normals,wood);
            SetBatch(ref _glassObject,ref _glassMesh,"House window glass",_dark,glassVertices,glassNormals,glass);
            SetBatch(ref _stoneObject,ref _stoneMesh,"House opening stone",_stone??_timber,stoneVertices,stoneNormals,stone);
            RefreshMaterial();
            _batchPoses=poses;_batchFrames=frames;
            _uploadMs=stage.Elapsed.TotalMilliseconds;
        }
        /// <summary>Story 048 AC-4 check: the frames of the last batch with the beams fitted to each (only those the batch drew).</summary>
        internal IEnumerable<((Vector2 A,Vector2 B,float Floor,float Half,Vector2 Centre,int Flags) Frame,WallModule Geometry)> FrameSolids()
        {
            if(_batchFrames==null)yield break;
            foreach(var f in _batchFrames)
                if(_frameGeometry.TryGetValue((f.A,f.B,f.Floor,f.Half,f.Centre,f.Flags,_height),out var geometry))yield return (f,geometry);
        }
        private const string StoneSuffix="+stone";
        // Story 048: a facade on a stone storey when any of its owning blocks is stone.
        private bool OnStone(HouseFacade face,DualHousePieceSet set)
        {
            if(StyleOf==null || !set.HasStyleKit)return false;
            foreach(var owner in face.Owners)if(StyleOf(owner)==HouseStyle.Stone)return true;
            return false;
        }
        // Story 048: the timber framing of one framed facade: a post at each end, a head rail unless a storey stands above, posts
        // beside the opening, and one diagonal brace between each end post and the opening (or the middle of a blank face), only where one fits. A brace keeps
        // its thickness and changes its angle with the face. A face too narrow for a brace of two beam widths gets posts and rails only.
        // Flags: 1 head rail, 2 has a window or door at Centre with half-width Half. Nothing crosses the opening: posts stand against
        // the outermost frame or shutter, and the foot rail is the storey band of story 047.
        private void AppendFrame(DualHousePieceSet set,(Vector2 A,Vector2 B,float Floor,float Half,Vector2 Centre,int Flags) frame,
            List<Vector3> vertices,List<Vector3> normals,List<int> triangles)
        {
            WallModule beam=set.Beam;float bw=set.BeamWidth,end=set.Openings.EndClearance;
            Vector2 span=frame.B-frame.A;float width=span.magnitude;if(width<2f*end+bw)return;
            Vector2 along=span/width,outward=new Vector2(along.y,-along.x);
            float floor=frame.Floor,top=floor+_height,railTop=top-bw;
            Vector3 At(float x,float y)=>new Vector3(frame.A.x+along.x*x,y,frame.A.y+along.y*x);
            void Beam(Vector3 from,Vector3 to)=>DualCellMeshBuilder.AppendBeam(beam,set.BeamEndBevel,from,to,outward,vertices,triangles,normals);
            void Post(float x)=>Beam(At(x,floor),At(x,top));
            // Distances from one end of the face inward (d), turned into positions along it by the side.
            void Side(bool left,float openingEdge)
            {
                float X(float d)=>left?d:width-d;
                Post(X(bw*0.5f)); // the end post, flush with the end of the face
                float edge=openingEdge;
                // A post beside the opening only where it fits as well as a brace; otherwise the brace has the gap.
                if((frame.Flags&2)!=0 && edge-bw>=2f*bw){Post(X(edge-bw*0.5f));edge-=bw;}
                if(edge-bw<bw)return; // less than one beam width of gap: posts and rails only
                // A brace keeps its thickness and takes its angle from the gap: it climbs from the end post to the head rail,
                // ending far enough from the opening that its own thickness does not reach it.
                float foot=bw*0.5f,head=edge,footY=floor+set.BandHeight,rise=railTop-footY;
                for(int pass=0;pass<4;pass++)
                {
                    float slope=(head-foot)/rise;
                    head=edge-bw*0.5f*Mathf.Sqrt(1f+slope*slope);
                }
                // Only a proper diagonal: its run is at least BraceMinRun of its rise (about 60 degrees at most) and at most BraceMaxRun (45 degrees).
                if(head-foot<rise*set.BraceMinRun)return;
                head=Mathf.Min(head,foot+rise*set.BraceMaxRun);
                Beam(At(X(foot),footY),At(X(head),railTop));
            }
            if((frame.Flags&1)!=0)Beam(At(0f,top-bw*0.5f),At(width,top-bw*0.5f));
            float centre=Vector2.Dot(frame.Centre-frame.A,along);
            bool opening=(frame.Flags&2)!=0;
            Side(true,opening?centre-frame.Half:width*0.5f-bw*0.5f);
            Side(false,opening?width-(centre+frame.Half):width*0.5f-bw*0.5f);
        }

        private CellShape PlanShape(VertexAddress at)
        {
            CellShape shape=_classify(at);
            if(_planShapes.TryGetValue(at,out var previous) && previous!=shape)
            {
                float low=_ground[at.VertexIndex]+at.Level*_height;
                float openingTop=Mathf.Max(_set.Openings.WindowLift+_set.Openings.WindowHeight+_set.Openings.Frame,_set.Openings.DoorSize.y+_set.Openings.Frame);
                foreach(float floor in _candidates.Floors.Keys)if(floor+openingTop>=low-1e-6f && floor<=low+_height+1e-6f)_candidates.Invalid.Add(floor);
            }
            _planShapes[at]=shape;return shape;
        }

        private void UpdateCandidateInvalidation(DecorSet decor)
        {
            float openingTop=Mathf.Max(_set.Openings.WindowLift+_set.Openings.WindowHeight+_set.Openings.Frame,
                _set.Openings.DoorSize.y+_set.Openings.Frame);
            void Invalidate(float low,float high)
            {foreach(float floor in _candidates.Floors.Keys)if(floor+openingTop>=low-1e-6f && floor<=high+1e-6f)_candidates.Invalid.Add(floor);}
            var occupied=_occupiedScratch;occupied.Clear();
            foreach(var block in _castle.Blocks)occupied.Add(block.Key);occupied.UnionWith(_castle.Columns);
            foreach(var at in occupied)if(!_occupied.Contains(at)){float low=_ground[at.VertexIndex]+at.Level*_height;Invalidate(low,low+_height);}
            foreach(var at in _occupied)if(!occupied.Contains(at)){float low=_ground[at.VertexIndex]+at.Level*_height;Invalidate(low,low+_height);}
            _occupiedScratch=_occupied;_occupied=occupied;
            var roofs=_roofs.OpeningRoofBounds();
            foreach(var old in _oldRoofs)if(!roofs.ContainsKey(old.Key))Invalidate(old.Value.min.y,old.Value.max.y);
            foreach(var current in roofs)if(!_oldRoofs.ContainsKey(current.Key))Invalidate(current.Value.min.y,current.Value.max.y);
            _oldRoofs=roofs;
            ulong Mix(ulong value,int part)=>unchecked((value^(uint)part)*1099511628211UL);
            ulong reservations=14695981039346656037UL;
            foreach(var run in _castle.Access.Runs)
            {
                reservations=Mix(Mix(reservations,run.Level),run.Reachable?1:0);foreach(int point in run.Walkways)reservations=Mix(reservations,point);
                foreach(var door in run.Doors)reservations=Mix(Mix(reservations,door.Tower),door.Walkway);
            }
            foreach(var stair in _castle.Stairs)reservations=Mix(Mix(Mix(reservations,stair.Point),stair.Wall),stair.Rise);
            if(decor!=null)foreach(var torch in decor.Torches)
            {reservations=Mix(Mix(Mix(reservations,torch.Vertex),torch.Level),torch.Gate);reservations=Mix(Mix(reservations,torch.Outward.GetHashCode()),_castle.Contains(new VertexAddress(torch.Vertex,torch.Level))?1:0);}
            if(!_cacheReady || reservations!=_reservationHash)_candidates.Clear();
            _reservationHash=reservations;_cacheReady=true;
        }

        private void SetBatch(ref GameObject obj,ref Mesh mesh,string name,Material material,List<Vector3> vertices,List<Vector3> normals,List<int> triangles)
        {
            if(triangles.Count==0){Clear(obj,mesh);return;}
            if(obj==null)
            {obj=new GameObject(name);obj.transform.SetParent(_parent,false);mesh=new Mesh{name=name,indexFormat=UnityEngine.Rendering.IndexFormat.UInt32};obj.AddComponent<MeshFilter>().sharedMesh=mesh;obj.AddComponent<MeshRenderer>().sharedMaterial=material;}
            obj.SetActive(true);mesh.Clear();mesh.SetVertices(vertices);mesh.SetNormals(normals);mesh.SetTriangles(triangles,0,false);mesh.RecalculateBounds();
        }
        private static void Clear(GameObject obj,Mesh mesh){if(obj!=null)obj.SetActive(false);if(mesh!=null)mesh.Clear();}
        /// <summary>Release the two batches and the private glow material.</summary>
        public void Dispose()
        {
            void Release(UnityEngine.Object obj){if(obj==null)return;if(Application.isPlaying)UnityEngine.Object.Destroy(obj);else UnityEngine.Object.DestroyImmediate(obj);}
            Release(_woodMesh);Release(_glassMesh);Release(_stoneMesh);Release(_woodObject);Release(_glassObject);Release(_stoneObject);
        }
    }
}
