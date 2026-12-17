using System.Collections.Generic;
using System.Linq;
using CastleArchitect.Building;
using CastleArchitect.DualGrid;
using CastleArchitect.Grid;
using CastleArchitect.View;
using UnityEngine;

namespace CastleArchitect.Siege
{
    /// <summary>
    /// Draws damage on top of whatever renders the castle (Brief MVP feature 6, art pass story 010), so a player can trace a
    /// breach to a part of the castle in Review. Three tiers (art bible 4.3), each changing the outline as well as exposing
    /// Kiln Core: a chip is two patches and a few chunks spilled at the foot of the attacked face; a crack is a ring of tall
    /// patches, shards that break the top outline and more spilled chunks, with a Test-only emissive rim; a breach is a scar
    /// and a rubble apron that falls on the side the attack came from (art bible 6). Drawn over the vertex region of the damaged grid point
    /// (story 037). Shown in every phase, because the damage is real state until the player rebuilds. All sizes come from <see cref="SiegeLookSettings.DamageLook"/>.
    /// </summary>
    public sealed class HealthDamageView : MonoBehaviour
    {
        private const string RimsName = "Rims";
        private const string RingScarName = "Gateway ring scar";
        private readonly Dictionary<VertexAddress, List<Mesh>> _surfaceMeshes = new Dictionary<VertexAddress, List<Mesh>>();
        // Pennant sizes: fractions of the keep's shortest edge (width) or of one block height (height), centre heights above the keep top.
        private const float PennantPoleWidth = 0.05f;
        private const float PennantFlagLength = 0.32f;
        private const float PennantFlagHeight = 0.28f;
        private const float PennantHighest = 0.84f;
        private const float PennantLowest = 0.16f;
        // Holes in a roof (story 022), as fractions of the point's shortest edge: their size, and how far they sit from the point.
        private const float RoofHoleSize = 0.17f;
        private const float RoofHoleReach = 0.15f;
        private const int ChipRoofHoles = 2, CrackRoofHoles = 4;

        [SerializeField] private SiegeDirector _director;
        [SerializeField] private GridRenderer _grid;

        private HealthModel _health;
        private CutawayState _cutaway;
        private SiegeLookSettings.DamageLook _look;
        private Transform _root;
        private bool _rimsOn;
        private int _drawnWater; // the water the marks' rubble was laid for (story 029)
        private GameObject _pennant;
        private readonly Dictionary<VertexAddress, GameObject> _marks = new Dictionary<VertexAddress, GameObject>();
        // Whether each mark was drawn on a battered base (story 019).
        private readonly Dictionary<VertexAddress, bool> _drawnBattered = new Dictionary<VertexAddress, bool>();
        // The roof height each mark was drawn on, 0 for a block without a roof (story 022).
        private readonly Dictionary<VertexAddress, float> _drawnRoof = new Dictionary<VertexAddress, float>();

        // The plan each mark on an octagon tower was drawn from; other marks have none (story 045).
        private readonly Dictionary<VertexAddress, List<TowerDamagePlan.Part>> _drawnPlans = new Dictionary<VertexAddress, List<TowerDamagePlan.Part>>();

        // The side each mark was drawn for. The siege forgets its strikes when the next wave starts, but the mark stays (story 045).
        private readonly Dictionary<VertexAddress, Vector2> _drawnFrom = new Dictionary<VertexAddress, Vector2>();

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
            _root = new GameObject("Damage Marks").transform;
            _root.SetParent(_grid.transform, false);
            _health.HealthChanged += OnHealthChanged;
            _director.Placement.VertexState.StateChanged += OnCastleChanged;
            _drawnWater = _director.Placement.VertexState.WaterVersion;
            _director.Phases.PhaseChanged += OnPhaseChanged;
            _cutaway = _director.Placement.Cutaway;
            _cutaway.Changed += OnCutawayChanged;
            // Damage dealt before this view bound (a staged demo, for one) still has to be drawn.
            foreach (VertexAddress vertex in new List<VertexAddress>(_health.AffectedVertices)) OnHealthChanged(vertex);
            enabled = false; // bound: events drive the view from here on; OnCastleChanged asks for one LateUpdate
        }

