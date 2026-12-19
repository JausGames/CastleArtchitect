using System;
using System.Collections.Generic;
using UnityEngine;
namespace CastleArchitect.DualGrid
{
    /// <summary>Story 047 plaster half-pieces, without wall courses. Uses the wall selector and fitter unchanged.</summary>
    [CreateAssetMenu(fileName="HousePieces", menuName="Castle Architect/Dual House Piece Set")]
    public sealed class DualHousePieceSet : ScriptableObject
    {
        [Serializable] private struct Entry { public int Slot; public Mesh Mesh; }
        [SerializeField] private List<Entry> _entries = new List<Entry>();
        [SerializeField] private Mesh _timber;
        [SerializeField] private Mesh _window;
        [SerializeField] private HouseOpeningTuning _openings=new HouseOpeningTuning();
        /// <summary>Modelled window/door dimensions and appearance.</summary>
        public HouseOpeningTuning Openings=>_openings;
        private WallModule[] _windowParts;
        /// <summary>Frame=0, shutters=1, inset=2 of the one canonical window mesh.</summary>
        public WallModule WindowPart(int part)
        {
            if(_window==null)return null;
            if(_windowParts==null)
            {
                _windowParts=new WallModule[3];var vertices=_window.vertices;var normals=_window.normals;
                for(int i=0;i<3;i++)
                {
                    var remap=new Dictionary<int,int>();var usedVertices=new List<Vector3>();var usedNormals=new List<Vector3>();var triangles=_window.GetTriangles(i);
                    for(int t=0;t<triangles.Length;t++)
                    {
                        int old=triangles[t];if(!remap.TryGetValue(old,out int mapped))
                        {mapped=usedVertices.Count;remap.Add(old,mapped);usedVertices.Add(vertices[old]);usedNormals.Add(normals[old]);}
                        triangles[t]=mapped;
                    }
                    _windowParts[i]=new WallModule(usedVertices.ToArray(),usedNormals.ToArray(),triangles);
                }
            }
            return _windowParts[part];
        }
        [SerializeField] private float _postWidth = 0.07f;
        [SerializeField] private float _postRise = 0.02f;
        [SerializeField] private float _bandHeight = 0.05f;
        private Dictionary<int, WallModule> _cache;
        private Dictionary<int, WallModule> _capVariants;
        private readonly Vector2?[] _capProfiles = new Vector2?[2];
        // Canonical endpoint settings authored by house_pieces.py; bevel depth/height are read from the source mesh.
        [SerializeField] private float _capEndTaper = 0.24f;
        [SerializeField] private float _capEndFlat = 0.08f;
        [SerializeField] private float _capCornerTaper = 0.33333334f;
        /// <summary>Width of outer-corner posts, in world units.</summary>
        public float PostWidth => _postWidth;
        /// <summary>How far the timber stands proud of plaster.</summary>
        public float PostRise => _postRise;
        /// <summary>Height of a band between storeys.</summary>
        public float BandHeight => _bandHeight;
        /// <summary>Shared bevelled timber box.</summary>
        public WallModule Timber => ReadTimber();
        private WallModule _timberModule,_doorPlank;
        private WallModule[] _sidePieces;
        /// <summary>The visible front and bevels of a plank; its back is buried in plaster.</summary>
        public WallModule DoorPlank
        {
            get
            {
                if(_doorPlank!=null)return _doorPlank;
                var box=Timber;var triangles=new List<int>();
                for(int t=0;t<box.Triangles.Length;t+=3)
                    if(box.Vertices[box.Triangles[t]].z>=0.449f && box.Vertices[box.Triangles[t+1]].z>=0.449f && box.Vertices[box.Triangles[t+2]].z>=0.449f)
                    {triangles.Add(box.Triangles[t]);triangles.Add(box.Triangles[t+1]);triangles.Add(box.Triangles[t+2]);}
                return _doorPlank=new WallModule(box.Vertices,box.Normals,triangles.ToArray());
            }
        }
        private WallModule ReadTimber() => _timberModule ??= _timber == null ? null : new WallModule(_timber.vertices, _timber.normals, _timber.triangles);
        /// <summary>Strip course and endpoint bits, preserving the plaster silhouette and horizontal closure.</summary>
        public static int PlasterCode(int code)
        {
            int basic = code & 7;
            return basic | ((basic & 3) == 3 ? 80 : 0) | (code & DualWallModuleSet.CoveredBit);
        }
        /// <summary>The 18 plaster slots; the shared timber box is piece 19.</summary>
        public static IEnumerable<int> RequiredSlots()
        {
            foreach (int basic in new[] {0, 1, 2, 3, 7})
                foreach (bool covered in new[] {false,true})
                    for (int half=0; half<2; half++)
                        if (basic != 0 || !covered) yield return DualWallModuleSet.Slot(half==1, PlasterCode(basic | (covered ? 2048 : 0)));
        }
        /// <summary>The FBX basename of a plaster piece.</summary>
        public static string PieceName(int slot) => "House" + (slot >= DualWallModuleSet.TopFlag ? "Top_" : "Bottom_") + (slot & (DualWallModuleSet.CodeCount-1)).ToString("X4");
        private bool? _usable;
        private void OnValidate() => InvalidateCache();
        /// <summary>Discard copied mesh data after a generator/importer refresh.</summary>
        public void InvalidateCache() { _cache=null; _capVariants=null; _capProfiles[0]=_capProfiles[1]=null; _usable=null; _timberModule=null; _windowParts=null; _doorPlank=null; _sidePieces=null; }
        /// <summary>Whether the complete kit is linked.</summary>
        public bool IsUsable { get {
            if(_usable.HasValue) return _usable.Value;
            foreach(int slot in RequiredSlots()) if(GetPiece(slot >= DualWallModuleSet.TopFlag, slot & (DualWallModuleSet.CodeCount-1)) == null) return (_usable=false).Value;
            return (_usable=Timber != null).Value;
        } }
        /// <summary>A plaster half corresponding to the existing wall selection code.</summary>
        public WallModule GetPiece(bool top, int wallCode)
        {
            var source=GetSourcePiece(top,wallCode);
            if(source==null || (wallCode & DualWallModuleSet.CoveredBit)!=0 || (wallCode & 7)==0)return source;
            int key=DualWallModuleSet.Slot(top,wallCode);
            _capVariants ??= new Dictionary<int,WallModule>();
            if(_capVariants.TryGetValue(key,out var cached))return cached;
            return _capVariants[key]=CapVariant(source,top,wallCode);
        }

