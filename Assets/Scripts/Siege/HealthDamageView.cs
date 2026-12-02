using System.Collections.Generic;
using CastleArchitect.Building;
using CastleArchitect.Grid;
using CastleArchitect.TileSolver;
using UnityEngine;

namespace CastleArchitect.Siege
{
    /// <summary>
    /// Draws damage on top of whatever renders the castle (Brief MVP feature 6, art pass story 010), so a player can trace a
    /// breach to a part of the castle in Review. Three tiers (art bible 4.3), each changing the outline as well as exposing
    /// Kiln Core: a chip is two patches and a few chunks spilled at the foot of the attacked face; a crack is a ring of tall
    /// patches, shards that break the top outline and more spilled chunks, with a Test-only emissive rim; a breach is a scar
    /// and a rubble apron that falls on the side the attack came from (art bible 6). Shown in every phase, because the
    /// damage is real state until the player rebuilds. All sizes come from <see cref="SiegeLookSettings.DamageLook"/>.
    /// </summary>
    public sealed class HealthDamageView : MonoBehaviour
    {
        private const string RimsName = "Rims";
        // Pennant sizes: fractions of the keep's shortest edge (width) or of one block height (height), centre heights above the keep top.
        private const float PennantPoleWidth = 0.05f;
        private const float PennantFlagLength = 0.32f;
        private const float PennantFlagHeight = 0.28f;
        private const float PennantHighest = 0.84f;
        private const float PennantLowest = 0.16f;

        [SerializeField] private SiegeDirector _director;
        [SerializeField] private GridRenderer _grid;
        [Tooltip("Draws the castle pieces; found in the scene when left empty. Story 021 burns its hoardings.")]
        [SerializeField] private TileSolverView _solverView;

        private HealthModel _health;
        private SiegeLookSettings.DamageLook _look;
        private Transform _root;
        private bool _rimsOn;
        private GameObject _pennant;
        private readonly Dictionary<CellAddress, GameObject> _marks = new Dictionary<CellAddress, GameObject>();

        /// <summary>Bind scene references when authoring a preview through Unity Editor APIs.</summary>
        public void Configure(SiegeDirector director, GridRenderer grid)
        {
            _director = director;
            _grid = grid;
        }

        private void Update()
        {
            if (_health != null || _director.Health == null) return;
            _health = _director.Health;
            _look = _director.Look.Damage;
            _rimsOn = _director.Phases.Current == GamePhase.Test;
            if (_solverView == null) _solverView = FindFirstObjectByType<TileSolverView>();
            _root = new GameObject("Damage Marks").transform;
            _root.SetParent(_grid.transform, false);
            _health.HealthChanged += Refresh;
            _director.Phases.PhaseChanged += OnPhaseChanged;
            // Damage dealt before this view bound (a staged demo, for one) still has to be drawn.
            foreach (CellAddress cell in new List<CellAddress>(_health.AffectedCells)) Refresh(cell);
            enabled = false; // bound: events drive the view from here on
        }

        private void OnDestroy()
        {
            if (_health == null) return;
            _health.HealthChanged -= Refresh;
            if (_director != null) _director.Phases.PhaseChanged -= OnPhaseChanged;
        }

        // The crack rim shows during Test only (art bible 4.3, 4.4): off in Build and Review.
        private void OnPhaseChanged(GamePhase previous, GamePhase next)
        {
            _rimsOn = next == GamePhase.Test;
            foreach (GameObject mark in _marks.Values)
            {
                Transform rims = mark.transform.Find(RimsName);
                if (rims != null) rims.gameObject.SetActive(_rimsOn);
            }
        }

