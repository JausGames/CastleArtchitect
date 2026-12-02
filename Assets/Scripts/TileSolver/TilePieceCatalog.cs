using System;
using System.Collections.Generic;
using UnityEngine;

namespace CastleArchitect.TileSolver
{
    /// <summary>The simple shape used to draw a resolved cell. New kinds are appended so saved values keep their meaning.</summary>
    public enum TilePieceKind { Fallback, Wall, Corner, Tower, Gate, Keep, House }

    /// <summary>Designer-tunable placeholder proportions, as fractions of the cell width or the level height.</summary>
    [Serializable]
    public sealed class PieceProportions
    {
        [Range(0.2f, 1f)] [SerializeField] private float _footprintFraction = 0.7f;
        [Range(0.05f, 1f)] [SerializeField] private float _wallThickness = 0.35f;
        [Range(0.05f, 1f)] [SerializeField] private float _armThickness = 0.28f;
        [Range(0.05f, 1f)] [SerializeField] private float _walkwayWidth = 0.5f;
        [Range(0.01f, 0.5f)] [SerializeField] private float _walkwayHeight = 0.12f;
        [Range(0.1f, 1f)] [SerializeField] private float _towerDiameter = 0.42f;
        [Range(1f, 2f)] [SerializeField] private float _towerCapSpread = 1.35f;
        [Range(0.1f, 2f)] [SerializeField] private float _towerCapRise = 0.7f;
        [Range(0f, 0.3f)] [SerializeField] private float _houseInset = 0.05f;
        [Range(0.1f, 2f)] [SerializeField] private float _roofRise = 0.55f;
        [Range(0.05f, 1f)] [SerializeField] private float _gatePostWidth = 0.22f;
        [Range(0.05f, 1f)] [SerializeField] private float _gateDoorHeight = 0.78f;
        [Range(0.02f, 0.5f)] [SerializeField] private float _gateDoorThickness = 0.14f;
        [Range(0.05f, 0.5f)] [SerializeField] private float _gateLintelHeight = 0.22f;
        [Range(0.2f, 1f)] [SerializeField] private float _keepBase = 0.86f;
        [Range(0.01f, 0.5f)] [SerializeField] private float _keepCrownHeight = 0.12f;
        [Range(4, 32)] [SerializeField] private int _capSegments = 10;
        // Story 021: wall-top defences, chosen by rule from shape and height (art bible 6).
        [Range(0, 4)] [SerializeField] private int _slitsPerLevel = 1;
        [Range(1, 16)] [SerializeField] private int _hoardingHeight = 3;
        [Range(1, 16)] [SerializeField] private int _machicolationHeight = 4;
        [Range(0.05f, 0.6f)] [SerializeField] private float _hoardingDepth = 0.22f;
        [Range(0.1f, 1f)] [SerializeField] private float _hoardingRise = 0.55f;
        [Range(1f, 2f)] [SerializeField] private float _machicolationSpread = 1.45f;
        [Range(4, 16)] [SerializeField] private int _machicolationCorbels = 8;
        // Story 022: roof forms, chimneys and house styles, chosen by rule from the footprint and context (art bible 6).
        [Range(1, 32)] [SerializeField] private int _chimneyCells = 4;
        [Range(2, 16)] [SerializeField] private int _hipMinCells = 4;
        [Range(0.3f, 1f)] [SerializeField] private float _hipCompactFill = 0.72f;
        [Range(0.5f, 1f)] [SerializeField] private float _chimneyRidgeFraction = 0.8f;
        [Range(0.1f, 1f)] [SerializeField] private float _stoneSocleHeight = 0.27f;
        [Range(0.02f, 0.15f)] [SerializeField] private float _timberBeam = 0.06f;
        [Range(0.15f, 0.45f)] [SerializeField] private float _timberStudOffset = 0.32f;

