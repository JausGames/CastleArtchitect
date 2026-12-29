using System;
using System.Collections.Generic;
using System.Linq;
using CastleArchitect.Building;
using CastleArchitect.Grid;
using CastleArchitect.View;
using UnityEngine;

namespace CastleArchitect.DualGrid
{
    /// <summary>Look of one corner shape: its base colour and how strongly the block's colour index tints it.</summary>
    [Serializable]
    public struct DualShapeLook
    {
        /// <summary>Base colour of the shape.</summary>
        public Color Color;

        /// <summary>0 keeps <see cref="Color"/>; 1 replaces it with the plaster variant of the block's colour index.</summary>
        [Range(0f, 1f)] public float ColorTint;

        /// <summary>Create a look from a palette hex value (no '#') and a tint strength.</summary>
        public DualShapeLook(string hex, float tint)
        {
            Color = CastleVisualStyle.Palette.Color(hex);
            ColorTint = tint;
        }
    }

    /// <summary>
    /// Designer-tunable look of <see cref="DualCastleView"/> (story 034): colours default to the art-bible palette in
    /// <c>CastleVisualStyle.Palette</c>.
    /// </summary>
    [Serializable]
    public sealed class DualCastleLook
    {
        /// <summary>Isolated blocks: terracotta, the tower-cap colour, so towers read apart from stone walls.</summary>
        public DualShapeLook Tower = new DualShapeLook(CastleVisualStyle.Palette.Terracotta, 0.3f);

        /// <summary>Surrounded blocks; the colour index picks the plaster variant outright.</summary>
        public DualShapeLook House = new DualShapeLook(CastleVisualStyle.Palette.Plaster[0], 1f);

        /// <summary>Lines, corners and junctions: deep kiln stone, darker than house plaster under top light.</summary>
        public DualShapeLook Wall = new DualShapeLook(CastleVisualStyle.Palette.KilnStoneDeep, 0.15f);

        /// <summary>Colour of the gate marker on the ground quarters of a gate point.</summary>
        public Color GateMarkerColor = CastleVisualStyle.Palette.Color(CastleVisualStyle.Palette.Timber);

        /// <summary>Height of the gate marker slab as a fraction of one level.</summary>
        [Range(0.02f, 0.5f)] public float GateMarkerHeight = 0.12f;

        /// <summary>Blocks over a gatehouse passage (story 017) draw as this one gate block: deep kiln stone, like a wall.</summary>
        public DualShapeLook Gatehouse = new DualShapeLook(CastleVisualStyle.Palette.KilnStoneDeep, 0.15f);

        /// <summary>How far the gatehouse block reaches past the wall faces front and back, as a fraction of the wall's half depth.</summary>
        [Range(0f, 1f)] public float GatehouseDepthOvershoot = 0.3f;

        /// <summary>How far the flat top stands above one level, as a fraction of a level, so it does not z-fight the wall tops it overlaps.</summary>
        [Range(0f, 0.1f)] public float GatehouseTopLift = 0.02f;

        /// <summary>Width of each side pier as a fraction of the opening between the wall stacks.</summary>
        [Range(0.05f, 0.4f)] public float PierWidth = 0.2f;

        /// <summary>Height where the arch starts, as a fraction of one level.</summary>
        [Range(0.1f, 0.8f)] public float ArchSpringHeight = 0.4f;

        /// <summary>Height of the arch crown, as a fraction of one level; below the flat top at one level.</summary>
        [Range(0.3f, 0.95f)] public float ArchCrownHeight = 0.8f;

        /// <summary>Segments of the arch curve.</summary>
        [Range(4, 24)] public int ArchSegments = 10;

        /// <summary>Where the timber door stands in the passage, from -1 (back face) to 1 (front face) as a fraction of the block's half depth.</summary>
        [Range(-1f, 1f)] public float DoorPosition = -0.3f;

        /// <summary>Where the portcullis stands, in the same terms: near the front face, with a gap before the door.</summary>
        [Range(-1f, 1f)] public float PortcullisPosition = 0.7f;

        /// <summary>
        /// Authored door-to-portcullis centre clearance as a fraction of one level. Unlike <see cref="DoorPosition"/>, which the
        /// procedural fallback keeps, this is a fixed model-space gap so deep and angled passages do not hide the timber at the rear.
        /// </summary>
        [Range(0.12f, 0.4f)] public float AuthoredDoorClearance = 0.15f;

        /// <summary>Iron of the portcullis (art bible 4.3 gate hardware, <c>#4A4744</c>).</summary>
        public Color PortcullisColor = CastleVisualStyle.Palette.Color("4A4744");

        /// <summary>Vertical iron bars across the portcullis.</summary>
        [Range(2, 12)] public int PortcullisUprights = 5;

        /// <summary>Horizontal iron bars across the portcullis.</summary>
        [Range(1, 8)] public int PortcullisCrossbars = 3;

        /// <summary>Thickness of every portcullis bar as a fraction of one level.</summary>
        [Range(0.01f, 0.2f)] public float PortcullisBarThickness = 0.05f;

        /// <summary>Stone of the plinths round the gatehouse towers' bases.</summary>
        public Color TowerFlareColor = CastleVisualStyle.Palette.Color(CastleVisualStyle.Palette.KilnStoneShade);

        /// <summary>How far a tower's plinth stands out from the tower's own footprint, as a scale about the tower's point (1 is flush).</summary>
        [Range(1f, 1.6f)] public float TowerFlareScale = 1.18f;

        /// <summary>Height of the plinth as a fraction of one level.</summary>
        [Range(0.05f, 1f)] public float TowerFlareHeight = 0.25f;

        /// <summary>Height of a battered base's flare (story 019) as a fraction of one level; its foot reach is the <c>batter_width</c> datum.</summary>
        [Range(0.1f, 1f)] public float BatterFlareHeight = 0.5f;

        /// <summary>Story 044: how far below the flare height an authored flare's ledge ends, so the wall's middle groove above stays open (world units).</summary>
        [Range(0f, 0.1f)] public float BatterLedgeDrop = 0.03f;

        /// <summary>Crenels (story 020) on each exposed half side of a walkway point, so a full side shows twice as many.</summary>
        [Range(1, 4)] public int CrenelsPerHalfSide = 1;

        /// <summary>Length of a crenel along the wall, as a fraction of its share of the side; the rest is the gap.</summary>
        [Range(0.2f, 0.9f)] public float CrenelWidth = 0.5f;

        /// <summary>Thickness of a crenel from the outer to the inner face, as a fraction of the wall's half depth.</summary>
        [Range(0.1f, 0.6f)] public float CrenelDepth = 0.3f;

        /// <summary>Height of a crenel above the walkway, as a fraction of one level.</summary>
        [Range(0.05f, 0.6f)] public float CrenelHeight = 0.28f;

        /// <summary>How far a crenel stands back from the wall face, as a fraction of the wall's half depth.</summary>
        [Range(0f, 0.3f)] public float CrenelInset = 0.04f;

        /// <summary>How far a crenel reaches down into the wall, as a fraction of one level, so it has no gap under it on an authored top with a recess.</summary>
        [Range(0f, 0.3f)] public float CrenelSink = 0.1f;

        /// <summary>Stone of the derived stairs and of the frames round the tower doors (story 020).</summary>
        public Color AccessStoneColor = CastleVisualStyle.Palette.Color(CastleVisualStyle.Palette.KilnStoneLit);

        /// <summary>Timber of the tower doors that open onto a walkway (story 020).</summary>
        public Color TowerDoorColor = CastleVisualStyle.Palette.Color(CastleVisualStyle.Palette.Timber);

        /// <summary>Width of a tower door, as a fraction of the tower face it stands in.</summary>
        [Range(0.1f, 0.8f)] public float TowerDoorWidth = 0.35f;

        /// <summary>Height of a tower door above the walkway, as a fraction of one level.</summary>
        [Range(0.2f, 0.9f)] public float TowerDoorHeight = 0.65f;

        /// <summary>Thickness of the stone round a tower door, as a fraction of one level.</summary>
        [Range(0.02f, 0.3f)] public float TowerDoorFrame = 0.14f;

        /// <summary>On an octagon tower (story 045): the largest share of its side that a door takes with its frame. On a narrow tower the frame gets thinner.</summary>
        [Range(0.5f, 1f)] public float TowerDoorSideShare = 0.85f;

        /// <summary>How far the frame stands out from the tower face, as a fraction of one level; the door itself stands out half as far.</summary>
        [Range(0.02f, 0.3f)] public float TowerDoorReach = 0.12f;

        /// <summary>Width of a stair, as a fraction of the shortest grid edge at its point. A stair of two or more flights puts them side by side in it.</summary>
        [Range(0.3f, 1f)] public float StairWidth = 0.8f;

        /// <summary>Steps of one flight; a flight climbs one level.</summary>
        [Range(2, 10)] public int StairSteps = 4;

        /// <summary>Length of the landing at each end of a flight, as a fraction of the stair's length.</summary>
        [Range(0.05f, 0.4f)] public float StairLanding = 0.2f;

        /// <summary>Depth of the masonry under a step or landing, as a fraction of one level, where the ground is not nearer.</summary>
        [Range(0.2f, 1f)] public float StairThickness = 1f;

        /// <summary>How far the top landing reaches into the wall, as a fraction of the stair's half length, so no gap shows on a skewed face.</summary>
        [Range(0f, 0.5f)] public float StairOverlap = 0.15f;

        /// <summary>How far the top landing stands above the walkway, as a fraction of one level, so it does not z-fight the wall top it overlaps.</summary>
        [Range(0f, 0.1f)] public float StairTopLift = 0.02f;

        /// <summary>Story 045: ground area of a tower, as a multiple of the area its grid point has (1: as much ground as a wall or house on that point).</summary>
        [Range(0.5f, 1.5f)] public float TowerSize = 1f;

        /// <summary>Story 045: the crown of a tower that a wall-walk reaches, its crenels included (they take their size from the Crenel settings above, as
        /// shares of a side and of the distance from the crown's middle to its sides).</summary>
        public DualShapeLook TowerCrown = new DualShapeLook(CastleVisualStyle.Palette.Terracotta, 0.3f);

        /// <summary>The roof of every other tower.</summary>
        public DualShapeLook TowerCone = new DualShapeLook(CastleVisualStyle.Palette.Terracotta, 0.3f);

        /// <summary>Height of a crown's floor over the top of its tower, as a fraction of one level.</summary>
        [Range(0.15f, 1f)] public float TowerCrownHeight = 0.3f;

        /// <summary>Height of a cone's tip over the top of its tower, as a fraction of one level.</summary>
        [Range(0.4f, 2f)] public float TowerConeHeight = 0.8f;

        /// <summary>Where a wall beside a tower stands on higher ground, its top can be level with the tower's: how far the joint's top falls
        /// toward the tower's middle, as a fraction of one level, so the two tops do not flicker.</summary>
        [Range(0.05f, 1f)] public float TowerNeckDip = 0.3f;

        /// <summary>Colour of the flat caps on the cut level of the cutaway view (story 025).</summary>
        public Color CutCapColor = CastleVisualStyle.Palette.Color(CastleVisualStyle.Palette.KilnStoneLit);

        /// <summary>Story 049: colour of the authored keep's stone (art bible 4.3, Kiln Stone body).</summary>
        public Color KeepStoneColor = CastleVisualStyle.Palette.Color(CastleVisualStyle.Palette.KilnStoneLit);

        /// <summary>Story 049: colour of the authored keep's roof (art bible 4.3, Verdigris is reserved for the keep's cap).</summary>
        public Color KeepRoofColor = CastleVisualStyle.Palette.Color(CastleVisualStyle.Palette.Verdigris);
    }

    /// <summary>
    /// Draws a <see cref="VertexCastleState"/> in the main game (story 034, <c>design/game-brief.md</c>): one child object
    /// per non-empty dual cell, built by <see cref="DualCellMeshBuilder"/> with one sub-mesh per distinct corner shape and
    /// colour present (tower, house, wall, keep), plus a gate marker on the ground quarters of gate points. Rebuilds only the
    /// cells named by <see cref="VertexCastleState.CellsChanged"/> and the cells re-tinted through
    /// <see cref="VertexCastleState.ShapesAffected"/>. A vertex's level 0 is drawn at its terrain ground level.
    /// Reachable walkways get crenels, and the towers and stairs that reach them their doors and steps (story 020).
    /// With <see cref="Cutaway"/> active (story 025) the cells above the cut level are hidden and those on it get flat caps.
    /// </summary>
    public sealed partial class DualCastleView : MonoBehaviour
    {
        [SerializeField] private DualCastleLook _look = new DualCastleLook();

        [SerializeField] private DualHouseRoofTuning _roofTuning = new DualHouseRoofTuning();

        [Tooltip("Authored wall modules (story 041), towers (story 045), and gatehouses (story 046); null draws them procedurally.")]
        [SerializeField] private DualWallModuleSet _wallModules;

        private sealed class CellObject
        {
            public GameObject Object;
            public MeshRenderer Renderer;
            public MeshFilter Filter;
            public Mesh Mesh;
            public CellInputs Inputs;
            // Story 050: how many indices (three to a triangle) each quarter of the cell drew, so the triangles of one block can be found again in the sub-meshes.
            public readonly int[] QuarterTriangles = new int[4];
        }

        // Story 044: everything that decides a cell's mesh and materials and can change after Bind. A cell whose inputs are what they
        // were when it was drawn is not drawn again. Corners, border sides, ground heights and the look are fixed once bound.
        private struct CellInputs : IEquatable<CellInputs>
        {
            public DualCellMask Mask;
            public ulong HouseIntervalStamp; // physical occupancy of shifted neighbouring storeys on terrain steps
            public bool CutLevel;
            public int HousesAbove, HousesBelow, HouseQuarters, WallQuarters, AboveWalls, BelowWalls; // bit q: drawn with wall pieces, here and one level up and down
            public int StoneQuarters, LedgeQuarters, StoneAbove, StoneBelow; // story 048: bit q: a full stone storey here; with another house storey above it; the house above, below is stone (a wall beside carries its course into it)
            public DualCellMeshBuilder.TowerQuarters Towers; // story 045: the towers drawn as columns, not by the cell, and their necks
            public int GateQuarters;                         // bit q: empty ground quarter of a gate, which gets the marker slab
            public int Key0, Key1, Key2, Key3;               // material key (shape and colour) of each occupied quarter

            public int Key(int quarter) => quarter == 0 ? Key0 : quarter == 1 ? Key1 : quarter == 2 ? Key2 : Key3;

            public bool Equals(CellInputs other) =>
                HouseIntervalStamp == other.HouseIntervalStamp && Mask.Here == other.Mask.Here && Mask.Above == other.Mask.Above && Mask.Below == other.Mask.Below && CutLevel == other.CutLevel &&
                StoneQuarters == other.StoneQuarters && LedgeQuarters == other.LedgeQuarters && StoneAbove == other.StoneAbove && StoneBelow == other.StoneBelow && HousesAbove == other.HousesAbove && HousesBelow == other.HousesBelow && HouseQuarters == other.HouseQuarters && WallQuarters == other.WallQuarters && AboveWalls == other.AboveWalls && BelowWalls == other.BelowWalls &&
                Towers.Equals(other.Towers) && GateQuarters == other.GateQuarters && Key0 == other.Key0 && Key1 == other.Key1 && Key2 == other.Key2 && Key3 == other.Key3;
        }

        private readonly List<Vector3> _houseTimberVertices=new List<Vector3>(),_houseTimberNormals=new List<Vector3>();
        private readonly List<int> _houseTimberTriangles = new List<int>();
        // Story 048: house styles (derived, never saved), the stone ledges of each cell and the stone lower halves of half-stone quarters.
        private Dictionary<VertexAddress, HouseStyle> _houseStyles = new Dictionary<VertexAddress, HouseStyle>();
        // Story 048 AC-10: the styles are recomputed after every edit into the spare dictionary, with reused scratch collections.
        private Dictionary<VertexAddress, HouseStyle> _houseStylesSpare = new Dictionary<VertexAddress, HouseStyle>();
        private readonly HouseStyleRule.Workspace _houseStyleWorkspace = new HouseStyleRule.Workspace();
        private bool _houseStylesChanged;
        private readonly List<Vector3> _houseLedgeVertices = new List<Vector3>(), _houseLedgeNormals = new List<Vector3>();
        private readonly List<int> _houseLedgeTriangles = new List<int>(), _houseStoneLower = new List<int>();
        private readonly SortedDictionary<DualCellAddress, WallModule> _houseLedgeCells =
            new SortedDictionary<DualCellAddress, WallModule>(Comparer<DualCellAddress>.Create((a, b) => a.QuadIndex != b.QuadIndex ? a.QuadIndex.CompareTo(b.QuadIndex) : a.Level.CompareTo(b.Level)));
        private readonly List<int> _mergedHouseLedgeTriangles = new List<int>();
        private const int StoneLowerKey = (int)CellShape.Wall << 8;

        private readonly SortedDictionary<DualCellAddress, WallModule> _houseTimberCells =
            new SortedDictionary<DualCellAddress, WallModule>(Comparer<DualCellAddress>.Create((a,b)=>a.QuadIndex!=b.QuadIndex?a.QuadIndex.CompareTo(b.QuadIndex):a.Level.CompareTo(b.Level)));
        private readonly List<Vector3> _mergedHouseTimberVertices=new List<Vector3>(),_mergedHouseTimberNormals=new List<Vector3>();
        private readonly List<int> _mergedHouseTimberTriangles=new List<int>();
        private GameObject _houseTimberObject;
        private Mesh _houseTimberMesh;
        private bool _houseTimberDirty;
        private DualCellMeshBuilder.HousePieceFitCache _houseFits;
        private WallModule _houseFitSource;
        // Posts depend on the horizontal silhouette; bands also read the block below. A cap-only edit above a house
        // must not rebuild identical attachments or upload the castle-wide timber batch again.
        private readonly Dictionary<DualCellAddress, (int Here, int Below, int Houses, WallModule Source, Vector3 Sizes, Vector4 Ground, int Styles)> _houseTimberInputs =
            new Dictionary<DualCellAddress, (int, int, int, WallModule, Vector3, Vector4, int)>();
        /// <summary>The merged house timber surface; one draw call for the whole castle, null when absent.</summary>
        public Mesh HouseTimberMesh => _houseTimberMesh;

        private const int GateKey = -1;
        private const int PortcullisKey = -2;
        private const int FlareKey = -3;
        private const int CutCapKey = -4;
        private const int AccessStoneKey = -5;
        private const int TowerDoorKey = -6;
        private const int CapShape = 0x100; // story 045: added to the TowerCap where other keys hold the CellShape

        // Story 017: the iron portcullis and flared tower bases of one gatehouse, drawn as a separate mesh around its point.
        private sealed class GatehouseObject
        {
            public GameObject Object;
            public Mesh Mesh;
            public GatewayFrame Frame;
        }

        /// <summary>The fitted ground-level stone frame, in grid coordinates, for damage and fit checks.</summary>
        public readonly struct GatewayFrame
        {
            public readonly Vector2 Centre, Along, Outward;
            public readonly float Reach, Depth, Radius, Height, Spring, RingWidth;
            public GatewayFrame(Vector2 centre, Vector2 along, Vector2 outward, float reach, float depth, float radius, float height,
                float spring = 0f, float ringWidth = 0.07f)
            { Centre = centre; Along = along; Outward = outward; Reach = reach; Depth = depth; Radius = radius; Height = height; Spring = spring; RingWidth = ringWidth; }
        }

