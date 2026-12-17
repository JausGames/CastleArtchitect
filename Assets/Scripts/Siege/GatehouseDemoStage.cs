using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using CastleArchitect.Building;
using CastleArchitect.DualGrid;
using CastleArchitect.Grid;
using CastleArchitect.View;
using UnityEngine;

namespace CastleArchitect.Siege
{
    /// <summary>
    /// Screenshot and validation aid for story 017 (<c>design/game-brief.md</c>, gatehouses), started by
    /// <see cref="SiegeDirector"/> for <c>--gatehouse-demo build|test|build-close|test-close|plain-straight|plain-angle|paint-1|paint-2|paint-3</c> and
    /// <c>--gatehouse-validate &lt;log path&gt;</c>.
    /// Both stage the same castle: a gate point with a wall of three points on each side, and a tower (a block stacked on a
    /// wall point) at the end of each side. <c>build</c> frames it in Build; <c>review</c> breaches it through the siege's own
    /// strike path and frames the breach in Review. The validation writes PASS or FAIL lines for the story's rules to the
    /// given path: a gatehouse is recognised, a tower on the neighbour along the wall still counts, a gate with one tower is a
    /// gate, towers two points away leave a gate, removing a tower reverts it and keeps the damage fraction, and undo and
    /// redo restore it.
    /// </summary>
    public sealed class GatehouseDemoStage : MonoBehaviour
    {
        private const int ChainLength = 3;            // wall points on each side of the gate, counted from the gate
        private const int SettleFrames = 5;
        private const float CameraDistance = 3.5f, CameraPitch = 30f, CloseCameraDistance = 2.4f, CloseCameraPitch = 22f;
        private const float DamagedFraction = 0.6f;   // remaining health before a tower is removed in the validation
        private const float ObliqueYaw = 50f;     // the oblique demo turns the camera this far off the passage axis
        private const float FractionTolerance = 1e-4f;

        private SiegeDirector _director;
        private string _demo, _logPath;
        private VertexCastleState _castle;
        private string _typeId;
        private int _gate;
        private int[] _sideA, _sideB;
        private readonly StringBuilder _log = new StringBuilder();
        private bool _allPassed = true;

        /// <summary>Stage a named gate look (null for none) and, when <paramref name="logPath"/> is set, validate.</summary>
        public void Begin(SiegeDirector director, string demo, string logPath)
        {
            _director = director;
            _demo = demo;
            _logPath = logPath;
            StartCoroutine(Run());
        }

        private IEnumerator Run()
        {
            yield return null;
            _castle = _director.Placement.VertexState;
            foreach (BlockDefinition definition in _director.Placement.Palette.Definitions)
                if (definition.Id != _castle.KeepTypeId) { _typeId = definition.Id; break; }
            bool moat = _demo == "bridge-down" || _demo == "bridge-up";
            bool built;
            if (moat)
            {
                built = MoatDemoStage.BuildCastle(_castle, _typeId, true, out Drawbridge bridge);
                _gate = bridge.Gate;
                if (built && VertexClassifier.TryGetGateWalls(_castle, _gate, out int a, out int b))
                { _sideA = new[] { a }; _sideB = new[] { b }; }
            }
            else built = BuildLayout(_demo == "plain-angle" || _demo == "plain-angle-damaged");
            if (_logPath != null) Validate(built);
            if (!built || _demo == null) yield break;

            bool painting = _demo == "paint-1" || _demo == "paint-2" || _demo == "paint-3";
            bool plain = _demo == "plain-straight" || _demo == "plain-angle" || _demo == "plain-angle-damaged" || painting;
            int tower = _demo == "oblique" ? 1 : 0; // oblique: towers on the wall points' neighbours, the wall points one block high
            if (!plain && !moat && (_logPath == null || _demo == "oblique")) SetTowers(tower, tower);
            if (painting) ApplyPaintStage();
            if (_demo == "walkway") PlaceWalkway();
            if (_demo == "cutaway") _director.Placement.Cutaway.Set(0);
            Vector2 outward = Outward();
            for (int i = 0; i < SettleFrames; i++) yield return null;
            if (_demo == "test" || _demo == "test-close" || _demo == "bridge-up") _director.StartWave();
            if (_demo == "review") _director.BreachForDemo(_gate, outward);
            if (_demo == "damaged" || _demo == "damaged-close" || _demo == "plain-angle-damaged")
                _director.Health.Damage(new VertexAddress(_gate, 0), _director.Health.MaxHealthOf(new VertexAddress(_gate, 0)) * 0.6f);
            LogGatewayGeometry(_demo);
            if (_demo == "damaged" || _demo == "damaged-close" || _demo == "plain-angle-damaged")
            {
                var damage = FindFirstObjectByType<HealthDamageView>();
                Debug.Log("[gatehouse-damage] " + (damage != null ? damage.DescribeGatewayDamage(_gate) : "no HealthDamageView"));
                if (_director.Placement.TryGetGatewayFrame(_gate, out DualCastleView.GatewayFrame frame))
                    Debug.Log($"[gatehouse-frame] centre={frame.Centre} along={frame.Along} outward={frame.Outward} reach={frame.Reach:F4} radius={frame.Radius:F4} depth={frame.Depth:F4} height={frame.Height:F4}");
            }
            Frame(outward);
        }

