using CastleArchitect.Building;
using CastleArchitect.DualGrid;
using UnityEngine;
using CastleArchitect.View;

namespace CastleArchitect.Siege
{
    /// <summary>
    /// The marks one tower has earned (story 012, art bible 4.3 and 6; drawn over the tower point's vertex region since story 037): Ember Gold notches stacking up the shaft, one per
    /// kill, a crown band instead once the notch cap is passed, and soot on the crenels facing its first shot. Holds the
    /// state (kills, soot side) and redraws its few boxes whenever either changes. All parts sit on the grade-exempt layer
    /// like the damage marks, so they keep their colour in Lose.
    /// </summary>
    internal sealed class TowerMarkView
    {
        private const int Crenels = 8; // the ring of merlons on an exposed tower top

        private readonly SiegeLookSettings.MarkLook _look;
        private readonly Material _gold;
        private readonly Material _soot;
        private readonly GameObject _root;
        private int _kills;
        private float _sootAngle;
        private (TowerShape Shape, float Top, int Kills, float SootAngle)? _drawn; // what the marks on an octagon tower were drawn for (story 045)

        /// <summary>Create the (empty) mark holder for the tower on grid point <paramref name="vertexIndex"/>, under <paramref name="parent"/>.</summary>
        public TowerMarkView(Transform parent, int vertexIndex, SiegeLookSettings.MarkLook look, Material gold, Material soot)
        {
            _look = look;
            _gold = gold;
            _soot = soot;
            _root = new GameObject("Tower Marks " + vertexIndex);
            _root.transform.SetParent(parent, false);
        }

        /// <summary>Kills credited to this tower so far, capped at one past the notch cap (the crown stage).</summary>
        public int Kills => _kills;

        /// <summary>Whether a kill would change the marks (false once the crown is on).</summary>
        public bool CanAddKill => _kills <= _look.notch_cap;

        /// <summary>Count one more kill. Past the crown stage nothing changes.</summary>
        public void AddKill()
        {
            if (CanAddKill) _kills++;
        }

        /// <summary>Set the side the soot is on: the grid-space angle (radians from +X toward +Z) of the tower's first shot.</summary>
        public void SetSootAngle(float radians) => _sootAngle = radians;

        /// <summary>Remove the marks from the scene.</summary>
        public void Destroy() => Object.Destroy(_root);

        /// <summary>Hide the marks above <paramref name="plane"/> (grid-local height, the cutaway's cut) and show the rest.</summary>
        public void ApplyCut(float plane)
        {
            foreach (Transform child in _root.transform)
                child.gameObject.SetActive(_root.transform.localPosition.y + child.localPosition.y < plane);
        }

        /// <summary>
        /// Rebuild the marks on an octagon tower (story 045) whose point lies at the height <paramref name="ground"/> and whose highest block ends
        /// at <paramref name="top"/> (grid space). The notches are octagon bands round the bare shaft. The crown band runs round the ring of a
        /// crown, or round the shaft right under the eave of a cone. The soot lies on the crenels that face the first shot, or on those sides of
        /// the eave; on a stump without a cap, on the edge of its top. Does nothing when all of that is as it was drawn.
        /// </summary>
        public void Redraw(TowerShape shape, float ground, float top, float blockHeight)
        {
            var now = (shape, top, _kills, _sootAngle);
            if (_drawn.HasValue && _drawn.Value.Equals(now)) return;
            _drawn = now;
            foreach (Transform child in _root.transform) Object.Destroy(child.gameObject);
            TowerShaft shaft = shape.Shaft;
            _root.transform.localPosition = new Vector3(shaft.Centre.x, ground, shaft.Centre.y);
            top -= ground;
            float turn = -shaft.Turn * Mathf.Rad2Deg;
            void Band(string name, float apothem, float middle, float height)
            {
                GameObject band = CastleVisualStyle.Octagon(_root.transform, name, Vector3.up * middle, new Vector3(apothem, height, apothem), _gold);
                band.transform.localRotation = Quaternion.Euler(0f, turn, 0f);
            }

            if (_kills > _look.notch_cap)
            {
                float height = _look.crown_height * blockHeight, standsOut = shaft.Apothem * (_look.crown_radius_over_shaft - 1f);
                if (shape.Cap == TowerCap.Crown) Band("Crown band", shape.CapApothem + standsOut, top + shape.CapRise * 0.5f, height);
                else Band("Crown band", shaft.Apothem + standsOut, top - height * 0.5f, height);
            }
            else
            {
                // As below, from where the bare shaft starts.
                float height = _look.notch_height * blockHeight, first = shape.ShaftStart + _look.notch_first_lift * blockHeight;
                float pitch = _look.notch_spacing * blockHeight;
                if (_look.notch_cap > 1) pitch = Mathf.Min(pitch, (top - first - height) / (_look.notch_cap - 1));
                for (int i = 0; i < _kills; i++)
                    Band("Kill notch " + i, shaft.Apothem * _look.notch_radius_over_shaft, first + i * pitch + height * 0.5f, height);
            }

            bool crenels = shape.Cap == TowerCap.Crown, eave = shape.Cap == TowerCap.Cone;
            float depth = _look.soot_eave_depth * blockHeight, edge = eave ? shape.EaveHeight : depth;
            Vector3 size = crenels ? shape.CrenelSize * _look.soot_grow : new Vector3(depth * _look.soot_grow, edge * _look.soot_grow,
                2f * shape.CapApothem * Mathf.Tan(Mathf.PI / TowerShaft.Sides));
            float distance = crenels ? shape.CrenelDistance : shape.CapApothem - depth * 0.5f;
            float middleOfSoot = top + (eave ? edge * 0.5f : -edge * 0.5f);
            if (crenels)
            {
                // The lower bevel of the cover lies under the floor, or the crenel's foot would show beside it.
                float over = shape.CrenelSize.y * (1f + _look.soot_grow) * 0.5f;
                size.y = over / (1f - CastleVisualStyle.BevelFraction);
                middleOfSoot = top + shape.CapRise + over - size.y * 0.5f;
            }
            int facing = shaft.SideToward(new Vector2(Mathf.Cos(_sootAngle), Mathf.Sin(_sootAngle)));
            for (int offset = -(_look.soot_merlon_count - 1) / 2; offset <= _look.soot_merlon_count / 2; offset++)
            {
                Vector2 outward = shaft.Normal(facing + offset) * distance;
                GameObject cover = CastleVisualStyle.Box(_root.transform, crenels ? "Crenel soot" : "Eave soot",
                    new Vector3(outward.x, middleOfSoot, outward.y), size, _soot, true);
                cover.transform.localRotation = Quaternion.Euler(0f, turn - 360f * (facing + offset) / TowerShaft.Sides, 0f);
            }
            CastleArchitect.View.GradeExempt.Assign(_root); // marks keep their colour in Lose (art bible 2.5)
        }

