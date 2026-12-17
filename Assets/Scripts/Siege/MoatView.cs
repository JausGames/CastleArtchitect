using System.Collections.Generic;
using CastleArchitect.Building;
using CastleArchitect.DualGrid;
using CastleArchitect.Grid;
using CastleArchitect.View;
using UnityEngine;

namespace CastleArchitect.Siege
{
    /// <summary>
    /// Draws the moat (story 029, art bible 3.4). The water itself is part of the board (<see cref="GridRenderer.SetWater"/>); this view
    /// hands it the dug points and draws the derived drawbridges: three Timber planks with iron bands, lowered in Build, raised at
    /// the gate from the start of a wave, and lying broken across the water once the walkers have beaten one down. It also draws
    /// the damage of a raised bridge (art bible 4.3: Kiln Core patches, with the Test-only rim on a crack), because the marks turn
    /// with the deck. Added by <see cref="SiegeDirector"/>.
    /// </summary>
    public sealed class MoatView : MonoBehaviour
    {
        // Look-only sizes, in world units unless noted; no feature is thinner than CastleVisualStyle.MinFeature.
        private const int Planks = 3;
        private const float WidthOfEdge = 0.62f;      // deck width, as a fraction of the shortest grid edge at the water point
        private const float PlankGap = 0.012f;
        private const float Thickness = 0.05f;
        private const float BankOverlap = 0.07f;      // how far each end rests on its bank
        private const float BandWidth = 0.05f;
        private const float BandThickness = 0.08f;    // shows on both faces, so a raised bridge has its iron too
        private const float FirstBand = 0.28f, SecondBand = 0.72f; // along the deck, over the water when lowered
        private const float RaisedDegrees = 80f;      // not quite upright: it hangs a little outward
        private const float PatchSize = 0.12f, PatchThickness = 0.09f, RimBorder = 0.04f, RimThickness = 0.075f;
        // How each plank of a broken bridge lies: turn, roll, tip (degrees) and drop.
        private static readonly Vector4[] FallenPlanks =
            { new Vector4(-9f, 10f, 4f, 0.02f), new Vector4(5f, -7f, -3f, 0.005f), new Vector4(13f, 14f, 7f, 0.035f) };

        /// <summary>Height of a lowered deck's iron bands above the ground: what is drawn on a bridge goes above it.</summary>
        public const float DeckHeight = (Thickness + BandThickness) * 0.5f;

        private enum Pose { Lowered, Raised, Fallen }

        private readonly struct Drawn
        {
            public readonly Drawbridge Bridge;
            public readonly Pose Pose;
            public readonly DamageTier Tier;
            public readonly bool Rims;
            public readonly Vector2 RaisedHinge;

            public Drawn(Drawbridge bridge, Pose pose, DamageTier tier, bool rims, Vector2 raisedHinge = default)
            {
                Bridge = bridge;
                Pose = pose;
                Tier = tier;
                Rims = rims;
                RaisedHinge = raisedHinge;
            }

            public bool Same(Drawn other) => Bridge.Equals(other.Bridge) && Pose == other.Pose && Tier == other.Tier && Rims == other.Rims && RaisedHinge == other.RaisedHinge;
        }

        private SiegeDirector _director;
        private GridRenderer _grid;
        private VertexCastleState _castle;
        private int _drawnWater = -1;
        private readonly Dictionary<int, (Drawn Look, GameObject Object)> _bridges = new Dictionary<int, (Drawn, GameObject)>();
        private readonly Dictionary<int, Drawn> _wanted = new Dictionary<int, Drawn>(); // reused every frame, like _stale
        private readonly List<int> _stale = new List<int>();

        /// <summary>Follow the director's castle and draw its water and bridges.</summary>
        public void Begin(SiegeDirector director, GridRenderer grid)
        {
            _director = director;
            _grid = grid;
            _castle = director.Placement.VertexState;
            _castle.StateChanged += RefreshWater;
            RefreshWater();
        }

        private void OnDestroy()
        {
            if (_castle != null) _castle.StateChanged -= RefreshWater;
        }

        private void RefreshWater()
        {
            if (_drawnWater == _castle.WaterVersion) return;
            _drawnWater = _castle.WaterVersion;
            _grid.SetWater(_castle.Water, _director.Look.Moat.water_depth, _director.Look.Moat.WaterColour);
        }