        private void OnDestroy()
        {
            foreach (List<Mesh> meshes in _surfaceMeshes.Values) foreach (Mesh mesh in meshes) Destroy(mesh);
            _surfaceMeshes.Clear();
            if (_health == null) return;
            _health.HealthChanged -= OnHealthChanged;
            _cutaway.Changed -= OnCutawayChanged;
            if (_director == null) return;
            _director.Phases.PhaseChanged -= OnPhaseChanged;
            if (_director.Placement.VertexState != null) _director.Placement.VertexState.StateChanged -= OnCastleChanged;
        }

        // Story 023: the keep's storeys and the towers around it move the pennant pole whatever happened to the keep's health.
        // Story 019: a block that gained or lost its batter keeps its health fraction, so no HealthChanged is raised: redraw
        // the ground-level marks whose battered state differs from when they were drawn (their chunks sit beyond the flare).
        // Story 029: digging or filling in beside a ground-level mark moves the ground under its rubble.
        // Story 045: on a tower, doors, caps and whatever stands beside it decide where the marks go.
        private void OnCastleChanged()
        {
            UpdatePennant(_director.Placement.VertexState.KeepVertex);
            bool waterMoved = _drawnWater != _director.Placement.VertexState.WaterVersion;
            _drawnWater = _director.Placement.VertexState.WaterVersion;
            foreach (VertexAddress vertex in new List<VertexAddress>(_marks.Keys))
                if ((vertex.Level == 0 && waterMoved) ||
                    (vertex.Level == 0 && _drawnBattered.TryGetValue(vertex, out bool drawn) && drawn != IsBatteredNow(vertex)) ||
                    (_drawnRoof.TryGetValue(vertex, out float roof) && !Mathf.Approximately(roof, RoofRiseNow(vertex))))
                    Refresh(vertex);
            enabled = true; // the tower marks wait for LateUpdate: many blocks can fall in one frame
        }

        // Once bound, runs only in a frame in which the castle changed.
        private void LateUpdate()
        {
            if (_health == null) return; // still waiting for the siege: Update has to run again
            enabled = false;
            foreach (VertexAddress vertex in new List<VertexAddress>(_marks.Keys))
                if (PlanMoved(vertex)) Refresh(vertex);
        }

        // Only new damage can turn a mark to another side.
        private void OnHealthChanged(VertexAddress vertex)
        {
            if (_director.TryGetAttackDirection(vertex.VertexIndex, out Vector2 from)) _drawnFrom[vertex] = from;
            Refresh(vertex);
        }

        private bool PlanMoved(VertexAddress vertex)
        {
            List<TowerDamagePlan.Part> drawn = _drawnPlans[vertex], now = PlanNow(vertex, _health.TierAt(vertex), _drawnFrom[vertex]);
            return drawn == null || now == null ? drawn != now : !now.SequenceEqual(drawn);
        }

        // Story 045: what to draw on an octagon tower, or where one fell; null for everything else.
        private List<TowerDamagePlan.Part> PlanNow(VertexAddress vertex, DamageTier tier, Vector2 from)
        {
            BlockPlacementController placement = _director.Placement;
            if (vertex.Level == 0 && tier != DamageTier.Breach && placement.TryGetGatewayFrame(vertex.VertexIndex, out DualCastleView.GatewayFrame gate))
                return GatewayPatches(gate, _grid.Data.Vertices[vertex.VertexIndex], tier, from);
            bool tower = tier == DamageTier.Breach
                ? _health.IsFallenTower(vertex) & placement.TryGetFallenTowerShape(vertex.VertexIndex, out TowerShape shape)
                : placement.TryGetTowerShape(vertex, out shape);
            if (!tower) return null;
            return new TowerDamagePlan(placement.VertexState, _grid.Data, _director.Look, placement.BlockHeight,
                block => placement.TryGetRoofRise(block, out _), placement.ContainsGatewayStone).Compute(vertex, shape, tier, from);
        }

