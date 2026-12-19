using System;
using System.Collections.Generic;
using CastleArchitect.Building;
using CastleArchitect.Grid;
using CastleArchitect.View;
using UnityEngine;

// The EditMode tests and the timing check read the roof view directly.
[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("Assembly-CSharp-Editor")]

namespace CastleArchitect.DualGrid
{
    /// <summary>Designer data for roofs on classified House points (story 022). Heights are fractions of one level height.</summary>
    [Serializable]
    public sealed class DualHouseRoofTuning
    {
        /// <summary>Smallest compact footprint, in House points, that gets a hipped roof.</summary>
        [Range(4, 12)] public int HipMinPoints = 4;

        /// <summary>Footprint area over convex-hull area below which a wide footprint has separate arms.</summary>
        [Range(0.55f, 0.9f)] public float HipCompactFill = 0.72f;

        /// <summary>Turn at a point of a narrow footprint that counts as a bend rather than grid wobble.</summary>
        [Range(20f, 60f)] public float BendAngleDegrees = 35f;

        /// <summary>How far an inner corner of a wide footprint reaches in from the hull, in grid edges, before it counts as arms meeting.</summary>
        [Range(0.75f, 2f)] public float ValleyMinDepth = 1f;

        /// <summary>House points per chimney.</summary>
        [Range(2, 12)] public int ChimneyPoints = 4;

        /// <summary>Preferred lowest chimney position, as a fraction of the roof's rise.</summary>
        [Range(0.65f, 0.95f)] public float ChimneyHighRoofFraction = 0.8f;

        /// <summary>Roof rise, in level heights, per world unit of distance from the eaves.</summary>
        [Range(0.2f, 2f)] public float Pitch = 1.5f;

        /// <summary>Highest a roof rises above its eaves, in level heights; a wider roof ends in a flat top.</summary>
        [Range(0.5f, 4f)] public float MaxRise = 2f;

        /// <summary>Chimney height above the roof at its centre.</summary>
        [Range(0.15f, 0.7f)] public float ChimneyHeight = 0.42f;

        /// <summary>Half the chimney's width.</summary>
        [Range(0.08f, 0.25f)] public float ChimneyWidth = 0.15f;

        /// <summary>Height of an authored chimney cap, in world units, within the original chimney top.</summary>
        [Range(0.05f, 0.1f)] public float ChimneyCapHeight = 0.05f;

        /// <summary>Cap width as a fraction of the original chimney shaft width.</summary>
        [Range(1f, 1.6f)] public float ChimneyCapWidth = 1.25f;

        /// <summary>Half the width of a valley strip.</summary>
        [Range(0.02f, 0.1f)] public float ValleyWidth = 0.05f;

        /// <summary>Valley colour as a fraction of the roof colour.</summary>
        [Range(0.5f, 0.9f)] public float ValleyShade = 0.72f;

        /// <summary>Height and overhang of the timber rim; 0.14 of a level is the art bible's smallest feature (0.05 units).</summary>
        [Range(0.08f, 0.25f)] public float RimDepth = 0.14f;

        /// <summary>How far broken roof pieces reach over a breach, as a fraction of the way to the lost point.</summary>
        [Range(0.1f, 0.6f)] public float BrokenReach = 0.4f;
    }

    /// <summary>
    /// Builds one roof mesh per connected, same-height group of exposed House points. Each point's dual quarters are split along
    /// the line from the point to the quad centre, and every height is the distance to the nearest eave, so hips, ridges and
    /// valleys are mesh edges shared by their two sides. When the siege knocks a block out from under a roof, the roof keeps the
    /// shape it had and loses that part of its surface (a ruin), until the gap is rebuilt or the player edits what still carries it.
    /// </summary>
    internal sealed class DualHouseRoofView
    {
        // Sub-mesh keys: 0-3 roof, 4-7 gable plaster and 8-11 valley for each façade colour, then these three.
        private const int ChimneyKey = 12, TimberKey = 13, CoreKey = 14, KeyCount = 15;
        private static readonly bool LogForms = Array.IndexOf(Environment.GetCommandLineArgs(), "--house-roof-demo") >= 0;

        private enum RoofForm { Single, Gable, Hip, Valley }

        // One piece of the footprint's outline, from A to B with the roof on its left. Outside is the grid point across it, -1 on
        // the grid border.
        private struct Edge
        {
            public Vector2 A, B;
            public long KeyA, KeyB;
            public int Inside, Outside;
            public bool Gable;
        }

        private sealed class RoofObject
        {
            public GameObject Object;
            public Mesh Mesh;
            public Vector3[] OcclusionVertices;
            public int[] OcclusionTriangles;
            public Bounds OcclusionBounds;
            public int Level;
            public float BaseY;
            // The points the roof was planned on, with its rise above each.
            public Dictionary<int, float> Points = new Dictionary<int, float>();
            // The points the siege has taken since (none yet when only a block beside it fell); null while the roof follows the blocks.
            public HashSet<int> Broken;

            public bool Lost(int point) => Broken != null && Broken.Contains(point);
        }

        private readonly GridData _grid;
        private readonly VertexCastleState _state;
        private readonly Func<VertexAddress, CellShape> _classify;
        private readonly Func<DualHousePieceSet> _housePieces;
        private WallModule _featureTimber, _featureBox, _rimSource, _rimBox;
        private float _rimSize;
        private readonly WallModule[] _rimSections = new WallModule[4];
        private readonly Dictionary<(Vector3 A,Vector3 B,Vector3 OA,Vector3 OB,float Size,float Lift,bool JA,bool JB),WallModule> _fittedRims = new Dictionary<(Vector3,Vector3,Vector3,Vector3,float,float,bool,bool),WallModule>();
        private readonly HashSet<(Vector3 A,Vector3 B,Vector3 OA,Vector3 OB,float Size,float Lift,bool JA,bool JB)> _seenRims = new HashSet<(Vector3,Vector3,Vector3,Vector3,float,float,bool,bool)>();
        private readonly Dictionary<Vector3,WallModule> _chimneyBoxes = new Dictionary<Vector3,WallModule>();
        private readonly Transform _parent;
        private readonly Material _template;
        private readonly DualHouseRoofTuning _tuning;
        private readonly float _levelHeight;
        private readonly Material[] _materials = new Material[KeyCount];
        private readonly Dictionary<VertexAddress, RoofObject> _roofAt = new Dictionary<VertexAddress, RoofObject>();
        private readonly HashSet<RoofObject> _ruins = new HashSet<RoofObject>();
        private readonly Dictionary<VertexAddress, float> _exposed = new Dictionary<VertexAddress, float>();
        private int _cut = int.MaxValue;
        private bool _initialized;

        // Scratch buffers, reused by every build.
        private readonly HashSet<int> _points = new HashSet<int>();
        private readonly List<int> _quads = new List<int>();
        private readonly HashSet<int> _quadSet = new HashSet<int>();
        private readonly List<Edge> _edges = new List<Edge>();
        private readonly List<Vector4> _eaves = new List<Vector4>();
        private readonly Vector2[] _gableCorners = new Vector2[4];
        private readonly Dictionary<int, float> _pointRise = new Dictionary<int, float>();
        private readonly Dictionary<long, float> _rises = new Dictionary<long, float>();
        private readonly List<Vector3> _vertices = new List<Vector3>();
        private readonly List<Vector3> _normals = new List<Vector3>();
        private readonly List<int>[] _triangles = new List<int>[KeyCount];
        private float _slope, _maxRise;

