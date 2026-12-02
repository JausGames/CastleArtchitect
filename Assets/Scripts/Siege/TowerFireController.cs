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
    /// Art pass (story 010, art bible 4.3 and 6): a shot is Ember Gold and emissive with a motion trail, and a tower that
    /// has fired leaves a scorch mark at its foot, on the side it fired toward; towers that never fired have none.
    /// </summary>
    public sealed class TowerFireController : MonoBehaviour
    {
        private sealed class Tower
        {
            public int HeightInBlocks;
            public float Cooldown;
        }

        private sealed class Shot
        {
            public Transform Body;
            public Walker Target;
        }

        [SerializeField] private SiegeDirector _director;
        [SerializeField] private GridRenderer _grid;
        [SerializeField] private TextAsset _towerData;
        [SerializeField] private Material _shotMaterial;

        private TowerFireSettings _settings;
        private SiegeLookSettings _look;
        private CastleState _castle;
        private Transform _shotRoot;
        private Transform _scorchRoot;
        private readonly Dictionary<int, GameObject> _scorch = new Dictionary<int, GameObject>();
        private bool _towersStale = true;
        private readonly Dictionary<int, Tower> _towers = new Dictionary<int, Tower>();
        private readonly Dictionary<int, int> _tops = new Dictionary<int, int>();
        private readonly List<int> _gone = new List<int>();
        private readonly List<Shot> _shots = new List<Shot>();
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
                _scorchRoot = new GameObject("Tower Scorch").transform;
                _scorchRoot.SetParent(_grid.transform, false);
            }
            bool testing = _director.Phases.Current == GamePhase.Test;
            // Range rings: Build and Review only, never in Test or behind an end screen (story 015).
            if (_ranges == null)
                _ranges = new TowerRangeView(_grid.transform, _grid.Data, _castle, _settings, _look.Range,
                    _director.Placement.BlockHeight);
            Keyboard keyboard = Keyboard.current;
            _ranges.Tick(!testing && _director.EndState == SiegeEndState.None, keyboard != null && keyboard.rKey.isPressed,
                _director.Placement.HoverPreview, _director.Placement.HoverHitQuad);
            if (!testing) return;

            if (_towersStale) RefreshTowers();
            FlyShots(Time.deltaTime);
            if (_settings.FireRate > 0f) FireTowers(Time.deltaTime);
        }

        private void MarkStale() => _towersStale = true;

        private void OnPhaseChanged(GamePhase previous, GamePhase next)
        {
            _towersStale = true;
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
                if (_scorch.TryGetValue(quad, out GameObject mark)) Destroy(mark); // a rebuilt or destroyed tower is clean again
                _scorch.Remove(quad);
            }

            foreach (KeyValuePair<int, int> top in _tops)
            {
                if (!_towers.TryGetValue(top.Key, out Tower tower)) _towers.Add(top.Key, tower = new Tower());
                tower.HeightInBlocks = top.Value + 1;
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
                if (!_scorch.ContainsKey(entry.Key)) _scorch.Add(entry.Key, DrawScorch(entry.Key, nearest.transform.position - muzzle));
                _shots.Add(new Shot { Body = body.transform, Target = nearest });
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
                shot.Target.TakeDamage(_settings.Damage);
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

        // A flat dark scorch disc at the foot of a tower, pushed toward the target it fired at (art bible 6).
        private GameObject DrawScorch(int quadIndex, Vector3 worldToTarget)
        {
            GridData data = _grid.Data;
            int[] quad = data.Quads[quadIndex];
            Vector2 centre = Vector2.zero;
            float shortest = float.PositiveInfinity;
            for (int i = 0; i < 4; i++)
            {
                centre += data.Vertices[quad[i]];
                shortest = Mathf.Min(shortest, Vector2.Distance(data.Vertices[quad[i]], data.Vertices[quad[(i + 1) % 4]]));
            }
            centre *= 0.25f;
            Vector3 local = _grid.transform.InverseTransformDirection(worldToTarget);
            Vector2 toward = new Vector2(local.x, local.z).normalized * (shortest * _look.Damage.scorch_offset);
            float diameter = shortest * _look.Damage.scorch_radius * 2f;
            // A flat box turned toward the target, longer than wide: a burn streak on the side the tower fired at.
            // (The round column mesh's top cap faces down, so a flat column shows only its rim from above.)
            GameObject scorch = CastleVisualStyle.Box(_scorchRoot, "Scorch " + quadIndex,
                new Vector3(centre.x + toward.x, _look.Damage.scorch_thickness * 0.25f, centre.y + toward.y),
                new Vector3(diameter * _look.Damage.scorch_width_ratio, _look.Damage.scorch_thickness, diameter), CastleVisualStyle.Recess);
            scorch.transform.localRotation = Quaternion.Euler(0f, Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg, 0f);
            return scorch;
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
