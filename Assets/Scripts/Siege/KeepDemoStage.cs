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
    /// Screenshot and validation aid for story 023 (<c>design/game-brief.md</c>, the growing keep), started by
    /// <see cref="SiegeDirector"/> for <c>--keep-demo 1|2|max</c> and <c>--keep-validate &lt;log path&gt;</c>. The demo clears the
    /// castle, builds exactly enough ground blocks, on the points farthest from the keep, through <see cref="VertexCastleState.ApplyEdits"/>,
    /// for the keep to have that many storeys, and frames the keep in Build. The validation writes PASS or FAIL lines
    /// and a final RESULT line for the story's rules.
    /// </summary>
    public sealed class KeepDemoStage : MonoBehaviour
    {
        private const int SettleFrames = 5;
        private const float CameraDistance = 3.4f, CameraPitch = 22f, CameraYaw = 35f; // framing, not gameplay
        private const float FractionTolerance = 1e-4f;
        private const float DamagedFraction = 0.6f;     // keep health fraction carried through the storey changes
        private const int TowerBlocks = 3;              // blocks of the validation's tall tower
        private const int BlockedLevel = 1; // the level above the keep's own block, which the validation fills
        private const int BlockedStoreyLevel = 2; // the level above the keep's second storey, which the "blocked" demo fills
        private const int TowerDemoBlocks = 4;     // blocks of the "tower" demo's tower
        private const float FillerDistance = 1.5f; // grid-space distance from the keep of the demo's filler blocks

        private SiegeDirector _director;
        private string _demo, _logPath;
        private VertexCastleState _castle;
        private HealthModel _health;
        private string _typeId;
        private readonly List<int> _sites = new List<int>();
        private int _placed, _nearSite;
        private GridData _grid;
        private Transform _gridTransform;
        private readonly StringBuilder _log = new StringBuilder();
        private bool _allPassed = true;

        /// <summary>Stage <paramref name="demo"/> ("1", "2" or "max", null for none) and, when <paramref name="logPath"/> is set, validate.</summary>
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
            _health = _director.Health;
            GridRenderer gridRenderer = FindFirstObjectByType<GridRenderer>();
            _grid = gridRenderer.Data;
            _gridTransform = gridRenderer.transform;
            foreach (BlockDefinition definition in _director.Placement.Palette.Definitions)
                if (definition.Id != _castle.KeepTypeId) { _typeId = definition.Id; break; }
            FindSites();
            ClearCastle();
            if (_logPath != null) Validate();
            if (_demo == null) yield break;

            KeepSettings rules = _health.KeepRules;
            // "tower" keeps one storey (no filler); "blocked" has the filler for the max and a block the keep cannot grow past.
            int storeys = _demo == "max" || _demo == "blocked" ? rules.MaxStoreys : _demo == "2" ? 2 : 1;
            SetBlocks((storeys - 1) * rules.StoreyBlocks);
            Vector2 focus = _grid.Vertices[_castle.KeepVertex.VertexIndex];
            float distance = CameraDistance, yaw = CameraYaw;
            if (_demo == "tower")
            {
                // The nearest free point is the tower's: the keep and the tower side by side, seen from the side.
                int site = _nearSite;
                for (int level = 0; level < TowerDemoBlocks; level++)
                    _castle.TryPlace(new VertexAddress(site, level), _typeId, 0);
                Vector2 between = _grid.Vertices[site] - focus;
                focus += between * 0.5f;
                distance += between.magnitude;
                Vector3 side = _gridTransform.TransformDirection(new Vector3(-between.y, 0f, between.x));
                yaw = Mathf.Atan2(-side.x, -side.z) * Mathf.Rad2Deg;
            }
            else if (_demo == "blocked") StageBlocked();
            for (int i = 0; i < SettleFrames; i++) yield return null;
            Frame(focus, distance, yaw);
        }

        // A stack on a neighbour of the keep's point holds a block on the keep's own point one level above the second storey,
        // so the 3rd storey cannot rise and the keep stops at 2.
        private void StageBlocked()
        {
            VertexAddress keep = _castle.KeepVertex;
            foreach (int neighbor in _castle.Topology.GetVertexNeighbors(keep.VertexIndex))
            {
                if (_castle.Topology.IsBorderVertex(neighbor) || _castle.IsRock(neighbor)) continue;
                for (int level = 0; level <= keep.Level + BlockedStoreyLevel; level++)
                    _castle.TryPlace(new VertexAddress(neighbor, level), _typeId, 0);
                break;
            }
            bool placed = _castle.TryPlace(new VertexAddress(keep.VertexIndex, keep.Level + BlockedStoreyLevel), _typeId, 0);
            Debug.Log("[keep-demo] blocked: block placed " + placed + ", keep storeys " + _health.KeepStoreys);
        }

        // Ground points a block can go on, at mid distance from the keep first (so the castle shows round the keep without
        // hiding it or sitting on the horizon).
        private void FindSites()
        {
            GridData data = FindFirstObjectByType<GridRenderer>().Data;
            int keep = _castle.KeepVertex.VertexIndex;
            Vector2 keepPoint = data.Vertices[keep];
            for (int vertex = 0; vertex < _castle.Topology.VertexCount; vertex++)
                if (vertex != keep && !_castle.Topology.IsBorderVertex(vertex) && !_castle.IsRock(vertex) &&
                    System.Array.IndexOf(_castle.Topology.GetVertexNeighbors(keep), vertex) < 0) _sites.Add(vertex);
            _nearSite = _sites[0];
            foreach (int site in _sites)
                if (Vector2.Distance(data.Vertices[site], keepPoint) < Vector2.Distance(data.Vertices[_nearSite], keepPoint)) _nearSite = site;
            _sites.Sort((a, b) => Mathf.Abs(Vector2.Distance(data.Vertices[a], keepPoint) - FillerDistance)
                .CompareTo(Mathf.Abs(Vector2.Distance(data.Vertices[b], keepPoint) - FillerDistance)));
        }

        private void ClearCastle()
        {
            var edits = new List<VertexEdit>();
            foreach (var block in _castle.Blocks)
                if (block.Value.TypeId != _castle.KeepTypeId) edits.Add(VertexEdit.Remove(block.Key));
            _castle.ApplyEdits(edits);
            _placed = 0;
        }

        // The castle holds exactly `count` ground blocks at the first sites (all in one undo step). Returns how many stand.
        private int SetBlocks(int count)
        {
            count = Mathf.Min(count, _sites.Count);
            var edits = new List<VertexEdit>();
            for (int i = _placed; i < count; i++) edits.Add(VertexEdit.Place(new VertexAddress(_sites[i], 0), _typeId, 0));
            for (int i = count; i < _placed; i++) edits.Add(VertexEdit.Remove(new VertexAddress(_sites[i], 0)));
            _castle.ApplyEdits(edits);
            _placed = count;
            return count;
        }

        // The keep and its pole fill the middle of the screen, clear of the top-left help panel and the top-right panel.
        private void Frame(Vector2 point, float distance, float yaw)
        {
            var orbit = FindFirstObjectByType<OrbitCamera>();
            if (orbit == null) return;
            _director.KeepView.GetPole(out float poleBase, out float poleTop);
            var focus = new GameObject("Keep Demo Focus").transform;
            focus.position = _gridTransform.TransformPoint(new Vector3(point.x, poleTop * 0.5f, point.y));
            orbit.SetTarget(focus);
            orbit.SetMinimumDistance(2f);
            orbit.SetView(yaw, CameraPitch, distance);
        }

        private void Check(string rule, bool passed)
        {
            _allPassed &= passed;
            _log.AppendLine((passed ? "PASS: " : "FAIL: ") + rule);
        }

        private void Validate()
        {
            _log.AppendLine("Story 023 keep validation, " + System.DateTime.Now.ToString("yyyy-MM-dd HH:mm"));
            KeepSettings rules = _health.KeepRules;
            int perStorey = rules.StoreyBlocks;
            var keep = _castle.KeepVertex;
            GridData data = FindFirstObjectByType<GridRenderer>().Data;
            float block = _director.Placement.BlockHeight;
            bool enough = _sites.Count >= rules.MaxStoreys * perStorey + 1;
            Check("the grid has enough free ground points (" + _sites.Count + ") to reach the cap", enough);

            // 1. An empty castle: one storey, the base health.
            Check("an empty castle gives the keep 1 storey", _health.KeepStoreys == 1);
            float baseHealth = _health.KeepMaxHealth;
            Check("... at the base health " + baseHealth + " (health.keep)", Mathf.Approximately(baseHealth, _health.MaxHealthOf(keep)));
            float oneStoreyTop = _director.KeepView.KeepTop();

            // 2. The threshold.
            SetBlocks(perStorey - 1);
            Check((perStorey - 1) + " blocks leave the keep at 1 storey", _health.KeepStoreys == 1);
            SetBlocks(perStorey);
            Check(perStorey + " blocks (keep_storey_blocks) give the keep its 2nd storey", _health.KeepStoreys == 2);
            Check("... and the keep is taller: " + _director.KeepView.KeepTop() + " against " + oneStoreyTop,
                _director.KeepView.KeepTop() > oneStoreyTop);

            // 3. The cap.
            SetBlocks((rules.MaxStoreys - 1) * perStorey);
            Check("(max - 1) * keep_storey_blocks blocks give the max " + rules.MaxStoreys + " storeys", _health.KeepStoreys == rules.MaxStoreys);
            SetBlocks(rules.MaxStoreys * perStorey + 1);
            Check("blocks beyond that do not add a storey beyond keep_max_storeys", _health.KeepStoreys == rules.MaxStoreys);

            // 4. A block in the way: the keep stops one storey lower and the block stays.
            SetBlocks((rules.MaxStoreys - 1) * perStorey);
            var inWay = new VertexAddress(keep.VertexIndex, keep.Level + BlockedLevel);
            int before = CountBlocks();
            bool placed = _castle.TryPlace(inWay, _typeId, 0);
            Check("a block can be placed on the keep's point one level up" + (placed ? "" : " (refused)"), placed);
            Check("the keep stops at 1 storey with a block on its next level", _health.KeepStoreys == 1);
            _director.KeepView.GetPole(out _, out float buriedTop);
            Check("the pole still clears the block on the keep's point (" + buriedTop + ")",
                buriedTop >= _castle.GroundLevel(keep.VertexIndex) * data.TerrainLevelHeight +
                    (keep.Level + BlockedLevel + 1) * block + _director.Look.Keep.pole_margin * block - FractionTolerance);
            Check("the block survives and no block was deleted (" + before + " + 1 = " + CountBlocks() + ")",
                _castle.Contains(inWay) && CountBlocks() == before + 1);
            _castle.TryRemove(inWay);
            Check("with the way clear again the keep is back at the max", _health.KeepStoreys == rules.MaxStoreys);

            // 5. Health scales and keeps its fraction; restores and loss still work.
            float maxHealth = _health.KeepMaxHealth;
            Check("max storeys give max health " + maxHealth + " = health.keep + (storeys - 1) * keep_health_per_storey",
                Mathf.Approximately(maxHealth, baseHealth + (rules.MaxStoreys - 1) * rules.HealthPerStorey));
            _health.RestoreKeep();
            _health.Damage(keep, (1f - DamagedFraction) * maxHealth);
            Check("the keep took damage down to fraction " + DamagedFraction,
                Mathf.Abs(_health.FractionAt(keep) - DamagedFraction) < FractionTolerance);
            SetBlocks(0);
            Check("fewer blocks shrink the keep to 1 storey and its max health to " + baseHealth,
                _health.KeepStoreys == 1 && Mathf.Approximately(_health.KeepMaxHealth, baseHealth));
            Check("... and the health fraction stays " + DamagedFraction + " (health " + _health.KeepHealth + ")",
                Mathf.Abs(_health.FractionAt(keep) - DamagedFraction) < FractionTolerance &&
                Mathf.Abs(_health.KeepHealth - DamagedFraction * baseHealth) < FractionTolerance * baseHealth);
            SetBlocks(perStorey);
            Check("growing again raises the max and keeps the fraction",
                _health.KeepStoreys == 2 && Mathf.Abs(_health.FractionAt(keep) - DamagedFraction) < FractionTolerance &&
                Mathf.Approximately(_health.KeepMaxHealth, rules.MaxHealthFor(baseHealth, 2)));
            _health.RestoreKeep();
            Check("restoring the keep gives it its full current max health", Mathf.Approximately(_health.KeepHealth, _health.KeepMaxHealth));
            int destroyed = 0;
            void OnDestroyed() => destroyed++;
            _health.KeepDestroyed += OnDestroyed;
            bool fell = _health.Damage(keep, _health.KeepMaxHealth);
            _health.KeepDestroyed -= OnDestroyed;
            Check("damage equal to the new max destroys the keep (the loss path)", fell && destroyed == 1 && _health.KeepHealth <= 0f);
            _health.RestoreKeep();
            SetBlocks(0);

            // 6. Undo and redo.
            SetBlocks(perStorey);
            Check("the blocks that make the 2nd storey are one undo step: 2 storeys", _health.KeepStoreys == 2);
            Check("undo shrinks the keep to 1 storey", _castle.Undo() && _health.KeepStoreys == 1);
            Check("redo grows it to 2 storeys again", _castle.Redo() && _health.KeepStoreys == 2);
            VertexCastleSnapshot snapshot = _castle.Capture();
            SetBlocks(0);
            _castle.Restore(snapshot);
            _placed = perStorey;
            Check("restoring a saved castle (load) brings the 2nd storey back", _health.KeepStoreys == 2);
            SetBlocks(0);

            // 7. A tower taller than the keep raises the pennant pole.
            _director.KeepView.GetPole(out float poleBase, out float poleTop);
            Check("with no tower the pole is the keep top plus pole_margin",
                Mathf.Approximately(poleTop, _director.KeepView.KeepTop() + _director.Look.Keep.pole_margin * block));
            int site = _sites[0];
            bool built = true;
            for (int level = 0; level < TowerBlocks; level++) built &= _castle.TryPlace(new VertexAddress(site, level), _typeId, 0);
            float towerTop = _castle.GroundLevel(site) * data.TerrainLevelHeight + TowerBlocks * block;
            Check("a " + TowerBlocks + "-block isolated tower stands" + (built ? "" : " (a placement was refused)"),
                built && _castle.Classify(new VertexAddress(site, 0)) == CellShape.Tower);
            _director.KeepView.GetPole(out float tallBase, out float tallTop);
            Check("the tower (top " + towerTop + ") is above the keep (top " + _director.KeepView.KeepTop() + ")", towerTop > _director.KeepView.KeepTop());
            Check("the pole rises to the tower top plus pole_margin (" + tallTop + ")",
                Mathf.Abs(tallTop - (towerTop + _director.Look.Keep.pole_margin * block)) < FractionTolerance && tallTop > poleTop);
            Check("the pole still starts on the keep's cap", Mathf.Approximately(tallBase, poleBase));
            for (int level = TowerBlocks - 1; level >= 0; level--) _castle.TryRemove(new VertexAddress(site, level));

            _log.AppendLine(_allPassed ? "RESULT: PASS" : "RESULT: FAIL");
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(_logPath)));
            File.WriteAllText(_logPath, _log.ToString());
            Debug.Log("[keep-validate] wrote " + _logPath);
        }

        private int CountBlocks()
        {
            int count = 0;
            foreach (var _ in _castle.Blocks) count++;
            return count;
        }
    }
}
