using CastleArchitect.Pathfinding;

namespace CastleArchitect.Siege
{
    /// <summary>
    /// The building kinds the distraction score weighs (story 074): a column counts as a wall; a gatehouse and a drawbridge count as a
    /// gate; open ground and the keep are never a distraction target.
    /// </summary>
    public enum DistractionKind
    {
        /// <summary>Not a target: open ground or the keep.</summary>
        None,
        /// <summary>A tower.</summary>
        Tower,
        /// <summary>A house.</summary>
        House,
        /// <summary>A wall, a derived stair or a column.</summary>
        Wall,
        /// <summary>A gate, a gatehouse or a drawbridge.</summary>
        Gate
    }

    /// <summary>
    /// The settings of the distraction score (story 074), the <c>distraction</c> block of <c>WaveData.json</c> (schema in
    /// <c>WaveData.md</c>). Immutable. The rule they drive is written on <see cref="DistractionScore"/> and <see cref="DistractionField"/>.
    /// </summary>
    public sealed class DistractionSettings
    {
        /// <summary>A unit gains score toward each building within this distance (grid XZ, world units) every second it is there.</summary>
        public float NearRadius { get; }

        /// <summary>Score a second near a tower.</summary>
        public float NearWeightTower { get; }

        /// <summary>Score a second near a house.</summary>
        public float NearWeightHouse { get; }

        /// <summary>Score a second near a wall or column.</summary>
        public float NearWeightWall { get; }

        /// <summary>Score a second near a gate, gatehouse or drawbridge.</summary>
        public float NearWeightGate { get; }

        /// <summary>Score toward a tower each time one of its shots hits the unit.</summary>
        public float HitWeight { get; }

        /// <summary>Exponential fade rate of every score: score times exp(-fade x seconds).</summary>
        public float FadePerSecond { get; }

        /// <summary>Seconds after a raid ends or is given up during which the unit gains no score and diverts to nothing.</summary>
        public float CooldownSeconds { get; }

        /// <summary>A target whose approach costs more than this (path cost) is given up.</summary>
        public float GiveUpPathCost { get; }

        /// <summary>Distance (grid XZ, world units) within which a diverting unit calls the units around it.</summary>
        public float RaidCallRadius { get; }

        /// <summary>Score a called unit gains at distance zero from the caller, at chain depth 0.</summary>
        public float RaidCallPoints { get; }

        /// <summary>Each step of the call chain multiplies the call points by this.</summary>
        public float RaidCallChainFactor { get; }

        /// <summary>Create the settings; values are taken as given (the wave data file is the place they are checked).</summary>
        public DistractionSettings(float nearRadius, float nearWeightTower, float nearWeightHouse, float nearWeightWall, float nearWeightGate,
            float hitWeight, float fadePerSecond, float cooldownSeconds, float giveUpPathCost, float raidCallRadius, float raidCallPoints,
            float raidCallChainFactor)
        {
            NearRadius = nearRadius;
            NearWeightTower = nearWeightTower;
            NearWeightHouse = nearWeightHouse;
            NearWeightWall = nearWeightWall;
            NearWeightGate = nearWeightGate;
            HitWeight = hitWeight;
            FadePerSecond = fadePerSecond;
            CooldownSeconds = cooldownSeconds;
            GiveUpPathCost = giveUpPathCost;
            RaidCallRadius = raidCallRadius;
            RaidCallPoints = raidCallPoints;
            RaidCallChainFactor = raidCallChainFactor;
        }

        /// <summary>
        /// The distraction kind of a path cell kind: a column or wall (a stair is read as a wall by the pathfinder) is a wall; a gatehouse
        /// and a drawbridge are a gate; open ground and the keep are <see cref="DistractionKind.None"/>.
        /// </summary>
        public static DistractionKind KindOf(PathCellKind kind)
        {
            switch (kind)
            {
                case PathCellKind.Tower: return DistractionKind.Tower;
                case PathCellKind.House: return DistractionKind.House;
                case PathCellKind.Wall:
                case PathCellKind.Column: return DistractionKind.Wall;
                case PathCellKind.Gate:
                case PathCellKind.Gatehouse:
                case PathCellKind.Drawbridge: return DistractionKind.Gate;
                default: return DistractionKind.None;
            }
        }

        /// <summary>The score a second near a building of path kind <paramref name="kind"/>; 0 for open ground and the keep.</summary>
        public float NearWeightOf(PathCellKind kind)
        {
            switch (KindOf(kind))
            {
                case DistractionKind.Tower: return NearWeightTower;
                case DistractionKind.House: return NearWeightHouse;
                case DistractionKind.Wall: return NearWeightWall;
                case DistractionKind.Gate: return NearWeightGate;
                default: return 0f;
            }
        }
    }
}