        /// <summary>Fraction of the shortest cell edge used as the nominal piece width.</summary>
        public float FootprintFraction => _footprintFraction;
        /// <summary>Wall core width, as a fraction of piece width.</summary>
        public float WallThickness => _wallThickness;
        /// <summary>Wall arm width toward a joined side, as a fraction of piece width.</summary>
        public float ArmThickness => _armThickness;
        /// <summary>Walkway slab width on an exposed wall top, as a fraction of piece width.</summary>
        public float WalkwayWidth => _walkwayWidth;
        /// <summary>Walkway slab thickness, as a fraction of level height.</summary>
        public float WalkwayHeight => _walkwayHeight;
        /// <summary>Tower diameter, as a fraction of piece width.</summary>
        public float TowerDiameter => _towerDiameter;
        /// <summary>Tower cap base radius relative to the tower radius.</summary>
        public float TowerCapSpread => _towerCapSpread;
        /// <summary>Tower cap cone height, as a fraction of level height.</summary>
        public float TowerCapRise => _towerCapRise;
        /// <summary>House inset from an exposed cell edge, as a fraction of the shortest cell edge. Joined edges get none.</summary>
        public float HouseInset => _houseInset;
        /// <summary>Roof rise over half an average cell edge, as a fraction of level height.</summary>
        public float RoofRise => _roofRise;
        /// <summary>Gate post width, as a fraction of piece width.</summary>
        public float GatePostWidth => _gatePostWidth;
        /// <summary>Closed door height, as a fraction of level height.</summary>
        public float GateDoorHeight => _gateDoorHeight;
        /// <summary>Closed door thickness, as a fraction of piece width.</summary>
        public float GateDoorThickness => _gateDoorThickness;
        /// <summary>Gate lintel thickness, as a fraction of level height.</summary>
        public float GateLintelHeight => _gateLintelHeight;
        /// <summary>Keep body width, as a fraction of piece width.</summary>
        public float KeepBase => _keepBase;
        /// <summary>Keep crown thickness, as a fraction of level height.</summary>
        public float KeepCrownHeight => _keepCrownHeight;
        /// <summary>Segments around a tower cap cone.</summary>
        public int CapSegments => _capSegments;
        /// <summary>
        /// Arrow slits per level on each wall or tower face that looks toward the nearest spawn edge (story 021,
        /// <c>slits_per_level</c>). A face gets this many on every level it rises, so the count follows height.
        /// </summary>
        public int SlitsPerLevel => _slitsPerLevel;
        /// <summary>Wall top height, in levels, from which its outer faces carry a timber hoarding (<c>hoarding_height</c>).</summary>
        public int HoardingHeight => _hoardingHeight;
        /// <summary>Tower top height, in levels, from which it carries stone machicolations under its cap (<c>machicolation_height</c>).</summary>
        public int MachicolationHeight => _machicolationHeight;
        /// <summary>How far a hoarding gallery overhangs the wall face, as a fraction of piece width.</summary>
        public float HoardingDepth => _hoardingDepth;
        /// <summary>Hoarding gallery height, floor to eaves, as a fraction of level height.</summary>
        public float HoardingRise => _hoardingRise;
        /// <summary>Machicolated parapet diameter relative to the tower diameter; the corbels reach out to it.</summary>
        public float MachicolationSpread => _machicolationSpread;
        /// <summary>Stone corbels in the ring under a machicolated tower parapet.</summary>
        public int MachicolationCorbels => _machicolationCorbels;
        /// <summary>
        /// Roof cells per chimney (story 022, <c>chimney_cells</c>): a roof gets one chimney per this many cells, rounded
        /// down, and every roof of two or more cells gets at least one. Chimneys stand on the ridge.
        /// </summary>
        public int ChimneyCells => _chimneyCells;
        /// <summary>Fewest cells a footprint at least two cells wide needs before its roof becomes hipped (story 022).</summary>
        public int HipMinCells => _hipMinCells;
        /// <summary>
        /// How much of its bounding box a footprint must fill to count as a compact block with a hipped roof (story 022).
        /// A footprint at least two cells wide that fills less is an L or T and gets valleys where its ridges meet.
        /// </summary>
        public float HipCompactFill => _hipCompactFill;
        /// <summary>A chimney may only stand where the roof reaches this fraction of its highest rise, so it sits on the ridge.</summary>
        public float ChimneyRidgeFraction => _chimneyRidgeFraction;
        /// <summary>
        /// Stone ground floor style (a house against a wall): height of the Kiln Stone base on a one-storey house, as a
        /// fraction of level height. A house with a storey above gets its whole ground storey in stone.
        /// </summary>
        public float StoneSocleHeight => _stoneSocleHeight;
        /// <summary>Timber-framed style (a house on a terrace): beam thickness, as a fraction of level height.</summary>
        public float TimberBeam => _timberBeam;
        /// <summary>Timber-framed style: distance of each upright stud from the façade middle, as a fraction of the edge length.</summary>
        public float TimberStudOffset => _timberStudOffset;
    }

    /// <summary>An authored piece variant with four horizontal and two vertical join profiles.</summary>
    [Serializable]
    public sealed class TilePieceDefinition
    {
        [SerializeField] private string _id;
        [SerializeField] private string _blockTypeId;
        [SerializeField] private TilePieceKind _kind;
        [SerializeField] private byte _requiredOn;
        [SerializeField] private byte _requiredOff;
        [SerializeField] private byte _sideProfiles;
        [SerializeField] private byte _bottomProfile;
        [SerializeField] private byte _topProfile;
        [Min(0f)] [SerializeField] private float _cost;
        [SerializeField] private Material _material;