        /// <summary>The unchanged canonical FBX half, for provenance and physical source-mesh validation.</summary>
        public WallModule GetSourcePiece(bool top, int wallCode)
        {
            int code=PlasterCode(wallCode), slot=DualWallModuleSet.Slot(top,code);
            if ((code & 7)==0 && (code & 2048)!=0) return Empty;
            _cache ??= new Dictionary<int,WallModule>();
            if (_cache.TryGetValue(slot,out var cached)) return cached;
            foreach (var entry in _entries)
                if(entry.Slot==slot && entry.Mesh!=null) return _cache[slot]=new WallModule(entry.Mesh.vertices,entry.Mesh.normals,entry.Mesh.triangles);
            return null;
        }

        /// <summary>Authored cap bevel depth (x) and height (y), in canonical quarter/level coordinates.</summary>
        internal Vector2 CapProfile(bool top)
        {
            int half=top?1:0;if(_capProfiles[half].HasValue)return _capProfiles[half].Value;
            var source=GetSourcePiece(top,1);float joint=top?1f:0f,outer=0f,straight=0.5f;
            foreach(var p in source.Vertices)
            {
                if(Mathf.Abs(p.y-joint)<1e-5f)outer=Mathf.Max(outer,p.x);
                if(Mathf.Abs(p.x-1f)<1e-5f)straight=top?Mathf.Max(straight,p.y):Mathf.Min(straight,p.y);
            }
            var result=new Vector2(1f-outer,top?1f-straight:straight);_capProfiles[half]=result;return result;
        }

        /// <summary>Sample an enabled authored cap edge at canonical y/along; flags select sharp or continuing endpoints.</summary>
        internal float EndInset(bool top,float y,float along,bool startContinues,bool endContinues)
        {
            var profile=CapProfile(top);if(profile.x<1e-5f || profile.y<1e-5f)return 0f;
            float start=startContinues?1f:Mathf.Clamp01((along-_capEndFlat)/(_capEndTaper-_capEndFlat));
            float end=endContinues?1f:Mathf.Clamp01((1f-along-_capEndFlat)/(_capEndTaper-_capEndFlat));
            return profile.x*Mathf.Clamp01(1f-(top?1f-y:y)/profile.y)*Mathf.Min(start,end);
        }