        /// <summary>Time the last <see cref="Rebuild"/> took, for the AC-8 comparison.</summary>
        internal double LastMilliseconds { get; private set; }
        private double _rimMs,_chimneyMs,_uploadMs;
        internal string FeatureTimings=>$"rim={_rimMs:F4} chimney={_chimneyMs:F4} roofupload={_uploadMs:F4}";

        public DualHouseRoofView(GridData grid, VertexCastleState state, Transform parent, Material template,
            DualHouseRoofTuning tuning, float levelHeight, Func<VertexAddress, CellShape> classify = null, Func<DualHousePieceSet> housePieces = null)
        {
            _grid = grid;
            _state = state;
            _classify = classify ?? state.Classify;
            _housePieces = housePieces;
            _parent = parent;
            _template = template;
            _tuning = tuning;
            _levelHeight = levelHeight;
            for (int i = 0; i < KeyCount; i++) _triangles[i] = new List<int>();
        }

        /// <summary>
        /// Find which roofs the siege has broken and which ruins are over, from the castle as it stands. Call before
        /// <see cref="Rebuild"/> with the same points; all points of a roof that became, stayed or stopped being a ruin are added
        /// to <paramref name="dirtyPoints"/>.
        /// </summary>
        public void UpdateRuins(HashSet<int> dirtyPoints)
        {
            if (!_initialized || (_ruins.Count == 0 && _state.Demolished.Count == 0)) return;
            var touched = new HashSet<RoofObject>();
            foreach (int point in dirtyPoints)
                for (int level = 0; level < _state.LevelCap; level++)
                    if (_roofAt.TryGetValue(new VertexAddress(point, level), out RoofObject roof)) touched.Add(roof);
            foreach (RoofObject roof in touched)
            {
                var broken = new HashSet<int>();
                bool standing = false, edited = false, strained = false;
                foreach (int point in roof.Points.Keys)
                {
                    var at = new VertexAddress(point, roof.Level);
                    if (_state.IsDemolished(at)) broken.Add(point);
                    else if (!_state.Contains(at) || _state.Contains(new VertexAddress(point, roof.Level + 1))) edited = true;
                    else
                    {
                        standing = true;
                        strained |= !strained && IsStrained(at);
                    }
                }
                bool ruin = (broken.Count > 0 || strained) && standing && !edited;
                if (!ruin && roof.Broken == null) continue; // an ordinary edit: Rebuild plans the roof again
                roof.Broken = ruin ? broken : null;
                if (ruin) _ruins.Add(roof);
                else _ruins.Remove(roof);
                foreach (int point in roof.Points.Keys) dirtyPoints.Add(point);
            }
        }

        // The siege took a block beside this one, which made it a Wall: its roof stays up, whole, until a block under it falls.
        // Walkers always break a Wall first, so without this the roof would be gone before they reach it.
        private bool IsStrained(VertexAddress at)
        {
            if (_classify(at) == CellShape.House) return false;
            foreach (int neighbor in _state.Topology.GetVertexNeighbors(at.VertexIndex))
                if (_state.IsDemolished(new VertexAddress(neighbor, at.Level))) return true;
            return false;
        }

        /// <summary>Whether the point still carries part of a broken roof at <paramref name="level"/>, whatever its shape is now.</summary>
        public bool IsUnderRuin(int point, int level) =>
            _ruins.Count > 0 && _roofAt.TryGetValue(new VertexAddress(point, level), out RoofObject roof) &&
            roof.Broken != null && !roof.Broken.Contains(point);

        /// <summary>The height of the roof surface above the top of the block at <paramref name="at"/>, when that block carries a roof.</summary>
        public bool TryGetRise(VertexAddress at, out float rise)
        {
            rise = 0f;
            return _roofAt.TryGetValue(at, out RoofObject roof) && !roof.Lost(at.VertexIndex) &&
                roof.Points.TryGetValue(at.VertexIndex, out rise);
        }

        /// <summary>Rendered roof identities and bounds used to invalidate only floor candidates touched by replaced surfaces.</summary>
        public Dictionary<int,Bounds> OpeningRoofBounds()
        {
            var bounds=new Dictionary<int,Bounds>();
            foreach(var roof in _roofAt.Values)if(roof.Mesh!=null && roof.Object.activeSelf)bounds[roof.Mesh.GetInstanceID()]=roof.OcclusionBounds;
            return bounds;
        }
        private readonly HashSet<RoofObject> _occlusionVisited=new HashSet<RoofObject>();
        private readonly Vector3[] _clipA=new Vector3[12],_clipB=new Vector3[12];
        /// <summary>Whether an actual rendered roof triangle intersects a facade's opening rectangle, including its projection.</summary>
        public bool CoversOpening(HouseFacade face,float bottom,float top,float halfWidth)
        {
            Vector2 middle=(face.A+face.B)*0.5f,along=(face.B-face.A).normalized,outward=face.Normal;
            Vector2 radius=new Vector2(Mathf.Abs(along.x)*halfWidth+Mathf.Abs(outward.x)*0.07f,Mathf.Abs(along.y)*halfWidth+Mathf.Abs(outward.y)*0.07f);
            var box=new Bounds(new Vector3(middle.x,(bottom+top)*0.5f,middle.y),new Vector3(radius.x*2f,top-bottom,radius.y*2f));
            _occlusionVisited.Clear();
            foreach(var roof in _roofAt.Values)
            {
                if(!_occlusionVisited.Add(roof) || roof.Mesh==null || !roof.Object.activeSelf || !roof.OcclusionBounds.Intersects(box))continue;
                var vertices=roof.OcclusionVertices;var triangles=roof.OcclusionTriangles;
                for(int t=0;t<triangles.Length;t+=3)
                {
                    Vector3 a=vertices[triangles[t]],b=vertices[triangles[t+1]],c=vertices[triangles[t+2]];
                    if(Mathf.Max(a.y,Mathf.Max(b.y,c.y))<bottom || Mathf.Min(a.y,Mathf.Min(b.y,c.y))>top ||
                        Mathf.Max(a.x,Mathf.Max(b.x,c.x))<box.min.x || Mathf.Min(a.x,Mathf.Min(b.x,c.x))>box.max.x ||
                        Mathf.Max(a.z,Mathf.Max(b.z,c.z))<box.min.z || Mathf.Min(a.z,Mathf.Min(b.z,c.z))>box.max.z)continue;
                    for(int v=0;v<3;v++)
                    {
                        Vector3 p=vertices[triangles[t+v]];Vector2 flat=new Vector2(p.x,p.z)-middle;
                        _clipA[v]=new Vector3(Vector2.Dot(flat,along),p.y,Vector2.Dot(flat,outward));
                    }
                    int count=3;var input=_clipA;var output=_clipB;
                    for(int axis=0;axis<3 && count>0;axis++)
                        for(int side=0;side<2 && count>0;side++)
                        {
                            float lo=axis==0?-halfWidth:axis==1?bottom:-0.01f,hi=axis==0?halfWidth:axis==1?top:0.07f;
                            float plane=side==0?lo:hi;
                            Vector3 previous=input[count-1];float before=side==0?previous[axis]-plane:plane-previous[axis];int used=0;
                            for(int i=0;i<count;i++)
                            {
                                Vector3 current=input[i];float after=side==0?current[axis]-plane:plane-current[axis];
                                if((before>=0)!=(after>=0))output[used++]=Vector3.Lerp(previous,current,before/(before-after));
                                if(after>=0)output[used++]=current;
                                previous=current;before=after;
                            }
                            count=used;var swap=input;input=output;output=swap;
                        }
                    if(count>0)return true;
                }
            }
            return false;
        }