        // Finds a gate point near the keep with a wall chain on two sides (the most opposite pair of its neighbours first, so the
        // wall is straight) and puts the ground blocks up. False when the grid has none.
        private bool BuildLayout(bool angled)
        {
            QuadTopology topology = _castle.Topology;
            GridData data = FindFirstObjectByType<GridRenderer>().Data;
            int keep = _castle.KeepVertex.VertexIndex;
            Vector2 keepPoint = data.Vertices[keep];
            var gates = new List<int>();
            for (int gate = 0; gate < topology.VertexCount; gate++)
                if (gate != keep && !topology.IsBorderVertex(gate) && !_castle.IsRock(gate) &&
                    System.Array.IndexOf(topology.GetVertexNeighbors(keep), gate) < 0) gates.Add(gate);
            gates.Sort((a, b) => Vector2.Distance(data.Vertices[a], keepPoint).CompareTo(Vector2.Distance(data.Vertices[b], keepPoint)));
            foreach (int gate in gates)
            {
                int[] neighbors = topology.GetVertexNeighbors(gate);
                Vector2 centre = data.Vertices[gate];
                var pairs = new List<(int I, int J, float Dot)>();
                for (int i = 0; i < neighbors.Length; i++)
                    for (int j = i + 2; j < neighbors.Length; j++)
                    {
                        if (i == 0 && j == neighbors.Length - 1) continue;
                        pairs.Add((i, j, Vector2.Dot((data.Vertices[neighbors[i]] - centre).normalized,
                            (data.Vertices[neighbors[j]] - centre).normalized)));
                    }
                pairs.Sort((a, b) => angled ? b.Dot.CompareTo(a.Dot) : a.Dot.CompareTo(b.Dot)); // straightest or most angled valid pair first
                foreach ((int i, int j, float _) in pairs)
                {
                    var used = new HashSet<int> { gate };
                    var gateSide = new HashSet<int>(neighbors);
                    int[] a = Chain(neighbors[i], gate, gateSide, used, keep);
                    int[] b = a == null ? null : Chain(neighbors[j], gate, gateSide, used, keep);
                    if (b == null) continue;

                    var edits = new List<VertexEdit>();
                    foreach (int vertex in a) edits.Add(VertexEdit.Place(new VertexAddress(vertex, 0), _typeId, 0));
                    foreach (int vertex in b) edits.Add(VertexEdit.Place(new VertexAddress(vertex, 0), _typeId, 0));
                    _castle.ApplyEdits(edits);
                    _gate = gate;
                    _sideA = a;
                    _sideB = b;
                    if (_castle.Classify(new VertexAddress(gate, 0)) == CellShape.Gate && AllWall(a) && AllWall(b)) return true;
                    _castle.Undo();
                }
            }
            return false;
        }

        private bool AllWall(int[] chain)
        {
            foreach (int vertex in chain)
                if (_castle.Classify(new VertexAddress(vertex, 0)) != CellShape.Wall) return false;
            return true;
        }

        // A line of ChainLength free ground points starting at `first`, each next to the one before, none touching the gate's
        // other neighbours or the other chain. Null when none fits. The points join `used`.
        private int[] Chain(int first, int gate, HashSet<int> gateSide, HashSet<int> used, int keep)
        {
            var chain = new List<int> { first };
            if (!Usable(first, keep) || used.Contains(first)) return null;
            used.Add(first);
            while (chain.Count < ChainLength)
            {
                int from = chain[chain.Count - 1], next = -1;
                foreach (int candidate in _castle.Topology.GetVertexNeighbors(from))
                {
                    if (candidate == gate || gateSide.Contains(candidate) || used.Contains(candidate) ||
                        !Usable(candidate, keep)) continue;
                    bool touches = false;
                    foreach (int around in _castle.Topology.GetVertexNeighbors(candidate))
                        if (around != from && used.Contains(around)) touches = true;
                    if (touches) continue;
                    next = candidate;
                    break;
                }
                if (next < 0) return null;
                chain.Add(next);
                used.Add(next);
            }
            return chain.ToArray();
        }

