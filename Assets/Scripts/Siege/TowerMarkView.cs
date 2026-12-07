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
        /// Rebuild the marks on a tower whose shaft stands at <paramref name="axis"/> (grid space, ground level) with the
        /// given shaft diameter, <paramref name="blocks"/> blocks tall, each <paramref name="blockHeight"/> high.
        /// </summary>
        public void Redraw(Vector3 axis, float shaftDiameter, int blocks, float blockHeight)
        {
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