        /// <summary>Get the actual authored gateway frame; absent for procedural or destroyed gateways.</summary>
        public bool TryGetGatewayFrame(int vertex, out GatewayFrame frame)
        {
            frame = default;
            if (_gatePieces == null || !_gatehouses.TryGetValue(vertex, out GatehouseObject gateway)) return false;
            frame = gateway.Frame;
            return true;
        }

        /// <summary>The current authored gateway surface in grid coordinates, for damage attached to its actual facets.</summary>
        public Mesh GatewaySurface(int vertex) => _gatePieces != null && _gatehouses.TryGetValue(vertex, out GatehouseObject gateway) ? gateway.Mesh : null;

        /// <summary>Whether a grid-local point lies in an authored gateway's stone, for neighbouring damage attachment.</summary>
        public bool ContainsGatewayStone(Vector3 point)
        {
            if (_gatePieces == null) return false;
            foreach (KeyValuePair<int, GatehouseObject> entry in _gatehouses)
            {
                GatewayFrame frame = entry.Value.Frame;
                Vector2 flat = new Vector2(point.x, point.z) - frame.Centre;
                float x = Mathf.Abs(Vector2.Dot(flat, frame.Along)), z = Mathf.Abs(Vector2.Dot(flat, frame.Outward));
                float y = point.y - GroundLevel(entry.Key) * _grid.TerrainLevelHeight;
                if (y < 0f || y > frame.Height || x > frame.Reach) continue;
                float spring = _look.ArchSpringHeight * _levelHeight;
                float radial = y <= spring ? x : Mathf.Sqrt(x * x + (y - spring) * (y - spring));
                if (radial < frame.Radius) continue;
                if (z <= frame.Depth || (radial <= frame.Radius + _gatePieces.RingWidth && z <= frame.Depth + 0.03f)) return true;
            }
            return false;
        }

        private readonly Dictionary<int, GatehouseObject> _gatehouses = new Dictionary<int, GatehouseObject>();
        private readonly HashSet<int> _pendingGatehouses = new HashSet<int>();
        private readonly HashSet<int> _siegeGateways = new HashSet<int>(); // the classified set frozen only while Test runs
        private bool _gateBuildLook = true;
        private bool _gatewaysFrozen;
        // Story 019: the sloped flare round the foot of each battered point, one small mesh per point in the point's own material.
        private readonly Dictionary<int, GatehouseObject> _batters = new Dictionary<int, GatehouseObject>();
        private readonly HashSet<int> _pendingBatters = new HashSet<int>();
        private readonly List<int> _batterNeighbours = new List<int>(); // story 044: scratch for the points round pending flares
        private readonly List<int> _batterTriangles = new List<int>();
        // Story 045: the octagon column of each point with tower blocks, one mesh per point with one sub-mesh per material.
        private readonly Dictionary<int, GatehouseObject> _towers = new Dictionary<int, GatehouseObject>();
        private readonly HashSet<int> _pendingTowers = new HashSet<int>();
        private readonly Dictionary<int, (int Level, TowerPiece Foot, TowerPiece Head, int Key, TowerCap Cap)[]> _drawnTowerBlocks =
            new Dictionary<int, (int, TowerPiece, TowerPiece, int, TowerCap)[]>(); // what each column in _towers shows
        private readonly List<(int Level, TowerPiece Foot, TowerPiece Head, int Key, TowerCap Cap)> _towerBlocks =
            new List<(int, TowerPiece, TowerPiece, int, TowerCap)>();
        private DualTowerPieceSet _towerPieces; // null while towers are drawn procedurally; read at the start of every redraw
        private DualGatePieceSet _gatePieces; // null while gatehouses use their story-017 procedural mesh
        // The shape of each block and column, worked out once per redraw: a cell asks for its corners' shapes on three levels, and a shape
        // reads all the neighbours of a whole stack. Index: point * LevelCap + level; valid where the stamp is the running one.
        private CellShape[] _shapes;
        private int[] _shapeStamps;
        private int _shapeStamp;
        private readonly List<DualCellAddress> _rebuiltCells = new List<DualCellAddress>(); // the cells really redrawn since the last ClearRebuiltCells

        /// <summary>The cells whose meshes were really redrawn since <see cref="ClearRebuiltCells"/> (an unchanged cell is skipped): the check of story 048 AC-6 reads it.</summary>
        internal IReadOnlyList<DualCellAddress> RebuiltCells => _rebuiltCells;

        /// <summary>Whether <see cref="RebuiltCells"/> is filled (off in play: nothing grows).</summary>
        internal bool TrackRebuiltCells;

        /// <summary>Forget the redrawn cells counted so far.</summary>
        internal void ClearRebuiltCells() => _rebuiltCells.Clear();

        private bool _houseStylesKnown; // the styles have been derived at least once since Bind: a view bound in a wave derives them once
        private byte[] _styleGrid; // the house styles by point and level: 0 none, else 1 + the style
        private bool[] _steps; // per quad, see OnStep; the ground never changes
        // Story 020: what the access rule adds at a point, one small mesh each: the crenels of a walkway and the tower doors that
        // open onto it, or the stair on a ground point.
        private readonly Dictionary<int, GatehouseObject> _accessObjects = new Dictionary<int, GatehouseObject>();
        private readonly HashSet<int> _pendingAccess = new HashSet<int>();
        private readonly List<int> _crenelTriangles = new List<int>();
        private readonly List<int> _towerDoorTriangles = new List<int>();
        private readonly List<int> _accessStoneTriangles = new List<int>();
        private readonly Vector3[] _prism = new Vector3[4];
        // Story 044: one normal per vertex of _decoVertices (zero for a procedural one, whose normal is recalculated), the cage the
        // next piece is fitted to, its height planes, and the plane positions it is built from (scratch, so an edit allocates nothing).
        private readonly List<Vector3> _decoNormals = new List<Vector3>();
        private readonly Vector2[] _cage = new Vector2[9];
        private readonly float[] _cageHeights = new float[3];
        private readonly float[] _spanX = new float[4], _spanZ = new float[3];
        private readonly bool[] _crenelled = new bool[4];
        private AccessMap _drawnAccess;
        private readonly List<Vector3> _decoVertices = new List<Vector3>();
        private readonly List<int> _ironTriangles = new List<int>();
        private readonly List<int> _flareTriangles = new List<int>();
        private readonly List<int> _blockTriangles = new List<int>();
        private readonly List<int> _doorTriangles = new List<int>();
        private readonly List<int> _gatehouseTopTriangles = new List<int>();
        private readonly List<Vector2> _footprint = new List<Vector2>();

        private readonly Dictionary<DualCellAddress, CellObject> _cells = new Dictionary<DualCellAddress, CellObject>();
        private readonly Dictionary<int, Material> _materials = new Dictionary<int, Material>();
        private readonly HashSet<DualCellAddress> _pending = new HashSet<DualCellAddress>();
        private readonly HashSet<int> _roofDirtyPoints = new HashSet<int>();
        private readonly List<Vector3> _vertices = new List<Vector3>();
        private readonly List<int>[] _quarterTriangles =
            { new List<int>(), new List<int>(), new List<int>(), new List<int>() };
        private readonly List<int>[] _markerTriangleLists = new List<int>[4];
        private readonly List<Vector3> _normals = new List<Vector3>();
        private readonly List<Vector3> _meshNormals = new List<Vector3>();
        private readonly List<int> _markerTriangles = new List<int>();
        private readonly List<int> _markerLists = new List<int>();
        private readonly List<int> _capTriangles = new List<int>();
        private readonly List<int> _bucketKeys = new List<int>();
        private readonly List<List<int>> _bucketTriangles = new List<List<int>>();
        private readonly Vector2[] _corners = new Vector2[4];
        private readonly float[] _ground = new float[4];
        private GridData _grid;
        private int[] _pointGroundLevels;
        // Terrain belongs to the immutable bound GridData/QuadTopology. A new board/load binds a new cache.
        private int GroundLevel(int point)=>_pointGroundLevels[point];
        private VertexCastleState _state;
        private Material _blockTemplate;
        private Material _keepMaterial;
        private float _levelHeight;
        private int _drawnCut = int.MaxValue;
        private DualHouseRoofView _houseRoofs;
        private DualHouseOpeningView _houseOpenings;
        /// <summary>Derived facade plan, including explicit blank reasons.</summary>
        public IReadOnlyList<HouseFacade> HouseFacades=>_houseOpenings?.Faces ?? Array.Empty<HouseFacade>();
        /// <summary>Two globally batched opening surfaces, for full-rebuild validation.</summary>
        public Mesh HouseOpeningTimberMesh=>_houseOpenings?.TimberMesh;
        /// <summary>Dark or emissive window inset surface.</summary>
        public Mesh HouseWindowMesh=>_houseOpenings?.GlassMesh;
        /// <summary>Whether the current window material is lit for Test.</summary>
        /// <summary>Actual opening rebuild stage costs, in milliseconds.</summary>
        public string HouseOpeningTimings=>_houseOpenings?.Timings;
        public bool HouseWindowsLit=>_houseOpenings!=null && _houseOpenings.Lit;
        /// <summary>Use the same phase, glow material and derived decor reservations as torches.</summary>
        public void SetHouseLook(Material glow,CastleArchitect.Siege.SiegeLookSettings.DecorLook look,Func<DecorSet> frozenDecor,bool lit)
        {
            _houseOpenings?.SetTorchEmission(glow);_houseOpenings?.Configure(glow,look,frozenDecor,lit);
            _houseOpenings?.Rebuild(_wallModules?.Houses,Cutaway.HiddenAbove,true);
        }

        /// <summary>The cutaway view's state (story 025). View only: it never changes the castle.</summary>
        public CutawayState Cutaway { get; } = new CutawayState();

        /// <summary>The material of the cut level's flat caps; available once bound.</summary>
        public Material CutCapMaterial => MaterialFor(CutCapKey);

        /// <summary>
        /// Set the look-only gate state (story 046): raised portcullises in Build, down in Test/Review. Test alone freezes gateway
        /// membership so siege damage cannot grow a new arch; Review and Build derive gateways live while the player edits.
        /// </summary>
        public void SetGateLook(bool raised, bool freezeGateways)
        {
            if (_state == null || (_gateBuildLook == raised && _gatewaysFrozen == freezeGateways)) return;
            _gateBuildLook = raised;
            _gatewaysFrozen = freezeGateways;
            _siegeGateways.Clear();
            if (freezeGateways)
            {
                // Classifications, not the render cache, are the rule source. This includes a valid gateway even if its previous draw
                // was cut away or awaiting a refresh when Test began.
                for (int vertex = 0; vertex < _state.Topology.VertexCount; vertex++)
                    if (VertexClassifier.IsGateway(_state.Classify(new VertexAddress(vertex, 0)))) _siegeGateways.Add(vertex);
            }
            for (int vertex = 0; vertex < _state.Topology.VertexCount; vertex++) _pendingGatehouses.Add(vertex);
            RebuildPending();
        }

        /// <summary>
        /// Count rule-derived gateways and how many still use procedural/missing geometry (story 046 validation). In Test,
        /// gateways not present at wave start are intentionally omitted and do not count as procedural leftovers.
        /// </summary>
        public (int Gateways, int Procedural) CountGatewayGeometry()
        {
            int gateways = 0, procedural = 0;
            for (int vertex = 0; vertex < _state.Topology.VertexCount; vertex++)
            {
                CellShape shape = ShapeOf(new VertexAddress(vertex, 0));
                if (!VertexClassifier.IsGateway(shape)) continue;
                if (_gatewaysFrozen && !_siegeGateways.Contains(vertex)) continue;
                gateways++;
                if (!_gatehouses.ContainsKey(vertex) || _gatePieces == null) procedural++;
            }
            return (gateways, procedural);
        }

        /// <summary>Demo/validation facts for one drawn gateway's door and iron submeshes.</summary>
        public bool TryGetGatewayGeometry(int vertex, out int doorTriangles, out Bounds doorBounds,
            out int ironTriangles, out Bounds ironBounds)
        {
            doorTriangles = ironTriangles = 0;
            doorBounds = ironBounds = default;
            if (!_gatehouses.TryGetValue(vertex, out GatehouseObject gateway)) return false;
            Mesh mesh = gateway.Mesh;
            bool Read(int subMesh, out int triangleCount, out Bounds bounds)
            {
                int[] indices = mesh.GetTriangles(subMesh);
                triangleCount = indices.Length / 3;
                bounds = default;
                if (indices.Length == 0) return false;
                Vector3[] vertices = mesh.vertices;
                bounds = new Bounds(vertices[indices[0]], Vector3.zero);
                for (int i = 1; i < indices.Length; i++) bounds.Encapsulate(vertices[indices[i]]);
                return true;
            }
            bool door = Read(3, out doorTriangles, out doorBounds);
            bool iron = Read(0, out ironTriangles, out ironBounds);
            return door && iron;
        }

        /// <summary>The height of the roof surface above the top of a block that carries a roof (story 022); false when it carries none.</summary>
        public bool TryGetRoofRise(VertexAddress block, out float rise)
        {
            rise = 0f;
            return _houseRoofs != null && _houseRoofs.TryGetRise(block, out rise);
        }

        /// <summary>
        /// How high the cap drawn on a block stands over the block's top (story 045): the floor of a crown, the tip of a cone, 0 where none is
        /// drawn: the cutaway takes the caps of its own level and above.
        /// </summary>
        public float TowerCapRise(VertexAddress block) => _towerPieces == null || block.Level >= Cutaway.HiddenAbove ? 0f : RiseOf(CapOn(block));

        /// <summary>
        /// Story 049: how high the highest point of the cap on a tower's top block stands over the block's top, the cutaway ignored: a crown's
        /// crenel tops or a cone's tip; 0 without a cap or a modelled tower. The keep's flagpole rises above it.
        /// </summary>
        public float TowerCapTop(VertexAddress block)
        {
            if (!TryGetTowerShape(block, out TowerShape shape)) return 0f;
            return shape.Cap == TowerCap.Crown ? shape.CapRise + shape.CrenelSize.y : shape.CapRise;
        }

        private float RiseOf(TowerCap cap) =>
            cap == TowerCap.Crown ? _look.TowerCrownHeight * _levelHeight : cap == TowerCap.Cone ? _look.TowerConeHeight * _levelHeight : 0f;

        // The cap of a block's tower, cut or not. A house that lost its neighbours in a siege is a tower, but its broken roof still stands on it.
        private TowerCap CapOn(VertexAddress block) =>
            _houseRoofs != null && _houseRoofs.IsUnderRuin(block.VertexIndex, block.Level) ? TowerCap.None : _state.TowerCapAt(block);

        /// <summary>
        /// The shape of the octagon tower whose highest block is <paramref name="top"/>, as it looks without the cutaway (story 045); false when
        /// that block is no tower or towers are drawn procedurally.
        /// </summary>
        public bool TryGetTowerShape(VertexAddress top, out TowerShape shape)
        {
            shape = default;
            if (_towerPieces == null || !_state.Contains(top) || _state.Classify(top) != CellShape.Tower) return false;
            int vertex = top.VertexIndex, foot = top.Level;
            while (foot > 0 && _state.Classify(new VertexAddress(vertex, foot - 1)) == CellShape.Tower) foot--;
            TowerShaft shaft = TowerShaft.At(_grid, _state.Topology, vertex, _look.TowerSize);
            float start = foot * _levelHeight, reach = shaft.Apothem;
            if (foot == 0 && _state.IsBattered(vertex))
            {
                start = _look.BatterFlareHeight * _levelHeight - _look.BatterLedgeDrop;
                reach += TowerBaseStep(shaft, vertex, _state.Batter.Width * 0.5f);
            }
            else if (foot == 0 && HasPlinth(vertex))
            {
                start = _look.TowerFlareHeight * _levelHeight;
                reach *= _look.TowerFlareScale;
            }

            TowerCap cap = CapOn(top);
            TowerHalf crown = _towerPieces.GetPiece(TowerPiece.Crown), cone = _towerPieces.GetPiece(TowerPiece.Cone);
            float apothem = cap == TowerCap.Crown ? crown.ApothemOn(shaft) : cap == TowerCap.Cone ? cone.ApothemOn(shaft) : shaft.Apothem;
            bool crenels = cap == TowerCap.Crown;
            shape = new TowerShape(shaft, cap, RiseOf(cap), apothem, cap == TowerCap.Cone ? cone.EdgeHeightOn(shaft) : 0f,
                crenels ? apothem * (1f - _look.CrenelInset - _look.CrenelDepth * 0.5f) : 0f,
                crenels ? new Vector3(apothem * _look.CrenelDepth, _look.CrenelHeight * _levelHeight,
                    2f * apothem * Mathf.Tan(Mathf.PI / TowerShaft.Sides) * _look.CrenelWidth) : Vector3.zero, start, reach);
            return true;
        }

        /// <summary>The bare octagon of a tower that stood at a ground point and fell (story 045); false when towers are drawn procedurally.</summary>
        public bool TryGetFallenTowerShape(int vertex, out TowerShape shape)
        {
            shape = default;
            if (_towerPieces == null) return false;
            TowerShaft shaft = TowerShaft.At(_grid, _state.Topology, vertex, _look.TowerSize);
            shape = new TowerShape(shaft, TowerCap.None, 0f, shaft.Apothem, 0f, 0f, Vector3.zero, 0f, shaft.Apothem);
            return true;
        }

        // How far the foot of a battered tower stands out from its shaft: on average as far as the flares of the walls.
        private float TowerBaseStep(TowerShaft shaft, int vertex, float unitReach)
        {
            int[] neighbours = _state.Topology.GetVertexNeighbors(vertex);
            float step = 0f;
            foreach (int neighbour in neighbours) step += (_grid.Vertices[neighbour] - shaft.Centre).magnitude * unitReach / neighbours.Length;
            return step;
        }

        private bool HasPlinth(int tower)
        {
            foreach (int gate in _gatehouses.Keys)
                if (VertexClassifier.TryGetGatehouse(_state, new VertexAddress(gate, 0), out _, out _, out int a, out int b) && (a == tower || b == tower)) return true;
            return false;
        }

        /// <summary>Elapsed time of the last pending-cell and roof redraw, for same-scene stroke comparisons.</summary>
        public double LastRedrawMilliseconds { get; private set; }