        /// <summary>Rebuild the roofs that <paramref name="dirtyPoints"/> or a moved cut can have changed.</summary>
        public void Rebuild(int cut, HashSet<int> dirtyPoints)
        {
            WallModule featureTimber = _housePieces?.Invoke()?.Timber;
            bool sourceChanged = !ReferenceEquals(featureTimber, _featureTimber);
            bool full = !_initialized || cut != _cut || sourceChanged;
            if(sourceChanged){_fittedRims.Clear();_seenRims.Clear();_chimneyBoxes.Clear();_featureBox=null;}
            _featureTimber = featureTimber;
            if (!full && dirtyPoints.Count == 0) return;
            var clock = System.Diagnostics.Stopwatch.StartNew();
            _rimMs=_chimneyMs=_uploadMs=0;
            _cut = cut;
            _initialized = true;

            var seeds = new List<VertexAddress>();
            var ruins = new HashSet<RoofObject>();
            if (full)
            {
                foreach (RoofObject roof in new HashSet<RoofObject>(_roofAt.Values))
                    if (roof.Broken != null) ruins.Add(roof);
                    else Forget(roof);
                _exposed.Clear();
                foreach (KeyValuePair<VertexAddress, BlockRecord> pair in _state.Blocks)
                    if (RefreshExposed(pair.Key)) seeds.Add(pair.Key);
            }
            else
                foreach (int point in dirtyPoints)
                    for (int level = 0; level < _state.LevelCap; level++)
                    {
                        var at = new VertexAddress(point, level);
                        if (_roofAt.TryGetValue(at, out RoofObject roof))
                        {
                            if (roof.Broken != null) ruins.Add(roof);
                            else
                            {
                                foreach (int other in roof.Points.Keys) seeds.Add(new VertexAddress(other, roof.Level));
                                Forget(roof);
                            }
                        }
                        if (RefreshExposed(at)) seeds.Add(at);
                    }
            foreach (RoofObject ruin in ruins) Build(ruin);

            var visited = new HashSet<VertexAddress>();
            var queue = new Queue<VertexAddress>();
            foreach (VertexAddress seed in seeds)
            {
                if (!_exposed.TryGetValue(seed, out float baseY) || !visited.Add(seed)) continue;
                var roof = new RoofObject { Level = seed.Level, BaseY = baseY };
                queue.Enqueue(seed);
                while (queue.Count > 0)
                {
                    VertexAddress at = queue.Dequeue();
                    roof.Points.Add(at.VertexIndex, 0f);
                    if (_roofAt.TryGetValue(at, out RoofObject old)) Forget(old); // joined through a point that was not under it
                    foreach (int neighbor in _state.Topology.GetVertexNeighbors(at.VertexIndex))
                    {
                        var next = new VertexAddress(neighbor, at.Level);
                        if (_exposed.TryGetValue(next, out float height) && Mathf.Abs(height - baseY) < 0.0001f &&
                            visited.Add(next)) queue.Enqueue(next);
                    }
                }
                foreach (int point in roof.Points.Keys) _roofAt[new VertexAddress(point, roof.Level)] = roof;
                Build(roof);
            }
            clock.Stop();
            LastMilliseconds = clock.Elapsed.TotalMilliseconds;
        }

        /// <summary>Release runtime meshes and materials with the owning view.</summary>
        public void Dispose()
        {
            foreach (RoofObject roof in new HashSet<RoofObject>(_roofAt.Values)) Forget(roof);
            foreach (Material material in _materials)
                if (material != null) Release(material);
        }

        private static void Release(UnityEngine.Object item)
        {
            if (Application.isPlaying) UnityEngine.Object.Destroy(item);
            else UnityEngine.Object.DestroyImmediate(item); // EditMode tests and checks
        }

        private void Forget(RoofObject roof)
        {
            foreach (int point in roof.Points.Keys)
            {
                var at = new VertexAddress(point, roof.Level);
                if (_roofAt.TryGetValue(at, out RoofObject owner) && owner == roof) _roofAt.Remove(at);
            }
            _ruins.Remove(roof);
            Clear(roof);
        }

        private static void Clear(RoofObject roof)
        {
            if (roof.Object == null) return;
            Release(roof.Mesh);
            Release(roof.Object);
            roof.Object = null;
        }

        // Keeps _exposed right for one address: a House block with nothing on it, not above the cut and not under a ruin.
        private bool RefreshExposed(VertexAddress at)
        {
            if (at.Level > _cut || !_state.Contains(at) || _state.Contains(new VertexAddress(at.VertexIndex, at.Level + 1)) ||
                IsUnderRuin(at.VertexIndex, at.Level) || _classify(at) != CellShape.House)
            {
                _exposed.Remove(at);
                return false;
            }
            _exposed[at] = GroundY(at.VertexIndex) + (at.Level + 1) * _levelHeight;
            return true;
        }

        private float GroundY(int point) => _state.GroundLevel(point) * _grid.TerrainLevelHeight;

        private void Build(RoofObject roof)
        {
            Clear(roof);
            if (roof.Level > _cut) return; // a ruin above the cut comes back with it

            _points.Clear();
            foreach (int point in roof.Points.Keys) _points.Add(point);
            CollectOutline();
            if (_edges.Count == 0) return;
            RoofForm form = ChooseForm(out List<int> valleyQuads);
            if (form == RoofForm.Gable || form == RoofForm.Valley) MarkGables(form);

            _slope = _levelHeight * _tuning.Pitch;
            _maxRise = _levelHeight * _tuning.MaxRise;
            _eaves.Clear();
            foreach (Edge edge in _edges)
                if (!edge.Gable) _eaves.Add(new Vector4(edge.A.x, edge.A.y, edge.B.x - edge.A.x, edge.B.y - edge.A.y));
            _pointRise.Clear();
            _rises.Clear();
            _vertices.Clear();
            _normals.Clear();
            foreach (List<int> list in _triangles) list.Clear();

            foreach (int point in _points) _pointRise.Add(point, Rise(_grid.Vertices[point]));
            roof.Points = new Dictionary<int, float>(_pointRise);
            foreach (int quad in _quads) AddSurface(roof, quad);
            AddGableEnds(roof);
            long featureStart=System.Diagnostics.Stopwatch.GetTimestamp();AddRim(roof);
            _rimMs+=(System.Diagnostics.Stopwatch.GetTimestamp()-featureStart)*1000.0/System.Diagnostics.Stopwatch.Frequency;
            var valleys = new List<(Vector2 Start, Vector2 End)>();
            foreach (int quad in valleyQuads) AddValley(roof, quad, valleys);
            featureStart=System.Diagnostics.Stopwatch.GetTimestamp();int chimneys = AddChimneys(roof, valleys);
            _chimneyMs+=(System.Diagnostics.Stopwatch.GetTimestamp()-featureStart)*1000.0/System.Diagnostics.Stopwatch.Frequency;
            featureStart=System.Diagnostics.Stopwatch.GetTimestamp();Upload(roof);
            _uploadMs+=(System.Diagnostics.Stopwatch.GetTimestamp()-featureStart)*1000.0/System.Diagnostics.Stopwatch.Frequency;

            if (LogForms)
                Debug.Log("[house-roof-demo] roof level " + roof.Level + ": " + _points.Count + " points, " + form + ", " +
                    valleyQuads.Count + " valleys, " + chimneys + " chimneys, " + (roof.Broken == null ? 0 : roof.Broken.Count) +
                    " broken; points " + string.Join(",", roof.Points.Keys));
        }

