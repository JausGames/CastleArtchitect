using System.Collections.Generic;
using CastleArchitect.Building;
using CastleArchitect.Grid;
using CastleArchitect.TileSolver;
using UnityEngine;

namespace CastleArchitect.Siege
{
    /// <summary>
    /// Draws damage on top of whatever renders the castle (Brief MVP feature 6), so a player can trace a breach to a part
    /// of the castle in Review. Kiln Core patches on a damaged block (art bible 4.3): a few short ones for a chip, a ring
    /// of tall ones for a crack; destroyed ground cells get a Kiln Core scar and a rubble apron. Shown in every phase,
    /// because the damage is real state until the player rebuilds. A stand-in for the siege art pass (story 010).
    /// </summary>
    public sealed class HealthDamageView : MonoBehaviour
    {
        // Visual proportions, as fractions of the cell's shortest edge or of one block height.
        private const float PatchCentre = 0.21f;
        private const float PatchDepth = 0.22f;
        private const float PatchWidth = 0.16f;
        private const float ChipPatchHeight = 0.30f;
        private const float ChipPatchLift = 0.70f;
        private const float CrackPatchHeight = 0.60f;
        private const float CrackPatchLift = 0.50f;
        private const float ScarSize = 0.80f;
        private const float ScarThickness = 0.05f;
        private const int RubbleChunks = 6;

        [SerializeField] private SiegeDirector _director;
        [SerializeField] private GridRenderer _grid;

        private HealthModel _health;
        private Transform _root;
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
            _root = new GameObject("Damage Marks").transform;
            _root.SetParent(_grid.transform, false);
            _health.HealthChanged += Refresh;
            // Damage dealt before this view bound (a staged demo, for one) still has to be drawn.
            foreach (CellAddress cell in new List<CellAddress>(_health.AffectedCells)) Refresh(cell);
            enabled = false; // bound: events drive the view from here on
        }

        private void OnDestroy()
        {
            if (_health != null) _health.HealthChanged -= Refresh;
        }

        private void Refresh(CellAddress cell)
        {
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

            if (tier == DamageTier.Breach) DrawRubble(mark.transform, cell, shortest, height);
            else if (tier == DamageTier.Chip)
            {
                // Two patches on opposite faces, chosen from the cell so redraws are stable.
                int face = CastleVisualStyle.EdgeVariant(cell.QuadIndex, cell.QuadIndex + 1, cell.HeightStep, 4);
                DrawPatch(mark.transform, face, shortest, height, ChipPatchHeight, ChipPatchLift);
                DrawPatch(mark.transform, (face + 2) % 4, shortest, height, ChipPatchHeight, ChipPatchLift);
            }
            else
                for (int face = 0; face < 4; face++)
                    DrawPatch(mark.transform, face, shortest, height, CrackPatchHeight, CrackPatchLift);
            CastleArchitect.View.GradeExempt.Assign(mark); // damage keeps its colour in Lose (art bible 2.5)
        }

        private static void DrawPatch(Transform parent, int face, float shortest, float height,
            float patchHeight, float lift)
        {
            // Faces 0..3 are +x, +z, -x, -z. The patch straddles the surface so it reads as exposed core.
            Vector3 direction = face == 0 ? Vector3.right : face == 1 ? Vector3.forward :
                face == 2 ? Vector3.left : Vector3.back;
            bool alongX = face % 2 == 0;
            Vector3 scale = alongX
                ? new Vector3(shortest * PatchDepth, height * patchHeight, shortest * PatchWidth)
                : new Vector3(shortest * PatchWidth, height * patchHeight, shortest * PatchDepth);
            CastleVisualStyle.Box(parent, "Kiln Core patch",
                direction * (shortest * PatchCentre) + Vector3.up * (height * lift), scale,
                CastleVisualStyle.Core, true);
        }

        private static void DrawRubble(Transform parent, CellAddress cell, float shortest, float height)
        {
            CastleVisualStyle.Box(parent, "Kiln Core scar", Vector3.up * (height * ScarThickness * 0.5f),
                new Vector3(shortest * ScarSize, height * ScarThickness, shortest * ScarSize),
                CastleVisualStyle.Core, true);
            for (int i = 0; i < RubbleChunks; i++)
            {
                float angle = CastleVisualStyle.EdgeVariant(cell.QuadIndex, i, cell.HeightStep, 360) * Mathf.Deg2Rad;
                float radius = shortest * (0.10f + 0.05f * CastleVisualStyle.EdgeVariant(cell.QuadIndex, i + 16, cell.HeightStep, 4));
                float size = shortest * (0.08f + 0.03f * CastleVisualStyle.EdgeVariant(cell.QuadIndex, i + 32, cell.HeightStep, 3));
                GameObject chunk = CastleVisualStyle.Box(parent, "Rubble",
                    new Vector3(Mathf.Cos(angle) * radius, size * 0.5f + height * ScarThickness, Mathf.Sin(angle) * radius),
                    new Vector3(size, size, size), i % 2 == 0 ? CastleVisualStyle.DarkStone : CastleVisualStyle.Core, true);
                chunk.transform.localRotation = Quaternion.Euler(0f, angle * Mathf.Rad2Deg, 0f);
            }
        }
    }
}