        /// <summary>
        /// Start following <paramref name="state"/> and draw what it already holds. The view becomes a child of
        /// <paramref name="gridTransform"/> with an identity transform, so meshes are in grid-local space like the ground.
        /// </summary>
        /// <param name="palette">Source of the keep material and the building material copied for tinted shapes.</param>
        public void Bind(GridData grid, VertexCastleState state, BlockPalette palette, float levelHeight,
            Transform gridTransform)
        {
            _houseTimberCells.Clear();_houseLedgeCells.Clear();_houseTimberInputs.Clear();_houseTimberDirty=true;_houseStyles.Clear();_houseStylesKnown=false;if(_styleGrid!=null)Array.Clear(_styleGrid,0,_styleGrid.Length);
            _houseFits=new DualCellMeshBuilder.HousePieceFitCache(grid,levelHeight);_houseFitSource=null;
            if(_houseTimberMesh!=null) Destroy(_houseTimberMesh);
            if(_houseTimberObject!=null) Destroy(_houseTimberObject);
            _houseTimberMesh=null;_houseTimberObject=null;
            for (int i = 0; i < _markerTriangleLists.Length; i++) _markerTriangleLists[i] = _markerTriangles;
            _grid = grid;
            _state = state;
            _pointGroundLevels=new int[grid.Vertices.Count];
            for(int point=0;point<_pointGroundLevels.Length;point++)_pointGroundLevels[point]=state.GroundLevel(point);
            _levelHeight = levelHeight;
            _shapeStamp=1;
            _keepCellsVertex = -1; // story 049: a new board has no keep cells drawn yet
            _keepDirty = true;
            _shapes = new CellShape[grid.Vertices.Count * state.LevelCap];
            _shapeStamps = new int[_shapes.Length];
            _styleGrid = new byte[_shapes.Length];
            _steps = new bool[grid.Quads.Count];
            for (int quad = 0; quad < _steps.Length; quad++)
                _steps[quad] = Array.Exists(grid.Quads[quad], corner => state.GroundLevel(corner) != state.GroundLevel(grid.Quads[quad][0]));
            _keepMaterial = palette.Keep.Material;
            foreach (BlockDefinition definition in palette.Definitions)
                if (!definition.IsKeep) { _blockTemplate = definition.Material; break; }
            transform.SetParent(gridTransform, false);
            _houseRoofs = new DualHouseRoofView(grid, state, transform, _blockTemplate, _roofTuning, levelHeight, ShapeOf, () => _wallModules?.Houses);
            _houseOpenings?.Dispose();
            _houseOpenings=new DualHouseOpeningView(grid,state,transform,MaterialFor(TowerDoorKey),MaterialFor(PortcullisKey),
                levelHeight,_houseRoofs,_roofTuning.MaxRise*levelHeight,ShapeOf,MaterialFor(StoneLowerKey));
            _houseOpenings.StyleOf = StyleAt;
            _state.ShapesAffected += OnShapesAffected;
            _state.CellsChanged += OnCellsChanged;
            Cutaway.Changed += OnCutawayChanged;
            _drawnCut = Cutaway.HiddenAbove;

            foreach (KeyValuePair<VertexAddress, BlockRecord> block in _state.Blocks)
                foreach (int quad in _state.Topology.GetVertexQuads(block.Key.VertexIndex))
                    _pending.Add(new DualCellAddress(quad, block.Key.Level));
            foreach (VertexAddress column in _state.Columns)
                foreach (int quad in _state.Topology.GetVertexQuads(column.VertexIndex))
                    for (int level = column.Level - 1; level <= column.Level + 1; level++)
                        if (level >= 0) _pending.Add(new DualCellAddress(quad, level));
            foreach (KeyValuePair<VertexAddress, BlockRecord> block in _state.Blocks)
            {
                _pendingTowers.Add(block.Key.VertexIndex);
                if (block.Key.Level == 0) _pendingBatters.Add(block.Key.VertexIndex);
                foreach (int neighbor in _state.Topology.GetVertexNeighbors(block.Key.VertexIndex))
                    _pendingGatehouses.Add(neighbor); // a gatehouse point is next to a wall point
            }
            AddPendingAccess();
            RebuildPending();
        }

        private void OnDestroy()
        {
            Cutaway.Changed -= OnCutawayChanged;
            if (_state != null)
            {
                _state.ShapesAffected -= OnShapesAffected;
                _state.CellsChanged -= OnCellsChanged;
            }
            foreach (CellObject cell in _cells.Values) Destroy(cell.Mesh);
            foreach (GatehouseObject gatehouse in _gatehouses.Values) Destroy(gatehouse.Mesh);
            foreach (GatehouseObject flare in _batters.Values) Destroy(flare.Mesh);
            foreach (GatehouseObject access in _accessObjects.Values) Destroy(access.Mesh);
            foreach (GatehouseObject tower in _towers.Values) Destroy(tower.Mesh);
            if (_keepObject != null) Destroy(_keepObject.Mesh);
            _houseRoofs?.Dispose();
            _houseOpenings?.Dispose();
            _houseFits?.Clear();
            if(_houseTimberMesh != null) Destroy(_houseTimberMesh);
            if(_houseTimberObject != null) Destroy(_houseTimberObject);
            foreach (Material material in _materials.Values)
                if (material != _keepMaterial) Destroy(material); // the keep material is the palette's shared asset
        }

        // Re-tint: the cells around each vertex whose shape may have changed, at level 0 (gate markers) and at every
        // level that holds a block there. The cells of CellsChanged follow in the same batch.
        private void OnShapesAffected(IReadOnlyList<int> vertices)
        {
            foreach (int vertex in vertices)
            {
                Array.Clear(_shapeStamps,vertex*_state.LevelCap,_state.LevelCap);
                _roofDirtyPoints.Add(vertex);
                _pendingGatehouses.Add(vertex);
                _pendingAccess.Add(vertex); // crenels and doors read their point's top and the neighbours at its level
                _pendingTowers.Add(vertex);
                _pendingBatters.Add(vertex); // a flare reads its point's stack and the emptiness and gates of its neighbours
                foreach (int quad in _state.Topology.GetVertexQuads(vertex))
                {
                    AddPendingStep(quad);
                    _pending.Add(new DualCellAddress(quad, 0));
                    for (int level = 1; level < _state.LevelCap; level++)
                    {
                        var solid = new VertexAddress(vertex, level);
                        if (_state.Contains(solid) || _state.IsColumn(solid)) // a pier's top piece reads the shape of the block above it
                            _pending.Add(new DualCellAddress(quad, level));
                    }
                }
            }
        }

        private void OnCellsChanged(IReadOnlyList<DualCellAddress> cells)
        {
            foreach (DualCellAddress address in cells)
                foreach(int point in _grid.Quads[address.QuadIndex])Array.Clear(_shapeStamps,point*_state.LevelCap,_state.LevelCap);
            foreach (DualCellAddress address in cells)
            {
                _pending.Add(address);
                AddPendingStep(address.QuadIndex);
                NoteKeepCell(address);
                // A flare reads its neighbours' columns, and a column change names cells but no affected vertices (story 019).
                foreach (int corner in _grid.Quads[address.QuadIndex])
                {
                    _roofDirtyPoints.Add(corner);
                    if (address.Level == 0) _pendingBatters.Add(corner);
                    _pendingAccess.Add(corner); // crenels read their neighbours' columns
                    _pendingTowers.Add(corner); // a tower reads what stands right above and below it
                }
            }
            // An edit at one end of a run can make all of it reachable or not: its crenels come or go together (story 020).
            if (_drawnAccess != _state.Access)
                foreach (AccessRun run in _state.Access.Runs)
                    foreach (int walkway in run.Walkways)
                        if (_drawnAccess.HasCrenels(walkway) != run.Reachable) _pendingAccess.Add(walkway);
            // The same edit can give a far tower its first door or take its last, and the end of a siege lets every cap follow the rule
            // again. RefreshTower leaves a tower alone whose blocks and cap are what they were.
            _pendingTowers.UnionWith(_drawnTowerBlocks.Keys);
            RebuildPending();
        }

        // Only the cells on the old and the new cut level change shape (they gain or lose their caps); the rest show or hide.
        private void OnCutawayChanged()
        {
            int cut = Cutaway.HiddenAbove;
            if (cut == _drawnCut) return;
            _houseTimberDirty=true;
            _keepDirty = true;
            foreach (KeyValuePair<DualCellAddress, CellObject> cell in _cells)
            {
                int level = cell.Key.Level;
                cell.Value.Renderer.enabled = level <= cut;
                // The level under a cut level sees its wall-piece neighbour above change (story 043).
                if (level == cut || level == _drawnCut || level == cut - 1 || level == _drawnCut - 1) _pending.Add(cell.Key);
                else if (OnStep(cell.Key.QuadIndex)) _pending.Add(cell.Key); // a tower beside it can cross the cut on another level
            }
            // A cell inside a solid mass has no faces and so no object until the cut gives it a cap: queue it from the castle.
            foreach (KeyValuePair<VertexAddress, BlockRecord> block in _state.Blocks)
            {
                AddPendingCap(block.Key, cut);
                _pendingTowers.Add(block.Key.VertexIndex); // a tower column ends under the cut level
            }
            foreach (VertexAddress column in _state.Columns) AddPendingCap(column, cut);
            if (cut == 0 || _drawnCut == 0) // a gatehouse stands on level 0
                foreach (int vertex in _gatehouses.Keys) _pendingGatehouses.Add(vertex);
            AddPendingAccess();
            _drawnCut = cut;
            RebuildPending();
        }

        private void AddPendingCap(VertexAddress solid, int cut)
        {
            if (solid.Level != cut) return;
            foreach (int quad in _state.Topology.GetVertexQuads(solid.VertexIndex))
                _pending.Add(new DualCellAddress(quad, cut));
        }

        // Every point that crenels, a door or a stair can stand on.
        private void AddPendingAccess()
        {
            foreach (AccessRun run in _state.Access.Runs) _pendingAccess.UnionWith(run.Walkways);
            foreach (AccessStair stair in _state.Stairs) _pendingAccess.Add(stair.Point);
        }

        /// <summary>Last actual redraw stage timings, queried only by performance diagnostics.</summary>
        public string HouseRedrawTimings {get;private set;}
        private void RebuildPending()
        {
            var redrawClock = System.Diagnostics.Stopwatch.StartNew();
            double cellsMs=0,accessMs=0,roofsMs=0,timberMs=0;
            _towerPieces = _wallModules != null ? _wallModules.Towers : null;
            _gatePieces = _wallModules != null ? _wallModules.Gates : null;
            WallModule houseFitSource=_wallModules?.Houses?.Timber;
            if(!ReferenceEquals(houseFitSource,_houseFitSource)){_houseFits?.Clear();_houseFitSource=houseFitSource;}
            RefreshHouseStyles();
            QueueKeepCells();
            foreach (DualCellAddress address in _pending) Rebuild(address);
            _pending.Clear();
            cellsMs=redrawClock.Elapsed.TotalMilliseconds;
            // A point under a broken roof can turn into a Wall or a Tower, but shows the roof and no crenels or cap: all change together (stories 022, 045).
            int roofPoints = _roofDirtyPoints.Count;
            _houseRoofs?.UpdateRuins(_roofDirtyPoints);
            if (_roofDirtyPoints.Count != roofPoints)
            {
                _pendingAccess.UnionWith(_roofDirtyPoints);
                _pendingTowers.UnionWith(_roofDirtyPoints);
            }
            if (_towerPieces != null || _drawnTowerBlocks.Count > 0)
                foreach (int vertex in _pendingTowers) RefreshTower(vertex);
            // Story 045: a plinth also reads what else lies beside its tower: water, or another gateway.
            foreach (int gate in _gatehouses.Keys)
                if (VertexClassifier.TryGetGatehouse(_state, new VertexAddress(gate, 0), out _, out _, out int towerA, out int towerB) &&
                    (_pendingTowers.Contains(towerA) || _pendingTowers.Contains(towerB))) _pendingGatehouses.Add(gate);
            _pendingTowers.Clear();
            foreach (int vertex in _pendingGatehouses) RefreshGateway(vertex);
            _pendingGatehouses.Clear();
            // Story 049: after the gateways, as the keep's door faces the nearest one.
            NoteKeepDoorGate();
            if (_keepDirty) RefreshKeep();
            // Story 044: a flare piece also reads whether the points across its quads flare (a side runs on or ends), so they redraw too.
            DualWallDetailSet details = _wallModules != null ? _wallModules.Details : null;
            if (details != null && details.HasFlares)
            {
                _batterNeighbours.Clear();
                foreach (int vertex in _pendingBatters)
                    foreach (int quad in _state.Topology.GetVertexQuads(vertex))
                        _batterNeighbours.AddRange(_grid.Quads[quad]);
                _pendingBatters.UnionWith(_batterNeighbours);
            }
            foreach (int vertex in _pendingBatters) RefreshBatter(vertex);
            _pendingBatters.Clear();
            foreach (int vertex in _pendingAccess) RefreshAccess(vertex);
            _pendingAccess.Clear();
            accessMs=redrawClock.Elapsed.TotalMilliseconds-cellsMs;
            long roofStart=System.Diagnostics.Stopwatch.GetTimestamp();
            _houseRoofs?.Rebuild(Cutaway.HiddenAbove, _roofDirtyPoints);
            roofsMs=(System.Diagnostics.Stopwatch.GetTimestamp()-roofStart)*1000.0/System.Diagnostics.Stopwatch.Frequency;
            _houseOpenings?.Rebuild(_wallModules?.Houses,Cutaway.HiddenAbove,_roofDirtyPoints.Count>0 || _houseStylesChanged);
            _houseStylesChanged=false;
            if(_houseOpenings!=null && Array.IndexOf(Environment.GetCommandLineArgs(),"--house-roof-demo")>=0)
            {
                Debug.Log($"[house-openings] faces={HouseFacades.Count} windows={HouseFacades.Count(f=>f.Kind=="window"||f.Kind=="shuttered")} doors={HouseFacades.Count(f=>f.Kind=="door")} blank={HouseFacades.Count(f=>f.Kind=="blank")}");
                foreach(var face in HouseFacades)Debug.Log($"[house-face] group={face.Group} point={face.Point} level={face.Level} floor={face.Floor:F3} width={face.Width:F3} {face.Kind}: {face.Reason} walkway={face.Walkway}");
            }
            _roofDirtyPoints.Clear();
            _drawnAccess = _state.Access;
            long timberStart=System.Diagnostics.Stopwatch.GetTimestamp();RebuildHouseTimber();
            timberMs=(System.Diagnostics.Stopwatch.GetTimestamp()-timberStart)*1000.0/System.Diagnostics.Stopwatch.Frequency;
            redrawClock.Stop();
            HouseRedrawTimings=$"cells={cellsMs:F4} access={accessMs:F4} roofs={roofsMs:F4} timber={timberMs:F4} {_houseRoofs?.FeatureTimings}";
            LastRedrawMilliseconds = redrawClock.Elapsed.TotalMilliseconds;
        }

        // Draws, updates or removes what the access rule adds at a point (story 020). The cutaway hides crenels from their own
        // level down, as it does everything above the caps of the cut level; a door goes with the tower block it stands in, and
        // a stair ends at the cut.
        private void RefreshAccess(int vertex)
        {
            _decoVertices.Clear();
            _decoNormals.Clear();
            _crenelTriangles.Clear();
            _towerDoorTriangles.Clear();
            _accessStoneTriangles.Clear();
            int crenelKey = 0;
            if (_state.TryGetStair(vertex, out AccessStair stair)) AddStair(stair);
            else if (_state.Access.TryGetRun(vertex, out AccessRun run))
            {
                var top = new VertexAddress(vertex, run.Level);
                _state.TryGetBlock(top, out BlockRecord record);
                crenelKey = ((int)DrawnShape(top) << 8) | record.ColorIndex;
                if (run.Reachable && run.Level < Cutaway.HiddenAbove &&
                    (_houseRoofs == null || !_houseRoofs.IsUnderRuin(vertex, run.Level))) AddCrenels(top);
                foreach (AccessDoor door in run.Doors)
                    if (door.Walkway == vertex) AddTowerDoor(door, run.Level);
            }

            _accessObjects.TryGetValue(vertex, out GatehouseObject access);
            if (_decoVertices.Count == 0)
            {
                if (access == null) return;
                Destroy(access.Object);
                Destroy(access.Mesh);
                _accessObjects.Remove(vertex);
                return;
            }
            if (access == null)
            {
                var child = new GameObject();
                child.transform.SetParent(transform, false);
                access = new GatehouseObject { Object = child, Mesh = new Mesh { name = "Wall-walk access" } };
                child.AddComponent<MeshFilter>().sharedMesh = access.Mesh;
                child.AddComponent<MeshRenderer>();
                _accessObjects.Add(vertex, access);
            }
            access.Object.name = "Wall-walk access " + vertex;
            access.Mesh.Clear();
            access.Mesh.SetVertices(_decoVertices);
            access.Mesh.subMeshCount = 3;
            access.Mesh.SetTriangles(_crenelTriangles, 0, false);
            access.Mesh.SetTriangles(_towerDoorTriangles, 1, false);
            access.Mesh.SetTriangles(_accessStoneTriangles, 2, false);
            SetNormals(access.Mesh, _decoVertices.Count, _decoNormals);
            access.Mesh.RecalculateBounds();
            access.Object.GetComponent<MeshRenderer>().sharedMaterials =
                new[] { MaterialFor(crenelKey), MaterialFor(TowerDoorKey), MaterialFor(AccessStoneKey) };
        }

        // Crenels along each exposed edge of a walkway: the half-midlines toward a neighbour with nothing solid at that level,
        // and the grid border. Built per quad in unit coordinates, so they follow the wall faces on skewed quads.
        // The four sides of the point's quarter, in order round it: the border side from the point to the next edge midpoint, the side
        // toward the next neighbour from there to the quad centre, the one toward the previous neighbour, and the other border side.
        private void AddCrenels(VertexAddress top)
        {
            float y = GroundLevel(top.VertexIndex) * _grid.TerrainLevelHeight + (top.Level + 1) * _levelHeight;
            foreach (int quad in _state.Topology.GetVertexQuads(top.VertexIndex))
            {
                int[] corners = _grid.Quads[quad];
                int corner = Array.IndexOf(corners, top.VertexIndex), next = (corner + 1) % 4, previous = (corner + 3) % 4;
                for (int i = 0; i < 4; i++) _corners[i] = _grid.Vertices[corners[i]];
                Vector2 point = QuadMath.UnitCorner(corner);
                Vector2 midNext = QuadMath.UnitEdgeMidpoint(corner), midPrevious = QuadMath.UnitEdgeMidpoint(previous);
                _crenelled[0] = _state.Topology.GetNeighbor(quad, corner) < 0;
                _crenelled[1] = IsCrenelled(top, corners[next]);
                _crenelled[2] = IsCrenelled(top, corners[previous]);
                _crenelled[3] = _state.Topology.GetNeighbor(quad, previous) < 0;
                DualWallDetailSet details = _wallModules != null ? _wallModules.Details : null;
                if (details != null && details.HasCrenels)
                {
                    AddCrenelPieces(details, point, midNext - point, midPrevious - point, y);
                    continue;
                }
                if (_crenelled[1]) AddCrenelLine(midNext, QuadMath.UnitCentre, point - midNext, y);
                if (_crenelled[2]) AddCrenelLine(midPrevious, QuadMath.UnitCentre, point - midPrevious, y);
                if (_crenelled[0]) AddCrenelLine(point, midNext, midPrevious - point, y);
                if (_crenelled[3]) AddCrenelLine(point, midPrevious, midNext - point, y);
            }
        }