        // The diegetic keep health (art bible 7.3): a pennant on a pole above the keep that lowers as its health falls.
        private void UpdatePennant(CellAddress keep)
        {
            if (_pennant != null) Destroy(_pennant);
            GridData grid = _grid.Data;
            int[] quad = grid.Quads[keep.QuadIndex];
            Vector2 centre = Vector2.zero;
            float shortest = float.PositiveInfinity;
            for (int i = 0; i < 4; i++)
            {
                centre += grid.Vertices[quad[i]];
                shortest = Mathf.Min(shortest, Vector2.Distance(grid.Vertices[quad[i]], grid.Vertices[quad[(i + 1) % 4]]));
            }
            centre *= 0.25f;
            float height = _director.Placement.BlockHeight;
            float fraction = _health.FractionAt(keep);
            _pennant = new GameObject("Keep Pennant");
            _pennant.transform.SetParent(_root, false);
            _pennant.transform.localPosition = new Vector3(centre.x, (keep.HeightStep + 1) * height, centre.y);
            CastleVisualStyle.Box(_pennant.transform, "Pennant pole", Vector3.up * (height * 0.5f),
                new Vector3(shortest * PennantPoleWidth, height, shortest * PennantPoleWidth), CastleVisualStyle.Wood);
            CastleVisualStyle.Box(_pennant.transform, "Pennant flag",
                new Vector3(shortest * PennantFlagLength * 0.5f, height * Mathf.Lerp(PennantLowest, PennantHighest, fraction), 0f),
                new Vector3(shortest * PennantFlagLength, height * PennantFlagHeight, shortest * PennantPoleWidth * 0.6f),
                CastleVisualStyle.Verdigris);
        }

        private void Refresh(CellAddress cell)
        {
            if (cell.Equals(_director.Placement.State.KeepCell)) UpdatePennant(cell);
            else UpdateHoarding(cell.QuadIndex);
            if (_marks.TryGetValue(cell, out GameObject old))
            {
                Destroy(old);
                _marks.Remove(cell);
            }
            DamageTier tier = _health.TierAt(cell);
            if (tier == DamageTier.None) return;

            GridData grid = _grid.Data;
            int[] quad = grid.Quads[cell.QuadIndex];
            Vector2 centre = Vector2.zero;
            float shortest = float.PositiveInfinity;
            for (int i = 0; i < 4; i++)
            {
                centre += grid.Vertices[quad[i]];
                shortest = Mathf.Min(shortest, Vector2.Distance(grid.Vertices[quad[i]], grid.Vertices[quad[(i + 1) % 4]]));
            }
            centre *= 0.25f;
            float height = _director.Placement.BlockHeight;

            var mark = new GameObject("Damage " + tier + " " + cell.QuadIndex + ":" + cell.HeightStep);
            mark.transform.SetParent(_root, false);
            mark.transform.localPosition = new Vector3(centre.x, cell.HeightStep * height, centre.y);
            _marks.Add(cell, mark);

            // The side the attack came from; a cell nothing struck (staged damage) gets a stable pseudo-random side.
            Vector2 from;
            if (!_director.TryGetAttackDirection(cell.QuadIndex, out from))
            {
                float guess = CastleVisualStyle.EdgeVariant(cell.QuadIndex, 99, cell.HeightStep, 360) * Mathf.Deg2Rad;
                from = new Vector2(Mathf.Cos(guess), Mathf.Sin(guess));
            }
            float angle = Mathf.Atan2(from.y, from.x) * Mathf.Rad2Deg;
            int face = FaceOf(from);

            if (tier == DamageTier.Breach) DrawBreach(mark.transform, cell, shortest, height, angle);
            else if (tier == DamageTier.Chip)
            {
                // Two patches on opposite faces, the attacked one first.
                DrawPatch(mark.transform, null, face, shortest, height, _look.chip_patch_height, _look.chip_patch_lift);
                DrawPatch(mark.transform, null, (face + 2) % 4, shortest, height, _look.chip_patch_height, _look.chip_patch_lift);
                DrawChunks(mark.transform, cell, angle, _look.chip_chunk_count, shortest, 0);
            }
            else
            {
                var rims = new GameObject(RimsName);
                rims.transform.SetParent(mark.transform, false);
                rims.SetActive(_rimsOn);
                for (int f = 0; f < 4; f++)
                    DrawPatch(mark.transform, rims.transform, f, shortest, height, _look.crack_patch_height, _look.crack_patch_lift);
                DrawShards(mark.transform, face, shortest, height);
                DrawChunks(mark.transform, cell, angle, _look.crack_chunk_count, shortest, 0);
            }
            CastleArchitect.View.GradeExempt.Assign(mark); // damage keeps its colour in Lose (art bible 2.5)
        }