        // ---- Footprint ----

        private static long MidKey(int a, int b) => ((long)Math.Min(a, b) << 32) | (uint)Math.Max(a, b);

        // Two points across a quad from each other touch at its centre without joining: `corner` keeps their outlines apart.
        private static long CentreKey(int quad, int corner) => -1L - (quad * 8L + corner + 1);

        private static Vector2 Mid(Vector2 a, Vector2 b) => (a + b) * 0.5f;

        private Vector2 Centre(int[] ids) =>
            (_grid.Vertices[ids[0]] + _grid.Vertices[ids[1]] + _grid.Vertices[ids[2]] + _grid.Vertices[ids[3]]) * 0.25f;

        // Which corners of a quad are in the footprint, one bit each.
        private int Mask(int[] ids)
        {
            int mask = 0;
            for (int i = 0; i < 4; i++)
                if (_points.Contains(ids[i])) mask |= 1 << i;
            return mask;
        }

        private static bool Has(int mask, int corner) => (mask >> corner & 1) != 0;

        // The quads around the footprint and its outline, counter-clockwise: in each quad the half-midlines between a point inside
        // and one outside, and on the grid border the half edges beside a point.
        private void CollectOutline()
        {
            _quads.Clear();
            _quadSet.Clear();
            _edges.Clear();
            foreach (int point in _points)
                foreach (int quad in _state.Topology.GetVertexQuads(point))
                    if (_quadSet.Add(quad)) _quads.Add(quad);
            foreach (int quad in _quads)
            {
                int[] ids = _grid.Quads[quad];
                int mask = Mask(ids);
                Vector2 centre = Centre(ids);
                for (int i = 0; i < 4; i++)
                {
                    if (!Has(mask, i)) continue;
                    int next = (i + 1) % 4, previous = (i + 3) % 4, id = ids[i];
                    Vector2 point = _grid.Vertices[id];
                    Vector2 toNext = Mid(point, _grid.Vertices[ids[next]]), toPrevious = Mid(point, _grid.Vertices[ids[previous]]);
                    long nextKey = MidKey(id, ids[next]), previousKey = MidKey(id, ids[previous]), pointKey = MidKey(id, id);
                    long centreKey = CentreKey(quad, mask == 5 || mask == 10 ? i : -1);
                    if (!Has(mask, next)) AddEdge(toNext, centre, nextKey, centreKey, id, ids[next]);
                    if (!Has(mask, previous)) AddEdge(centre, toPrevious, centreKey, previousKey, id, ids[previous]);
                    if (_state.Topology.GetNeighbor(quad, i) < 0) AddEdge(point, toNext, pointKey, nextKey, id, -1);
                    if (_state.Topology.GetNeighbor(quad, previous) < 0) AddEdge(toPrevious, point, previousKey, pointKey, id, -1);
                }
            }
        }

        private void AddEdge(Vector2 a, Vector2 b, long keyA, long keyB, int inside, int outside)
        {
            if ((b - a).sqrMagnitude < 1e-10f) return;
            _edges.Add(new Edge { A = a, B = b, KeyA = keyA, KeyB = keyB, Inside = inside, Outside = outside });
        }

        // The form rules of the story. `valleys` lists the quads whose centre is an inner corner where two arms meet: exactly three
        // of their points are in the footprint. In a narrow footprint every inner corner is one. The outline of a wide footprint on
        // an irregular grid also has shallow steps, so there the corner has to reach in from the hull.
        private RoofForm ChooseForm(out List<int> valleys)
        {
            valleys = new List<int>();
            if (_points.Count == 1) return RoofForm.Single;
            int links = 0;
            bool branched = false, bent = false;
            float edgeLength = 0f;
            foreach (int point in _points)
            {
                int count = 0;
                Vector2 first = default, second = default;
                foreach (int next in _state.Topology.GetVertexNeighbors(point))
                {
                    if (!_points.Contains(next)) continue;
                    first = second;
                    second = _grid.Vertices[next] - _grid.Vertices[point];
                    edgeLength += second.magnitude;
                    count++;
                }
                links += count;
                branched |= count > 2;
                bent |= count == 2 && Vector2.Angle(first, -second) > _tuning.BendAngleDegrees;
            }
            edgeLength /= links;
            bool narrow = links / 2 == _points.Count - 1; // no closed ring of points: every arm is one point wide
            if (narrow && !branched && !bent) return RoofForm.Gable;

            List<Vector2> hull = null;
            float deepest = 0f;
            int deepestQuad = -1;
            foreach (int quad in _quads)
            {
                int[] ids = _grid.Quads[quad];
                int mask = Mask(ids);
                if (mask != 7 && mask != 11 && mask != 13 && mask != 14) continue; // not three of the four
                if (narrow) { valleys.Add(quad); continue; }
                if (hull == null) hull = ConvexHull();
                Vector2 corner = Centre(ids);
                float depth = float.PositiveInfinity;
                for (int i = 0; i < hull.Count; i++)
                    depth = Mathf.Min(depth, Mathf.Sqrt(SquaredDistance(corner, hull[i], hull[(i + 1) % hull.Count])));
                if (depth >= _tuning.ValleyMinDepth * edgeLength) valleys.Add(quad);
                if (depth > deepest) { deepest = depth; deepestQuad = quad; }
            }
            if (narrow || valleys.Count > 0) return RoofForm.Valley;
            if (deepestQuad >= 0 && Area() < _tuning.HipCompactFill * Area(hull))
            {
                valleys.Add(deepestQuad);
                return RoofForm.Valley;
            }
            return _points.Count >= _tuning.HipMinPoints ? RoofForm.Hip : RoofForm.Gable;
        }

        // A narrow arm ends in a gable: the outline between its last point and the neighbour straight ahead of it. A small closed
        // block below the hipped size has no arm ends, so its gables are the sides across its long axis.
        private void MarkGables(RoofForm form)
        {
            bool found = false;
            foreach (int point in _points)
            {
                int only = -1, count = 0;
                int[] neighbors = _state.Topology.GetVertexNeighbors(point);
                foreach (int next in neighbors)
                    if (_points.Contains(next)) { only = next; count++; }
                if (count != 1) continue;
                found = true;
                Vector2 ahead = (_grid.Vertices[point] - _grid.Vertices[only]).normalized;
                int end = -1;
                float best = 0.5f; // nothing within 60 degrees: the arm ends at the grid border
                foreach (int next in neighbors)
                {
                    float along = Vector2.Dot((_grid.Vertices[next] - _grid.Vertices[point]).normalized, ahead);
                    if (next != only && along > best) { best = along; end = next; }
                }
                for (int i = 0; i < _edges.Count; i++)
                {
                    Edge edge = _edges[i];
                    if (edge.Inside != point) continue;
                    if (end >= 0 ? edge.Outside != end : edge.Outside >= 0 || Vector2.Dot(Outward(edge), ahead) < 0.7f) continue;
                    edge.Gable = true;
                    _edges[i] = edge;
                }
            }
            if (found || form != RoofForm.Gable) return;
            Vector2 axis = LongAxis();
            for (int i = 0; i < _edges.Count; i++)
            {
                Edge edge = _edges[i];
                edge.Gable = Mathf.Abs(Vector2.Dot(Outward(edge), axis)) > 0.8f;
                _edges[i] = edge;
            }
        }

        private static Vector2 Outward(Edge edge)
        {
            Vector2 along = (edge.B - edge.A).normalized;
            return new Vector2(along.y, -along.x);
        }