        // Story 044: the crenels of one quarter from authored pieces, where AddCrenelLine would put its boxes. Where two sides with
        // crenels meet, one corner piece takes the place of the two boxes that would overlap there, and reaches as far along both sides
        // as they did. `toNext` and `toPrevious` are the quarter's edges from its point, in unit coordinates of the quad in _corners.
        private void AddCrenelPieces(DualWallDetailSet details, Vector2 point, Vector2 toNext, Vector2 toPrevious, float y)
        {
            int count = _look.CrenelsPerHalfSide;
            float outer = _look.CrenelInset, inner = _look.CrenelInset + _look.CrenelDepth;
            _cageHeights[0] = y - _look.CrenelSink * _levelHeight;
            _cageHeights[1] = y + _look.CrenelHeight * _levelHeight;
            for (int side = 0; side < 4; side++)
            {
                if (!_crenelled[side]) continue;
                bool cornerBefore = _crenelled[(side + 3) % 4], cornerAfter = _crenelled[(side + 1) % 4];
                // Corner `side` is where this side starts. Both directions lead away from it along its two sides.
                Vector2 corner = QuarterCorner(side), along = QuarterCorner(side + 1) - corner, across = QuarterCorner(side + 3) - corner;

                // A piece on `planes` x planes (_spanX) and as many z planes (_spanZ).
                void Piece(WallDetail detail, int planes)
                {
                    for (int row = 0; row < planes; row++)
                        for (int column = 0; column < planes; column++)
                        {
                            Vector2 local = corner + along * _spanX[column] + across * _spanZ[row];
                            _cage[column + row * planes] = QuadMath.Bilinear(_corners, point + toNext * local.x + toPrevious * local.y);
                        }
                    details.GetPiece(detail).Append(_cage, _cageHeights, _decoVertices, _decoNormals, _crenelTriangles);
                }

                float From(int i) => (i + 0.5f - _look.CrenelWidth * 0.5f) / count;
                float To(int i) => (i + 0.5f + _look.CrenelWidth * 0.5f) / count;
                _spanZ[0] = outer;
                _spanZ[1] = inner;
                for (int i = cornerBefore ? 1 : 0; i < (cornerAfter ? count - 1 : count); i++)
                {
                    _spanX[0] = From(i);
                    _spanX[1] = To(i);
                    Piece(WallDetail.Crenel, 2);
                }
                if (!cornerBefore) continue;

                // A side with a corner at both ends and a single crenel (a wall that ends on the grid border) has no room for two legs:
                // its corners get none along it, so each is the other side's crenel carried on to the corner.
                bool legAlong = count > 1 || !cornerAfter, legAcross = count > 1 || !_crenelled[(side + 2) % 4];
                float end = To(0);
                _spanX[0] = outer;
                if (legAlong && legAcross)
                {
                    _spanX[1] = _spanZ[1] = inner;
                    _spanX[2] = _spanZ[2] = end;
                    Piece(WallDetail.CrenelCorner, 3);
                }
                else
                {
                    _spanX[1] = legAlong ? end : inner;
                    _spanZ[1] = legAcross ? end : inner;
                    Piece(WallDetail.Crenel, 2);
                }
            }
        }

        // The corners of a quarter in order round it, with the point at the origin, the next edge midpoint at x = 1 and the previous one at y = 1.
        private static Vector2 QuarterCorner(int index) => QuadMath.UnitCorner(index % 4);

        // Nothing solid stands beside the walkway there, and no stair lands on that side. A gatehouse is not a block, but its
        // flat top carries the walkway on over the passage.
        private bool IsCrenelled(VertexAddress top, int neighbor)
        {
            var beside = new VertexAddress(neighbor, top.Level);
            CellShape shape = _state.Classify(beside);
            bool besideGateway = _gatePieces != null ? VertexClassifier.IsGateway(shape) : shape == CellShape.Gatehouse;
            return !_state.Contains(beside) && !_state.IsColumn(beside) &&
                !_state.IsStairLanding(top.VertexIndex, neighbor) && !besideGateway;
        }

        // Evenly spaced crenels on the line from `start` to `end`; `inward` reaches from the line across the wall's half depth
        // (all in unit coordinates of the quad held in _corners). `y` is the height of the walkway.
        private void AddCrenelLine(Vector2 start, Vector2 end, Vector2 inward, float y)
        {
            int count = _look.CrenelsPerHalfSide;
            Vector2 outer = inward * _look.CrenelInset, inner = inward * (_look.CrenelInset + _look.CrenelDepth);
            float bottom = y - _look.CrenelSink * _levelHeight, height = (_look.CrenelSink + _look.CrenelHeight) * _levelHeight;
            for (int i = 0; i < count; i++)
            {
                Vector2 from = Vector2.Lerp(start, end, (i + 0.5f - _look.CrenelWidth * 0.5f) / count);
                Vector2 to = Vector2.Lerp(start, end, (i + 0.5f + _look.CrenelWidth * 0.5f) / count);
                _prism[0] = BatterPoint(from + outer, bottom);
                _prism[1] = BatterPoint(to + outer, bottom);
                _prism[2] = BatterPoint(to + inner, bottom);
                _prism[3] = BatterPoint(from + inner, bottom);
                Vector3 centre = (_prism[0] + _prism[1] + _prism[2] + _prism[3]) * 0.25f, up = Vector3.up * height;
                for (int side = 0; side < 4; side++)
                {
                    Vector3 a = _prism[side], b = _prism[(side + 1) % 4];
                    AddQuad(_crenelTriangles, a, b, b + up, a + up, (a + b) * 0.5f - centre);
                }
                AddQuad(_crenelTriangles, _prism[0] + up, _prism[1] + up, _prism[2] + up, _prism[3] + up, Vector3.up);
            }
        }

        // A timber door in a stone frame on the tower face toward the walkway, standing on the walkway. On a terrace step the
        // tower can end level with the walkway: then there is no face to stand in and nothing is drawn.
        private void AddTowerDoor(AccessDoor door, int level)
        {
            int floor = GroundLevel(door.Walkway) + level + 1;
            var block = new VertexAddress(door.Tower, floor - GroundLevel(door.Tower));
            if (!_state.Contains(block) || block.Level > Cutaway.HiddenAbove) return;

            // A column's face is the side of the octagon nearest the walkway (story 045); no two neighbours share one (CheckDoorSides). A procedural face runs through the middle of the edge to the centre of the quad on each side of it (one on the grid border).
            Vector2 tower = _grid.Vertices[door.Tower], walkway = _grid.Vertices[door.Walkway], middle = (tower + walkway) * 0.5f;
            Vector2 firstEnd = middle, lastEnd = middle;
            int sides = 0;
            float room = float.PositiveInfinity; // for half a door with its frame
            bool column = IsColumnTower(block);
            if (column)
            {
                TowerShaft shaft = TowerShaft.At(_grid, _state.Topology, door.Tower, _look.TowerSize);
                room = shaft.SideLength * 0.5f * _look.TowerDoorSideShare;
                Vector2 facing = shaft.NormalToward(walkway - tower), halfSide = new Vector2(-facing.y, facing.x) * (shaft.SideLength * 0.5f);
                middle = shaft.Centre + facing * shaft.Apothem;
                firstEnd = middle - halfSide;
                lastEnd = middle + halfSide;
            }
            foreach (int quad in _state.Topology.GetVertexQuads(door.Tower))
            {
                if (column) break;
                int[] corners = _grid.Quads[quad];
                if (Array.IndexOf(corners, door.Walkway) < 0) continue;
                for (int i = 0; i < 4; i++) _corners[i] = _grid.Vertices[corners[i]];
                if (sides++ == 0) firstEnd = QuadMath.Bilinear(_corners, QuadMath.UnitCentre);
                else lastEnd = QuadMath.Bilinear(_corners, QuadMath.UnitCentre);
            }
            if (sides == 1) middle = (firstEnd + lastEnd) * 0.5f;
            Vector2 face = lastEnd - firstEnd, along = face.normalized;
            Vector3 u = new Vector3(along.x, 0f, along.y), n = new Vector3(-along.y, 0f, along.x);
            // On an octagon the door takes at most that share of the room for door and frame, so that a frame is left at any setting.
            float half = Mathf.Min(face.magnitude * _look.TowerDoorWidth * 0.5f, room * _look.TowerDoorSideShare), height = _look.TowerDoorHeight * _levelHeight;
            float frame = Mathf.Min(_look.TowerDoorFrame * _levelHeight, room - half), reach = _look.TowerDoorReach * _levelHeight;
            var sill = new Vector3(middle.x, GroundLevel(door.Walkway) * _grid.TerrainLevelHeight + (level + 1) * _levelHeight, middle.y);
            DualWallDetailSet details = _wallModules != null ? _wallModules.Details : null;
            if (details != null && details.HasDoors)
            {
                // Story 044: the frame and the door stand straight along the chord, as the boxes do. The face bends at the edge midpoint,
                // so both reach as far behind and in front of the chord through `middle` as the face strays from it under the frame.
                Vector2 normal = new Vector2(-along.y, along.x);
                if (Vector2.Dot(normal, walkway - tower) < 0f) normal = -normal;
                float FaceOffset(float at) => Vector2.Dot((at < 0f ? middle - firstEnd : lastEnd - middle).normalized * at, normal);
                float behind = Mathf.Min(0f, Mathf.Min(FaceOffset(-half - frame), FaceOffset(half + frame)));
                float ahead = Mathf.Max(0f, Mathf.Max(FaceOffset(-half - frame), FaceOffset(half + frame)));
                _spanX[0] = -half - frame;
                _spanX[1] = -half;
                _spanX[2] = half;
                _spanX[3] = half + frame;
                StraightCage(middle, along, normal, behind - reach, ahead + reach);
                _cageHeights[0] = sill.y;
                _cageHeights[1] = sill.y + height;
                _cageHeights[2] = sill.y + height + frame;
                details.GetPiece(WallDetail.DoorFrame).Append(_cage, _cageHeights, _decoVertices, _decoNormals, _accessStoneTriangles);
                for (int plane = 0; plane < 4; plane++) _spanX[plane] = half * (2f * plane / 3f - 1f); // the door's planks, equally wide
                StraightCage(middle, along, normal, behind - reach * 0.5f, ahead + reach * 0.5f);
                details.GetPiece(WallDetail.Door).Append(_cage, _cageHeights, _decoVertices, _decoNormals, _towerDoorTriangles);
                return;
            }
            Vector3 up = Vector3.up * (height * 0.5f);
            AddBox(_towerDoorTriangles, sill + up, u * half, up, n * (reach * 0.5f));
            for (int side = -1; side <= 1; side += 2)
                AddBox(_accessStoneTriangles, sill + up + u * (side * (half + frame * 0.5f)), u * (frame * 0.5f), up, n * reach);
            AddBox(_accessStoneTriangles, sill + Vector3.up * (height + frame * 0.5f), u * (half + frame),
                Vector3.up * (frame * 0.5f), n * reach);
        }

        // Story 044: a straight door piece's cage. x plane i stands _spanX[i] along `along` from `middle`; z plane 0 lies `back` along
        // `normal` (toward the walkway; negative: into the tower) and z plane 1 at `front`.
        private void StraightCage(Vector2 middle, Vector2 along, Vector2 normal, float back, float front)
        {
            for (int x = 0; x < 4; x++)
            {
                Vector2 at = middle + along * _spanX[x];
                _cage[x] = at + normal * back;
                _cage[x + 4] = at + normal * front;
            }
        }

        // A stair on its ground point, against the face of the wall point it climbs to: one flight per level between a landing
        // at the wall and one at the far side. Flights turn back on each other in two lanes, so any height fits on one point; a
        // single flight takes the full width. The last flight always climbs toward the wall.
        private void AddStair(AccessStair stair)
        {
            Vector2 point = _grid.Vertices[stair.Point], toWall = (_grid.Vertices[stair.Wall] - point) * 0.5f;
            float half = toWall.magnitude, shortest = float.PositiveInfinity;
            foreach (int next in _state.Topology.GetVertexNeighbors(stair.Point))
                shortest = Mathf.Min(shortest, Vector2.Distance(point, _grid.Vertices[next]));
            float width = shortest * 0.5f * _look.StairWidth, flightEnd = half * (1f - 2f * _look.StairLanding);
            Vector3 u = new Vector3(toWall.x, 0f, toWall.y) / half, n = new Vector3(-u.z, 0f, u.x);
            var foot = new Vector3(point.x, GroundLevel(stair.Point) * _grid.TerrainLevelHeight, point.y);
            float cut = Cutaway.HiddenAbove == int.MaxValue ? float.PositiveInfinity : (Cutaway.HiddenAbove + 1) * _levelHeight;
            DualWallDetailSet details = _wallModules != null ? _wallModules.Details : null;
            bool pieces = details != null && details.HasStairs;

            // A block of masonry from `from` to `to` along the stair and `left` to `right` across it, its top at height `top`: a step
            // or landing piece (story 044) whose front is at `from`, or a box where the cutaway slices it.
            void Block(WallDetail kind, float from, float to, float left, float right, float top)
            {
                float bottom = Mathf.Max(0f, top - _look.StairThickness * _levelHeight);
                if (bottom >= cut) return;
                if (pieces && top <= cut)
                {
                    for (int x = 0; x < 2; x++)
                        for (int z = 0; z < 2; z++)
                        {
                            Vector3 at = foot + u * (x == 0 ? from : to) + n * (z == 0 ? left : right);
                            _cage[x + z * 2] = new Vector2(at.x, at.z);
                        }
                    _cageHeights[0] = foot.y + bottom;
                    _cageHeights[1] = foot.y + top;
                    details.GetPiece(kind).Append(_cage, _cageHeights, _decoVertices, _decoNormals, _accessStoneTriangles);
                    return;
                }
                top = Mathf.Min(top, cut);
                AddBox(_accessStoneTriangles, foot + u * ((from + to) * 0.5f) + n * ((left + right) * 0.5f) +
                    Vector3.up * ((bottom + top) * 0.5f), u * (Mathf.Abs(to - from) * 0.5f), Vector3.up * ((top - bottom) * 0.5f),
                    n * ((right - left) * 0.5f));
            }

            for (int flight = 0; flight < stair.Rise; flight++)
            {
                bool last = flight == stair.Rise - 1;
                float direction = (stair.Rise - 1 - flight) % 2 == 0 ? 1f : -1f;
                float left = stair.Rise > 1 && flight % 2 == 1 ? 0f : -width, right = stair.Rise > 1 && flight % 2 == 0 ? 0f : width;
                for (int step = 0; step < _look.StairSteps; step++)
                    Block(WallDetail.Step, direction * Mathf.Lerp(-flightEnd, flightEnd, (float)step / _look.StairSteps),
                        direction * Mathf.Lerp(-flightEnd, flightEnd, (step + 1f) / _look.StairSteps), left, right,
                        (flight + (step + 1f) / (_look.StairSteps + 1f)) * _levelHeight);
                Block(WallDetail.Landing, direction * flightEnd, direction * half * (last ? 1f + _look.StairOverlap : 1f), -width, width,
                    (flight + 1f + (last ? _look.StairTopLift : 0f)) * _levelHeight);
            }
        }

        // Story 044: the flare sides of `vertex` in the quad with `corners`: whether it flares toward its next and previous corner, and
        // whether each of those sides runs on at the quad centre (into its outer corner, or into the flare of the point beside it).
        private void FlareSides(int vertex, int[] corners, BatterSettings batter, out bool toNext, out bool toPrevious, out bool nextRunsOn,
            out bool previousRunsOn)
        {
            int corner = Array.IndexOf(corners, vertex);
            int next = corners[(corner + 1) % 4], previous = corners[(corner + 3) % 4], opposite = corners[(corner + 2) % 4];
            // The foot of a tower follows its octagon (story 045), so no side of a wall runs on into it: it is finished there.
            bool RunsOnInto(int from, int toward) => BatterRule.FlaresToward(_state, from, toward, batter) && !HasTowerBase(from);
            toNext = BatterRule.FlaresToward(_state, vertex, next, batter);
            toPrevious = BatterRule.FlaresToward(_state, vertex, previous, batter);
            nextRunsOn = toNext && (toPrevious || RunsOnInto(previous, opposite) || RunsOnInto(opposite, next));
            previousRunsOn = toPrevious && (toNext || RunsOnInto(next, opposite) || RunsOnInto(opposite, previous));
        }

        // Whether the battered base of a point is the authored foot of an octagon tower (story 045).
        private bool HasTowerBase(int vertex) => _towerPieces != null && _wallModules.Details != null && _wallModules.Details.HasFlares &&
            IsTower(new VertexAddress(vertex, 0));

        // The foot of a battered tower: level all round its octagon, as high and, on average, as wide as the flares of the walls (`batter_width`
        // of half the way to the neighbouring points). It has no slope toward water and gateways, as BatterRule.FlaresToward has none; into a
        // block, a pier or a stair beside the tower it simply runs.
        private void AddTowerBase(int vertex, float bottom, float top, float unitReach)
        {
            TowerShaft shaft = TowerShaft.At(_grid, _state.Topology, vertex, _look.TowerSize);
            var splay = new TowerSplay { LedgeShare = _wallModules.Details.FlareLedgeShare, StepOut = TowerBaseStep(shaft, vertex, unitReach) };
            foreach (int neighbour in _state.Topology.GetVertexNeighbors(vertex))
                if (_state.IsWater(neighbour) || VertexClassifier.IsGateway(ShapeOf(new VertexAddress(neighbour, 0)))) splay.ClosedSides |= SidesToward(shaft, neighbour);
            _towerPieces.GetPiece(TowerPiece.Base).Append(shaft, bottom, top, _decoVertices, _decoNormals, _batterTriangles, splay);
        }

        // The sides of a tower's octagon (one bit each) that face a neighbouring point: the nearest one, and the two beside that, whose feet
        // reach round in front of it.
        private int SidesToward(TowerShaft shaft, int neighbour)
        {
            int sides = 0, side = shaft.SideToward(_grid.Vertices[neighbour] - shaft.Centre);
            for (int i = side + TowerShaft.Sides - 1; i <= side + TowerShaft.Sides + 1; i++) sides |= 1 << i % TowerShaft.Sides;
            return sides;
        }

        // The sides of an octagon whose foot line, `reach` from the axis, would stand in or before the opening between the piers of `gate`.
        private int SidesInPassage(TowerShaft shaft, float reach, int gate)
        {
            VertexClassifier.TryGetGateWalls(_state, gate, out int wallA, out int wallB);
            Vector2 start = (_grid.Vertices[gate] + _grid.Vertices[wallA]) * 0.5f, end = (_grid.Vertices[gate] + _grid.Vertices[wallB]) * 0.5f;
            Vector2 along = (end - start).normalized, centre = (start + end) * 0.5f;
            float opening = (end - start).magnitude * (0.5f - _look.PierWidth), half = reach * Mathf.Tan(Mathf.PI / TowerShaft.Sides);
            int sides = 0;
            for (int side = 0; side < TowerShaft.Sides; side++)
            {
                Vector2 normal = shaft.Normal(side), toCorner = new Vector2(-normal.y, normal.x) * half, middle = shaft.Centre + normal * reach - centre;
                float first = Vector2.Dot(middle - toCorner, along), last = Vector2.Dot(middle + toCorner, along);
                if (Mathf.Min(first, last) < opening && Mathf.Max(first, last) > -opening) sides |= 1 << side;
            }
            return sides;
        }