        // Story 021: a wall's timber hoarding takes the damage tiers one step ahead of the stone, so it burns away first:
        // a chipped wall has a scorched hoarding, a cracked wall only charred joists, and a breach leaves nothing.
        // The worst tier anywhere in the column counts, since walkers strike the ground cell under the hoarding.
        private void UpdateHoarding(int quadIndex)
        {
            if (_solverView == null) return;
            DamageTier worst = DamageTier.None;
            int levels = _director.Placement.State.MaximumHeightSteps;
            for (int height = 0; height < levels; height++)
            {
                DamageTier tier = _health.TierAt(new CellAddress(quadIndex, height));
                if (tier > worst) worst = tier;
            }
            _solverView.SetHoardingWear(quadIndex, HoardingWearFor(worst));
        }

        private static HoardingWear HoardingWearFor(DamageTier tier)
        {
            switch (tier)
            {
                case DamageTier.Chip: return HoardingWear.Scorched;
                case DamageTier.Crack: return HoardingWear.Burnt;
                case DamageTier.Breach: return HoardingWear.Gone;
                default: return HoardingWear.Intact;
            }
        }

        // Faces 0..3 are +x, +z, -x, -z.
        private static int FaceOf(Vector2 from)
        {
            if (Mathf.Abs(from.x) >= Mathf.Abs(from.y)) return from.x >= 0f ? 0 : 2;
            return from.y >= 0f ? 1 : 3;
        }

        private static Vector3 Direction(int face) =>
            face == 0 ? Vector3.right : face == 1 ? Vector3.forward : face == 2 ? Vector3.left : Vector3.back;

        // The patch straddles the surface so it reads as exposed core. With a rims parent it also gets a slightly larger,
        // shallower rim box behind it, so the rim shows as a border around the patch.
        private void DrawPatch(Transform parent, Transform rims, int face, float shortest, float height,
            float patchHeight, float lift)
        {
            bool alongX = face % 2 == 0;
            float depth = shortest * _look.patch_depth;
            float width = shortest * _look.patch_width;
            float tall = height * patchHeight;
            Vector3 position = Direction(face) * (shortest * _look.patch_centre) + Vector3.up * (height * lift);
            CastleVisualStyle.Box(parent, "Kiln Core patch", position,
                alongX ? new Vector3(depth, tall, width) : new Vector3(width, tall, depth), CastleVisualStyle.Core, true);
            if (rims == null) return;
            float border = shortest * _look.rim_border * 2f;
            float rimDepth = depth * _look.rim_depth_fraction;
            CastleVisualStyle.Box(rims, "Crack rim", position,
                alongX ? new Vector3(rimDepth, tall + border, width + border) : new Vector3(width + border, tall + border, rimDepth),
                CastleVisualStyle.CrackRim(_look.rim_emission_intensity), true);
        }

        // Tilted Kiln Core shards standing out of the top of the attacked face: the broken crenel of a crack.
        private void DrawShards(Transform parent, int face, float shortest, float height)
        {
            Vector3 outward = Direction(face);
            Vector3 tangent = face % 2 == 0 ? Vector3.forward : Vector3.right;
            Quaternion tilt = Quaternion.AngleAxis(_look.shard_tilt_degrees, Vector3.Cross(Vector3.up, outward));
            float width = shortest * _look.shard_width;
            float thickness = shortest * _look.patch_depth * 0.5f;
            float tall = height * _look.shard_height;
            for (int i = 0; i < _look.crack_shard_count; i++)
            {
                float offset = (i - (_look.crack_shard_count - 1) * 0.5f) * shortest * (_look.shard_width + _look.shard_spacing);
                GameObject shard = CastleVisualStyle.Box(parent, "Kiln Core shard",
                    outward * (shortest * _look.patch_centre) + tangent * offset + Vector3.up * (height + tall * 0.2f),
                    face % 2 == 0 ? new Vector3(thickness, tall, width) : new Vector3(width, tall, thickness),
                    CastleVisualStyle.Core, true);
                shard.transform.localRotation = tilt;
            }
        }

