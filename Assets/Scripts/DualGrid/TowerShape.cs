using CastleArchitect.Building;
using UnityEngine;

namespace CastleArchitect.DualGrid
{
    /// <summary>
    /// What an octagon tower looks like with nothing cut away (story 045), for everything that sits on it: kill marks, the firing point and
    /// damage shards. Lengths are world units; heights are over the top of the tower's highest block unless said otherwise.
    /// From <see cref="DualCastleView.TryGetTowerShape"/>.
    /// </summary>
    public readonly struct TowerShape
    {
        /// <summary>Where the shaft stands, its size and its turn.</summary>
        public readonly TowerShaft Shaft;

        /// <summary>The cap on the tower.</summary>
        public readonly TowerCap Cap;

        /// <summary>Height of the crown's floor or the cone's tip; 0 without a cap.</summary>
        public readonly float CapRise;

        /// <summary>Distance from the axis to the sides of the crown or the eave; without a cap, of the shaft.</summary>
        public readonly float CapApothem;

        /// <summary>Height of the upper edge of the cone's eave; 0 without a cone.</summary>
        public readonly float EaveHeight;

        /// <summary>Distance of a crenel's middle from the axis; 0 without a crown.</summary>
        public readonly float CrenelDistance;

        /// <summary>Size of a crenel: outward (x), over the floor (y) and along its side (z); zero without a crown.</summary>
        public readonly Vector3 CrenelSize;

        /// <summary>Height over the ground point where the bare shaft starts: over a battered foot, a plinth, or the blocks the tower stands on.</summary>
        public readonly float ShaftStart;

        /// <summary>Distance from the axis to the sides of the foot or the plinth on the ground; without one, of the shaft.</summary>
        public readonly float FootApothem;

        /// <summary>Create a shape.</summary>
        public TowerShape(TowerShaft shaft, TowerCap cap, float capRise, float capApothem, float eaveHeight, float crenelDistance, Vector3 crenelSize,
            float shaftStart, float footApothem)
        {
            Shaft = shaft;
            Cap = cap;
            CapRise = capRise;
            CapApothem = capApothem;
            EaveHeight = eaveHeight;
            CrenelDistance = crenelDistance;
            CrenelSize = crenelSize;
            ShaftStart = shaftStart;
            FootApothem = footApothem;
        }

        /// <summary>
        /// Where a shot toward <paramref name="toward"/> (grid plane) leaves the cap, from the middle of the tower's top: past the edge of the
        /// crown at the height of its crenels, or past the cone's eave, so that nothing of the tower is in its way. Zero without a cap.
        /// </summary>
        public Vector3 FiringOffset(Vector2 toward, float clearance)
        {
            if (Cap == TowerCap.None || toward == Vector2.zero) return Vector3.zero;
            Vector2 flat = toward.normalized;
            flat *= (CapApothem + clearance) / Vector2.Dot(flat, Shaft.NormalToward(flat));
            return new Vector3(flat.x, Cap == TowerCap.Crown ? CapRise + CrenelSize.y : EaveHeight * 0.5f, flat.y);
        }

        /// <summary>Height of the top of the tower at <paramref name="distance"/> from its axis: the crown's floor, or the slope of the cone.</summary>
        public float SurfaceAt(float distance) =>
            Cap == TowerCap.Cone ? Mathf.Lerp(CapRise, EaveHeight, distance / CapApothem) : CapRise;
    }
}