        private bool Usable(int vertex, int keep) =>
            vertex != keep && !_castle.Topology.IsBorderVertex(vertex) && !_castle.IsRock(vertex) &&
            !_castle.Contains(new VertexAddress(vertex, 0));

        // Puts a tower (a block on level 1) on each side at the given chain index, taking away the other level-1 blocks of the chains.
        private void SetTowers(int indexA, int indexB)
        {
            var edits = new List<VertexEdit>();
            for (int i = 0; i < ChainLength; i++)
            {
                edits.Add(i == indexA ? VertexEdit.Place(new VertexAddress(_sideA[i], 1), _typeId, 0)
                    : VertexEdit.Remove(new VertexAddress(_sideA[i], 1)));
                edits.Add(i == indexB ? VertexEdit.Place(new VertexAddress(_sideB[i], 1), _typeId, 0)
                    : VertexEdit.Remove(new VertexAddress(_sideB[i], 1)));
            }
            _castle.ApplyEdits(edits);
        }

        // Three deterministic snapshots of ordinary painting: the last near-wall point is absent, its placement sprouts a plain
        // gate, then painting one storey upward leaves that arch live. These make the story's intentionally eager gate rule visible.
        private void ApplyPaintStage()
        {
            if (_demo == "paint-1") _castle.TryRemove(new VertexAddress(_sideB[0], 0));
            else if (_demo == "paint-3") _castle.TryPlace(new VertexAddress(_sideA[0], 1), _typeId, 0);
        }

        // Levels 1 and 2 on the two end towers (levels 0 to 2 with the wall block).
        private void RaiseTowers()
        {
            var edits = new List<VertexEdit>();
            foreach (int wall in new[] { _sideA[0], _sideB[0] })
                for (int level = 1; level <= 2; level++) edits.Add(VertexEdit.Place(new VertexAddress(wall, level), _typeId, 0));
            _castle.ApplyEdits(edits);
        }

        // A block above the passage, on the gatehouse's flat top, if the support rules allow it; otherwise the reason is logged.
        private void PlaceWalkway()
        {
            // A walkway block turns a one-high tower into wall (it gains an occupied neighbour at its level), so the towers go three
            // high first: the level-2 block stays isolated and the column stays tower.
            RaiseTowers();
            var above = new VertexAddress(_gate, 1);
            if (!_castle.CanPlace(above, _typeId, 0, out PlacementRefusal refusal))
            {
                Debug.Log("[gatehouse-demo] walkway refused: " + refusal);
                return;
            }
            _castle.TryPlace(above, _typeId, 0);
            Debug.Log("[gatehouse-demo] walkway placed; the gate point is now " + ShapeOfGate());
        }

        // Unit vector in grid XZ from the gate away from the keep, along the passage's open side.
        private Vector2 Outward()
        {
            GridData data = FindFirstObjectByType<GridRenderer>().Data;
            Vector2 gate = data.Vertices[_gate];
            Vector2 along = (data.Vertices[_sideB[0]] - data.Vertices[_sideA[0]]).normalized;
            Vector2 outward = new Vector2(-along.y, along.x);
            return Vector2.Dot(outward, gate - data.Vertices[_castle.KeepVertex.VertexIndex]) < 0f ? -outward : outward;
        }

        // The camera stands on the outward side so the portcullis faces it; the gate is the centre of the view, clear of the corner panels.
        private void Frame(Vector2 outward)
        {
            var orbit = FindFirstObjectByType<OrbitCamera>();
            if (orbit == null) return;
            GridRenderer grid = FindFirstObjectByType<GridRenderer>();
            Vector2 point = grid.Data.Vertices[_gate];
            var focus = new GameObject("Gatehouse Demo Focus").transform;
            focus.position = grid.transform.TransformPoint(new Vector3(point.x, 0f, point.y));
            Vector3 world = grid.transform.TransformDirection(new Vector3(outward.x, 0f, outward.y));
            orbit.SetTarget(focus);
            orbit.SetMinimumDistance(2f);
            bool close = _demo == "build-close" || _demo == "test-close" || _demo == "damaged-close";
            orbit.SetView(Mathf.Atan2(-world.x, -world.z) * Mathf.Rad2Deg + (_demo == "oblique" ? ObliqueYaw : _demo == "inside" ? 180f : 0f),
                close ? CloseCameraPitch : CameraPitch, _demo == "far" ? 8f : close ? CloseCameraDistance : CameraDistance);
        }

