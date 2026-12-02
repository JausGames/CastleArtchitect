using System.Collections.Generic;
using CastleArchitect.Building;
using CastleArchitect.Grid;
using CastleArchitect.TileSolver;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CastleArchitect.Siege
{
    /// <summary>
    /// Towers fire on their own during the Test phase (Brief MVP feature 7, Story 007). Every cell the castle classifies
    /// as a tower fires at the nearest living walker within its range, which grows with the height of its column. A shot
    /// is a small glowing sphere that flies from the top of the tower to the walker and damages it on arrival; if the
    /// walker is gone by then the shot fizzles. Nothing fires outside Test, and shots in flight are cleared when Test ends.
    /// The towers are re-derived from the castle whenever it changes, so a destroyed tower stops at once.
    /// Art pass (story 010, art bible 4.3): a shot is Ember Gold and emissive with a motion trail.
    /// Tower marks (story 012, art bible 4.3 and 6): a tower that has fired gets soot on the crenels facing its first
    /// shot; each walker its shot kills adds an Ember Gold notch up the shaft, and the kill after the cap swaps them for a
    /// crown band. Marks stay through Test, Review and Build, are cleared when the next wave starts, and a destroyed or
    /// rebuilt tower loses its own. Towers that never fired stay clean.
    /// Flanking (story 018): a tower that projects beyond a wall's outer face flanks it (<see cref="FlankingRule"/>), and
    /// its shots deal <see cref="TowerFireSettings.FlankDamageBonus"/> extra damage to a walker that stands next to the
    /// flanked wall when the shot lands. The flanked walls are re-derived with the towers, so a destroyed wall stops the
    /// bonus at once.
    /// </summary>
    public sealed class TowerFireController : MonoBehaviour
    {
        private sealed class Tower
        {
            public int HeightInBlocks;
            public float Cooldown;
            /// <summary>Quads next to the wall this tower flanks (story 018); empty when it flanks none.</summary>
            public readonly HashSet<int> Approach = new HashSet<int>();
        }

        private sealed class Shot
        {
            public Transform Body;
            public Walker Target;
            public int TowerQuad;
        }

        // Names TileSolverView gives the resolved pieces: the group, and the shaft of a tower cell ("{id} {quad}:{step}").
        private const string PieceGroupName = "Resolved Castle Pieces";
        private const string ShaftName = "Faceted stone tower";

        [SerializeField] private SiegeDirector _director;
        [SerializeField] private GridRenderer _grid;
        [SerializeField] private TextAsset _towerData;
        [SerializeField] private Material _shotMaterial;

        private TowerFireSettings _settings;
        private SiegeLookSettings _look;
        private CastleState _castle;
        private Transform _shotRoot;
        private Transform _markRoot;
        private Transform _pieceRoot;
        private Material _sootMaterial;
        private readonly Dictionary<int, TowerMarkView> _marks = new Dictionary<int, TowerMarkView>();
        private bool _towersStale = true;
        private readonly Dictionary<int, Tower> _towers = new Dictionary<int, Tower>();
        private readonly Dictionary<int, int> _tops = new Dictionary<int, int>();
        private readonly List<int> _gone = new List<int>();
        private readonly List<Shot> _shots = new List<Shot>();
        private readonly HashSet<int> _groundWalls = new HashSet<int>();
        private readonly HashSet<int> _flanked = new HashSet<int>();
        private int[] _borderDistance;
        private TowerRangeView _ranges;

        /// <summary>The tower range rings (story 015); null until the castle exists.</summary>
        public TowerRangeView Ranges => _ranges;

        /// <summary>Bind scene references when authoring a preview through Unity Editor APIs.</summary>
        public void Configure(SiegeDirector director, GridRenderer grid, TextAsset towerData, Material shotMaterial)
        {
            _director = director;
            _grid = grid;
            _towerData = towerData;
            _shotMaterial = shotMaterial;
        }

        private void Start() => _director.Phases.PhaseChanged += OnPhaseChanged;

        private void OnDestroy()
        {
            if (_director != null) _director.Phases.PhaseChanged -= OnPhaseChanged;
            if (_castle != null) _castle.StateChanged -= MarkStale;
            if (_sootMaterial != null) Destroy(_sootMaterial);
            _ranges?.Dispose();
        }

        private void Update()
        {
            if (_castle == null)
            {
                if (_director.Spawner == null) return; // the director has not built the castle yet
                _settings = TowerFireSettings.Parse(_towerData.text);
                _look = _director.Look;
                _castle = _director.Placement.State;
                _castle.StateChanged += MarkStale;
                _shotRoot = new GameObject("Tower Shots").transform;
                _shotRoot.SetParent(transform, false);
                _markRoot = new GameObject("Tower Marks").transform;
                _markRoot.SetParent(_grid.transform, false);
                _sootMaterial = new Material(CastleVisualStyle.Recess)
                {
                    name = "Tower soot",
                    color = Color.Lerp(CastleVisualStyle.Palette.Color(CastleVisualStyle.Palette.Recess), Color.black, _look.Marks.soot_darkness)
                };
            }
            bool testing = _director.Phases.Current == GamePhase.Test;
            // Range rings: Build and Review only, never in Test or behind an end screen (story 015).
            if (_ranges == null)
                _ranges = new TowerRangeView(_grid.transform, _grid.Data, _castle, _settings, _look.Range,
                    _director.Placement.BlockHeight);
            Keyboard keyboard = Keyboard.current;
            _ranges.Tick(!testing && _director.EndState == SiegeEndState.None, keyboard != null && keyboard.rKey.isPressed,
                _director.Placement.HoverPreview, _director.Placement.HoverHitQuad);
            // Outside Test the towers are only re-derived while marks exist, so a tower edited away in Build loses them.
            if (_towersStale && (testing || _marks.Count > 0)) RefreshTowers();
            if (!testing) return;

            FlyShots(Time.deltaTime);
            if (_settings.FireRate > 0f) FireTowers(Time.deltaTime);
        }

        private void MarkStale() => _towersStale = true;

        private void OnPhaseChanged(GamePhase previous, GamePhase next)
        {
            _towersStale = true;
            if (next == GamePhase.Test) ClearAllMarks(); // the next wave starts: every tower is clean again
            if (previous != GamePhase.Test) return;
            foreach (Shot shot in _shots) Destroy(shot.Body.gameObject);
            _shots.Clear();
        }

        // A tower is a column of blocks the castle classifies as tower masonry; its top block gives the column height.
        private void RefreshTowers()
        {
            _towersStale = false;
            TowerRangeView.CollectTowerTops(_castle, _tops); // the same towers the range rings show

            _gone.Clear();
            foreach (int quad in _towers.Keys)
                if (!_tops.ContainsKey(quad)) _gone.Add(quad);
            foreach (int quad in _gone)
            {
                _towers.Remove(quad);
                ClearMarks(quad); // a destroyed tower is clean again
            }

            foreach (KeyValuePair<int, int> top in _tops)
            {
                if (!_towers.TryGetValue(top.Key, out Tower tower)) _towers.Add(top.Key, tower = new Tower());
                if (tower.HeightInBlocks != top.Value + 1) ClearMarks(top.Key); // a rebuilt tower is clean again
                // Heights are absolute levels, so a tower on a terrace already counts the terrain under it (story 028):
                // RangeFor(HeightInBlocks) is RangeFor(terrainLevel + height), and its muzzle sits on the real top.
                tower.HeightInBlocks = top.Value + 1;
            }
            RefreshFlanks();
        }

        // Which walls each tower flanks, within its ground reach (the radius of its range ring), and the quads beside them.
        private void RefreshFlanks()
        {
            if (_borderDistance == null) _borderDistance = FlankingRule.BorderDistances(_castle.Topology);
            FlankingRule.CollectGroundWalls(_castle, _groundWalls);
            float blockHeight = _director.Placement.BlockHeight;
            foreach (KeyValuePair<int, Tower> entry in _towers)
            {
                int height = entry.Value.HeightInBlocks;
                FlankingRule.FindFlankedWalls(_grid.Data, _castle.Topology, _borderDistance, _groundWalls.Contains,
                    entry.Key, _settings.GroundReachFor(height, height * blockHeight), _settings.FlankMinProjection, _flanked);
                FlankingRule.CollectApproach(_castle.Topology, _flanked, entry.Value.Approach);
            }
        }

        // Whether the tower on `towerQuad` flanks the wall `walker` stands next to. A tower destroyed in flight gives no bonus.
        private bool IsFlanked(int towerQuad, Walker walker)
        {
            if (!_towers.TryGetValue(towerQuad, out Tower tower) || tower.Approach.Count == 0) return false;
            Vector3 local = _grid.transform.InverseTransformPoint(walker.transform.position);
            return FlankingRule.IsInAny(_grid.Data, tower.Approach, new Vector2(local.x, local.z));
        }

        private void ClearMarks(int quad)
        {
            if (!_marks.TryGetValue(quad, out TowerMarkView marks)) return;
            marks.Destroy();
            _marks.Remove(quad);
        }

        private void ClearAllMarks()
        {
            foreach (TowerMarkView marks in _marks.Values) marks.Destroy();
            _marks.Clear();
        }

        /// <summary>
        /// Give the tower on grid quad <paramref name="quadIndex"/> one kill notch (the same path a shot that kills uses).
        /// Does nothing if the tower has not fired (no marks yet) or is gone.
        /// </summary>
        public void AddKillMark(int quadIndex)
        {
            if (!_marks.TryGetValue(quadIndex, out TowerMarkView marks) || !marks.CanAddKill) return;
            marks.AddKill();
            DrawMarks(quadIndex, marks);
        }

        /// <summary>
        /// Stain the tower on grid quad <paramref name="quadIndex"/> on the side given by <paramref name="worldToTarget"/>, as
        /// its first shot does. Does nothing if the tower already has marks (the soot stays where the first shot put it).
        /// </summary>
        public void MarkFirstShot(int quadIndex, Vector3 worldToTarget)
        {
            if (_marks.ContainsKey(quadIndex)) return;
            if (_towersStale) RefreshTowers(); // outside Test nothing has derived the towers yet (the screenshot demo marks in Review)
            Vector3 local = _grid.transform.InverseTransformDirection(worldToTarget);
            var marks = new TowerMarkView(_markRoot, quadIndex, _look.Marks, _shotMaterial, _sootMaterial);
            marks.SetSootAngle(Mathf.Atan2(local.z, local.x));
            _marks.Add(quadIndex, marks);
            DrawMarks(quadIndex, marks);
        }

        // The marks sit on the drawn shaft: its diameter is read from the tower's own mesh, so a catalog change cannot detach them.
        private void DrawMarks(int quadIndex, TowerMarkView marks)
        {
            if (!_towers.TryGetValue(quadIndex, out Tower tower)) return;
            if (_pieceRoot == null) _pieceRoot = _grid.transform.Find(PieceGroupName);
            if (_pieceRoot == null) return;
            string suffix = " " + quadIndex + ":" + (tower.HeightInBlocks - 1);
            foreach (Transform piece in _pieceRoot)
            {
                if (!piece.name.EndsWith(suffix)) continue;
                Transform shaft = piece.Find(ShaftName);
                if (shaft == null) continue;
                marks.Redraw(new Vector3(piece.localPosition.x, 0f, piece.localPosition.z), shaft.localScale.x,
                    tower.HeightInBlocks, _director.Placement.BlockHeight);
                return;
            }
        }

        private void FireTowers(float deltaTime)
        {
            IReadOnlyList<Walker> walkers = _director.Spawner.Alive;
            foreach (KeyValuePair<int, Tower> entry in _towers)
            {
                Tower tower = entry.Value;
                tower.Cooldown = Mathf.Max(0f, tower.Cooldown - deltaTime);
                if (tower.Cooldown > 0f) continue;

                Vector3 muzzle = MuzzleOf(entry.Key, tower.HeightInBlocks);
                float range = _settings.RangeFor(tower.HeightInBlocks);
                Walker nearest = null;
                float best = range * range;
                foreach (Walker walker in walkers)
                {
                    float distance = (walker.transform.position - muzzle).sqrMagnitude;
                    if (distance > best) continue;
                    best = distance;
                    nearest = walker;
                }
                if (nearest == null) continue;

                tower.Cooldown = 1f / _settings.FireRate;
                GameObject body = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                body.name = "Tower Shot";
                Destroy(body.GetComponent<Collider>());
                body.transform.SetParent(_shotRoot, false);
                body.transform.position = muzzle;
                body.transform.localScale = Vector3.one * _settings.ProjectileSize;
                var renderer = body.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = _shotMaterial;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                AddTrail(body);
                MarkFirstShot(entry.Key, nearest.transform.position - muzzle);
                _shots.Add(new Shot { Body = body.transform, Target = nearest, TowerQuad = entry.Key });
            }
        }

        private void FlyShots(float deltaTime)
        {
            for (int i = _shots.Count - 1; i >= 0; i--)
            {
                Shot shot = _shots[i];
                if (shot.Target == null || !shot.Target.IsAlive) // the walker died or left before the shot arrived: it hits nothing
                {
                    RetireShot(shot.Body.gameObject);
                    _shots.RemoveAt(i);
                    continue;
                }
                Vector3 toTarget = shot.Target.transform.position - shot.Body.position;
                float step = _settings.ProjectileSpeed * deltaTime;
                if (toTarget.magnitude > step)
                {
                    shot.Body.position += toTarget.normalized * step;
                    continue;
                }
                shot.Target.TakeDamage(_settings.DamageAgainst(IsFlanked(shot.TowerQuad, shot.Target)));
                if (!shot.Target.IsAlive) AddKillMark(shot.TowerQuad); // this shot brought its health to zero: the kill is this tower's
                RetireShot(shot.Body.gameObject);
                _shots.RemoveAt(i);
            }
        }

        // The shot disappears at once, but its trail stops emitting and fades out over its own lifetime.
        private static void RetireShot(GameObject body)
        {
            body.GetComponent<MeshRenderer>().enabled = false;
            var trail = body.GetComponent<TrailRenderer>();
            trail.emitting = false;
            Destroy(body, trail.time);
        }

        // The motion trail of art bible 4.3: the shot's own Ember Gold material, tapering to nothing behind it.
        private void AddTrail(GameObject body)
        {
            var trail = body.AddComponent<TrailRenderer>();
            trail.sharedMaterial = _shotMaterial;
            trail.time = _look.Shot.trail_time;
            trail.widthMultiplier = _settings.ProjectileSize * _look.Shot.trail_width_ratio;
            trail.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f));
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            trail.generateLightingData = true; // the Lit material needs normals to shade the trail
        }

        // World position of the top of the tower's column, above the quad centre.
        private Vector3 MuzzleOf(int quadIndex, int heightInBlocks)
        {
            GridData data = _grid.Data;
            int[] quad = data.Quads[quadIndex];
            Vector2 centre = Vector2.zero;
            for (int i = 0; i < 4; i++) centre += data.Vertices[quad[i]];
            centre *= 0.25f;
            return _grid.transform.TransformPoint(
                new Vector3(centre.x, heightInBlocks * _director.Placement.BlockHeight, centre.y));
        }
    }
}