        private Vector2 LongAxis()
        {
            Vector2 origin = Vector2.zero;
            foreach (int point in _points) origin += _grid.Vertices[point];
            origin /= _points.Count;
            float xx = 0f, xy = 0f, yy = 0f;
            foreach (int point in _points)
            {
                Vector2 d = _grid.Vertices[point] - origin;
                xx += d.x * d.x; xy += d.x * d.y; yy += d.y * d.y;
            }
            float angle = 0.5f * Mathf.Atan2(2f * xy, xx - yy);
            return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
        }

        private float Area()
        {
            float twice = 0f;
            foreach (Edge edge in _edges) twice += Cross(edge.A, edge.B);
            return Mathf.Abs(twice) * 0.5f;
        }

        private static float Area(List<Vector2> polygon)
        {
            float twice = 0f;
            for (int i = 0; i < polygon.Count; i++) twice += Cross(polygon[i], polygon[(i + 1) % polygon.Count]);
            return Mathf.Abs(twice) * 0.5f;
        }

        private List<Vector2> ConvexHull()
        {
            var points = new List<Vector2>(_edges.Count);
            foreach (Edge edge in _edges) points.Add(edge.A);
            points.Sort((a, b) => a.x == b.x ? a.y.CompareTo(b.y) : a.x.CompareTo(b.x));
            var hull = new List<Vector2>();
            for (int pass = 0; pass < 2; pass++)
            {
                int start = hull.Count;
                foreach (Vector2 p in points)
                {
                    while (hull.Count >= start + 2 &&
                        Cross(hull[hull.Count - 1] - hull[hull.Count - 2], p - hull[hull.Count - 1]) <= 0f)
                        hull.RemoveAt(hull.Count - 1);
                    hull.Add(p);
                }
                hull.RemoveAt(hull.Count - 1); // the other half starts there
                points.Reverse();
            }
            return hull;
        }

        private static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;

        private static float SquaredDistance(Vector2 point, Vector2 a, Vector2 b)
        {
            Vector2 edge = b - a;
            float squared = edge.sqrMagnitude;
            float t = squared > 0f ? Mathf.Clamp01(Vector2.Dot(point - a, edge) / squared) : 0f;
            return (point - a - t * edge).sqrMagnitude;
        }

        // ---- Surface ----

        // The roof's height above the block tops: the distance to the nearest eave times the pitch, up to the highest rise.
        private float Rise(Vector2 p)
        {
            float nearest = float.PositiveInfinity;
            for (int i = 0; i < _eaves.Count; i++)
            {
                Vector4 eave = _eaves[i];
                float x = p.x - eave.x, y = p.y - eave.y;
                float t = (x * eave.z + y * eave.w) / (eave.z * eave.z + eave.w * eave.w);
                t = t < 0f ? 0f : t > 1f ? 1f : t;
                x -= t * eave.z;
                y -= t * eave.w;
                float squared = x * x + y * y;
                if (squared < nearest) nearest = squared;
            }
            return float.IsInfinity(nearest) ? 0f : Mathf.Min(Mathf.Sqrt(nearest) * _slope, _maxRise);
        }

        // The rise at an edge midpoint or quad centre, worked out once per roof.
        private float RiseAt(long key, Vector2 position)
        {
            if (!_rises.TryGetValue(key, out float rise)) _rises.Add(key, rise = Rise(position));
            return rise;
        }

        private static Vector3 At(Vector2 flat, float y) => new Vector3(flat.x, y, flat.y);

        private void AddSurface(RoofObject roof, int quad)
        {
            int[] ids = _grid.Quads[quad];
            int mask = Mask(ids);
            Vector2 centre = Centre(ids);
            Vector3 c = At(centre, roof.BaseY + RiseAt(CentreKey(quad, -1), centre));
            for (int i = 0; i < 4; i++)
            {
                int id = ids[i];
                if (!Has(mask, i) || roof.Lost(id)) continue;
                int next = ids[(i + 1) % 4], previous = ids[(i + 3) % 4];
                Vector2 point = _grid.Vertices[id], toNext = Mid(point, _grid.Vertices[next]), toPrevious = Mid(point, _grid.Vertices[previous]);
                Vector3 p = At(point, roof.BaseY + _pointRise[id]);
                Vector3 n = At(toNext, roof.BaseY + RiseAt(MidKey(id, next), toNext));
                Vector3 q = At(toPrevious, roof.BaseY + RiseAt(MidKey(id, previous), toPrevious));
                List<int> triangles = _triangles[Colour(id, roof.Level)];
                AddTriangle(triangles, p, c, n);
                AddTriangle(triangles, p, q, c);
                if (roof.Lost(next)) AddBreak(roof, id, next, n, c, 0);
                if (roof.Lost(previous)) AddBreak(roof, id, previous, q, c, 1);
            }
        }

        // Where the roof was torn from the point the siege took, along a-b: Kiln Core shows under the torn edge, and uneven pieces
        // of roof still reach over the gap. They follow the old surface toward the lost point, so they line up with the rest.
        private void AddBreak(RoofObject roof, int point, int lost, Vector3 a, Vector3 b, int salt)
        {
            const int pieces = 3;
            Vector3 gone = At(_grid.Vertices[lost], roof.BaseY + _pointRise[lost]);
            Vector3 outward = gone - At(_grid.Vertices[point], gone.y);
            Vector3 footA = new Vector3(a.x, roof.BaseY, a.z), footB = new Vector3(b.x, roof.BaseY, b.z);
            AddFace(_triangles[CoreKey], a, b, footB, footA, outward);
            List<int> roofTriangles = _triangles[Colour(point, roof.Level)];
            for (int i = 0; i < pieces; i++)
            {
                float uneven = CastleVisualStyle.EdgeVariant(point, lost, i + salt * pieces, 100) / 100f;
                Vector3 from = Vector3.Lerp(a, b, (float)i / pieces), to = Vector3.Lerp(a, b, (i + 1f) / pieces);
                Vector3 tip = Vector3.Lerp(Vector3.Lerp(from, to, 0.25f + 0.5f * uneven), gone,
                    _tuning.BrokenReach * (0.35f + 0.65f * uneven));
                AddFacing(roofTriangles, from, to, tip, Vector3.up);
                AddFacing(_triangles[TimberKey], from, to, tip, Vector3.down);
            }
        }

        // The plaster face of a gable, between its pitched edge and the top of the block.
        private void AddGableEnds(RoofObject roof)
        {
            var kit=_featureTimber!=null?_housePieces?.Invoke():null;
            foreach (Edge edge in _edges)
            {
                if (!edge.Gable || roof.Lost(edge.Inside)) continue;
                var indices=_triangles[4 + Colour(edge.Inside, roof.Level)];int start=indices.Count;
                if(kit!=null)
                {
                    Vector2 outward=Outward(edge),far=edge.B*2f-edge.A;
                    _gableCorners[0]=edge.A-outward;_gableCorners[1]=edge.A+outward;
                    _gableCorners[2]=far+outward;_gableCorners[3]=far-outward;
                    float riseA=RiseAt(edge.KeyA,edge.A),riseB=RiseAt(edge.KeyB,edge.B);
                    // Canonical side x=1,z=0..1 maps to the original gable A/B. Vary only the source
                    // sheet's height; the shared patch helper prunes collapsed roof-tip triangles and calls
                    // the existing wall fitter with its inverse-transpose normal transform.
                    DualCellMeshBuilder.AppendHousePatch(kit.SidePiece(0),_gableCorners,0,
                        v=>new Vector3(v.x,roof.BaseY+v.y*Mathf.LerpUnclamped(riseA,riseB,v.z),v.z),
                        _vertices,indices,_normals);
                    DualCellMeshBuilder.ActiveHouseAudit?.Record(-1,"gable",true,indices,start);
                    continue;
                }
                AddFace(_triangles[4 + Colour(edge.Inside, roof.Level)], At(edge.A, roof.BaseY + RiseAt(edge.KeyA, edge.A)),
                    At(edge.B, roof.BaseY + RiseAt(edge.KeyB, edge.B)), At(edge.B, roof.BaseY), At(edge.A, roof.BaseY),
                    At(Outward(edge), 0f));
                DualCellMeshBuilder.ActiveHouseAudit?.Record(-1,"gable",false,indices,start);
            }
        }