        // Draws, updates or removes the flare of the ground point (story 019). Each exposed level-0 side of a battered point
        // slopes from the wall face at the top of the flare down to a foot reaching `batter_width` into the empty quarter.
        // Built per quad in unit coordinates: the sides are the half-midlines from an edge midpoint to the quad centre, and a
        // side's foot is that line moved along the shared grid edge toward the empty neighbour. Two quads sharing an edge give
        // the same foot on it, so flares join along a run; where a side ends against something else it is closed by a small
        // end face (hidden inside any flare or wall that continues), an outer corner by a corner cone.
        private void RefreshBatter(int vertex)
        {
            _batters.TryGetValue(vertex, out GatehouseObject flare);
            _decoVertices.Clear();
            _decoNormals.Clear();
            _batterTriangles.Clear();
            if (_state.IsBattered(vertex))
            {
                BatterSettings batter = _state.Batter;
                float groundY = GroundLevel(vertex) * _grid.TerrainLevelHeight;
                float height = _look.BatterFlareHeight * _levelHeight;
                float reach = batter.Width * 0.5f; // the empty quarter is half a quad wide in unit coordinates
                // Story 044: a wall's flare from pieces. Story 045: a tower has one foot all round its octagon.
                bool towerBase = HasTowerBase(vertex);
                DualWallDetailSet details = _wallModules != null ? _wallModules.Details : null;
                bool pieces = details != null && details.HasFlares && _state.Classify(new VertexAddress(vertex, 0)) != CellShape.Tower;
                _cageHeights[0] = groundY;
                _cageHeights[1] = groundY + height - _look.BatterLedgeDrop;
                if (towerBase) AddTowerBase(vertex, _cageHeights[0], _cageHeights[1], reach);
                foreach (int quad in _state.Topology.GetVertexQuads(vertex))
                {
                    if (towerBase) break;
                    int[] corners = _grid.Quads[quad];
                    int corner = Array.IndexOf(corners, vertex), next = (corner + 1) % 4, previous = (corner + 3) % 4;
                    for (int i = 0; i < 4; i++) _corners[i] = _grid.Vertices[corners[i]];
                    FlareSides(vertex, corners, batter, out bool toNext, out bool toPrevious, out bool nextRunsOn, out bool previousRunsOn);
                    Vector2 stepNext = (QuadMath.UnitCorner(next) - QuadMath.UnitCorner(corner)) * reach;
                    Vector2 stepPrevious = (QuadMath.UnitCorner(previous) - QuadMath.UnitCorner(corner)) * reach;
                    if (pieces)
                    {
                        // A side runs on at the quad centre into the outer corner, or straight on into the other point's flare; at an inner
                        // corner it ends inside the flare across it.
                        if (toNext)
                            AddFlareSide(details, QuadMath.UnitEdgeMidpoint(corner), stepNext, _state.Topology.GetNeighbor(quad, corner) < 0, nextRunsOn);
                        if (toPrevious)
                            AddFlareSide(details, QuadMath.UnitEdgeMidpoint(previous), stepPrevious, _state.Topology.GetNeighbor(quad, previous) < 0, previousRunsOn);
                        if (!toNext || !toPrevious) continue;
                        _cage[0] = QuadMath.Bilinear(_corners, QuadMath.UnitCentre);
                        _cage[1] = QuadMath.Bilinear(_corners, QuadMath.UnitCentre + stepNext);
                        _cage[2] = QuadMath.Bilinear(_corners, QuadMath.UnitCentre + stepPrevious);
                        _cage[3] = QuadMath.Bilinear(_corners, QuadMath.UnitCentre + stepNext + stepPrevious);
                        details.GetPiece(WallDetail.FlareCorner).Append(_cage, _cageHeights, _decoVertices, _decoNormals, _batterTriangles);
                        continue;
                    }
                    if (toNext)
                        AddBatterSide(QuadMath.UnitEdgeMidpoint(corner), stepNext, groundY, height,
                            _state.Topology.GetNeighbor(quad, corner) < 0);
                    if (toPrevious)
                        AddBatterSide(QuadMath.UnitEdgeMidpoint(previous), stepPrevious, groundY, height,
                            _state.Topology.GetNeighbor(quad, previous) < 0);
                    if (!toNext || !toPrevious) continue;
                    // An outer corner: both sides slope away from the point's corner, so a cone closes the gap between them.
                    Vector3 apex = BatterPoint(QuadMath.UnitCentre, groundY + height);
                    Vector3 footNext = BatterPoint(QuadMath.UnitCentre + stepNext, groundY);
                    Vector3 footPrevious = BatterPoint(QuadMath.UnitCentre + stepPrevious, groundY);
                    Vector3 tip = BatterPoint(QuadMath.UnitCentre + stepNext + stepPrevious, groundY);
                    Vector3 outward = tip - BatterPoint(QuadMath.UnitCentre, groundY) + Vector3.up;
                    AddQuad(_batterTriangles, apex, footNext, tip, tip, outward);
                    AddQuad(_batterTriangles, apex, tip, footPrevious, footPrevious, outward);
                }
            }

            if (_decoVertices.Count == 0)
            {
                if (flare == null) return;
                Destroy(flare.Object);
                Destroy(flare.Mesh);
                _batters.Remove(vertex);
                return;
            }
            if (flare == null)
            {
                var child = new GameObject();
                child.transform.SetParent(transform, false);
                flare = new GatehouseObject { Object = child, Mesh = new Mesh { name = "Battered base" } };
                child.AddComponent<MeshFilter>().sharedMesh = flare.Mesh;
                child.AddComponent<MeshRenderer>();
                _batters.Add(vertex, flare);
            }
            flare.Object.name = "Battered base " + vertex;
            flare.Mesh.Clear();
            flare.Mesh.SetVertices(_decoVertices);
            flare.Mesh.subMeshCount = 1;
            flare.Mesh.SetTriangles(_batterTriangles, 0, false);
            flare.Mesh.RecalculateNormals();
            flare.Mesh.RecalculateBounds();
            var ground = new VertexAddress(vertex, 0);
            _state.TryGetBlock(ground, out BlockRecord record);
            flare.Object.GetComponent<MeshRenderer>().sharedMaterial =
                MaterialFor(((int)_state.Classify(ground) << 8) | record.ColorIndex);
        }

        // One flared side: the half-midline from edge midpoint `mid` to the quad centre (the wall face, at the top of the
        // flare), and the slope down to the same line moved by `step` (in unit coordinates) at ground height `groundY`.
        // The end at the centre is always closed; the end on the edge midpoint only on the grid border (elsewhere the
        // quad across the edge draws the same side, so the flare runs on).
        private void AddBatterSide(Vector2 mid, Vector2 step, float groundY, float height, bool closeMidEnd)
        {
            float top = groundY + height;
            Vector3 midTop = BatterPoint(mid, top), centreTop = BatterPoint(QuadMath.UnitCentre, top);
            Vector3 midBase = BatterPoint(mid, groundY), centreBase = BatterPoint(QuadMath.UnitCentre, groundY);
            Vector3 midFoot = BatterPoint(mid + step, groundY), centreFoot = BatterPoint(QuadMath.UnitCentre + step, groundY);
            AddQuad(_batterTriangles, midTop, centreTop, centreFoot, midFoot, midFoot - midBase + Vector3.up);
            // The end faces are triangles (a quad with its last point repeated), facing along the wall away from the slope.
            AddQuad(_batterTriangles, centreBase, centreTop, centreFoot, centreFoot, centreBase - midBase);
            if (closeMidEnd) AddQuad(_batterTriangles, midBase, midTop, midFoot, midFoot, midBase - centreBase);
        }

        // Story 044: one flared side from pieces, on the half-midline from `mid` to the quad centre, its foot moved by `step` (unit
        // coordinates of the quad in _corners), heights in _cageHeights. Where it does not run on at the centre, the end piece finishes
        // it there; where it runs on there but meets the grid border, the end piece is turned round to finish it at the border instead.
        private void AddFlareSide(DualWallDetailSet details, Vector2 mid, Vector2 step, bool border, bool runsOn)
        {
            bool finishAtBorder = runsOn && border;
            Vector2 from = finishAtBorder ? QuadMath.UnitCentre : mid, to = finishAtBorder ? mid : QuadMath.UnitCentre;
            _cage[0] = QuadMath.Bilinear(_corners, from);
            _cage[1] = QuadMath.Bilinear(_corners, to);
            _cage[2] = QuadMath.Bilinear(_corners, from + step);
            _cage[3] = QuadMath.Bilinear(_corners, to + step);
            details.GetPiece(runsOn && !border ? WallDetail.FlareSide : WallDetail.FlareEnd)
                .Append(_cage, _cageHeights, _decoVertices, _decoNormals, _batterTriangles);
        }

        // A unit-square position of the quad held in _corners, at height y.
        private Vector3 BatterPoint(Vector2 unit, float y)
        {
            Vector2 flat = QuadMath.Bilinear(_corners, unit);
            return new Vector3(flat.x, y, flat.y);
        }

        // Draws or removes a gateway (story 046): authored plain gates and gatehouses, or the exact story-017 gatehouse fallback.
        private void RefreshGateway(int vertex)
        {
            var address = new VertexAddress(vertex, 0);
            CellShape shape = ShapeOf(address);
            bool isGatehouse = VertexClassifier.TryGetGatehouse(_state, address, out int wallA, out int wallB, out int towerA, out int towerB);
            bool isPlain = !isGatehouse && _gatePieces != null && shape == CellShape.Gate &&
                VertexClassifier.TryGetGateWalls(_state, vertex, out wallA, out wallB);
            // The set frozen at wave start may lose a gate as masonry falls, but a new rule-derived gap never sprouts an arch mid-siege.
            bool phaseAllows = !_gatewaysFrozen || _siegeGateways.Contains(vertex);
            _gatehouses.TryGetValue(vertex, out GatehouseObject deco);
            if ((!isGatehouse && !isPlain) || !phaseAllows)
            {
                if (deco == null) return;
                Destroy(deco.Object);
                Destroy(deco.Mesh);
                _gatehouses.Remove(vertex);
                return;
            }

            _decoVertices.Clear();
            _decoNormals.Clear();
            _ironTriangles.Clear();
            _flareTriangles.Clear();
            _blockTriangles.Clear();
            _doorTriangles.Clear();
            _gatehouseTopTriangles.Clear();
            Vector2 gate = _grid.Vertices[vertex];
            float groundY = GroundLevel(vertex) * _grid.TerrainLevelHeight;
            // The opening: from the middle of the gate-to-wall edge on one side to the same on the other.
            Vector2 start = (gate + _grid.Vertices[wallA]) * 0.5f, end = (gate + _grid.Vertices[wallB]) * 0.5f;
            Vector2 along = (end - start).normalized;
            Vector2 outward = new Vector2(-along.y, along.x);
            if (Vector2.Dot(outward, gate - _grid.Vertices[_state.KeepVertex.VertexIndex]) < 0f) outward = -outward;
            Vector3 u3 = new Vector3(along.x, 0f, along.y), n3 = new Vector3(outward.x, 0f, outward.y);
            Vector2 centre = (start + end) * 0.5f;

            // The walls' real depth is about one grid edge at the gate (their faces sit half an edge either side of the point).
            float edge = 0f;
            int[] around = _state.Topology.GetVertexNeighbors(vertex);
            foreach (int next in around) edge += Vector2.Distance(gate, _grid.Vertices[next]);
            edge /= around.Length;
            float depth = edge * 0.5f * (isGatehouse ? 1f + _look.GatehouseDepthOvershoot : 1f);
            float width = (end - start).magnitude, pier = width * _look.PierWidth;
            float reach = width * 0.5f + pier * 0.5f;          // half span of the block, reaching into the wall stacks
            float r = width * 0.5f - pier;                     // half width of the arch opening
            bool blockAbove = _state.Contains(new VertexAddress(vertex, 1));
            float top = _levelHeight * (1f + (_gatePieces != null && blockAbove ? 0f : _look.GatehouseTopLift));
            float spring = _look.ArchSpringHeight * _levelHeight;
            float rise = _look.ArchCrownHeight * _levelHeight - spring, bar = _look.PortcullisBarThickness * _levelHeight;
            if (_gatePieces != null)
            {
                // Round, never elliptical: a wide gate leaves more pier when its modelled ring needs the room above the crown.
                r = Mathf.Max(0.05f, Mathf.Min(r, top - spring - _gatePieces.RingWidth));
                rise = r;
                // A skewed chord need not pass through an octagon's widest part. Fit to the actual intersection of the
                // chord and each immediate flanking tower, rather than a grid-shaped tower's nominal half width.
                if (isGatehouse)
                {
                    if (towerA == wallA || towerA == wallB) reach = Mathf.Max(reach, TowerEntry(towerA));
                    if (towerB == wallA || towerB == wallB) reach = Mathf.Max(reach, TowerEntry(towerB));
                }
            }
            float TowerEntry(int tower)
            {
                TowerShaft shaft = TowerShaft.At(_grid, _state.Topology, tower, _look.TowerSize);
                Vector2 direction = along * Mathf.Sign(Vector2.Dot(shaft.Centre - centre, along));
                float enter = 0f, leave = float.PositiveInfinity;
                for (int face = 0; face < TowerShaft.Sides; face++)
                {
                    Vector2 normal = shaft.Normal(face);
                    float speed = Vector2.Dot(direction, normal);
                    float room = shaft.Apothem - Vector2.Dot(centre - shaft.Centre, normal);
                    if (Mathf.Abs(speed) < 1e-6f) { if (room < 0f) return reach; continue; }
                    float distance = room / speed;
                    if (speed < 0f) enter = Mathf.Max(enter, distance);
                    else leave = Mathf.Min(leave, distance);
                }
                return enter <= leave ? enter + 0.05f : reach;
            }
            int segments = _look.ArchSegments;

            Vector3 P(float s, float d, float y) =>
                new Vector3(centre.x + along.x * s + outward.x * d, groundY + y, centre.y + along.y * s + outward.y * d);

            if (_gatePieces != null)
            {
                int blockFirst = _blockTriangles.Count;
                _gatePieces.GetPiece(GateStonePiece.Block).Append(centre, along, outward, reach, depth, r, spring, groundY, top,
                    _decoVertices, _decoNormals, _blockTriangles);
                MoveFlatTop(_blockTriangles, blockFirst, _gatehouseTopTriangles, groundY + top);
                _gatePieces.GetPiece(GateStonePiece.Ring).Append(centre, along, outward, reach, depth, r, spring, groundY, top,
                    _decoVertices, _decoNormals, _blockTriangles);
                if (!blockAbove && Cutaway.HiddenAbove != 0) AddGatehouseCrenels(centre, along, outward, reach, depth, top);

                // Keep the authored timber close enough to the outer mouth to remain legible through deep/angled passages, while
                // retaining a fixed model-space gap behind the portcullis. The procedural fallback below keeps DoorPosition.
                float doorDepth = depth * _look.PortcullisPosition - _look.AuthoredDoorClearance * _levelHeight;
                _gatePieces.GetPiece(GateStonePiece.Door).AppendAtDepth(centre, along, outward, reach, depth, r, spring, groundY, top,
                    doorDepth, _decoVertices, _decoNormals, _doorTriangles);
                _gatePieces.GetPiece(GateStonePiece.DoorBands).AppendAtDepth(centre, along, outward, reach, depth, r, spring, groundY, top,
                    doorDepth, _decoVertices, _decoNormals, _ironTriangles);
                if (isGatehouse) AddAuthoredPortcullis(centre, along, outward, depth, r, spring, rise, groundY, top);
            }
            else
            {
                // Story 017 fallback, unchanged when authored walls are off: two piers and a segmented arch.
                for (int side = -1; side <= 1; side += 2)
                {
                    float inner = side * r, outer = side * reach;
                    AddQuad(_blockTriangles, P(inner, depth, 0f), P(outer, depth, 0f), P(outer, depth, top), P(inner, depth, top), n3);
                    AddQuad(_blockTriangles, P(inner, -depth, 0f), P(outer, -depth, 0f), P(outer, -depth, top), P(inner, -depth, top), -n3);
                    AddQuad(_blockTriangles, P(inner, -depth, 0f), P(inner, depth, 0f), P(inner, depth, spring), P(inner, -depth, spring), -side * u3);
                    AddQuad(_blockTriangles, P(outer, -depth, 0f), P(outer, depth, 0f), P(outer, depth, top), P(outer, -depth, top), side * u3);
                }
                // Preserve the legacy vertex append order as well as the visible triangles: regression hashes include both.
                float doorDepth = depth * _look.DoorPosition;
                AddQuad(_doorTriangles, P(-r, doorDepth, 0f), P(r, doorDepth, 0f), P(r, doorDepth, spring), P(-r, doorDepth, spring), n3);
                AddQuad(_doorTriangles, P(-r, doorDepth, 0f), P(r, doorDepth, 0f), P(r, doorDepth, spring), P(-r, doorDepth, spring), -n3);
                for (int i = 0; i < segments; i++)
                {
                    float a0 = Mathf.PI * i / segments, a1 = Mathf.PI * (i + 1) / segments;
                    float x0 = -r * Mathf.Cos(a0), y0 = spring + rise * Mathf.Sin(a0);
                    float x1 = -r * Mathf.Cos(a1), y1 = spring + rise * Mathf.Sin(a1);
                    AddQuad(_blockTriangles, P(x0, depth, y0), P(x1, depth, y1), P(x1, depth, top), P(x0, depth, top), n3);
                    AddQuad(_blockTriangles, P(x0, -depth, y0), P(x1, -depth, y1), P(x1, -depth, top), P(x0, -depth, top), -n3);
                    AddQuad(_blockTriangles, P(x0, -depth, y0), P(x1, -depth, y1), P(x1, depth, y1), P(x0, depth, y0),
                        u3 * (-(x0 + x1) * 0.5f) + Vector3.up * (spring - (y0 + y1) * 0.5f));
                    AddQuad(_doorTriangles, P(x0, doorDepth, spring), P(x1, doorDepth, spring), P(x1, doorDepth, y1), P(x0, doorDepth, y0), n3);
                    AddQuad(_doorTriangles, P(x0, doorDepth, spring), P(x1, doorDepth, spring), P(x1, doorDepth, y1), P(x0, doorDepth, y0), -n3);
                }
                AddQuad(_gatehouseTopTriangles, P(-reach, -depth, top), P(reach, -depth, top), P(reach, depth, top), P(-reach, depth, top), Vector3.up);
                float portcullis = depth * _look.PortcullisPosition;
                for (int i = 0; i < _look.PortcullisUprights; i++)
                {
                    float x = ((i + 0.5f) / _look.PortcullisUprights - 0.5f) * 2f * r;
                    float barTop = spring + rise * Mathf.Sqrt(Mathf.Max(0f, 1f - x * x / (r * r))) - bar * 0.5f;
                    AddBox(_ironTriangles, P(x, portcullis, barTop * 0.5f), u3 * (bar * 0.5f), Vector3.up * (barTop * 0.5f), n3 * (bar * 0.5f));
                }
                for (int j = 1; j <= _look.PortcullisCrossbars; j++)
                {
                    float y = (spring + rise * 0.6f) * j / _look.PortcullisCrossbars;
                    float fraction = y <= spring ? 0f : (y - spring) / rise;
                    float half = r * Mathf.Sqrt(Mathf.Max(0f, 1f - fraction * fraction));
                    AddBox(_ironTriangles, P(0f, portcullis, y), u3 * half, Vector3.up * (bar * 0.5f), n3 * (bar * 0.5f));
                }
            }

            if (isGatehouse)
            {
                // Story 019: a battered tower shows its own flare (RefreshBatter) instead of the plinth.
                if (!_state.IsBattered(towerA)) AddPlinth(towerA, vertex, GroundLevel(towerA) * _grid.TerrainLevelHeight);
                if (!_state.IsBattered(towerB)) AddPlinth(towerB, vertex, GroundLevel(towerB) * _grid.TerrainLevelHeight);
            }

            if (deco == null)
            {
                var child = new GameObject();
                child.transform.SetParent(transform, false);
                deco = new GatehouseObject { Object = child, Mesh = new Mesh { name = "Gateway" } };
                child.AddComponent<MeshFilter>().sharedMesh = deco.Mesh;
                child.AddComponent<MeshRenderer>();
                _gatehouses.Add(vertex, deco);
            }
            deco.Object.name = (isGatehouse ? "Gatehouse " : "Gate ") + vertex;
            deco.Frame = new GatewayFrame(centre, along, outward, reach, depth, r, top, spring, _gatePieces != null ? _gatePieces.RingWidth : 0f);
            deco.Mesh.Clear();
            deco.Mesh.SetVertices(_decoVertices);
            deco.Mesh.subMeshCount = 5;
            deco.Mesh.SetTriangles(_ironTriangles, 0, false);
            deco.Mesh.SetTriangles(_flareTriangles, 1, false);
            deco.Mesh.SetTriangles(_blockTriangles, 2, false);
            deco.Mesh.SetTriangles(_doorTriangles, 3, false);
            deco.Mesh.SetTriangles(_gatehouseTopTriangles, 4, false);
            if (_gatePieces == null) deco.Mesh.RecalculateNormals();
            else SetNormals(deco.Mesh, _decoVertices.Count, _decoNormals);
            deco.Mesh.RecalculateBounds();
            deco.Object.GetComponent<MeshRenderer>().sharedMaterials = new[]
            {
                MaterialFor(PortcullisKey), MaterialFor(FlareKey), MaterialFor((int)(isGatehouse ? CellShape.Gatehouse : CellShape.Gate) << 8),
                MaterialFor(GateKey), Cutaway.HiddenAbove == 0 ? CutCapMaterial : MaterialFor((int)(isGatehouse ? CellShape.Gatehouse : CellShape.Gate) << 8)
            };
        }