        private void Check(string rule, bool passed)
        {
            _allPassed &= passed;
            _log.AppendLine((passed ? "PASS: " : "FAIL: ") + rule);
        }

        private void LogGatewayGeometry(string look)
        {
            DualCastleView view = FindFirstObjectByType<DualCastleView>();
            if (view != null && view.TryGetGatewayGeometry(_gate, out int doorTriangles, out Bounds doorBounds,
                out int ironTriangles, out Bounds ironBounds))
            {
                Debug.Log($"[gatehouse-demo] {look}: door {doorTriangles} triangles at {doorBounds}; " +
                    $"iron {ironTriangles} triangles at {ironBounds}");
            }
            else Debug.LogWarning($"[gatehouse-demo] {look}: gateway {_gate} has no drawn door/iron geometry");
        }

        private void CheckGatewayGeometry(DualCastleView view, string kind)
        {
            int doorTriangles = 0, ironTriangles = 0;
            Bounds doorBounds = default, ironBounds = default;
            bool found = view != null && view.TryGetGatewayGeometry(_gate, out doorTriangles, out doorBounds,
                out ironTriangles, out ironBounds);
            Check(kind + " draws a non-empty timber door (" + (found ? doorTriangles : 0) + " triangles, " +
                (found ? doorBounds.ToString() : "no bounds") + ")", found && doorTriangles > 0 && doorBounds.size.y > 0.1f);
            Check(kind + " draws non-empty iron in front of it (" + (found ? ironTriangles : 0) + " triangles, " +
                (found ? ironBounds.ToString() : "no bounds") + ")", found && ironTriangles > 0 && ironBounds.size.y > 0.05f);
        }

        private CellShape ShapeOfGate() => _castle.Classify(new VertexAddress(_gate, 0));