        // The side of a point nothing struck (staged damage): pseudo-random, but always the same.
        // Patches lie on the two solid piers, clear of the arch moulding and the half-height course. They turn with the fitted
        // gateway rather than with the cardinal board axes. Breaches keep the existing grounded rubble path.
        private List<TowerDamagePlan.Part> GatewayPatches(DualCastleView.GatewayFrame gate, Vector2 point, DamageTier tier, Vector2 from)
        {
            var parts = new List<TowerDamagePlan.Part>();
            // Towers swallow the outside halves of a gatehouse's piers. Keep the mark on the inner flat strip just beyond
            // the 0.07 arch moulding, rather than centring it on the whole pier where the tower can occlude it.
            const float RingClearance = 0.075f;
            float width = Mathf.Min(gate.Height * _look.patch_width, 0.06f, gate.Reach - gate.Radius - RingClearance - 0.05f);
            if (width <= 0f)
            {
                // A narrow gate can have no exposed flat pier once ring and edge bevel are reserved. Keep damage on the
                // authored ring facets instead of silently drawing an empty mark or reducing it to an unreadable sliver.
                float size = Mathf.Min(0.05f, gate.RingWidth);
                float scarHeight = tier == DamageTier.Crack ? Mathf.Max(size, Mathf.Min(gate.Spring * 0.5f, gate.Height * _look.crack_patch_height)) : size;
                foreach (int face in new[] { -1, 1 })
                    foreach (int side in new[] { -1, 1 })
                    {
                        Vector2 flat = gate.Centre - point + gate.Along * (side * (gate.Radius + gate.RingWidth * 0.5f)) + gate.Outward * (face * gate.Depth);
                        parts.Add(new TowerDamagePlan.Part(RingScarName, new Vector3(flat.x, gate.Spring * 0.65f, flat.y),
                            new Vector3(size, scarHeight, 0f), Quaternion.LookRotation(new Vector3(face * gate.Outward.x, 0f, face * gate.Outward.y)), TowerDamagePlan.Stone.Core));
                    }
                return parts;
            }
            float depth = gate.Height * _look.patch_depth;
            float tall = gate.Height * (tier == DamageTier.Crack ? _look.crack_patch_height : _look.chip_patch_height);
            tall = Mathf.Min(tall, gate.Height * 0.22f);
            float outwardSign = Vector2.Dot(from, gate.Outward) >= 0f ? 1f : -1f;
            for (int face = 0; face < (tier == DamageTier.Crack ? 2 : 1); face++)
                for (int side = -1; side <= 1; side += 2)
                {
                    float normalSign = face == 0 ? outwardSign : -outwardSign;
                    float across = gate.Radius + RingClearance + width * 0.5f;
                    Vector2 flat = gate.Centre - point + gate.Along * (side * across) + gate.Outward * (normalSign * gate.Depth);
                    Vector3 position = new Vector3(flat.x, gate.Height * 0.73f, flat.y);
                    Quaternion rotation = Quaternion.LookRotation(new Vector3(gate.Outward.x, 0f, gate.Outward.y), Vector3.up);
                    parts.Add(new TowerDamagePlan.Part("Gateway Kiln Core patch", position, new Vector3(width, tall, depth), rotation, TowerDamagePlan.Stone.Core));
                    if (tier == DamageTier.Crack)
                    {
                        // The generic damage border can be taller than a short gate pier. Bound the complete rim, not just its
                        // core patch, to the flat stone below the modelled roof bevel and outside the jamb bevel.
                        float rimWidth = Mathf.Min(width + depth, 2f * Mathf.Min(across - gate.Radius - RingClearance, gate.Reach - 0.05f - across));
                        float rimHeight = Mathf.Min(tall + depth, 2f * (gate.Height - 0.05f - position.y));
                        parts.Add(new TowerDamagePlan.Part("Gateway crack rim", position, new Vector3(rimWidth, rimHeight, depth * _look.rim_depth_fraction), rotation, TowerDamagePlan.Stone.Rim));
                    }
                }
            return parts;
        }