        // Kiln Core chunks spilled at the foot of the face the attack came from; `salt` keeps different sets apart.
        private void DrawChunks(Transform parent, CellAddress cell, float angleDegrees, int count, float shortest, int salt)
        {
            Vector3 outward = new Vector3(Mathf.Cos(angleDegrees * Mathf.Deg2Rad), 0f, Mathf.Sin(angleDegrees * Mathf.Deg2Rad));
            Vector3 tangent = new Vector3(-outward.z, 0f, outward.x);
            for (int i = 0; i < count; i++)
            {
                float along = CastleVisualStyle.EdgeVariant(cell.QuadIndex, salt + i + 48, cell.HeightStep, 100) / 100f;
                float across = CastleVisualStyle.EdgeVariant(cell.QuadIndex, salt + i + 80, cell.HeightStep, 100) / 100f;
                float size = shortest * _look.chunk_size * (0.7f + 0.6f * across);
                GameObject chunk = CastleVisualStyle.Box(parent, "Kiln Core chunk",
                    outward * (shortest * (0.5f + _look.chunk_reach * along)) + tangent * ((across - 0.5f) * shortest * 0.5f) +
                    Vector3.up * (size * 0.5f),
                    new Vector3(size, size, size), CastleVisualStyle.Core, true);
                chunk.transform.localRotation = Quaternion.Euler(0f, across * 360f, 0f);
            }
        }

        private void DrawBreach(Transform parent, CellAddress cell, float shortest, float height, float angleDegrees)
        {
            float scarThickness = height * _look.scar_thickness;
            CastleVisualStyle.Box(parent, "Kiln Core scar", Vector3.up * (scarThickness * 0.5f),
                new Vector3(shortest * _look.scar_size, scarThickness, shortest * _look.scar_size),
                CastleVisualStyle.Core, true);
            for (int i = 0; i < _look.inner_rubble_chunks; i++)
            {
                float angle = CastleVisualStyle.EdgeVariant(cell.QuadIndex, i, cell.HeightStep, 360) * Mathf.Deg2Rad;
                float radius = shortest * (0.10f + 0.05f * CastleVisualStyle.EdgeVariant(cell.QuadIndex, i + 16, cell.HeightStep, 4));
                float size = shortest * (0.08f + 0.03f * CastleVisualStyle.EdgeVariant(cell.QuadIndex, i + 32, cell.HeightStep, 3));
                GameObject chunk = CastleVisualStyle.Box(parent, "Rubble",
                    new Vector3(Mathf.Cos(angle) * radius, size * 0.5f + scarThickness, Mathf.Sin(angle) * radius),
                    new Vector3(size, size, size), i % 2 == 0 ? CastleVisualStyle.DarkStone : CastleVisualStyle.Core, true);
                chunk.transform.localRotation = Quaternion.Euler(0f, angle * Mathf.Rad2Deg, 0f);
            }

            // The apron: a fan of rubble from the cell's edge outward on the side the attack came from, big pieces near
            // the wall and small ones at the far end.
            for (int i = 0; i < _look.apron_chunks; i++)
            {
                float reach = CastleVisualStyle.EdgeVariant(cell.QuadIndex, i + 64, cell.HeightStep, 100) / 100f;
                float spread = CastleVisualStyle.EdgeVariant(cell.QuadIndex, i + 96, cell.HeightStep, 100) / 100f;
                float fan = (angleDegrees + (spread * 2f - 1f) * _look.apron_spread_degrees) * Mathf.Deg2Rad;
                float distance = shortest * (0.4f + _look.apron_length * reach);
                float size = shortest * (0.14f - 0.07f * reach);
                GameObject chunk = CastleVisualStyle.Box(parent, "Rubble apron",
                    new Vector3(Mathf.Cos(fan) * distance, size * 0.5f + scarThickness, Mathf.Sin(fan) * distance),
                    new Vector3(size, size, size), i % 2 == 0 ? CastleVisualStyle.DarkStone : CastleVisualStyle.Core, true);
                chunk.transform.localRotation = Quaternion.Euler(0f, spread * 360f, 0f);
            }
        }
    }
}