        // Deform the authored canonical rows, not their fitted world positions. Every output still goes through
        // DualCellMeshBuilder.AppendModule. The algebra is the wall generator's inset/corner profile.
        private WallModule CapVariant(WallModule source,bool top,int code)
        {
            bool next=(code & 1)!=0,previous=(code & 2)!=0,corner=(code & 4)!=0;
            var profile=CapProfile(top);float bx=profile.x,by=profile.y;
            // Legacy sources have no inset; permit the canonical getter before regeneration without inventing a bevel.
            if(bx<1e-5f)return source;
            float Ramp(float distance,bool continues)=>continues?1f:Mathf.Clamp01((distance-_capEndFlat)/(_capEndTaper-_capEndFlat));
            float Amount(float t,int edge,int centre)=>Mathf.Min(Ramp(t,(code & edge)!=0),Ramp(1f-t,(code & centre)!=0));
            Vector3 Move(Vector3 p)
            {
                float end=top?1f-p.y:p.y;
                float d=bx*Mathf.Clamp01(1f-end/by);
                float oldCorner=corner?bx:0f;
                float oldE=Mathf.Max(0f,oldCorner-(2f-Mathf.Sqrt(2f))*d);
                var nCorner=new Vector3(1f-d,p.y,1f-d-oldE);
                var pCorner=new Vector3(1f-d-oldE,p.y,1f-d);
                if(next && previous && ((p-nCorner).sqrMagnitude<1e-10f || (p-pCorner).sqrMagnitude<1e-10f))
                {
                    float c=corner?bx*((code & DualWallModuleSet.CornerEndBit)!=0?1f:Mathf.Clamp01(end/_capCornerTaper)):0f;
                    float dn=(code & DualWallModuleSet.NextFeatureBit)!=0?d*Ramp(c,(code & DualWallModuleSet.NextCentreEndBit)!=0):0f;
                    float dp=(code & DualWallModuleSet.PreviousFeatureBit)!=0?d*Ramp(c,(code & DualWallModuleSet.PreviousCentreEndBit)!=0):0f;
                    float e=Mathf.Max(0f,c-(2f-Mathf.Sqrt(2f))*(dn+dp)*0.5f);
                    return (p-nCorner).sqrMagnitude<1e-10f?new Vector3(1f-dn,p.y,1f-dp-e):new Vector3(1f-dn-e,p.y,1f-dp);
                }
                if(next && Mathf.Abs(p.x-(1f-d))<1e-5f)
                    p.x=1f-((code & DualWallModuleSet.NextFeatureBit)!=0?d*Amount(p.z,DualWallModuleSet.NextEdgeEndBit,DualWallModuleSet.NextCentreEndBit):0f);
                else if(previous && Mathf.Abs(p.z-(1f-d))<1e-5f)
                    p.z=1f-((code & DualWallModuleSet.PreviousFeatureBit)!=0?d*Amount(1f-p.x,DualWallModuleSet.PreviousCentreEndBit,DualWallModuleSet.PreviousEdgeEndBit):0f);
                return p;
            }
            var moved=new Vector3[source.Vertices.Length];for(int i=0;i<moved.Length;i++)moved[i]=Move(source.Vertices[i]);
            var vertices=new List<Vector3>();var normals=new List<Vector3>();var triangles=new List<int>();
            var compact=new Dictionary<(Vector3 Position,Vector3 Normal),int>();
            void Append(Vector3 position,Vector3 normal)
            {
                var key=(position,normal);
                if(!compact.TryGetValue(key,out int index))
                {index=vertices.Count;compact.Add(key,index);vertices.Add(position);normals.Add(normal);}
                triangles.Add(index);
            }
            for(int t=0;t<source.Triangles.Length;t+=3)
            {
                var a=moved[source.Triangles[t]];var b=moved[source.Triangles[t+1]];var c=moved[source.Triangles[t+2]];
                var normal=Vector3.Cross(b-a,c-a);if(normal.sqrMagnitude<1e-16f)continue;normal.Normalize();
                Append(a,normal);Append(b,normal);Append(c,normal);
            }
            return new WallModule(vertices.ToArray(),normals.ToArray(),triangles.ToArray());
        }
        /// <summary>A side-only plaster sheet, rotated in canonical quarter space; fitted by the existing wall fitter.</summary>
        public WallModule SidePiece(int side)
        {
            _sidePieces ??= new WallModule[4];
            if(_sidePieces[side]!=null)return _sidePieces[side];
            // Covered bottom next-face has no horizontal cap or feature: x=1, y=0..0.5, z=0..1.
            var source=GetPiece(false,0x0801);
            var vertices=new Vector3[source.Vertices.Length];var normals=new Vector3[vertices.Length];
            for(int i=0;i<vertices.Length;i++)
            {
                var v=source.Vertices[i];var n=source.Normals[i];
                // These rotations all have positive determinant, preserving the authored winding.
                vertices[i]=side==0?new Vector3(v.x,v.y*2f,v.z):
                    side==1?new Vector3(1f-v.z,v.y*2f,v.x):
                    side==2?new Vector3(v.z,v.y*2f,1f-v.x):new Vector3(1f-v.x,v.y*2f,1f-v.z);
                normals[i]=(side==0?new Vector3(n.x,n.y*0.5f,n.z):
                    side==1?new Vector3(-n.z,n.y*0.5f,n.x):
                    side==2?new Vector3(n.z,n.y*0.5f,-n.x):new Vector3(-n.x,n.y*0.5f,-n.z)).normalized;
            }
            return _sidePieces[side]=new WallModule(vertices,normals,source.Triangles);
        }
        private static readonly WallModule Empty = new WallModule(Array.Empty<Vector3>(),Array.Empty<Vector3>(),Array.Empty<int>());
    }
}