        /// <summary>
        /// Rebuild the marks on a procedurally drawn tower whose shaft stands at <paramref name="axis"/> (grid space, ground level) with the
        /// given shaft diameter, <paramref name="blocks"/> blocks tall, each <paramref name="blockHeight"/> high.
        /// </summary>
        public void Redraw(Vector3 axis, float shaftDiameter, int blocks, float blockHeight)
        {
            _drawn = null;
            foreach (Transform child in _root.transform) Object.Destroy(child.gameObject);
            _root.transform.localPosition = axis;
            float top = blocks * blockHeight;

            if (_kills > _look.notch_cap)
            {
                float crown = _look.crown_height * blockHeight;
                CastleVisualStyle.Column(_root.transform, "Crown band", new Vector3(0f, top - crown * 0.5f, 0f),
                    new Vector3(shaftDiameter * _look.crown_radius_over_shaft, crown, shaftDiameter * _look.crown_radius_over_shaft), _gold);
            }
            else
            {
                // Notches rise from the base; the pitch shrinks on a short tower so the whole stack fits under the top.
                float height = _look.notch_height * blockHeight;
                float first = _look.notch_first_lift * blockHeight;
                float pitch = _look.notch_spacing * blockHeight;
                if (_look.notch_cap > 1) pitch = Mathf.Min(pitch, (top - first - height) / (_look.notch_cap - 1));
                for (int i = 0; i < _kills; i++)
                    CastleVisualStyle.Column(_root.transform, "Kill notch " + i,
                        new Vector3(0f, first + i * pitch + height * 0.5f, 0f),
                        new Vector3(shaftDiameter * _look.notch_radius_over_shaft, height, shaftDiameter * _look.notch_radius_over_shaft), _gold);
            }

            // Soot: dark covers over the crenels around the one that faces the first shot (crenel i is centred at (i + 0.5) * 45 degrees).
            int facing = Mathf.FloorToInt(_sootAngle / (Mathf.PI * 2f / Crenels));
            for (int offset = -(_look.soot_merlon_count - 1) / 2; offset <= _look.soot_merlon_count / 2; offset++)
            {
                float angle = (Mathf.Repeat(facing + offset, Crenels) + 0.5f) * Mathf.PI * 2f / Crenels;
                Vector3 radial = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                GameObject cover = CastleVisualStyle.Box(_root.transform, "Crenel soot",
                    radial * shaftDiameter * _look.soot_ring_radius + Vector3.up * (top + _look.soot_lift * blockHeight),
                    new Vector3(shaftDiameter * _look.soot_radial_size, _look.soot_height * blockHeight,
                        shaftDiameter * _look.soot_tangent_size) * _look.soot_grow, _soot, true);
                cover.transform.localRotation = Quaternion.Euler(0f, -angle * Mathf.Rad2Deg, 0f);
            }
            CastleArchitect.View.GradeExempt.Assign(_root); // marks keep their colour in Lose (art bible 2.5)
        }
    }
}