        // ---- Rim ----

        // A timber bar along the outline, standing out from the wall face so it never shares a plane with it. It is mitred where the
        // outline turns, and left out where something taller closes the roof's side.
        private void AddRim(RoofObject roof)
        {
            float size = _levelHeight * _tuning.RimDepth, lift = size * 0.35f;
            var startsAt = new Dictionary<long, int>(_edges.Count);
            var endsAt = new Dictionary<long, int>(_edges.Count);
            var drawn = new bool[_edges.Count];
            for (int i = 0; i < _edges.Count; i++)
            {
                Edge edge = _edges[i];
                drawn[i] = !roof.Lost(edge.Inside) && (edge.Outside < 0 || !IsSolidAt(edge.Outside, roof.BaseY));
                if (!drawn[i]) continue;
                startsAt[edge.KeyA] = i;
                endsAt[edge.KeyB] = i;
            }
            List<int> timber = _triangles[TimberKey];
            WallModule rim = _featureTimber != null ? RimBox(size) : null;
            for (int i = 0; i < _edges.Count; i++)
            {
                if (!drawn[i]) continue;
                Edge edge = _edges[i];
                Vector2 normal = Outward(edge);
                bool joinsA = endsAt.TryGetValue(edge.KeyA, out int before), joinsB = startsAt.TryGetValue(edge.KeyB, out int after);
                Vector3 offsetA = At(Mitre(normal, joinsA ? Outward(_edges[before]) : normal) * size, 0f);
                Vector3 offsetB = At(Mitre(normal, joinsB ? Outward(_edges[after]) : normal) * size, 0f);
                Vector3 a = At(edge.A, roof.BaseY + RiseAt(edge.KeyA, edge.A)), b = At(edge.B, roof.BaseY + RiseAt(edge.KeyB, edge.B));
                if (rim != null)
                {
                    AddBevelledRim(rim, timber, a, b, offsetA, offsetB, size, lift, joinsA, joinsB);
                    continue;
                }
                Vector3 up = Vector3.up * lift, down = Vector3.up * (size - lift), outward = At(normal, 0f);
                Vector3 outA = a + offsetA, outB = b + offsetB;
                AddFace(timber, a + up, b + up, outB + up, outA + up, Vector3.up);
                AddFace(timber, outA + up, outB + up, outB - down, outA - down, outward);
                AddFace(timber, a + up, b + up, b, a, -outward);
                AddFace(timber, a - down, b - down, outB - down, outA - down, Vector3.down);
                if (!joinsA) AddFace(timber, a + up, outA + up, outA - down, a - down, a - b);
                if (!joinsB) AddFace(timber, b + up, outB + up, outB - down, b - down, b - a);
            }
        }

        // Fit the shared authored box only once per source/section. Its flat ends allow adjacent bars to share
        // the original story-022 mitre plane instead of introducing a notch at every outline subdivision.
        private WallModule RimBox(float size)
        {
            if (ReferenceEquals(_rimSource, _featureTimber) && _rimSize == size && _rimBox != null) return _rimBox;
            var vertices = new List<Vector3>(); var normals = new List<Vector3>(); var triangles = new List<int>();
            DualCellMeshBuilder.AppendHouseBox(FeatureBox(), Vector3.zero, Vector2.right, 1f, size, size,
                vertices, triangles, normals, true);
            var useful = new List<int>();
            for (int t = 0; t < triangles.Count; t += 3)
                if (Vector3.Cross(vertices[triangles[t + 1]] - vertices[triangles[t]], vertices[triangles[t + 2]] - vertices[triangles[t]]).sqrMagnitude > 1e-16f)
                { useful.Add(triangles[t]); useful.Add(triangles[t + 1]); useful.Add(triangles[t + 2]); }
            _rimSource = _featureTimber; _rimSize = size;Array.Clear(_rimSections,0,_rimSections.Length);
            return _rimBox = CompactRoofPiece(vertices,normals,useful);
        }

        private WallModule RimSection(WallModule rim,bool joinsA,bool joinsB)
        {
            int slot=(joinsA?1:0)|(joinsB?2:0);
            if(_rimSections[slot]!=null)return _rimSections[slot];
            var triangles=new List<int>();
            for(int t=0;t<rim.Triangles.Length;t+=3)
            {
                int a=rim.Triangles[t],b=rim.Triangles[t+1],c=rim.Triangles[t+2];
                float xa=rim.Vertices[a].x,xb=rim.Vertices[b].x,xc=rim.Vertices[c].x;
                if(joinsA && xa>0f && xb>0f && xc>0f || joinsB && xa<0f && xb<0f && xc<0f)continue;
                triangles.Add(a);triangles.Add(b);triangles.Add(c);
            }
            return _rimSections[slot]=CompactRoofPiece(rim.Vertices,rim.Normals,triangles);
        }

        // Warp the cached section into the existing rim cage. Sloped eaves and mitres shear it, so normals use
        // the inverse transpose of that cage's Jacobian rather than a rotation of the authored box normal.
        private void AddBevelledRim(WallModule rim, List<int> triangles, Vector3 a, Vector3 b,
            Vector3 offsetA, Vector3 offsetB, float size, float lift, bool joinsA, bool joinsB)
        {
            var key=(a,b,offsetA,offsetB,size,lift,joinsA,joinsB);
            if(_fittedRims.TryGetValue(key,out var fitted))
            {AppendRoofPiece(fitted,Vector3.zero,triangles);return;}
            rim=RimSection(rim,joinsA,joinsB);
            int start = _vertices.Count, triangleStart=triangles.Count;
            Vector3 edgeDelta=b-a,offsetDelta=offsetB-offsetA;
            // RimBox fits width 1 with flatEnds: every section x is exactly +0.5 or -0.5, so
            // along is exactly 0 or 1. Retain the original lerp expressions at those endpoints.
            Vector3 pointAtA=Vector3.LerpUnclamped(a,b,0f),pointAtB=Vector3.LerpUnclamped(a,b,1f);
            Vector3 offsetAtA=Vector3.LerpUnclamped(offsetA,offsetB,0f),offsetAtB=Vector3.LerpUnclamped(offsetA,offsetB,1f);
            Vector3 jzAtA=offsetAtA/size,jzAtB=offsetAtB/size;
            for (int i = 0; i < rim.Vertices.Length; i++)
            {
                Vector3 local = rim.Vertices[i], normal = rim.Normals[i];
                bool atA=local.x>0f;
                float across = local.z / size + 0.5f;
                Vector3 offset=atA?offsetAtA:offsetAtB;
                _vertices.Add((atA?pointAtA:pointAtB) + offset * across + Vector3.up * (local.y + lift - size * 0.5f));
                Vector3 jx = -(edgeDelta + offsetDelta * across), jz = atA?jzAtA:jzAtB;
                Vector3 transformed = new Vector3(jz.z*normal.x-jz.z*jx.y*normal.y-jx.z*normal.z,
                    (jz.z*jx.x-jz.x*jx.z)*normal.y,
                    -jz.x*normal.x+jz.x*jx.y*normal.y+jx.x*normal.z);
                _normals.Add(transformed.normalized);
            }
            for (int t = 0; t < rim.Triangles.Length; t += 3)
            {
                int ia = rim.Triangles[t], ib = rim.Triangles[t + 1], ic = rim.Triangles[t + 2];
                triangles.Add(start + ia); triangles.Add(start + ib); triangles.Add(start + ic);
            }
            // A first-seen cage is fully built now but needs no retained fitted arrays. Promote only repeated
            // cages; this avoids allocating three arrays per edge on a newly painted footprint.
            if(_seenRims.Count>=4096){_seenRims.Clear();_fittedRims.Clear();}
            if(!_seenRims.Add(key))
            {
                var positions=new Vector3[_vertices.Count-start];var normals=new Vector3[positions.Length];
                _vertices.CopyTo(start,positions,0,positions.Length);_normals.CopyTo(start,normals,0,normals.Length);
                var indices=new int[triangles.Count-triangleStart];for(int i=0;i<indices.Length;i++)indices[i]=triangles[triangleStart+i]-start;
                _fittedRims[key]=new WallModule(positions,normals,indices);
            }
        }