        // The bridges follow the castle, the phase and their own health; there are only ever as many as gates.
        private void LateUpdate()
        {
            if (_castle.Water.Count == 0 && _bridges.Count == 0) return; // no moat, no bridge
            _wanted.Clear();
            _stale.Clear();
            bool test = _director.Phases.Current == GamePhase.Test;
            foreach (Drawbridge bridge in _castle.Drawbridges)
                _wanted.Add(bridge.Water, new Drawn(bridge, _castle.DrawbridgesRaised ? Pose.Raised : Pose.Lowered,
                    _director.Health.TierAt(new VertexAddress(bridge.Water, 0)), test,
                    _castle.DrawbridgesRaised ? RaisedHingeOf(bridge) : default));
            foreach (Drawbridge bridge in _castle.BrokenDrawbridges)
                _wanted.Add(bridge.Water, new Drawn(bridge, Pose.Fallen, DamageTier.Breach, false));

            foreach (KeyValuePair<int, (Drawn Look, GameObject Object)> bridge in _bridges)
                if (!_wanted.TryGetValue(bridge.Key, out Drawn now) || !now.Same(bridge.Value.Look)) _stale.Add(bridge.Key);
            foreach (int water in _stale)
            {
                Destroy(_bridges[water].Object);
                _bridges.Remove(water);
            }
            foreach (KeyValuePair<int, Drawn> bridge in _wanted)
                if (!_bridges.ContainsKey(bridge.Key)) _bridges.Add(bridge.Key, (bridge.Value, Draw(bridge.Value)));
        }

        private Vector2 RaisedHingeOf(Drawbridge bridge)
        {
            IReadOnlyList<Vector2> points = _grid.Data.Vertices;
            Vector2 water = points[bridge.Water], bank = (points[bridge.Gate] + water) * 0.5f;
            Vector2 along = ((points[bridge.FarBank] + water) * 0.5f - bank).normalized;
            float shortest = float.PositiveInfinity;
            foreach (int next in _castle.Topology.GetVertexNeighbors(bridge.Water))
                shortest = Mathf.Min(shortest, Vector2.Distance(water, points[next]));
            Vector2 hinge = bank + along * (Thickness * 0.5f);
            return _director.Placement.TryGetGatewayFrame(bridge.Gate, out DualCastleView.GatewayFrame frame)
                ? RaisedGatewayHinge(hinge, along, shortest * WidthOfEdge, frame) : hinge;
        }

        // The deck turns about its gate end: +z runs along it to the far bank, +y is the side walked on.
        private GameObject Draw(Drawn look)
        {
            IReadOnlyList<Vector2> points = _grid.Data.Vertices;
            Vector2 water = points[look.Bridge.Water];
            Vector2 gateBank = (points[look.Bridge.Gate] + water) * 0.5f, farBank = (points[look.Bridge.FarBank] + water) * 0.5f;
            Vector2 along = (farBank - gateBank).normalized;
            float length = Vector2.Distance(gateBank, farBank) + BankOverlap * 2f;
            float shortest = float.PositiveInfinity;
            foreach (int next in _castle.Topology.GetVertexNeighbors(look.Bridge.Water))
                shortest = Mathf.Min(shortest, Vector2.Distance(water, points[next]));
            float width = shortest * WidthOfEdge, plank = (width - PlankGap * (Planks - 1)) / Planks;
            float ground = _castle.GroundLevel(look.Bridge.Water) * _grid.Data.TerrainLevelHeight;

            var root = new GameObject("Drawbridge " + look.Bridge.Water + " " + look.Pose);
            root.transform.SetParent(_grid.transform, false);
            // A raised deck stands on its hinge at the water's edge, clear of the gate; a lowered one rests on both banks.
            Vector2 hinge = look.Pose == Pose.Raised ? look.RaisedHinge : gateBank - along * BankOverlap;
            root.transform.localPosition = new Vector3(hinge.x, ground, hinge.y);
            root.transform.localRotation = Quaternion.LookRotation(new Vector3(along.x, 0f, along.y)) *
                Quaternion.Euler(look.Pose == Pose.Raised ? -RaisedDegrees : 0f, 0f, 0f);

            for (int i = 0; i < Planks; i++)
            {
                float across = (i - (Planks - 1) * 0.5f) * (plank + PlankGap);
                GameObject board = CastleVisualStyle.Box(root.transform, "Plank", new Vector3(across, Thickness * 0.5f, length * 0.5f),
                    new Vector3(plank, Thickness, length), CastleVisualStyle.Wood, true);
                if (look.Pose != Pose.Fallen) continue;
                Vector4 lies = FallenPlanks[i];
                board.transform.localPosition += Vector3.down * lies.w;
                board.transform.localRotation = Quaternion.Euler(lies.z, lies.x, lies.y);
                // The broken end shows its core, so the fallen bridge reads as damage in Review.
                AddCore(root.transform, new Vector3(across, Thickness * 0.6f - lies.w, length * (0.36f + 0.14f * i)), lies.x, 0.75f);
            }
            AddBand(root.transform, width, length * FirstBand, look.Pose == Pose.Fallen ? 14f : 0f);
            if (look.Pose != Pose.Fallen) AddBand(root.transform, width, length * SecondBand, 0f);

            if (look.Pose == Pose.Fallen || look.Tier == DamageTier.None) return root;
            int patches = look.Tier == DamageTier.Chip ? 1 : 3;
            for (int i = 0; i < patches; i++)
            {
                var at = new Vector3((i - (patches - 1) * 0.5f) * width * 0.3f, Thickness * 0.5f, length * (i == 1 ? 0.5f : 0.85f - 0.1f * i));
                AddCore(root.transform, at, 0f, 1f);
                if (look.Tier != DamageTier.Crack || !look.Rims) continue;
                GradeExempt.Assign(CastleVisualStyle.Box(root.transform, "Crack rim", at,
                    new Vector3(PatchSize + RimBorder, RimThickness, PatchSize + RimBorder),
                    CastleVisualStyle.CrackRim(_director.Look.Damage.rim_emission_intensity), true));
            }
            return root;
        }