        private void Validate(bool built)
        {
            _log.AppendLine("Stories 017 and 046 gateway validation, " + System.DateTime.Now.ToString("yyyy-MM-dd HH:mm"));
            if (!built)
            {
                Check("a gate with a wall chain on each side was found on the grid", false);
            }
            else
            {
                var gate = new VertexAddress(_gate, 0);
                Check("the staged gate point is a gate before any tower stands", ShapeOfGate() == CellShape.Gate);
                DualCastleView view = FindFirstObjectByType<DualCastleView>();
                (int gateways, int procedural) = view != null ? view.CountGatewayGeometry() : (0, 1);
                Check("authored plain gates have zero procedural leftovers (" + gateways + " gateways, " + procedural + " procedural)",
                    view != null && gateways > 0 && procedural == 0);
                CheckGatewayGeometry(view, "the authored plain gate");

                SetTowers(0, 0);
                Check("a gatehouse is recognised: a tower on each wall point", ShapeOfGate() == CellShape.Gatehouse);
                (gateways, procedural) = view != null ? view.CountGatewayGeometry() : (0, 1);
                Check("authored gatehouses have zero procedural leftovers (" + gateways + " gateways, " + procedural + " procedural)",
                    view != null && gateways > 0 && procedural == 0);
                CheckGatewayGeometry(view, "the authored gatehouse");
                float gatehouseHealth = _director.Health.MaxHealthOf(gate);

                // The hover note (story 017): the placement that completes a gatehouse says so, one that does not stays silent.
                SetTowers(0, -1);
                PlacementHoverPreview hover = _director.Placement.HoverPreview;
                if (hover == null) Check("the hover preview exists", false);
                else
                {
                    hover.Show(new VertexAddress(_sideB[0], 1), _typeId, 0, _director.Placement.BlockHeight);
                    Check("hover on the placement that completes a gatehouse says it makes a gatehouse: \"" + hover.Description + "\"",
                        hover.Description != null && hover.Description.Contains("makes a gatehouse"));
                    hover.Show(new VertexAddress(_sideB[2], 1), _typeId, 0, _director.Placement.BlockHeight);
                    Check("hover on a placement that does not complete one is silent: \"" + hover.Description + "\"",
                        hover.Description != null && !hover.Description.Contains("gatehouse"));
                    hover.Hide();
                }

                // The fire bonus goes to the towers FlanksGatehouseUnderAttack accepts: the two TryGetGatehouse returns. A tower
                // standing elsewhere on a side is not one of them. The walker and shot half of that path is not covered here.
                SetTowers(0, 0);
                _castle.TryPlace(new VertexAddress(_sideA[2], 1), _typeId, 0);
                bool found = VertexClassifier.TryGetGatehouse(_castle, gate, out _, out _, out int towerA, out int towerB);
                Check("the flanking towers are the two end towers and no other tower: " + towerA + " and " + towerB + " of " +
                    _sideA[0] + ", " + _sideB[0] + " (extra tower at " + _sideA[2] + ")",
                    found && towerA == _sideA[0] && towerB == _sideB[0]);
                _castle.TryRemove(new VertexAddress(_sideA[2], 1));

                // The brief's rule, documented: a walkway block gives a tower a neighbour at its own level, which makes it wall,
                // unless the tower rises one block higher where that block is still isolated.
                SetTowers(0, 0);
                RaiseTowers();
                bool placed = _castle.TryPlace(new VertexAddress(_gate, 1), _typeId, 0);
                Check("with three-high towers a walkway block over the passage keeps the gatehouse" +
                    (placed ? "" : " (the walkway was refused)"), placed && ShapeOfGate() == CellShape.Gatehouse);
                _castle.TryRemove(new VertexAddress(_gate, 1));
                foreach (int wall in new[] { _sideA[0], _sideB[0] }) _castle.TryRemove(new VertexAddress(wall, 2));
                placed = _castle.TryPlace(new VertexAddress(_gate, 1), _typeId, 0);
                Check("with two-high towers a walkway block makes it a plain gate (the towers become wall)" +
                    (placed ? "" : " (the walkway was refused)"), placed && ShapeOfGate() == CellShape.Gate);
                _castle.TryRemove(new VertexAddress(_gate, 1));

                // Story 017 AC-5 reach: an edit three points from the gate (beside the tower at chain index 1) changes its shape,
                // and the gate point is among the vertices the edit reports as affected, for the edit and for its undo.
                SetTowers(1, 0);
                var far = new VertexAddress(_sideA[2], 1);
                Check("a tower on the neighbour makes a gatehouse before the far edit", ShapeOfGate() == CellShape.Gatehouse);
                Check("the gate point is among the affected vertices of an edit three points away",
                    new List<int>(_castle.GetAffectedVertices(far)).Contains(_gate));
                _castle.TryPlace(far, _typeId, 0);
                Check("a block beside the tower turns it to wall and the gatehouse to a gate", ShapeOfGate() == CellShape.Gate);
                _castle.Undo();
                Check("the undo reports the gate point as affected and restores the gatehouse",
                    new List<int>(_castle.GetAffectedVertices(far)).Contains(_gate) && ShapeOfGate() == CellShape.Gatehouse);

                SetTowers(1, 0);
                Check("a tower on the wall point's neighbour along the wall still makes a gatehouse", ShapeOfGate() == CellShape.Gatehouse);

                SetTowers(0, -1);
                Check("a gate with one tower only is a gate", ShapeOfGate() == CellShape.Gate);

                SetTowers(2, 2);
                Check("a gate with towers two grid points from the wall points is a gate", ShapeOfGate() == CellShape.Gate);

                SetTowers(0, 0);
                float gateHealth = 0f;
                _director.Health.Damage(gate, (1f - DamagedFraction) * gatehouseHealth);
                Check("the damaged gatehouse keeps its remaining fraction " + DamagedFraction,
                    Mathf.Abs(_director.Health.FractionAt(gate) - DamagedFraction) < FractionTolerance);
                _castle.TryRemove(new VertexAddress(_sideB[0], 1));
                gateHealth = _director.Health.MaxHealthOf(gate);
                Check("removing a tower turns the gatehouse back into a gate", ShapeOfGate() == CellShape.Gate);
                Check("... and the damage fraction is kept", Mathf.Abs(_director.Health.FractionAt(gate) - DamagedFraction) < FractionTolerance);
                Check("a gatehouse has more health than a gate (" + gatehouseHealth + " against " + gateHealth + ")", gatehouseHealth > gateHealth);

                _castle.Undo();
                Check("undo restores the gatehouse, damage fraction kept", ShapeOfGate() == CellShape.Gatehouse &&
                    Mathf.Abs(_director.Health.FractionAt(gate) - DamagedFraction) < FractionTolerance);
                _castle.Redo();
                Check("redo removes the tower again: a gate, damage fraction kept", ShapeOfGate() == CellShape.Gate &&
                    Mathf.Abs(_director.Health.FractionAt(gate) - DamagedFraction) < FractionTolerance);
                _castle.Undo();
                Check("undo restores the gatehouse once more", ShapeOfGate() == CellShape.Gatehouse);
            }
            _log.AppendLine(_allPassed ? "RESULT: PASS" : "RESULT: FAIL");
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(_logPath)));
            File.WriteAllText(_logPath, _log.ToString());
            Debug.Log("[gatehouse-validate] wrote " + _logPath);
        }
    }
}