        // The authored block is one watertight mesh, but the cutaway shades the horizontal roof as a cut cap. Keep its bevel in
        // stone and move only exactly flat roof triangles to the cap submesh; at other cuts both submeshes share the stone material.
        private void MoveFlatTop(List<int> from, int first, List<int> to, float y)
        {
            const float WeldEpsilon = 1e-4f;
            for (int i = from.Count - 3; i >= first; i -= 3)
            {
                if (Mathf.Abs(_decoVertices[from[i]].y - y) > WeldEpsilon ||
                    Mathf.Abs(_decoVertices[from[i + 1]].y - y) > WeldEpsilon ||
                    Mathf.Abs(_decoVertices[from[i + 2]].y - y) > WeldEpsilon) continue;
                to.Add(from[i]);
                to.Add(from[i + 1]);
                to.Add(from[i + 2]);
                from.RemoveRange(i, 3);
            }
        }

        // Story 046 slice 2: authored bars are one-step raised in Build and down in Test/Review. The part inside the block is omitted,
        // so no bar can show through the roof. The lower 55% of the door is clear in Build.
        private void AddAuthoredPortcullis(Vector2 centre, Vector2 along, Vector2 outward, float depth, float r, float spring,
            float rise, float ground, float top)
        {
            GateStoneMesh bar = _gatePieces.GetPiece(GateStonePiece.PortcullisBar);
            Vector3 u = new Vector3(along.x, 0f, along.y), n = new Vector3(outward.x, 0f, outward.y);
            float at = depth * _look.PortcullisPosition;
            float crown = spring + rise;
            float lift = _gateBuildLook ? crown * 0.55f : 0f;
            int uprights = Mathf.Clamp(Mathf.FloorToInt(2f * r / 0.1f), 3, 5);
            Vector3 P(float x, float y) => new Vector3(centre.x + along.x * x + outward.x * at,
                ground + y, centre.y + along.y * x + outward.y * at);
            for (int i = 0; i < uprights; i++)
            {
                float x = ((i + 0.5f) / uprights - 0.5f) * 2f * (r - 0.025f);
                float barTop = Mathf.Min(top, spring + rise * Mathf.Sqrt(Mathf.Max(0f, 1f - x * x / (r * r)))) - 0.025f;
                if (barTop - lift < 0.05f) continue;
                bar.AppendBar(P(x, lift), Vector3.up, u, n, barTop - lift, _decoVertices, _decoNormals, _ironTriangles);
            }
            const int Crossbars = 2;
            for (int j = 1; j <= Crossbars; j++)
            {
                float y = crown * j / (Crossbars + 1f) + lift;
                if (y + 0.025f >= crown) continue;
                float fraction = y <= spring ? 0f : (y - spring) / rise;
                float half = r * Mathf.Sqrt(Mathf.Max(0f, 1f - fraction * fraction)) - 0.025f;
                if (half < 0.025f) continue;
                bar.AppendBar(P(-half, y), u, Vector3.up, n, half * 2f, _decoVertices, _decoNormals, _ironTriangles);
            }
        }

        // Story 046 slice 1: the wall-detail crenel, repeated across both faces. Even counts leave the banner's centre line clear.
        private void AddGatehouseCrenels(Vector2 centre, Vector2 along, Vector2 outward, float reach, float depth, float top)
        {
            DualWallDetailSet details = _wallModules != null ? _wallModules.Details : null;
            if (details == null || !details.HasCrenels) return;
            WallDetailPiece crenel = details.GetPiece(WallDetail.Crenel);
            int count = Mathf.Max(2, _look.CrenelsPerHalfSide * 2);
            float bottom = top - _look.CrenelSink * _levelHeight;
            _cageHeights[0] = bottom;
            _cageHeights[1] = top + _look.CrenelHeight * _levelHeight;
            float halfDepth = depth * _look.CrenelDepth;
            for (int face = -1; face <= 1; face += 2)
            {
                Vector2 faceNormal = outward * face;
                float outerDistance = depth * (1f - _look.CrenelInset);
                Vector2 outerLine = centre + faceNormal * outerDistance;
                Vector2 innerLine = outerLine - faceNormal * halfDepth;
                for (int i = 0; i < count; i++)
                {
                    float from = Mathf.Lerp(-reach, reach, (i + 0.5f - _look.CrenelWidth * 0.5f) / count);
                    float to = Mathf.Lerp(-reach, reach, (i + 0.5f + _look.CrenelWidth * 0.5f) / count);
                    _cage[0] = outerLine + along * from;
                    _cage[1] = outerLine + along * to;
                    _cage[2] = innerLine + along * from;
                    _cage[3] = innerLine + along * to;
                    crenel.Append(_cage, _cageHeights, _decoVertices, _decoNormals, _blockTriangles);
                }
            }
        }

        // A plinth round the base of a gatehouse tower. Round an octagon tower (story 045): the foot piece of a battered tower, as high as the
        // procedural plinth and standing out by the same share. Round a procedural one: the tower's own footprint (the dual polygon round its point, the edge
        // midpoints and quad centres DualCellMeshBuilder uses) scaled out about the point, so it shows as an even ledge.
        private void AddPlinth(int tower, int gate, float groundY)
        {
            if (_towerPieces != null && _wallModules.Details != null)
            {
                TowerShaft shaft = TowerShaft.At(_grid, _state.Topology, tower, _look.TowerSize);
                // Up to the piers of every gatehouse beside it, but not into a passage, nor over water.
                float reach = shaft.Apothem * _look.TowerFlareScale;
                int closed = SidesInPassage(shaft, reach, gate);
                foreach (int neighbour in _state.Topology.GetVertexNeighbors(tower))
                    if (_state.IsWater(neighbour)) closed |= SidesToward(shaft, neighbour);
                    else if (neighbour != gate && VertexClassifier.IsGateway(ShapeOf(new VertexAddress(neighbour, 0)))) closed |= SidesInPassage(shaft, reach, neighbour);
                _towerPieces.GetPiece(TowerPiece.Base).Append(shaft, groundY, groundY + _look.TowerFlareHeight * _levelHeight, _decoVertices, _decoNormals,
                    _flareTriangles, new TowerSplay { LedgeShare = _wallModules.Details.FlareLedgeShare, StepOut = reach - shaft.Apothem, ClosedSides = closed });
                return;
            }
            Vector2 point = _grid.Vertices[tower];
            _footprint.Clear();
            bool onBorder = false;
            foreach (int quad in _state.Topology.GetVertexQuads(tower))
            {
                int[] corners = _grid.Quads[quad];
                int corner = System.Array.IndexOf(corners, tower), previous = (corner + 3) % 4;
                for (int i = 0; i < 4; i++) _corners[i] = _grid.Vertices[corners[i]];
                AddFootprintPoint(QuadMath.Bilinear(_corners, QuadMath.UnitEdgeMidpoint(corner)));
                AddFootprintPoint(QuadMath.Bilinear(_corners, QuadMath.UnitCentre));
                AddFootprintPoint(QuadMath.Bilinear(_corners, QuadMath.UnitEdgeMidpoint(previous)));
                if (_state.Topology.GetNeighbor(quad, corner) < 0 || _state.Topology.GetNeighbor(quad, previous) < 0)
                    onBorder = true; // the tower's own point closes the polygon, placed after the sort
            }
            _footprint.Sort((a, b) => Mathf.Atan2(a.y - point.y, a.x - point.x).CompareTo(Mathf.Atan2(b.y - point.y, b.x - point.x)));
            if (onBorder) InsertAtWidestGap(point);
            float height = _look.TowerFlareHeight * _levelHeight;
            Vector3 low = new Vector3(point.x, groundY, point.y), centre = low + Vector3.up * height;
            for (int i = 0; i < _footprint.Count; i++)
            {
                Vector2 first = point + (_footprint[i] - point) * _look.TowerFlareScale;
                Vector2 second = point + (_footprint[(i + 1) % _footprint.Count] - point) * _look.TowerFlareScale;
                Vector3 offset0 = new Vector3(first.x - point.x, 0f, first.y - point.y);
                Vector3 offset1 = new Vector3(second.x - point.x, 0f, second.y - point.y);
                AddQuad(_flareTriangles, low + offset0, low + offset1, centre + offset1, centre + offset0, offset0 + offset1);
                AddQuad(_flareTriangles, centre, centre + offset0, centre + offset1, centre, Vector3.up);
            }
        }

        // The tower's own point has no angle round itself: it goes between the two footprint points furthest apart in angle.
        private void InsertAtWidestGap(Vector2 point)
        {
            int widest = _footprint.Count, count = _footprint.Count;
            float gap = -1f;
            for (int i = 0; i + 1 < count; i++)
            {
                float size = Mathf.Atan2(_footprint[i + 1].y - point.y, _footprint[i + 1].x - point.x) -
                    Mathf.Atan2(_footprint[i].y - point.y, _footprint[i].x - point.x);
                if (size > gap) { gap = size; widest = i + 1; }
            }
            if (count > 1 && 2f * Mathf.PI - (Mathf.Atan2(_footprint[count - 1].y - point.y, _footprint[count - 1].x - point.x) -
                Mathf.Atan2(_footprint[0].y - point.y, _footprint[0].x - point.x)) > gap) widest = count;
            _footprint.Insert(widest, point);
        }

        // Edge midpoints are shared by two quads: keep each footprint point once.
        private void AddFootprintPoint(Vector2 candidate)
        {
            foreach (Vector2 existing in _footprint)
                if ((existing - candidate).sqrMagnitude < 1e-8f) return;
            _footprint.Add(candidate);
        }

        // One flat quad (a, b, c, d around its edge), wound so that it faces the same way as `facing`.
        private void AddQuad(List<int> triangles, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 facing)
        {
            int first = _decoVertices.Count;
            _decoVertices.Add(a);
            _decoVertices.Add(b);
            _decoVertices.Add(c);
            _decoVertices.Add(d);
            for (int i = 0; i < 4; i++) _decoNormals.Add(Vector3.zero);
            Vector3 normal = Vector3.Cross(b - a, c - a);
            if (normal.sqrMagnitude < 1e-12f) normal = Vector3.Cross(c - a, d - b); // the first triangle is degenerate: use the diagonals
            bool forward = Vector3.Dot(normal, facing) >= 0f;
            triangles.Add(first);
            triangles.Add(forward ? first + 1 : first + 2);
            triangles.Add(forward ? first + 2 : first + 1);
            triangles.Add(first);
            triangles.Add(forward ? first + 2 : first + 3);
            triangles.Add(forward ? first + 3 : first + 2);
        }

        // A box with flat faces from three half-extent vectors: x, y and z each point from the centre to a face.
        private void AddBox(List<int> triangles, Vector3 centre, Vector3 halfX, Vector3 halfY, Vector3 halfZ)
        {
            AddFace(triangles, centre, halfX, halfY, halfZ);
            AddFace(triangles, centre, -halfX, halfZ, halfY);
            AddFace(triangles, centre, halfY, halfZ, halfX);
            AddFace(triangles, centre, -halfY, halfX, halfZ);
            AddFace(triangles, centre, halfZ, halfX, halfY);
            AddFace(triangles, centre, -halfZ, halfY, halfX);
        }

        // One quad on the face at centre + normal, spanning plus and minus u and w, wound so it faces along normal.
        private void AddFace(List<int> triangles, Vector3 centre, Vector3 normal, Vector3 u, Vector3 w)
        {
            int first = _decoVertices.Count;
            Vector3 face = centre + normal;
            _decoVertices.Add(face - u - w);
            _decoVertices.Add(face + u - w);
            _decoVertices.Add(face + u + w);
            _decoVertices.Add(face - u + w);
            for (int i = 0; i < 4; i++) _decoNormals.Add(Vector3.zero);
            bool forward = Vector3.Dot(Vector3.Cross(u, w), normal) > 0f;
            triangles.Add(first);
            triangles.Add(forward ? first + 1 : first + 2);
            triangles.Add(forward ? first + 2 : first + 1);
            triangles.Add(first);
            triangles.Add(forward ? first + 2 : first + 3);
            triangles.Add(forward ? first + 3 : first + 2);
        }

        // Story 045: whether a block is a tower drawn as an octagon column. The cut level of the cutaway view is drawn by its cells.
        private bool IsColumnTower(VertexAddress vertex) => _towerPieces != null && vertex.Level != Cutaway.HiddenAbove && IsTower(vertex);

        private bool IsTower(VertexAddress vertex) => ShapeOf(vertex) == CellShape.Tower;

        // The shape of a point as of this redraw (see _shapes).
        private CellShape ShapeOf(VertexAddress vertex)
        {
            if (vertex.Level >= _state.LevelCap) return CellShape.Empty;
            int index = vertex.VertexIndex * _state.LevelCap + vertex.Level;
            if (_shapeStamps[index] == _shapeStamp) return _shapes[index];
            _shapeStamps[index] = _shapeStamp;
            if (_state.IsColumn(vertex)) return _shapes[index] = CellShape.Column;
            // VertexClassifier.ClassifyBase inherits House through the supporting column. Reuse this view's
            // already-invalidated lower result instead of walking the same column again for each storey.
            if (vertex.Level > 0 && _state.TryGetBlock(vertex, out BlockRecord block) && block.TypeId != _state.KeepTypeId &&
                ShapeOf(new VertexAddress(vertex.VertexIndex, vertex.Level - 1)) == CellShape.House)
                return _shapes[index] = CellShape.House;
            return _shapes[index] = _state.Classify(vertex);
        }

        // Whether the block beside a tower reaches into it with a neck on its level: where a tower block stands at the same height. On
        // different ground the two have different level numbers (`towerLevel` is the tower's), and then both can be towers: each reaches
        // into the other.
        private bool HasNeck(int tower, int beside, int level, out int towerLevel)
        {
            towerLevel = level + GroundLevel(beside) - GroundLevel(tower);
            var block = new VertexAddress(beside, level);
            // Story 049: the keep's column takes necks from what stands beside it and reaches into nothing itself, but a tower beside it takes its
            // neck from the keep's column, as two towers beside each other do, so the joint is closed from both sides.
            var column = new VertexAddress(tower, towerLevel);
            if (level < 0 || towerLevel < 0) return false;
            if (IsKeepColumn(block)) return _towerPieces != null && IsTower(column);
            return (_state.Contains(block) || _state.IsColumn(block)) && ((_towerPieces != null && IsTower(column)) || IsKeepColumn(column));
        }

        // Whether a neck shows in the cutaway view: the tower's cut level is drawn by its cell, and a hidden tower block needs no neck toward a
        // drawn one. A neck that hangs on a hidden cell is right when the cut moves.
        private bool ShowsNeck(int level, int towerLevel) =>
            towerLevel != Cutaway.HiddenAbove && (towerLevel < Cutaway.HiddenAbove || level > Cutaway.HiddenAbove);

        // Whether the corners of a quad stand on different ground, so blocks beside each other can be on different levels.
        private bool OnStep(int quad) => _steps[quad];

        // Story 048: the derived style of a house block; plaster when it is not in the map.
        private HouseStyle StyleOf(VertexAddress block) => StyleAt(block) ?? HouseStyle.Plaster;

        // The same lookup as an array read: every cell asks for the styles of its quarters (story 048 AC-10).
        private HouseStyle? StyleAt(VertexAddress block)
        {
            if (_styleGrid == null || block.Level < 0 || block.Level >= _state.LevelCap) return null;
            int index = block.VertexIndex * _state.LevelCap + block.Level;
            return index >= 0 && index < _styleGrid.Length && _styleGrid[index] != 0 ? (HouseStyle)(_styleGrid[index] - 1) : (HouseStyle?)null;
        }