        /// <summary>Stable ID used to break exact cost ties.</summary>
        public string Id => _id;
        /// <summary>Shape key this variant draws (tower, house, wall, gate, keep), or * for a universal fallback.</summary>
        public string BlockTypeId => _blockTypeId;
        /// <summary>Placeholder shape family.</summary>
        public TilePieceKind Kind => _kind;
        /// <summary>Base selection cost before deterministic jitter.</summary>
        public float Cost => _cost;
        /// <summary>Saved material referenced by the preview scene and player.</summary>
        public Material Material => _material;
        /// <summary>Four one-bit side profile IDs, packed in canonical edge order.</summary>
        public byte SideProfiles => _sideProfiles;
        /// <summary>Profile ID at the bottom face: 0 is exposed, 1 joins a block below.</summary>
        public int BottomProfile => _bottomProfile;
        /// <summary>Profile ID at the top face: 0 is exposed, 1 joins a block above.</summary>
        public int TopProfile => _topProfile;

        /// <summary>Create an authored piece variant.</summary>
        public TilePieceDefinition(string id, string blockTypeId, TilePieceKind kind, byte requiredOn,
            byte requiredOff, byte sideProfiles, byte bottomProfile, byte topProfile, float cost, Material material)
        {
            _id = id;
            _blockTypeId = blockTypeId;
            _kind = kind;
            _requiredOn = requiredOn;
            _requiredOff = requiredOff;
            _sideProfiles = (byte)(sideProfiles & 15);
            _bottomProfile = (byte)(bottomProfile & 1);
            _topProfile = (byte)(topProfile & 1);
            _cost = cost;
            _material = material;
        }

        /// <summary>Whether the eight-corner pattern permits this variant.</summary>
        public bool Accepts(byte mask) => (mask & _requiredOn) == _requiredOn && (mask & _requiredOff) == 0;

        /// <summary>Get side profile ID 0 (capped) or 1 (joined) for canonical edge 0–3.</summary>
        public int Profile(int side) => (_sideProfiles >> side) & 1;
    }

    /// <summary>Inspector-editable variants with a cached lookup for all 256 corner masks.</summary>
    [CreateAssetMenu(menuName = "Castle Architect/Tile Piece Catalog")]
    public sealed class TilePieceCatalog : ScriptableObject
    {
        [SerializeField] private List<TilePieceDefinition> _definitions = new List<TilePieceDefinition>();
        [SerializeField] private PieceProportions _proportions = new PieceProportions();
        private List<TilePieceDefinition>[] _byMask;

        /// <summary>Authored variants, including guaranteed fallback profiles.</summary>
        public IReadOnlyList<TilePieceDefinition> Definitions => _definitions;

        /// <summary>Placeholder proportions shared by every piece in this catalog.</summary>
        public PieceProportions Proportions => _proportions ?? (_proportions = new PieceProportions());

        /// <summary>Return variants whose eight-corner requirements accept this exact mask.</summary>
        public IReadOnlyList<TilePieceDefinition> Candidates(byte mask)
        {
            if (_byMask == null) BuildLookup();
            return _byMask[mask];
        }

        /// <summary>Replace the catalog with designer-authored variants and rebuild the mask lookup.</summary>
        public void SetDefinitions(IEnumerable<TilePieceDefinition> definitions)
        {
            _definitions = new List<TilePieceDefinition>(definitions);
            BuildLookup();
        }

        private void OnEnable() => BuildLookup();
        private void OnValidate() => BuildLookup();

        private void BuildLookup()
        {
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (TilePieceDefinition definition in _definitions)
                if (definition == null || string.IsNullOrWhiteSpace(definition.Id) || !ids.Add(definition.Id) ||
                    string.IsNullOrWhiteSpace(definition.BlockTypeId) || definition.Cost < 0f ||
                    definition.BottomProfile > 1 || definition.TopProfile > 1)
                    throw new InvalidOperationException("Tile piece IDs must be unique and costs nonnegative.");

            _byMask = new List<TilePieceDefinition>[256];
            for (int mask = 0; mask < 256; mask++)
            {
                var candidates = new List<TilePieceDefinition>();
                foreach (TilePieceDefinition definition in _definitions)
                    if (definition.Accepts((byte)mask)) candidates.Add(definition);
                _byMask[mask] = candidates;
            }
        }
    }
}