        private WallModule FeatureBox()
        {
            if(_featureBox!=null)return _featureBox;
            return _featureBox=_featureTimber;
        }
        // Share identical position/normal pairs while preserving every authored normal discontinuity.
        // Traversing only indices also removes vertices unused after flattening the rim end rings.
        private static WallModule CompactRoofPiece(IReadOnlyList<Vector3> vertices,IReadOnlyList<Vector3> normals,IReadOnlyList<int> triangles)
        {
            var remap=new Dictionary<(Vector3 Position,Vector3 Normal),int>();
            var positions=new List<Vector3>();var directions=new List<Vector3>();var indices=new int[triangles.Count];
            for(int t=0;t<triangles.Count;t++)
            {
                int source=triangles[t];var key=(vertices[source],normals[source]);
                if(!remap.TryGetValue(key,out int index))
                {index=positions.Count;remap.Add(key,index);positions.Add(key.Item1);directions.Add(key.Item2);}
                indices[t]=index;
            }
            return new WallModule(positions.ToArray(),directions.ToArray(),indices);
        }

        private void AppendRoofPiece(WallModule piece,Vector3 centre,List<int> triangles)
        {
            int start=_vertices.Count;
            if(centre.Equals(Vector3.zero))_vertices.AddRange(piece.Vertices);
            else foreach(var p in piece.Vertices)_vertices.Add(new Vector3(p.x+centre.x,p.y+centre.y,p.z+centre.z));
            _normals.AddRange(piece.Normals);
            foreach(int index in piece.Triangles)triangles.Add(start+index);
        }
        private void AddChimneyBox(Vector3 centre,float width,float height,List<int> triangles)
        {
            var key=new Vector3(width,height,0f);
            if(!_chimneyBoxes.TryGetValue(key,out var box))
            {
                var v=new List<Vector3>();var n=new List<Vector3>();var t=new List<int>();
                DualCellMeshBuilder.AppendHouseBox(FeatureBox(),Vector3.zero,Vector2.right,width,width,height,v,t,n);
                box=new WallModule(v.ToArray(),n.ToArray(),t.ToArray());
                if(_chimneyBoxes.Count>=256)_chimneyBoxes.Clear();_chimneyBoxes[key]=box;
            }
            AppendRoofPiece(box,centre,triangles);
        }

        private static Vector2 Mitre(Vector2 normal, Vector2 other) =>
            (normal + other) / Mathf.Max(0.5f, 1f + Vector2.Dot(normal, other)); // a very sharp corner is blunted

        // Whether a block or column of the point stands above the height y.
        private bool IsSolidAt(int point, float y)
        {
            int level = Mathf.FloorToInt((y - GroundY(point)) / _levelHeight + 0.01f);
            if (level < 0) return true; // the ground itself is higher
            var at = new VertexAddress(point, level);
            return _state.Contains(at) || _state.IsColumn(at);
        }

        // ---- Valleys and chimneys ----

        // The darker strip from an inner corner of the eaves up to the ridge. It follows the mesh edge from the quad centre to the
        // footprint point across from the missing one, and goes on across full quads while the roof still climbs.
        private void AddValley(RoofObject roof, int quad, List<(Vector2 Start, Vector2 End)> valleys)
        {
            int[] ids = _grid.Quads[quad];
            int mask = Mask(ids), missing = 0;
            while (Has(mask, missing)) missing++;
            int corner = (missing + 2) % 4;
            Vector2 start = Centre(ids), end = _grid.Vertices[ids[corner]];
            AddValleyPiece(roof, quad, corner);
            for (int step = 0; step < 8; step++)
            {
                int point = ids[corner], nextQuad = -1;
                Vector2 position = _grid.Vertices[point], heading = (position - start).normalized;
                float best = 0.7f;
                foreach (int candidate in _state.Topology.GetVertexQuads(point))
                {
                    int[] corners = _grid.Quads[candidate];
                    if (Mask(corners) != 15) continue;
                    Vector2 centre = Centre(corners);
                    float along = Vector2.Dot((centre - position).normalized, heading);
                    if (along <= best || RiseAt(CentreKey(candidate, -1), centre) <= _pointRise[point] + 0.001f) continue;
                    best = along;
                    nextQuad = candidate;
                }
                if (nextQuad < 0) break;
                ids = _grid.Quads[nextQuad];
                corner = Array.IndexOf(ids, point);
                AddValleyPiece(roof, nextQuad, corner);
                end = Centre(ids);
                corner = (corner + 2) % 4;
                if (_pointRise[ids[corner]] <= RiseAt(CentreKey(nextQuad, -1), end) + 0.001f) break;
                AddValleyPiece(roof, nextQuad, corner);
                end = _grid.Vertices[ids[corner]];
            }
            valleys.Add((start, end));
        }

        // Between the quad centre and one of its points: half a strip on each side, lying in the roof plane of that side.
        private void AddValleyPiece(RoofObject roof, int quad, int corner)
        {
            int[] ids = _grid.Quads[quad];
            int id = ids[corner];
            if (roof.Lost(id)) return;
            Vector2 centre = Centre(ids), point = _grid.Vertices[id];
            float lift = _levelHeight * 0.008f;
            Vector3 c = At(centre, roof.BaseY + RiseAt(CentreKey(quad, -1), centre) + lift);
            Vector3 p = At(point, roof.BaseY + _pointRise[id] + lift);
            for (int side = 1; side <= 3; side += 2)
            {
                int other = ids[(corner + side) % 4];
                Vector2 mid = Mid(point, _grid.Vertices[other]);
                Vector3 m = At(mid, roof.BaseY + RiseAt(MidKey(id, other), mid) + lift);
                float reach = Mathf.Abs(Cross((point - centre).normalized, mid - centre));
                float share = reach > 0.0001f ? Mathf.Min(1f, _levelHeight * _tuning.ValleyWidth / reach) : 0f;
                AddFace(_triangles[8 + Colour(id, roof.Level)], c, p, Vector3.Lerp(p, m, share), Vector3.Lerp(c, m, share), Vector3.up);
            }
        }