        private static Vector2 GuessedSide(VertexAddress vertex)
        {
            float guess = CastleVisualStyle.EdgeVariant(vertex.VertexIndex, 99, vertex.Level, 360) * Mathf.Deg2Rad;
            return new Vector2(Mathf.Cos(guess), Mathf.Sin(guess));
        }

        private bool IsBatteredNow(VertexAddress vertex) =>
            vertex.Level == 0 && _director.Placement.VertexState.IsBattered(vertex.VertexIndex);

        /// <summary>Retain the actual generated mark state in deterministic gateway evidence captures.</summary>
        public string DescribeGatewayDamage(int point)
        {
            var address = new VertexAddress(point, 0);
            string result = $"tier={_health.TierAt(address)} fraction={_health.FractionAt(address):F3}";
            if (!_marks.TryGetValue(address, out GameObject mark)) return result + "; no mark object";
            result += $"; active={mark.activeInHierarchy} origin={mark.transform.localPosition}";
            foreach (MeshRenderer renderer in mark.GetComponentsInChildren<MeshRenderer>(true))
                result += $"; {renderer.name} active={renderer.gameObject.activeInHierarchy} enabled={renderer.enabled} bounds={renderer.bounds} colour={renderer.sharedMaterial.color}";
            return result;
        }

        private float RoofRiseNow(VertexAddress vertex) =>
            _director.Placement.TryGetRoofRise(vertex, out float rise) ? rise : 0f;

        // Story 025: marks above the cut are hidden with what they stand on. Story 045: the cut level of an octagon tower is drawn as a plain
        // block, which its marks do not fit.
        private bool IsMarkShown(VertexAddress vertex) => vertex.Level < _cutaway.HiddenAbove ||
            (vertex.Level == _cutaway.HiddenAbove && (_drawnPlans[vertex] == null || _health.TierAt(vertex) == DamageTier.Breach));