        /// <summary>Move only an authored gate's raised deck attachment beyond its front stone/ring and the deck's back thickness.</summary>
        public static Vector2 RaisedGatewayHinge(Vector2 hinge, Vector2 along, float width, DualCastleView.GatewayFrame frame)
        {
            Vector2 across = new Vector2(-along.y, along.x);
            float facing = Vector2.Dot(along, frame.Outward);
            Vector2 faceNormal = frame.Outward * (facing < 0f ? -1f : 1f);
            facing = Mathf.Abs(facing);
            if (facing <= 1e-4f) return hinge;
            // The ring projects 0.03; allow the complete iron band's back face, not just the plank centre.
            float required = frame.Depth + 0.03f + (Thickness + BandThickness) * 0.5f + 0.01f;
            float nearest = Vector2.Dot(hinge - frame.Centre, faceNormal) -
                Mathf.Abs(Vector2.Dot(across, faceNormal)) * (width + 0.02f) * 0.5f;
            return hinge + along * Mathf.Max(0f, (required - nearest) / facing);
        }

        private static void AddBand(Transform deck, float width, float at, float turn)
        {
            GameObject band = CastleVisualStyle.Box(deck, "Iron band", new Vector3(0f, Thickness * 0.5f, at),
                new Vector3(width + 0.02f, BandThickness, BandWidth), CastleVisualStyle.Iron, true);
            band.transform.localRotation = Quaternion.Euler(0f, turn, 0f);
        }

        // Kiln Core through both faces of the deck; it keeps its colour in Lose (art bible 2.5).
        private static void AddCore(Transform deck, Vector3 at, float turn, float size)
        {
            GameObject patch = CastleVisualStyle.Box(deck, "Kiln Core patch", at,
                new Vector3(PatchSize * size, PatchThickness, PatchSize * size), CastleVisualStyle.Core, true);
            patch.transform.localRotation = Quaternion.Euler(0f, turn, 0f);
            GradeExempt.Assign(patch);
        }

        /// <summary>The grid point whose region holds a grid-local position, or -1 off the board.</summary>
        public static int RegionAt(GridData grid, Vector2 position)
        {
            var corners = new Vector2[4];
            for (int quad = 0; quad < grid.Quads.Count; quad++)
            {
                if (!QuadMath.ContainsPoint(grid, quad, position)) continue;
                for (int i = 0; i < 4; i++) corners[i] = grid.Vertices[grid.Quads[quad][i]];
                Vector2 unit = QuadMath.InverseBilinear(corners, position);
                return grid.Quads[quad][QuadMath.NearestCorner(unit.x, unit.y)];
            }
            return -1;
        }
    }
}