        private int AddChimneys(RoofObject roof, List<(Vector2 Start, Vector2 End)> valleys)
        {
            if (_points.Count < 2) return 0;
            int count = Math.Max(1, _points.Count / Math.Max(2, _tuning.ChimneyPoints));
            var candidates = new List<int>(_points);
            candidates.Sort((a, b) =>
            {
                int compare = _pointRise[b].CompareTo(_pointRise[a]);
                return compare != 0 ? compare : a.CompareTo(b);
            });
            float peak = _pointRise[candidates[0]], width = _levelHeight * _tuning.ChimneyWidth;
            var chosen = new List<int>();
            bool IsClear(int candidate)
            {
                Vector2 p = _grid.Vertices[candidate];
                foreach (Edge edge in _edges)
                    if (SquaredDistance(p, edge.A, edge.B) < width * width * 2.25f) return false;
                foreach (var valley in valleys)
                    if (SquaredDistance(p, valley.Start, valley.End) < width * width * 4f) return false;
                foreach (int other in chosen)
                    if ((p - _grid.Vertices[other]).sqrMagnitude < width * width * 9f) return false;
                return true;
            }
            // High and clear first, then lower and clear; the last pass keeps the count on a roof with no clear point left.
            for (int pass = 0; pass < 3; pass++)
                foreach (int candidate in candidates)
                {
                    if (chosen.Count >= count) break;
                    if (chosen.Contains(candidate) ||
                        (pass == 0 && _pointRise[candidate] < peak * _tuning.ChimneyHighRoofFraction) ||
                        (pass < 2 && !IsClear(candidate))) continue;
                    chosen.Add(candidate);
                }
            List<int> triangles = _triangles[ChimneyKey];
            foreach (int point in chosen)
            {
                if (roof.Lost(point)) continue; // it fell with its part of the roof
                Vector2 p = _grid.Vertices[point];
                float surface = roof.BaseY + _pointRise[point];
                // From the centre to a corner of the shaft the roof falls by at most the pitch: start below that.
                float bottom = surface - Mathf.Min(_pointRise[point], width * 1.5f * _slope) - _levelHeight * 0.04f;
                if (_featureTimber != null)
                {
                    float top = surface + _levelHeight * _tuning.ChimneyHeight;
                    float capHeight = Mathf.Min(_tuning.ChimneyCapHeight, (top - bottom) * 0.5f);
                    float shaftTop = top - capHeight * 0.5f;
                    AddChimneyBox(new Vector3(p.x,(bottom+shaftTop)*0.5f,p.y),width*2f,shaftTop-bottom,triangles);
                    AddChimneyBox(new Vector3(p.x,top-capHeight*0.5f,p.y),width*2f*_tuning.ChimneyCapWidth,capHeight,triangles);
                    continue;
                }
                Vector3 a = new Vector3(p.x - width, bottom, p.y - width), b = new Vector3(p.x + width, bottom, p.y - width);
                Vector3 c = new Vector3(p.x + width, bottom, p.y + width), d = new Vector3(p.x - width, bottom, p.y + width);
                Vector3 up = Vector3.up * (surface + _levelHeight * _tuning.ChimneyHeight - bottom);
                AddFace(triangles, a, b, b + up, a + up, Vector3.back);
                AddFace(triangles, b, c, c + up, b + up, Vector3.right);
                AddFace(triangles, c, d, d + up, c + up, Vector3.forward);
                AddFace(triangles, d, a, a + up, d + up, Vector3.left);
                AddFace(triangles, a + up, b + up, c + up, d + up, Vector3.up);
            }
            return chosen.Count;
        }

        // ---- Mesh ----

        private int Colour(int point, int level)
        {
            _state.TryGetBlock(new VertexAddress(point, level), out BlockRecord block);
            return ((block.ColorIndex % 4) + 4) % 4;
        }

        // Wound clockwise as seen from the side it faces, with its own flat normal.
        private void AddTriangle(List<int> triangles, Vector3 a, Vector3 b, Vector3 c)
        {
            float ux = b.x - a.x, uy = b.y - a.y, uz = b.z - a.z, vx = c.x - a.x, vy = c.y - a.y, vz = c.z - a.z;
            float x = uy * vz - uz * vy, y = uz * vx - ux * vz, z = ux * vy - uy * vx;
            float length = (float)Math.Sqrt(x * x + y * y + z * z);
            if (length < 1e-9f) return;
            var normal = new Vector3(x / length, y / length, z / length);
            int start = _vertices.Count;
            _vertices.Add(a); _vertices.Add(b); _vertices.Add(c);
            _normals.Add(normal); _normals.Add(normal); _normals.Add(normal);
            triangles.Add(start); triangles.Add(start + 1); triangles.Add(start + 2);
        }

        private void AddFacing(List<int> triangles, Vector3 a, Vector3 b, Vector3 c, Vector3 facing)
        {
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), facing) >= 0f) AddTriangle(triangles, a, b, c);
            else AddTriangle(triangles, a, c, b);
        }

        // Four corners in order around one face.
        private void AddFace(List<int> triangles, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 facing)
        {
            AddFacing(triangles, a, b, c, facing);
            AddFacing(triangles, a, c, d, facing);
        }

        private void Upload(RoofObject roof)
        {
            int used = 0;
            foreach (List<int> triangles in _triangles)
                if (triangles.Count > 0) used++;
            var materials = new Material[used];
            var mesh = new Mesh { name = "House roof" };
            if (_vertices.Count > 65535) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(_vertices);
            mesh.SetNormals(_normals);
            mesh.subMeshCount = used;
            for (int key = 0, submesh = 0; key < KeyCount; key++)
            {
                if (_triangles[key].Count == 0) continue;
                mesh.SetTriangles(_triangles[key], submesh, false);
                materials[submesh++] = MaterialFor(key);
            }
            mesh.RecalculateBounds();
            roof.Mesh = mesh;
            // The uploaded CPU buffers are still available: retain their exact submesh-order stream without
            // reading it back through Unity's native mesh API.
            roof.OcclusionVertices=_vertices.ToArray();
            int indexCount=0;foreach(var indices in _triangles)indexCount+=indices.Count;
            roof.OcclusionTriangles=new int[indexCount];
            int indexStart=0;foreach(var indices in _triangles)
            {indices.CopyTo(roof.OcclusionTriangles,indexStart);indexStart+=indices.Count;}
            roof.OcclusionBounds=mesh.bounds;
            roof.Object = new GameObject("House roof");
            roof.Object.transform.SetParent(_parent, false);
            roof.Object.AddComponent<MeshFilter>().sharedMesh = mesh;
            roof.Object.AddComponent<MeshRenderer>().sharedMaterials = materials;
        }

        private Material MaterialFor(int key)
        {
            if (_materials[key] != null) return _materials[key];
            Color colour;
            if (key < 4) colour = CastleVisualStyle.Palette.Color(CastleVisualStyle.Palette.Roofs[key]);
            else if (key < 8) colour = CastleVisualStyle.Palette.Color(CastleVisualStyle.Palette.Plaster[key - 4]);
            else if (key < ChimneyKey)
            {
                colour = CastleVisualStyle.Palette.Color(CastleVisualStyle.Palette.Roofs[key - 8]) * _tuning.ValleyShade;
                colour.a = 1f;
            }
            else colour = CastleVisualStyle.Palette.Color(key == ChimneyKey ? CastleVisualStyle.Palette.KilnStoneLit :
                key == TimberKey ? CastleVisualStyle.Palette.Timber : CastleVisualStyle.Palette.KilnCore);
            return _materials[key] = new Material(_template) { name = "Dual house roof " + key, color = colour };
        }
    }
}