        private void OnCutawayChanged()
        {
            foreach (KeyValuePair<VertexAddress, GameObject> mark in _marks) mark.Value.SetActive(IsMarkShown(mark.Key));
            UpdatePennant(_director.Placement.VertexState.KeepVertex);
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

        // Position and size of a grid point's region: the point and the shortest grid edge at it (the region reaches half an
        // edge each way, as the cell it replaces was one edge wide).
        private void RegionOf(int vertex, out Vector2 centre, out float shortest)
        {
            GridData grid = _grid.Data;
            centre = grid.Vertices[vertex];
            shortest = float.PositiveInfinity;
            foreach (int neighbor in _director.Placement.VertexState.Topology.GetVertexNeighbors(vertex))
                shortest = Mathf.Min(shortest, Vector2.Distance(centre, grid.Vertices[neighbor]));
        }

        // Height of the bottom of a vertex's level in grid space: its terrain ground plus whole blocks.
        private float LevelBottom(VertexAddress vertex) =>
            _director.Placement.VertexState.GroundLevel(vertex.VertexIndex) * _grid.Data.TerrainLevelHeight +
            vertex.Level * _director.Placement.BlockHeight;

        // The diegetic keep health (art bible 7.3): a pennant on a pole above the keep that lowers as its health falls.
        private void UpdatePennant(VertexAddress keep)
        {
            if (_pennant != null) Destroy(_pennant);
            RegionOf(keep.VertexIndex, out Vector2 centre, out float shortest);
            float height = _director.Placement.BlockHeight;
            float fraction = _health.FractionAt(keep);
            // Story 023: the pole stands on the keep's cap and rises above the keep or the tallest tower, whichever is higher.
            _director.KeepView.GetPole(out float poleBase, out float poleTop);
            float pole = poleTop - poleBase;
            _pennant = new GameObject("Keep Pennant");
            _pennant.transform.SetParent(_root, false);
            _pennant.transform.localPosition = new Vector3(centre.x, poleBase, centre.y);
            CastleVisualStyle.Box(_pennant.transform, "Pennant pole", Vector3.up * (pole * 0.5f),
                new Vector3(shortest * PennantPoleWidth, pole, shortest * PennantPoleWidth), CastleVisualStyle.Wood);
            CastleVisualStyle.Box(_pennant.transform, "Pennant flag",
                new Vector3(shortest * PennantFlagLength * 0.5f, pole * Mathf.Lerp(PennantLowest, PennantHighest, fraction), 0f),
                new Vector3(shortest * PennantFlagLength, height * PennantFlagHeight, shortest * PennantPoleWidth * 0.6f),
                CastleVisualStyle.Verdigris);
            _pennant.SetActive(poleTop <= _director.Placement.CutPlaneHeight(keep.VertexIndex));
        }

        private void Refresh(VertexAddress vertex)
        {
            if (_surfaceMeshes.TryGetValue(vertex, out List<Mesh> surfaces))
            {
                foreach (Mesh mesh in surfaces) Destroy(mesh);
                _surfaceMeshes.Remove(vertex);
            }
            if (vertex.Equals(_director.Placement.VertexState.KeepVertex)) UpdatePennant(vertex);
            if (_marks.TryGetValue(vertex, out GameObject old))
            {
                Destroy(old);
                _marks.Remove(vertex);
                _drawnBattered.Remove(vertex);
                _drawnRoof.Remove(vertex);
                _drawnPlans.Remove(vertex);
            }
            DamageTier tier = _health.TierAt(vertex);
            if (tier == DamageTier.None)
            {
                _drawnFrom.Remove(vertex);
                return;
            }
            // Story 029: a drawbridge's damage turns with its deck, so MoatView draws it.
            if (vertex.Level == 0 && _director.Placement.VertexState.IsWater(vertex.VertexIndex)) return;

            RegionOf(vertex.VertexIndex, out Vector2 centre, out float shortest);
            float height = _director.Placement.BlockHeight;

            var mark = new GameObject("Damage " + tier + " " + vertex.VertexIndex + ":" + vertex.Level);
            mark.transform.SetParent(_root, false);
            mark.transform.localPosition = new Vector3(centre.x, LevelBottom(vertex), centre.y);
            _marks.Add(vertex, mark);
            _drawnBattered[vertex] = IsBatteredNow(vertex);
            float roofRise = RoofRiseNow(vertex);
            _drawnRoof[vertex] = roofRise;

            if (!_drawnFrom.TryGetValue(vertex, out Vector2 from)) _drawnFrom[vertex] = from = GuessedSide(vertex);
            List<TowerDamagePlan.Part> plan = PlanNow(vertex, tier, from);
            _drawnPlans[vertex] = plan;
            float angle = Mathf.Atan2(from.y, from.x) * Mathf.Rad2Deg;
            int face = FaceOf(from);

            if (plan != null) DrawPlan(mark.transform, plan, vertex);
            else if (tier == DamageTier.Breach) DrawBreach(mark.transform, vertex, shortest, height, angle);
            else if (tier == DamageTier.Chip)
            {
                // Two patches on opposite faces, the attacked one first.
                DrawPatch(mark.transform, null, face, shortest, height, _look.chip_patch_height, _look.chip_patch_lift);
                DrawPatch(mark.transform, null, (face + 2) % 4, shortest, height, _look.chip_patch_height, _look.chip_patch_lift);
                DrawChunks(mark.transform, vertex, angle, _look.chip_chunk_count, shortest, 0);
            }
            else
            {
                Transform rims = AddRims(mark.transform);
                for (int f = 0; f < 4; f++)
                    DrawPatch(mark.transform, rims, f, shortest, height, _look.crack_patch_height, _look.crack_patch_lift);
                DrawShards(mark.transform, face, shortest, height);
                DrawChunks(mark.transform, vertex, angle, _look.crack_chunk_count, shortest, 0);
            }
            if (roofRise > 0f && tier != DamageTier.Breach)
                DrawRoofHoles(mark.transform, vertex, tier == DamageTier.Chip ? ChipRoofHoles : CrackRoofHoles, shortest, height + roofRise);
            CastleArchitect.View.GradeExempt.Assign(mark); // damage keeps its colour in Lose (art bible 2.5)
            mark.SetActive(IsMarkShown(vertex));
        }

        // What holds the crack rims, so they show during Test only.
        private Transform AddRims(Transform mark)
        {
            var rims = new GameObject(RimsName);
            rims.transform.SetParent(mark, false);
            rims.SetActive(_rimsOn);
            return rims.transform;
        }

        private void DrawPlan(Transform mark, List<TowerDamagePlan.Part> plan, VertexAddress vertex)
        {
            Transform rims = null;
            foreach (TowerDamagePlan.Part part in plan)
            {
                if (part.Name == RingScarName)
                {
                    Mesh source = _director.Placement.GatewaySurface(vertex.VertexIndex);
                    Mesh scar = GatewayScarMesh(source, mark.localPosition, part);
                    if (scar.vertexCount == 0) { Destroy(scar); continue; }
                    var child = new GameObject(RingScarName);
                    child.transform.SetParent(mark, false);
                    child.AddComponent<MeshFilter>().sharedMesh = scar;
                    child.AddComponent<MeshRenderer>().sharedMaterial = CastleVisualStyle.Core;
                    if (!_surfaceMeshes.TryGetValue(vertex, out List<Mesh> meshes)) _surfaceMeshes.Add(vertex, meshes = new List<Mesh>());
                    meshes.Add(scar);
                    continue;
                }
                bool rim = part.Stone == TowerDamagePlan.Stone.Rim;
                if (rim && rims == null) rims = AddRims(mark);
                Material material = rim ? CastleVisualStyle.CrackRim(_look.rim_emission_intensity)
                    : part.Stone == TowerDamagePlan.Stone.Dark ? CastleVisualStyle.DarkStone : CastleVisualStyle.Core;
                CastleVisualStyle.Box(rim ? rims : mark, part.Name, part.Position, part.Size, material, true).transform.localRotation = part.Rotation;
            }
        }

        /// <summary>Clip front-facing stone facets to a damage rectangle, preserving the ring's actual depth profile.</summary>
        internal static Mesh GatewayScarMesh(Mesh source, Vector3 origin, TowerDamagePlan.Part part)
        {
            var vertices = new List<Vector3>();
            var indices = new List<int>();
            Vector3 normal = part.Rotation * Vector3.forward;
            Quaternion inverse = Quaternion.Inverse(part.Rotation);
            Vector3[] sourceVertices = source.vertices;
            int[] sourceIndices = source.GetTriangles(2);
            for (int i = 0; i < sourceIndices.Length; i += 3)
            {
                Vector3 a = sourceVertices[sourceIndices[i]], b = sourceVertices[sourceIndices[i + 1]], c = sourceVertices[sourceIndices[i + 2]];
                if (Vector3.Dot(Vector3.Cross(b - a, c - a).normalized, normal) < 0.15f) continue;
                var polygon = new List<Vector3> { inverse * (a - origin - part.Position), inverse * (b - origin - part.Position), inverse * (c - origin - part.Position) };
                // Reject the opposite passage face, and clip in the mark's plane. Its depth is never flattened.
                polygon = ClipScar(polygon, 2, -0.01f, true);
                polygon = ClipScar(polygon, 0, -part.Size.x * 0.5f, true);
                polygon = ClipScar(polygon, 0, part.Size.x * 0.5f, false);
                polygon = ClipScar(polygon, 1, -part.Size.y * 0.5f, true);
                polygon = ClipScar(polygon, 1, part.Size.y * 0.5f, false);
                int first = vertices.Count;
                foreach (Vector3 p in polygon) vertices.Add(part.Position + part.Rotation * p + normal * 0.001f);
                for (int j = 1; j + 1 < polygon.Count; j++) { indices.Add(first); indices.Add(first + j); indices.Add(first + j + 1); }
            }
            var mesh = new Mesh { name = RingScarName };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(indices, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static List<Vector3> ClipScar(List<Vector3> polygon, int axis, float plane, bool above)
        {
            var clipped = new List<Vector3>();
            if (polygon.Count == 0) return clipped;
            Vector3 previous = polygon[polygon.Count - 1];
            bool oldInside = above ? previous[axis] >= plane : previous[axis] <= plane;
            foreach (Vector3 current in polygon)
            {
                bool inside = above ? current[axis] >= plane : current[axis] <= plane;
                if (inside != oldInside) clipped.Add(Vector3.Lerp(previous, current, (plane - previous[axis]) / (current[axis] - previous[axis])));
                if (inside) clipped.Add(current);
                previous = current;
                oldInside = inside;
            }
            return clipped;
        }

        // Kiln Core showing through the roof around its highest place over the point: the roof hides the top of the block, where a
        // crack would show its shards.
        private void DrawRoofHoles(Transform parent, VertexAddress vertex, int count, float shortest, float roofTop)
        {
            float size = shortest * RoofHoleSize;
            for (int i = 0; i < count; i++)
            {
                float turn = 360f * (i + 0.5f * CastleVisualStyle.EdgeVariant(vertex.VertexIndex, i + 112, vertex.Level, 100) / 100f) / count;
                Vector3 offset = Quaternion.Euler(0f, turn, 0f) * Vector3.forward * (shortest * RoofHoleReach);
                GameObject hole = CastleVisualStyle.Box(parent, "Roof hole", offset + Vector3.up * (roofTop - size * 0.35f),
                    new Vector3(size, size, size), CastleVisualStyle.Core, true);
                hole.transform.localRotation = Quaternion.Euler(0f, turn, 0f);
            }
        }

        // Story 029: how far a chunk beside the mark falls when it lands in the moat, so it rests on the water.
        private float FallAt(Transform mark, Vector3 offset)
        {
            VertexCastleState castle = _director.Placement.VertexState;
            if (castle.Water.Count == 0) return 0f;
            Vector3 at = mark.localPosition + offset;
            return castle.IsWater(MoatView.RegionAt(_grid.Data, new Vector2(at.x, at.z))) ? _director.Look.Moat.water_depth : 0f;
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
        private void DrawChunks(Transform parent, VertexAddress cell, float angleDegrees, int count, float shortest, int salt)
        {
            Vector3 outward = new Vector3(Mathf.Cos(angleDegrees * Mathf.Deg2Rad), 0f, Mathf.Sin(angleDegrees * Mathf.Deg2Rad));
            Vector3 tangent = new Vector3(-outward.z, 0f, outward.x);
            // Story 019: on a battered base the chunks start beyond the flared foot, so the flare does not bury them. The foot
            // follows each quad's own edges (the wall face is half an edge out, the foot a further width * half an edge), so
            // the start is measured on the longest edge at the point, in units of the shortest edge.
            VertexCastleState castle = _director.Placement.VertexState;
            float start = 0.5f;
            if (IsBatteredNow(cell))
            {
                GridData grid = _grid.Data;
                float longest = 0f;
                foreach (int neighbor in castle.Topology.GetVertexNeighbors(cell.VertexIndex))
                    longest = Mathf.Max(longest, Vector2.Distance(grid.Vertices[cell.VertexIndex], grid.Vertices[neighbor]));
                start = 0.5f * (longest / shortest) * (1f + castle.Batter.Width);
            }
            for (int i = 0; i < count; i++)
            {
                float along = CastleVisualStyle.EdgeVariant(cell.VertexIndex, salt + i + 48, cell.Level, 100) / 100f;
                float across = CastleVisualStyle.EdgeVariant(cell.VertexIndex, salt + i + 80, cell.Level, 100) / 100f;
                float size = shortest * _look.chunk_size * (0.7f + 0.6f * across);
                GameObject chunk = CastleVisualStyle.Box(parent, "Kiln Core chunk",
                    outward * (shortest * (start + _look.chunk_reach * along)) + tangent * ((across - 0.5f) * shortest * 0.5f) +
                    Vector3.up * (size * 0.5f),
                    new Vector3(size, size, size), CastleVisualStyle.Core, true);
                chunk.transform.localPosition += Vector3.down * FallAt(parent, chunk.transform.localPosition);
                chunk.transform.localRotation = Quaternion.Euler(0f, across * 360f, 0f);
            }
        }

        private void DrawBreach(Transform parent, VertexAddress cell, float shortest, float height, float angleDegrees)
        {
            float scarThickness = height * _look.scar_thickness;
            CastleVisualStyle.Box(parent, "Kiln Core scar", Vector3.up * (scarThickness * 0.5f),
                new Vector3(shortest * _look.scar_size, scarThickness, shortest * _look.scar_size),
                CastleVisualStyle.Core, true);
            for (int i = 0; i < _look.inner_rubble_chunks; i++)
            {
                float angle = CastleVisualStyle.EdgeVariant(cell.VertexIndex, i, cell.Level, 360) * Mathf.Deg2Rad;
                float radius = shortest * (0.10f + 0.05f * CastleVisualStyle.EdgeVariant(cell.VertexIndex, i + 16, cell.Level, 4));
                float size = shortest * (0.08f + 0.03f * CastleVisualStyle.EdgeVariant(cell.VertexIndex, i + 32, cell.Level, 3));
                GameObject chunk = CastleVisualStyle.Box(parent, "Rubble",
                    new Vector3(Mathf.Cos(angle) * radius, size * 0.5f + scarThickness, Mathf.Sin(angle) * radius),
                    new Vector3(size, size, size), i % 2 == 0 ? CastleVisualStyle.DarkStone : CastleVisualStyle.Core, true);
                chunk.transform.localRotation = Quaternion.Euler(0f, angle * Mathf.Rad2Deg, 0f);
            }

            // The apron: a fan of rubble from the cell's edge outward on the side the attack came from, big pieces near
            // the wall and small ones at the far end.
            for (int i = 0; i < _look.apron_chunks; i++)
            {
                float reach = CastleVisualStyle.EdgeVariant(cell.VertexIndex, i + 64, cell.Level, 100) / 100f;
                float spread = CastleVisualStyle.EdgeVariant(cell.VertexIndex, i + 96, cell.Level, 100) / 100f;
                float fan = (angleDegrees + (spread * 2f - 1f) * _look.apron_spread_degrees) * Mathf.Deg2Rad;
                float distance = shortest * (0.4f + _look.apron_length * reach);
                float size = shortest * (0.14f - 0.07f * reach);
                GameObject chunk = CastleVisualStyle.Box(parent, "Rubble apron",
                    new Vector3(Mathf.Cos(fan) * distance, size * 0.5f + scarThickness, Mathf.Sin(fan) * distance),
                    new Vector3(size, size, size), i % 2 == 0 ? CastleVisualStyle.DarkStone : CastleVisualStyle.Core, true);
                chunk.transform.localPosition += Vector3.down * FallAt(parent, chunk.transform.localPosition);
                chunk.transform.localRotation = Quaternion.Euler(0f, spread * 360f, 0f);
            }
        }
    }
}