        // Story 048: derive the styles again from the castle and redraw the cells of every block whose style changed (its own cells and
        // the levels above and below, which read it). Styles are never saved. With authored walls off the map stays empty.
        private void RefreshHouseStyles()
        {
            // Story 048 AC-5: from the start of a wave until the castle is restored, Build returns or the player builds in Review, the styles stay as
            // they were when the wave began, like the tower caps: a wall that falls beside a house does not turn its stone into plaster.
            if (_state.SiegeFrozen && _houseStylesKnown) return;
            _houseStylesKnown = true;
            DualHousePieceSet houses = _wallModules?.Houses;
            Dictionary<VertexAddress, HouseStyle> next = _houseStylesSpare;
            if (houses != null && houses.HasStyleKit) HouseStyleRule.Compute(_state, ShapeOf, _houseStyleWorkspace, next);
            else next.Clear();
            bool changed = next.Count != _houseStyles.Count;
            foreach (KeyValuePair<VertexAddress, HouseStyle> pair in next)
            {
                if (_houseStyles.TryGetValue(pair.Key, out HouseStyle old) && old == pair.Value) continue;
                changed = true;
                foreach (int quad in _state.Topology.GetVertexQuads(pair.Key.VertexIndex))
                    for (int level = Math.Max(0, pair.Key.Level - 1); level <= pair.Key.Level + 1 && level < _state.LevelCap; level++)
                        _pending.Add(new DualCellAddress(quad, level));
            }
            if (_styleGrid != null)
            {
                foreach (VertexAddress old in _houseStyles.Keys) _styleGrid[old.VertexIndex * _state.LevelCap + old.Level] = 0;
                foreach (KeyValuePair<VertexAddress, HouseStyle> pair in next) _styleGrid[pair.Key.VertexIndex * _state.LevelCap + pair.Key.Level] = (byte)((int)pair.Value + 1);
            }
            _houseStylesSpare = _houseStyles;
            _houseStyles = next;
            if (!changed) return;
            _houseStylesChanged = true;
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "--house-roof-demo") >= 0)
                Debug.Log("[house-styles] " + next.Count + " blocks: " + HouseStyleRule.Describe(next));
        }

        // On a terrain step a cell can hold the neck of a tower block on another level: such a quad is redrawn on every level.
        private void AddPendingStep(int quad)
        {
            if (!OnStep(quad)) return;
            for (int level = 0; level < _state.LevelCap; level++) _pending.Add(new DualCellAddress(quad, level));
        }

        // Story 045: the tower quarters and necks of a cell. A block over or under a tower column is drawn as if the tower were not there,
        // because the octagon does not cover the same ground: the column closes its own ends. A quarter with only necks counts as occupied,
        // so that what is beside it stays open toward them.
        private void AddTowerInputs(ref CellInputs inputs, DualCellAddress address, int[] quad)
        {
            int here = inputs.Mask.Here, above = inputs.Mask.Above, below = inputs.Mask.Below;
            bool step = OnStep(address.QuadIndex);
            for (int quarter = 0; quarter < 4; quarter++)
            {
                int tower = quad[quarter], necksAbove = 0, necksBelow = 0, necks = 0;
                bool solid = DualCellMask.Has(inputs.Mask.Here, quarter), keep = IsKeepColumn(new VertexAddress(tower, address.Level));
                bool column = keep || (solid && IsColumnTower(new VertexAddress(tower, address.Level)));
                for (int side = 0; side < 2 && (column || step); side++)
                {
                    int beside = quad[(quarter + (side == 0 ? 1 : 3)) % 4], bit = 1 << (quarter * 2 + side);
                    if (!inputs.CutLevel && HasNeck(tower, beside, address.Level + 1, out int over) && (keep || ShowsNeck(address.Level + 1, over))) necksAbove |= bit;
                    if (HasNeck(tower, beside, address.Level - 1, out _)) necksBelow |= bit;
                    if (!HasNeck(tower, beside, address.Level, out int towerLevel) || !(keep || ShowsNeck(address.Level, towerLevel))) continue;
                    necks |= bit;
                    if (towerLevel != address.Level) inputs.Towers.Dipped |= bit;
                    var under = new VertexAddress(tower, towerLevel - 1);
                    if (towerLevel > 0 && !IsTower(under) && !IsKeepColumn(under) && (_state.Contains(under) || _state.IsColumn(under))) inputs.Towers.Raised |= bit;
                }
                inputs.Towers.Necks |= necks;
                inputs.Towers.NecksAbove |= necks & necksAbove;
                inputs.Towers.NecksBelow |= necks & necksBelow;
                if (solid && !column)
                {
                    if (DualCellMask.Has(inputs.Mask.Above, quarter) && IsColumnTower(new VertexAddress(tower, address.Level + 1))) above &= ~(1 << quarter);
                    if (DualCellMask.Has(inputs.Mask.Below, quarter) && (IsTower(new VertexAddress(tower, address.Level - 1)) ||
                        IsKeepColumn(new VertexAddress(tower, address.Level - 1)))) below &= ~(1 << quarter);
                    continue;
                }
                if (necksAbove != 0) above |= 1 << quarter;
                if (necksBelow != 0) below |= 1 << quarter;
                if (!column && necks == 0) continue;
                here |= 1 << quarter;
                inputs.Towers.Quarters |= 1 << quarter;
            }
            inputs.Mask = new DualCellMask((byte)here, (byte)above, (byte)below);
        }

        // Draws, updates or removes the octagon column of a point (story 045): two pieces per tower block below the cut level, each block
        // in its own material. Where the tower ends the column is closed, so what it stands on or carries need not fit the octagon.
        private void RefreshTower(int vertex)
        {
            _towerBlocks.Clear();
            for (int level = 0; level < _state.LevelCap && level < Cutaway.HiddenAbove; level++)
            {
                VertexAddress block = new VertexAddress(vertex, level), above = new VertexAddress(vertex, level + 1);
                if (!IsColumnTower(block)) continue;
                TowerPiece foot = TowerPiece.Foot, head = IsColumnTower(above) ? TowerPiece.Joint :
                    _state.Contains(above) || _state.IsColumn(above) ? TowerPiece.TopFlat : TowerPiece.Roof;
                TowerCap cap = head == TowerPiece.Roof ? CapOn(block) : TowerCap.None;
                if (cap != TowerCap.None) head = TowerPiece.TopFlat;
                if (level > 0)
                {
                    var below = new VertexAddress(vertex, level - 1);
                    if (IsTower(below)) foot = TowerPiece.Joint;
                    else if (!_state.Contains(below) && !_state.IsColumn(below)) foot = TowerPiece.Underside;
                }
                _state.TryGetBlock(block, out BlockRecord record);
                _towerBlocks.Add((level, foot, head, ((int)DrawnShape(block) << 8) | record.ColorIndex, cap));
            }
            // Nothing else decides the column, so one whose blocks are what they were is not drawn again.
            _drawnTowerBlocks.TryGetValue(vertex, out (int, TowerPiece, TowerPiece, int, TowerCap)[] drawn);
            if (drawn != null ? _towerBlocks.SequenceEqual(drawn) : _towerBlocks.Count == 0) return;
            if (_towerBlocks.Count == 0) _drawnTowerBlocks.Remove(vertex);
            else _drawnTowerBlocks[vertex] = _towerBlocks.ToArray();

            _decoVertices.Clear();
            _decoNormals.Clear();
            _bucketKeys.Clear();
            float ground = GroundLevel(vertex) * _grid.TerrainLevelHeight;
            TowerShaft shaft = TowerShaft.At(_grid, _state.Topology, vertex, _look.TowerSize);
            foreach ((int level, TowerPiece foot, TowerPiece head, int key, TowerCap cap) in _towerBlocks)
            {
                List<int> triangles = Bucket(key);
                float bottom = ground + level * _levelHeight, middle = bottom + _levelHeight * 0.5f;
                _towerPieces.GetPiece(foot).Append(shaft, bottom, middle, _decoVertices, _decoNormals, triangles);
                _towerPieces.GetPiece(head).Append(shaft, middle, bottom + _levelHeight, _decoVertices, _decoNormals, triangles);
                if (cap != TowerCap.None) AddCap(cap, shaft, bottom + _levelHeight, Bucket((CapShape + (int)cap) << 8 | (key & 0xFF)));
            }

            _towers.TryGetValue(vertex, out GatehouseObject tower);
            if (_decoVertices.Count == 0)
            {
                if (tower == null) return;
                Destroy(tower.Object);
                Destroy(tower.Mesh);
                _towers.Remove(vertex);
                return;
            }
            if (tower == null)
            {
                var child = new GameObject("Tower " + vertex);
                child.transform.SetParent(transform, false);
                tower = new GatehouseObject { Object = child, Mesh = new Mesh { name = "Tower" } };
                child.AddComponent<MeshFilter>().sharedMesh = tower.Mesh;
                child.AddComponent<MeshRenderer>();
                _towers.Add(vertex, tower);
            }
            tower.Mesh.Clear();
            tower.Mesh.SetVertices(_decoVertices);
            tower.Mesh.subMeshCount = _bucketKeys.Count;
            var materials = new Material[_bucketKeys.Count];
            for (int i = 0; i < materials.Length; i++)
            {
                tower.Mesh.SetTriangles(_bucketTriangles[i], i, false);
                materials[i] = MaterialFor(_bucketKeys[i]);
            }
            SetNormals(tower.Mesh, _decoVertices.Count, _decoNormals);
            tower.Mesh.RecalculateBounds();
            tower.Object.GetComponent<MeshRenderer>().sharedMaterials = materials;
        }

        // A cap on the flat top of a tower at height `top`. The middle of each side of a crown carries one crenel.
        private void AddCap(TowerCap cap, TowerShaft shaft, float top, List<int> triangles)
        {
            if (cap == TowerCap.Cone)
            {
                _towerPieces.GetPiece(TowerPiece.Cone).Append(shaft, top, top + _look.TowerConeHeight * _levelHeight, _decoVertices, _decoNormals, triangles);
                return;
            }
            TowerHalf ring = _towerPieces.GetPiece(TowerPiece.Crown);
            float floor = top + _look.TowerCrownHeight * _levelHeight, apothem = ring.ApothemOn(shaft);
            ring.Append(shaft, top, floor, _decoVertices, _decoNormals, triangles);
            _cageHeights[0] = floor - _look.CrenelSink * _levelHeight;
            _cageHeights[1] = floor + _look.CrenelHeight * _levelHeight;
            float half = apothem * Mathf.Tan(Mathf.PI / TowerShaft.Sides) * _look.CrenelWidth;
            for (int side = 0; side < TowerShaft.Sides; side++)
            {
                float turn = shaft.Turn + 2f * Mathf.PI * side / TowerShaft.Sides;
                Vector2 outward = new Vector2(Mathf.Cos(turn), Mathf.Sin(turn)), along = new Vector2(-outward.y, outward.x) * half;
                Vector2 outer = shaft.Centre + outward * (apothem * (1f - _look.CrenelInset)), inner = outer - outward * (apothem * _look.CrenelDepth);
                _cage[0] = outer - along;
                _cage[1] = outer + along;
                _cage[2] = inner - along;
                _cage[3] = inner + along;
                _towerPieces.Crenel.Append(_cage, _cageHeights, _decoVertices, _decoNormals, triangles);
            }
        }

        // The triangle list of a material key in the mesh being built; a new, empty one when the key is new to it.
        private List<int> Bucket(int key)
        {
            int bucket = _bucketKeys.IndexOf(key);
            if (bucket >= 0) return _bucketTriangles[bucket];
            bucket = _bucketKeys.Count;
            _bucketKeys.Add(key);
            if (_bucketTriangles.Count < _bucketKeys.Count) _bucketTriangles.Add(new List<int>());
            _bucketTriangles[bucket].Clear();
            return _bucketTriangles[bucket];
        }

        /// <summary>Count the tower blocks of the castle, and how many of them are drawn procedurally instead of as an octagon column (story 045 AC-1).</summary>
        public (int Towers, int Procedural) CountTowerBlocks()
        {
            _shapeStamp++;
            int towers = 0, procedural = 0;
            foreach (KeyValuePair<VertexAddress, BlockRecord> block in _state.Blocks)
            {
                if (!IsTower(block.Key)) continue;
                towers++;
                if (!_towers.ContainsKey(block.Key.VertexIndex) || block.Key.Level >= Cutaway.HiddenAbove) procedural++;
            }
            return (towers, procedural);
        }

        // Whether the quarter at a point is drawn with authored wall pieces (story 043): a wall or pier (over air too, story 043 slice 2). The caller leaves out the procedurally drawn cut level of the cutaway view when it looks upward; looking down it
        // does not, since the cell above the cut is hidden and must be right when the cut moves.
        private bool DrawnWithWallPieces(VertexAddress vertex)
        {
            if (_wallModules == null || !_wallModules.UseAuthoredWall) return false;
            CellShape shape = ShapeOf(vertex);
            return shape == CellShape.Column || shape == CellShape.Wall || (shape == CellShape.House && _wallModules.Houses != null);
        }

        // Story 043: the quarters of a cell that are walls or piers, and which quarters above and below are drawn with wall pieces
        // (that decides the level joint). Nothing when authored walls are off.
        private int WallInputs(DualCellAddress address, DualCellMask mask, int[] quad, bool authored, out int aboveWalls, out int belowWalls)
        {
            int wallQuarters = 0;
            bool houses=authored && _wallModules.Houses != null;
            aboveWalls = belowWalls = 0;
            for (int quarter = 0; quarter < 4 && authored; quarter++)
            {
                var vertex = new VertexAddress(quad[quarter], address.Level);
                if (DualCellMask.Has(mask.Here, quarter) && (ShapeOf(vertex) is CellShape.Column or CellShape.Wall || ShapeOf(vertex) == CellShape.House && houses))
                    wallQuarters |= 1 << quarter;
            }
            for (int quarter = 0; quarter < 4 && wallQuarters != 0; quarter++)
            {
                if (address.Level + 1 != Cutaway.HiddenAbove && DrawnWithWallPieces(new VertexAddress(quad[quarter], address.Level + 1))) aboveWalls |= 1 << quarter;
                if (address.Level > 0 && DrawnWithWallPieces(new VertexAddress(quad[quarter], address.Level - 1))) belowWalls |= 1 << quarter;
            }
            return wallQuarters;
        }

        /// <summary>
        /// Count the wall and pier quarters of the drawn cells, how many of them stand on air, and how many the piece selection leaves procedural (story 043 AC-1),
        /// with the same inputs <see cref="Rebuild"/> gives <see cref="DualCellMeshBuilder"/>. All of them count as procedural when the set is unusable.
        /// The cut level of the cutaway view is drawn procedurally by design and is counted in both numbers.
        /// </summary>
        public (int WallQuarters, int Procedural, int OnAir) CountWallQuarters()
        {
            _shapeStamp++;
            int walls = 0, procedural = 0, onAir = 0;
            var top = new int[4];
            var bottom = new int[4];
            bool usable = _wallModules != null && _wallModules.IsUsable;
            foreach (DualCellAddress address in _cells.Keys)
            {
                DualCellMask mask = _state.GetMask(address);
                int[] quad = _grid.Quads[address.QuadIndex];
                int wallQuarters = WallInputs(address, mask, quad, true, out int aboveWalls, out int belowWalls);
                if (wallQuarters == 0) continue;
                bool cutLevel = address.Level == Cutaway.HiddenAbove;
                WallPieceSelector.Select(mask, wallQuarters, aboveWalls, belowWalls, address.Level, 0, null, top, bottom);
                for (int quarter = 0; quarter < 4; quarter++)
                {
                    if ((wallQuarters >> quarter & 1) == 0) continue;
                    walls++;
                    if (address.Level > 0 && !DualCellMask.Has(mask.Below, quarter)) onAir++;
                    if (!usable || cutLevel || top[quarter] < 0) procedural++;
                }
            }
            return (walls, procedural, onAir);
        }

        private CellInputs InputsOf(DualCellAddress address, int[] quad,out IReadOnlyList<Vector2>[] houseOccupancy)
        {
            houseOccupancy=null;
            var inputs = new CellInputs { Mask = _state.GetMask(address), CutLevel = address.Level == Cutaway.HiddenAbove };
            if (inputs.CutLevel) inputs.Mask = new DualCellMask(inputs.Mask.Here, 0, inputs.Mask.Below); // nothing above is drawn: every top gets a cap
            byte solid = inputs.Mask.Here;
            if (solid != 0)
            {
                // Authored modules bring their own tops, so the cut level is drawn procedurally.
                if (_towerPieces != null || _keepPieces != null) AddTowerInputs(ref inputs, address, quad);
                bool authored = !inputs.CutLevel && _wallModules != null && _wallModules.UseAuthoredWall;
                inputs.WallQuarters = WallInputs(address, inputs.Mask, quad, authored, out inputs.AboveWalls, out inputs.BelowWalls);
                if(authored && _wallModules.Houses!=null)
                    for(int q=0;q<4;q++)
                    {
                        if(DualCellMask.Has(inputs.Mask.Here,q) && ShapeOf(new VertexAddress(quad[q],address.Level))==CellShape.House)inputs.HouseQuarters|=1<<q;
                        if(DualCellMask.Has(inputs.Mask.Above,q) && address.Level+1<_state.LevelCap && ShapeOf(new VertexAddress(quad[q],address.Level+1))==CellShape.House)inputs.HousesAbove|=1<<q;
                        if(DualCellMask.Has(inputs.Mask.Below,q) && address.Level>0 && ShapeOf(new VertexAddress(quad[q],address.Level-1))==CellShape.House)inputs.HousesBelow|=1<<q;
                        if(_wallModules.Houses.HasStyleKit && !OnStep(address.QuadIndex))
                        {
                            // A wall beside a stone storey above or below carries its course on into it (story 048 rework 4d).
                            if((inputs.HousesAbove>>q&1)!=0 && StyleOf(new VertexAddress(quad[q],address.Level+1))==HouseStyle.Stone)inputs.StoneAbove|=1<<q;
                            if((inputs.HousesBelow>>q&1)!=0 && StyleOf(new VertexAddress(quad[q],address.Level-1))==HouseStyle.Stone)inputs.StoneBelow|=1<<q;
                            // A stone storey is the house's own plaster piece in the wall's stone material (story 048). A ledge caps it where another storey starts above.
                            if((inputs.HouseQuarters>>q&1)!=0 && StyleOf(new VertexAddress(quad[q],address.Level))==HouseStyle.Stone)
                            {
                                inputs.StoneQuarters|=1<<q;
                                if((inputs.HousesAbove>>q&1)!=0 && StyleOf(new VertexAddress(quad[q],address.Level+1))!=HouseStyle.Stone)inputs.LedgeQuarters|=1<<q;
                            }
                        }
                    }
                inputs.Key0 = QuarterKey(address, inputs.Mask, quad, 0);
                inputs.Key1 = QuarterKey(address, inputs.Mask, quad, 1);
                inputs.Key2 = QuarterKey(address, inputs.Mask, quad, 2);
                inputs.Key3 = QuarterKey(address, inputs.Mask, quad, 3);
                // Story 048: a full stone storey is drawn in the wall's stone material, whatever its block colour.
                if ((inputs.StoneQuarters & 1) != 0) inputs.Key0 = StoneLowerKey;
                if ((inputs.StoneQuarters & 2) != 0) inputs.Key1 = StoneLowerKey;
                if ((inputs.StoneQuarters & 4) != 0) inputs.Key2 = StoneLowerKey;
                if ((inputs.StoneQuarters & 8) != 0) inputs.Key3 = StoneLowerKey;
            }
            if(inputs.HouseQuarters!=0 && OnStep(address.QuadIndex))
            {
                houseOccupancy=new IReadOnlyList<Vector2>[4];ulong stamp=14695981039346656037UL;
                for(int q=0;q<4;q++)
                {
                    var spans=new List<Vector2>();float ground=GroundLevel(quad[q])*_grid.TerrainLevelHeight;
                    for(int level=0;level<_state.LevelCap && level<=Cutaway.HiddenAbove;level++)
                    {
                        var block=new VertexAddress(quad[q],level);
                        if((!_state.Contains(block) && !_state.IsColumn(block)) || IsColumnTower(block) || IsKeepColumn(block))continue;
                        spans.Add(new Vector2(ground+level*_levelHeight,ground+(level+1)*_levelHeight));
                        stamp=unchecked((stamp^(uint)(q*_state.LevelCap+level+1))*1099511628211UL);
                    }
                    houseOccupancy[q]=spans;
                }
                inputs.HouseIntervalStamp=stamp;
            }
            // A gate is an empty level-0 point: its ground quarter is marked in each cell around it.
            if (address.Level == 0 && _gatePieces == null)
                for (int corner = 0; corner < 4; corner++)
                    if (!DualCellMask.Has(solid, corner) && VertexClassifier.IsGateway(ShapeOf(new VertexAddress(quad[corner], 0))))
                        inputs.GateQuarters |= 1 << corner;
            return inputs;
        }

        // The material key of one quarter; 0 where it is empty.
        private int QuarterKey(DualCellAddress address, DualCellMask mask, int[] quad, int quarter)
        {
            if (!DualCellMask.Has(mask.Here, quarter)) return 0;
            var vertex = new VertexAddress(quad[quarter], address.Level);
            _state.TryGetBlock(vertex, out BlockRecord block);
            CellShape shape = DrawnShape(vertex);
            return ((int)shape << 8) | (shape == CellShape.Keep ? 0 : block.ColorIndex);
        }

        private void Rebuild(DualCellAddress address)
        {

            int[] quad = _grid.Quads[address.QuadIndex];
            CellInputs inputs = InputsOf(address, quad,out var houseOccupancy);
            if (_cells.TryGetValue(address, out CellObject cell) && cell.Inputs.Equals(inputs)) return;
            if (TrackRebuiltCells) _rebuiltCells.Add(address);
            DualCellMask mask = inputs.Mask;
            int borderSides = 0;
            for (int side = 0; side < 4; side++)
            {
                _corners[side] = _grid.Vertices[quad[side]];
                _ground[side] = GroundLevel(quad[side]) * _grid.TerrainLevelHeight;
                if (_state.Topology.GetNeighbor(address.QuadIndex, side) < 0) borderSides |= 1 << side;
            }
            _vertices.Clear();
            _markerTriangles.Clear();
            _houseTimberTriangles.Clear();_houseTimberVertices.Clear();_houseTimberNormals.Clear();
            _houseLedgeTriangles.Clear();_houseLedgeVertices.Clear();_houseLedgeNormals.Clear();_houseStoneLower.Clear();
            _bucketKeys.Clear();
            _capTriangles.Clear();
            foreach (List<int> triangles in _quarterTriangles) triangles.Clear();

            _normals.Clear();
            DualHousePieceSet timberKit = mask.Here != 15 && inputs.HouseQuarters != 0 && inputs.WallQuarters != 0 && _wallModules.IsUsable ? _wallModules.Houses : null;
            var timberInputs = ((int)mask.Here, (int)mask.Below, inputs.HouseQuarters,
                timberKit != null ? timberKit.Timber : null,
                timberKit != null ? new Vector3(timberKit.PostWidth, timberKit.PostRise, timberKit.BandHeight) : Vector3.zero,
                new Vector4(_ground[0], _ground[1], _ground[2], _ground[3]),
                inputs.StoneQuarters | inputs.LedgeQuarters << 4);
            bool needsTimber = timberKit != null && inputs.HouseQuarters != 0 && mask.Here != 15;
            bool refreshTimber = needsTimber
                ? !_houseTimberInputs.TryGetValue(address, out var previousTimber) || !previousTimber.Equals(timberInputs)
                : _houseTimberCells.ContainsKey(address) || _houseLedgeCells.ContainsKey(address);
            if (!needsTimber) _houseTimberInputs.Remove(address);
            if (mask.Here != 0)
                DualCellMeshBuilder.Build(_corners, mask, borderSides, _levelHeight, address.Level, _ground, _vertices,
                    _quarterTriangles, inputs.WallQuarters != 0 ? _wallModules : null, inputs.WallQuarters,
                    inputs.WallQuarters != 0 ? _normals : null, inputs.CutLevel ? _capTriangles : null, inputs.AboveWalls, inputs.BelowWalls,
                    inputs.Towers, _look.TowerNeckDip * _levelHeight, inputs.HouseQuarters, refreshTimber ? _houseTimberTriangles : null, inputs.HousesAbove, inputs.HousesBelow,_houseTimberVertices,_houseTimberNormals,_houseFits,address.QuadIndex,houseOccupancy,
                    (inputs.StoneQuarters | inputs.LedgeQuarters | inputs.StoneAbove | inputs.StoneBelow) != 0 || (inputs.HouseQuarters != 0 && _wallModules.Houses != null && _wallModules.Houses.HasStyleKit) ? new DualCellMeshBuilder.HouseStyleInputs
                    { Stone = inputs.StoneQuarters, Ledge = inputs.LedgeQuarters, StoneAbove = inputs.StoneAbove, StoneBelow = inputs.StoneBelow,
                      LedgeVertices = _houseLedgeVertices, LedgeNormals = _houseLedgeNormals, LedgeTriangles = refreshTimber ? _houseLedgeTriangles : null } : null);
            for (int corner = 0; corner < 4 && inputs.GateQuarters != 0; corner++)
            {
                if ((inputs.GateQuarters >> corner & 1) == 0) continue;
                var slab = new DualCellMask((byte)(1 << corner), 0, (byte)(1 << corner));
                DualCellMeshBuilder.Build(_corners, slab, borderSides, _look.GateMarkerHeight * _levelHeight, 0,
                    _ground, _vertices,
                    _markerTriangleLists);
            }

            if (refreshTimber)
            {
                CacheHouseTimber(address);
                if (needsTimber) _houseTimberInputs[address] = timberInputs;
            }
            if (_vertices.Count == 0)
            {
                if (cell == null) return;
                Destroy(cell.Object);
                Destroy(cell.Mesh);
                _cells.Remove(address);
                return;
            }

            // Group the quarters' triangles by (shape, colour): one sub-mesh each.
            for (int quarter = 0; quarter < 4; quarter++)
            {
                if (_quarterTriangles[quarter].Count == 0) continue;
                Bucket(inputs.Key(quarter)).AddRange(_quarterTriangles[quarter]);
            }
            if (_houseStoneLower.Count > 0) Bucket(StoneLowerKey).AddRange(_houseStoneLower);

            if (_capTriangles.Count > 0) Bucket(CutCapKey).AddRange(_capTriangles);
            bool marker = _markerTriangles.Count > 0;
            int count = _bucketKeys.Count + (marker ? 1 : 0);
            var materials = new Material[count];
            for (int i = 0; i < _bucketKeys.Count; i++) materials[i] = MaterialFor(_bucketKeys[i]);
            if (marker) materials[count - 1] = MaterialFor(GateKey);

            if (cell == null)
            {
                var child = new GameObject();
                child.transform.SetParent(transform, false);
                var mesh = new Mesh { name = "Dual Castle Cell" };
                cell = new CellObject
                {
                    Object = child, Mesh = mesh,
                    Renderer = child.AddComponent<MeshRenderer>(), Filter = child.AddComponent<MeshFilter>()
                };
                cell.Filter.sharedMesh = mesh;
                _cells.Add(address, cell);
            }
            cell.Inputs = inputs;
            for (int quarter = 0; quarter < 4; quarter++) cell.QuarterTriangles[quarter] = _quarterTriangles[quarter].Count;
            cell.Object.name = address.ToString();
            cell.Mesh.Clear();
            cell.Mesh.SetVertices(_vertices);
            cell.Mesh.subMeshCount = count;
            for (int i = 0; i < _bucketKeys.Count; i++) cell.Mesh.SetTriangles(_bucketTriangles[i], i, false);
            if (marker) cell.Mesh.SetTriangles(_markerTriangles, count - 1, false);
            SetNormals(cell.Mesh, _vertices.Count, _normals);
            cell.Mesh.RecalculateBounds();
            cell.Renderer.sharedMaterials = materials;
            cell.Renderer.enabled = address.Level <= Cutaway.HiddenAbove;
        }

        // Scratch lists of the two collectors below, reused so a damage mark redraw allocates nothing here (story 050).
        private readonly List<Vector3> _collectVertices = new List<Vector3>();
        private readonly List<int> _collectIndices = new List<int>();
        private readonly List<int> _collectSeen = new List<int>(4);
        private readonly List<Mesh> _collectMeshes = new List<Mesh>();

        /// <summary>
        /// Story 050: the triangles drawn for one block, as corner triples in this view's space: the quarter of the block in every cell round its
        /// point on its level (story 050 "The rule": only the triangles drawn for this block count). What is drawn apart from the cells (house
        /// timber, ledges, flares, tower columns) is not part of a block's triangles. Appends to <paramref name="triangles"/>.
        /// </summary>
        internal void CollectBlockTriangles(VertexAddress block, List<Vector3> triangles)
        {
            if (CollectKeepTriangles(block, triangles, false)) return; // story 049: the authored keep's own faces
            List<Vector3> vertices = _collectVertices;
            List<int> indices = _collectIndices;
            foreach (int quadIndex in _state.Topology.GetVertexQuads(block.VertexIndex))
            {
                if (!_cells.TryGetValue(new DualCellAddress(quadIndex, block.Level), out CellObject cell)) continue;
                int quarter = Array.IndexOf(_grid.Quads[quadIndex], block.VertexIndex);
                if (quarter < 0) continue;
                int count = cell.QuarterTriangles[quarter];
                if (count == 0) continue;
                // The sub-meshes follow the first appearance of each key among the quarters that drew something, and a bucket holds its quarters in order.
                // This mirrors how Rebuild(DualCellAddress) fills _bucketKeys and _bucketTriangles: if that order changes, this lookup must change with it.
                int bucket = 0, offset = 0;
                List<int> seen = _collectSeen;
                seen.Clear();
                for (int q = 0; q < 4; q++)
                {
                    if (cell.QuarterTriangles[q] == 0) continue;
                    int key = cell.Inputs.Key(q), at = seen.IndexOf(key);
                    if (at < 0) { seen.Add(key); at = seen.Count - 1; }
                    if (q == quarter) bucket = at;
                    else if (q < quarter && key == cell.Inputs.Key(quarter)) offset += cell.QuarterTriangles[q];
                }
                cell.Mesh.GetVertices(vertices);
                cell.Mesh.GetTriangles(indices, bucket);
                for (int i = offset; i < offset + count; i++) triangles.Add(vertices[indices[i]]);
            }
        }

        /// <summary>
        /// Story 050: the triangles of the castle's blocks (cells, tower columns, gatehouses, flares, stairs and ramps) and of house timber and opening frames
        /// whose meshes reach within <paramref name="reach"/> of <paramref name="near"/>, as corner triples in this view's space: the triangles of the meshes
        /// <see cref="CollectCastleMeshes"/> gives, in its order. Appends.
        /// </summary>
        internal void CollectCastleTriangles(Vector2 near, float reach, List<Vector3> triangles)
        {
            _collectMeshes.Clear();
            CollectCastleMeshes(near, reach, _collectMeshes);
            foreach (Mesh mesh in _collectMeshes) AppendTriangles(mesh, triangles);
        }

        /// <summary>
        /// Story 050: the meshes <see cref="CollectCastleTriangles"/> takes its triangles from: those of the castle's blocks (cells, tower columns, gatehouses,
        /// flares, stairs and ramps), house timber and opening frames that reach within <paramref name="reach"/> of <paramref name="near"/>. Appends.
        /// </summary>
        internal void CollectCastleMeshes(Vector2 near, float reach, List<Mesh> meshes)
        {
            void Add(Mesh mesh)
            {
                if (mesh == null || mesh.vertexCount == 0) return;
                Bounds bounds = mesh.bounds;
                if (Vector2.Distance(new Vector2(bounds.center.x, bounds.center.z), near) > reach + bounds.extents.magnitude) return;
                meshes.Add(mesh);
            }
            foreach (CellObject cell in _cells.Values) Add(cell.Mesh);
            foreach (GatehouseObject tower in _towers.Values) Add(tower.Mesh);
            if (_keepObject != null) Add(_keepObject.Mesh);
            foreach (GatehouseObject gateway in _gatehouses.Values) Add(gateway.Mesh);
            foreach (GatehouseObject flare in _batters.Values) Add(flare.Mesh);
            foreach (GatehouseObject access in _accessObjects.Values) Add(access.Mesh);
            // Story 050: house timber and the frames of openings, drawn apart from the cells, can cover a patch.
            Add(_houseTimberMesh);
            Add(_houseOpenings?.TimberMesh);
            Add(_houseOpenings?.StoneMesh);
        }

        /// <summary>Story 050: a mesh's triangles as corner triples, sub-mesh by sub-mesh, as <see cref="CollectCastleTriangles"/> takes them. Appends.</summary>
        internal void AppendTriangles(Mesh mesh, List<Vector3> triangles)
        {
            mesh.GetVertices(_collectVertices);
            for (int sub = 0; sub < mesh.subMeshCount; sub++)
            {
                mesh.GetTriangles(_collectIndices, sub);
                foreach (int index in _collectIndices) triangles.Add(_collectVertices[index]);
            }
        }

        /// <summary>Story 050: the triangles of the castle's window panes, as corner triples in this view's space: no damage patch goes over one. Appends.</summary>
        internal void CollectWindowTriangles(List<Vector3> triangles)
        {
            Mesh glass = HouseWindowMesh;
            if (glass == null || glass.vertexCount == 0) return;
            glass.GetVertices(_collectVertices);
            glass.GetTriangles(_collectIndices, 0);
            foreach (int index in _collectIndices) triangles.Add(_collectVertices[index]);
        }

        private void CacheHouseTimber(DualCellAddress address)
        {
            if(_houseLedgeTriangles.Count==0){if(_houseLedgeCells.Remove(address)) _houseTimberDirty=true;}
            else{_houseTimberDirty=true;_houseLedgeCells[address]=new WallModule(_houseLedgeVertices.ToArray(),_houseLedgeNormals.ToArray(),_houseLedgeTriangles.ToArray());}
            if(_houseTimberTriangles.Count==0)
            {
                if(_houseTimberCells.Remove(address)) _houseTimberDirty=true;
                return;
            }
            _houseTimberDirty=true;
            _houseTimberCells[address]=new WallModule(_houseTimberVertices.ToArray(),_houseTimberNormals.ToArray(),_houseTimberTriangles.ToArray());
        }

        private void RebuildHouseTimber()
        {
            if(!_houseTimberDirty && _drawnCut==Cutaway.HiddenAbove) return;
            _houseTimberDirty=false;
            var vertices=_mergedHouseTimberVertices;var normals=_mergedHouseTimberNormals;var triangles=_mergedHouseTimberTriangles;var ledges=_mergedHouseLedgeTriangles;
            vertices.Clear();normals.Clear();triangles.Clear();ledges.Clear();
            foreach(var pair in _houseTimberCells)
            {
                if(pair.Key.Level>=Cutaway.HiddenAbove) continue;
                int start=vertices.Count;vertices.AddRange(pair.Value.Vertices);normals.AddRange(pair.Value.Normals);
                foreach(int index in pair.Value.Triangles) triangles.Add(start+index);
            }
            // Story 048: the stone ledges ride in the same mesh as a second sub-mesh in the wall's stone material.
            foreach(var pair in _houseLedgeCells)
            {
                if(pair.Key.Level>=Cutaway.HiddenAbove) continue;
                int start=vertices.Count;vertices.AddRange(pair.Value.Vertices);normals.AddRange(pair.Value.Normals);
                foreach(int index in pair.Value.Triangles) ledges.Add(start+index);
            }
            if(triangles.Count==0 && ledges.Count==0)
            {
                if(_houseTimberObject!=null) _houseTimberObject.SetActive(false);
                if(_houseTimberMesh!=null) _houseTimberMesh.Clear();
                return;
            }
            if(_houseTimberObject==null)
            {
                _houseTimberObject=new GameObject("House Timber");_houseTimberObject.transform.SetParent(transform,false);
                _houseTimberMesh=new Mesh {name="House Timber", indexFormat=UnityEngine.Rendering.IndexFormat.UInt32};
                _houseTimberObject.AddComponent<MeshFilter>().sharedMesh=_houseTimberMesh;
                _houseTimberObject.AddComponent<MeshRenderer>();
            }
            _houseTimberObject.GetComponent<MeshRenderer>().sharedMaterials=ledges.Count>0?new[]{MaterialFor(TowerDoorKey),MaterialFor(StoneLowerKey)}:new[]{MaterialFor(TowerDoorKey)};
            _houseTimberObject.SetActive(true);_houseTimberMesh.Clear();_houseTimberMesh.SetVertices(vertices);
            _houseTimberMesh.subMeshCount=ledges.Count>0?2:1;
            _houseTimberMesh.SetNormals(normals);_houseTimberMesh.SetTriangles(triangles,0,false);
            if(ledges.Count>0)_houseTimberMesh.SetTriangles(ledges,1,false);
            _houseTimberMesh.RecalculateBounds();
        }

        // Authored vertices keep the normals of their pieces; procedural ones (zero in `normals`, or after its end) get recalculated
        // ones. A mesh with authored faces only needs no recalculation (story 044).
        private void SetNormals(Mesh mesh, int vertexCount, List<Vector3> normals)
        {
            bool authoredOnly = normals.Count == vertexCount;
            for (int i = 0; i < normals.Count && authoredOnly; i++) authoredOnly = normals[i] != Vector3.zero;
            if (authoredOnly)
            {
                mesh.SetNormals(normals);
                return;
            }
            mesh.RecalculateNormals();
            if (normals.Count == 0) return;
            mesh.GetNormals(_meshNormals);
            for (int i = 0; i < normals.Count; i++)
                if (normals[i] != Vector3.zero) _meshNormals[i] = normals[i];
            mesh.SetNormals(_meshNormals);
        }

        // The shape whose look a block or column takes.
        private CellShape DrawnShape(VertexAddress vertex)
        {
            // A column (story 040) is a stone pier: drawn as wall, from the first solid below up to the block it holds.
            CellShape shape = ShapeOf(vertex);
            if (shape == CellShape.Column) shape = CellShape.Wall;
            // Story 017: a block over a gatehouse passage joins it as one gate block (a walkway over the passage).
            return vertex.Level > 0 && shape != CellShape.Keep &&
                ShapeOf(new VertexAddress(vertex.VertexIndex, 0)) == CellShape.Gatehouse ? CellShape.Gatehouse : shape;
        }

        // The material of a (shape, colour index) key, made once from the palette's building material.
        private Material MaterialFor(int key)
        {
            if (_materials.TryGetValue(key, out Material material)) return material;
            if (key == GateKey)
                material = Tinted("Gate marker", _look.GateMarkerColor);
            else if (key == PortcullisKey)
                material = Tinted("Portcullis", _look.PortcullisColor);
            else if (key == FlareKey)
                material = Tinted("Tower flare", _look.TowerFlareColor);
            else if (key == CutCapKey)
                material = Tinted("Cut cap", _look.CutCapColor);
            else if (key == AccessStoneKey)
                material = Tinted("Access stone", _look.AccessStoneColor);
            else if (key == TowerDoorKey)
                material = Tinted("Tower door", _look.TowerDoorColor);
            else if (key == KeepStoneKey)
                material = Tinted("Keep stone", _look.KeepStoneColor);
            else if (key == KeepRoofKey)
                material = Tinted("Keep roof", _look.KeepRoofColor);
            else
            {
                var shape = (CellShape)(key >> 8);
                if (shape == CellShape.Keep) return _materials[key] = _keepMaterial;
                string part = key >> 8 > CapShape ? "Tower " + (TowerCap)((key >> 8) - CapShape) : shape.ToString();
                material = Tinted(part + " " + (key & 0xFF), ShapeColor(key));
            }
            _materials.Add(key, material);
            return material;
        }

        // The colour of a (shape or cap, colour index) key.
        private Color ShapeColor(int key)
        {
            var shape = (CellShape)(key >> 8);
            var cap = (TowerCap)((key >> 8) - CapShape);
            DualShapeLook look = cap == TowerCap.Crown ? _look.TowerCrown : cap == TowerCap.Cone ? _look.TowerCone : shape == CellShape.House ? _look.House :
                shape == CellShape.Tower ? _look.Tower : shape == CellShape.Gatehouse ? _look.Gatehouse : _look.Wall;
            Color plaster = CastleVisualStyle.Palette.Color(CastleVisualStyle.Palette.Plaster[(key & 0xFF) % CastleVisualStyle.Palette.Plaster.Length]);
            return Color.Lerp(look.Color, plaster, look.ColorTint);
        }

        private Material Tinted(string name, Color color) =>
            new Material(_blockTemplate) { name = "Dual " + name, color = color };
    }
}
