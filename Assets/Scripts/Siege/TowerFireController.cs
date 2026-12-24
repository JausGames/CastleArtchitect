using System.Collections.Generic;
using CastleArchitect.Building;
using CastleArchitect.DualGrid;
using CastleArchitect.Grid;
using CastleArchitect.View;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CastleArchitect.Siege
{
    /// <summary>
    /// Towers fire on their own during the Test phase (Brief MVP feature 7, Story 007). Every grid point the castle classifies
    /// as a tower (story 037: on the dual grid) fires at the nearest living walker within its range, which grows with the height of its column. A shot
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
            /// <summary>Grid points next to the wall this tower flanks (story 018); empty when it flanks none.</summary>
            public readonly HashSet<int> Approach = new HashSet<int>();
        }

        private sealed class Shot
        {
            public Transform Body;
            public Walker Target;
            public int TowerVertex;
            /// <summary>Where the shot is for the game: it flies from the middle of the tower's highest block, and that decides when it lands.</summary>
            public Vector3 Position;
            /// <summary>Story 045: how far beside that it is drawn when it leaves the tower's cap; the gap closes as it nears its target.</summary>
            public Vector3 DrawnOffset;
            /// <summary>The distance to the target when it was fired.</summary>
            public float Distance;
        }

        // Story 083: fire arrows set a unit alight; it takes the burn's damage each tick until it runs out, whatever its armour.
        private sealed class Burn
        {
            public float PerSecond;
            public float SecondsLeft;
        }

        // Story 073: an archer's shot at a block or the keep, which do not move; it strikes through Land when it arrives.
        private sealed class UnitShot
        {
            public Transform Body;
            public Vector3 Target;
            public System.Action Land;
        }

        [SerializeField] private SiegeDirector _director;
        [SerializeField] private GridRenderer _grid;
        [SerializeField] private TextAsset _towerData;
        [SerializeField] private Material _shotMaterial;

        private TowerFireSettings _settings;
        private SiegeLookSettings _look;
        private VertexCastleState _castle;
        private CutawayState _cutaway;
        private Transform _shotRoot;
        private Transform _markRoot;
                private Material _sootMaterial;
        private readonly Dictionary<int, TowerMarkView> _marks = new Dictionary<int, TowerMarkView>();
        private bool _towersStale = true;
        private readonly Dictionary<int, Tower> _towers = new Dictionary<int, Tower>();
        private readonly Dictionary<int, int> _tops = new Dictionary<int, int>();
        private readonly List<int> _gone = new List<int>();
        private readonly List<Shot> _shots = new List<Shot>();
        private readonly List<UnitShot> _unitShots = new List<UnitShot>();
        private readonly Dictionary<Color, Material> _unitShotMaterials = new Dictionary<Color, Material>();
        private readonly HashSet<int> _groundWalls = new HashSet<int>();
        private readonly HashSet<int> _flanked = new HashSet<int>();
        private int[] _borderDistance;
        private readonly Dictionary<Walker, Burn> _burning = new Dictionary<Walker, Burn>(); // story 083: fire arrows
        private readonly List<Walker> _burnDone = new List<Walker>();
        private float _burnTick; // seconds since the last damage tick of the burning units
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
            if (_cutaway != null) _cutaway.Changed -= ApplyCut;
            if (_director != null && _director.Rewards != null) _director.Rewards.Changed -= ApplyRewards;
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
                _castle = _director.Placement.VertexState;
                _castle.StateChanged += MarkStale;
                _cutaway = _director.Placement.Cutaway;
                _cutaway.Changed += ApplyCut;
                if (_director.Rewards != null)
                {
                    _director.Rewards.Changed += ApplyRewards;
                    ApplyRewards();
                }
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
                _director.Placement.HoverPreview, _director.Placement.HoverSolidVertex);
            // Outside Test the towers are only re-derived while marks exist, so a tower edited away in Build loses them.
            if (_towersStale && (testing || _marks.Count > 0)) RefreshTowers();
            if (!testing) return;

            FlyShots(Time.deltaTime);
            FlyUnitShots(Time.deltaTime);
            BurnUnits(Time.deltaTime);
            if (_settings.FireRate > 0f) FireTowers(Time.deltaTime);
        }

        /// <summary>
        /// Story 073: fly an archer's shot from <paramref name="from"/> to <paramref name="to"/> (world positions) with the tower shot's
        /// look, size, speed and trail, recoloured to <paramref name="tint"/>; <paramref name="land"/> is called when it arrives. A shot
        /// still in flight when the wave ends lands nowhere. Before the tower fire has started (no castle yet) it lands at once.
        /// </summary>
        public void FireUnitShot(Vector3 from, Vector3 to, Color tint, System.Action land)
        {
            if (_shotRoot == null || _shotMaterial == null)
            {
                land();
                return;
            }
            if (!_unitShotMaterials.TryGetValue(tint, out Material material))
            {
                // The tower shot glows as much again as its colour; the recoloured one keeps that ratio.
                Color baseColour = _shotMaterial.color, glow = _shotMaterial.GetColor("_EmissionColor");
                float ratio = baseColour.maxColorComponent > 0f ? glow.maxColorComponent / baseColour.maxColorComponent : 1f;
                material = new Material(_shotMaterial) { name = _shotMaterial.name + " (unit)", color = tint };
                material.SetColor("_EmissionColor", tint * ratio);
                _unitShotMaterials[tint] = material;
            }
            Transform body = NewShotBody("Unit Shot", material, from);
            _unitShots.Add(new UnitShot { Body = body, Target = to, Land = land });
        }

        private void FlyUnitShots(float deltaTime)
        {
            float step = _settings.ProjectileSpeed * deltaTime;
            for (int i = _unitShots.Count - 1; i >= 0; i--)
            {
                UnitShot shot = _unitShots[i];
                Vector3 toTarget = shot.Target - shot.Body.position;
                if (toTarget.magnitude > step)
                {
                    shot.Body.position += toTarget.normalized * step;
                    continue;
                }
                _unitShots.RemoveAt(i);
                RetireShot(shot.Body.gameObject);
                shot.Land();
            }
        }

        // A shot's body at `position` (world): a small sphere with no collider and the motion trail of art bible 4.3, under the shot root.
        // Placed before the trail is added, so the trail starts where the shot does.
        private Transform NewShotBody(string name, Material material, Vector3 position)
        {
            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            body.name = name;
            Destroy(body.GetComponent<Collider>());
            body.transform.SetParent(_shotRoot, false);
            body.transform.position = position;
            body.transform.localScale = Vector3.one * _settings.ProjectileSize;
            var renderer = body.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            AddTrail(body, material);
            return body.transform;
        }

        // Story 083: the rewards changed (a pick, a Sandbox switch, a wave that ended one): ranges and flanks follow at once.
        private void ApplyRewards()
        {
            RewardModifiers mods = _director.Rewards.Modifiers;
            _settings.RangeFactor = mods.RangeFactor;
            _settings.FlankBonusAdd = mods.FlankBonusAdd;
            _towersStale = true;
        }

        private void MarkStale() => _towersStale = true;

        // Story 025: a tower's marks above the cut are hidden with the tower.
        private void ApplyCut()
        {
            foreach (KeyValuePair<int, TowerMarkView> marks in _marks)
                marks.Value.ApplyCut(MarkCutHeight(marks.Key));
        }

        // The height from which a tower's marks are hidden: the cut plane, and on an octagon tower the foot of its cut level, which is drawn as
        // a plain block that the marks do not fit (story 045).
        private float MarkCutHeight(int vertex)
        {
            float plane = _director.Placement.CutPlaneHeight(vertex);
            if (!_towers.TryGetValue(vertex, out Tower tower)) return plane;
            VertexAddress top = TopBlock(vertex, tower.HeightInBlocks);
            return top.Level >= _cutaway.HiddenAbove && _director.Placement.TryGetTowerShape(top, out _) ? plane - _director.Placement.BlockHeight : plane;
        }

        private void OnPhaseChanged(GamePhase previous, GamePhase next)
        {
            _towersStale = true;
            if (next == GamePhase.Test) ClearAllMarks(); // the next wave starts: every tower is clean again
            if (previous != GamePhase.Test) return;
            foreach (Shot shot in _shots) Destroy(shot.Body.gameObject);
            _shots.Clear();
            _burning.Clear();
            foreach (UnitShot shot in _unitShots) Destroy(shot.Body.gameObject); // a shot in flight when the wave ends lands nowhere
            _unitShots.Clear();
        }

        // A tower is a column of blocks on one grid point that the castle classifies as tower masonry; its top block gives the height.
        private void RefreshTowers()
        {
            _towersStale = false;
            TowerRangeView.CollectTowerTops(_castle, _tops); // the same towers the range rings show

            _gone.Clear();
            foreach (int vertex in _towers.Keys)
                if (!_tops.ContainsKey(vertex)) _gone.Add(vertex);
            foreach (int vertex in _gone)
            {
                _towers.Remove(vertex);
                ClearMarks(vertex); // a destroyed tower is clean again
            }

            foreach (KeyValuePair<int, int> top in _tops)
            {
                if (!_towers.TryGetValue(top.Key, out Tower tower)) _towers.Add(top.Key, tower = new Tower());
                if (tower.HeightInBlocks != top.Value + 1) ClearMarks(top.Key); // a rebuilt tower is clean again
                // Tops are absolute levels (ground level plus block level), so a tower on a terrace already counts the terrain
                // under it (story 028): RangeFor(HeightInBlocks) is RangeFor(terrainLevel + height).
                tower.HeightInBlocks = top.Value + 1;
            }
            // A wall built or taken away after the wave switches a cap, and a battered foot can come or go: the marks that stay follow (story 045).
            foreach (KeyValuePair<int, TowerMarkView> marks in _marks) DrawMarks(marks.Key, marks.Value);
            RefreshFlanks();
        }

        // Which walls each tower flanks, within its ground reach (the radius of its range ring), and the points beside them.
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

        // Whether the tower on `towerVertex` flanks the wall `walker` stands next to. A tower destroyed in flight gives no bonus.
        private bool IsFlanked(int towerVertex, Walker walker)
        {
            if (!_towers.TryGetValue(towerVertex, out Tower tower) || tower.Approach.Count == 0) return false;
            Vector3 local = _grid.transform.InverseTransformPoint(walker.transform.position);
            return FlankingRule.IsInAny(_grid.Data, _castle.Topology, tower.Approach, new Vector2(local.x, local.z));
        }

        // Story 017: whether the tower on `towerVertex` is one of the two towers of the gatehouse `walker` is attacking.
        // A walker attacking the gatehouse's drawbridge counts too (story 029).
        // Read from the castle as it stands when the shot lands, so a tower removed in flight gives no bonus.
        private bool FlanksGatehouseUnderAttack(int towerVertex, Walker walker)
        {
            if (walker.AttackedVertex < 0) return false;
            int gate = _castle.TryGetDrawbridge(walker.AttackedVertex, out Drawbridge bridge) ? bridge.Gate : walker.AttackedVertex;
            return VertexClassifier.TryGetGatehouse(_castle, new VertexAddress(gate, 0), out _, out _,
                out int towerA, out int towerB) && (towerVertex == towerA || towerVertex == towerB);
        }

        private void ClearMarks(int vertex)
        {
            if (!_marks.TryGetValue(vertex, out TowerMarkView marks)) return;
            marks.Destroy();
            _marks.Remove(vertex);
        }

        private void ClearAllMarks()
        {
            foreach (TowerMarkView marks in _marks.Values) marks.Destroy();
            _marks.Clear();
        }

        /// <summary>
        /// Give the tower on grid point <paramref name="vertexIndex"/> one kill notch (the same path a shot that kills uses).
        /// Does nothing if the tower has not fired (no marks yet) or is gone.
        /// </summary>
        public void AddKillMark(int vertexIndex)
        {
            if (!_marks.TryGetValue(vertexIndex, out TowerMarkView marks) || !marks.CanAddKill) return;
            marks.AddKill();
            DrawMarks(vertexIndex, marks);
        }

        /// <summary>
        /// Stain the tower on grid point <paramref name="vertexIndex"/> on the side given by <paramref name="worldToTarget"/>, as
        /// its first shot does. Does nothing if the tower already has marks (the soot stays where the first shot put it).
        /// </summary>
        public void MarkFirstShot(int vertexIndex, Vector3 worldToTarget)
        {
            if (_marks.ContainsKey(vertexIndex)) return;
            if (_towersStale) RefreshTowers(); // outside Test nothing has derived the towers yet
            Vector3 local = _grid.transform.InverseTransformDirection(worldToTarget);
            var marks = new TowerMarkView(_markRoot, vertexIndex, _look.Marks, _shotMaterial, _sootMaterial);
            marks.SetSootAngle(Mathf.Atan2(local.z, local.x));
            _marks.Add(vertexIndex, marks);
            DrawMarks(vertexIndex, marks);
        }

        // On an octagon tower the marks follow its shape (story 045). On a procedural one they sit on its vertex region (story 037): the shaft
        // is as wide as the shortest grid edge at the point, since the region reaches half an edge each way.
        private void DrawMarks(int vertexIndex, TowerMarkView marks)
        {
            if (!_towers.TryGetValue(vertexIndex, out Tower tower)) return;
            GridData data = _grid.Data;
            float blockHeight = _director.Placement.BlockHeight;
            if (_director.Placement.TryGetTowerShape(TopBlock(vertexIndex, tower.HeightInBlocks), out TowerShape shape))
            {
                marks.Redraw(shape, _castle.GroundLevel(vertexIndex) * data.TerrainLevelHeight, tower.HeightInBlocks * blockHeight, blockHeight);
                marks.ApplyCut(MarkCutHeight(vertexIndex));
                return;
            }
            Vector2 centre = data.Vertices[vertexIndex];
            float shortest = float.PositiveInfinity;
            foreach (int neighbor in _castle.Topology.GetVertexNeighbors(vertexIndex))
                shortest = Mathf.Min(shortest, Vector2.Distance(centre, data.Vertices[neighbor]));
            marks.Redraw(new Vector3(centre.x, 0f, centre.y), shortest, tower.HeightInBlocks, blockHeight);
            marks.ApplyCut(_director.Placement.CutPlaneHeight(vertexIndex));
        }

        private void FireTowers(float deltaTime)
        {
            IReadOnlyList<Walker> walkers = _director.Spawner.Alive;
            RewardModifiers mods = _director.Rewards?.Modifiers; // story 083
            float interval = 1f / (_settings.FireRate * (mods?.FireRateFactor ?? 1f));
            foreach (KeyValuePair<int, Tower> entry in _towers)
            {
                Tower tower = entry.Value;
                tower.Cooldown = Mathf.Max(0f, tower.Cooldown - deltaTime);
                if (tower.Cooldown > 0f) continue;

                Vector3 muzzle = MuzzleOf(entry.Key, tower.HeightInBlocks);
                float range = _settings.RangeFor(tower.HeightInBlocks);
                Walker nearest = null, second = null;
                float best = range * range, secondBest = best;
                foreach (Walker walker in walkers)
                {
                    float distance = (walker.transform.position - muzzle).sqrMagnitude;
                    if (distance > secondBest) continue;
                    if (distance <= best)
                    {
                        second = nearest;
                        secondBest = best;
                        nearest = walker;
                        best = distance;
                    }
                    else
                    {
                        second = walker;
                        secondBest = distance;
                    }
                }
                if (nearest == null) continue;

                tower.Cooldown = interval;
                Launch(entry.Key, tower, muzzle, nearest, true);
                // Story 083, double shot: a tall enough tower shoots a second arrow, at the next nearest unit when there is one.
                if (mods != null && mods.DoubleShotFromLevel > 0 && tower.HeightInBlocks >= mods.DoubleShotFromLevel)
                    Launch(entry.Key, tower, muzzle, second ?? nearest, false);
            }
        }

        private void Launch(int towerVertex, Tower tower, Vector3 muzzle, Walker target, bool first)
        {
            Vector3 toTarget = target.transform.position - muzzle, drawnOffset = DrawnOffset(towerVertex, tower.HeightInBlocks, toTarget);
            Transform body = NewShotBody("Tower Shot", _shotMaterial, muzzle + drawnOffset);
            if (first) MarkFirstShot(towerVertex, target.transform.position - muzzle);
            _shots.Add(new Shot { Body = body, Target = target, TowerVertex = towerVertex, Position = muzzle, DrawnOffset = drawnOffset,
                Distance = toTarget.magnitude });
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
                Vector3 toTarget = shot.Target.transform.position - shot.Position;
                float step = _settings.ProjectileSpeed * deltaTime;
                if (toTarget.magnitude > step)
                {
                    shot.Position += toTarget.normalized * step;
                    shot.Body.position = shot.Position + shot.DrawnOffset * Mathf.Clamp01((toTarget.magnitude - step) / shot.Distance);
                    continue;
                }
                RewardModifiers mods = _director.Rewards?.Modifiers; // story 083
                float damage = _settings.DamageAgainst(IsFlanked(shot.TowerVertex, shot.Target));
                if (FlanksGatehouseUnderAttack(shot.TowerVertex, shot.Target)) damage *= _director.GatehouseFireBonus;
                if (mods != null) damage *= mods.DamageFactorAgainst(shot.Target.Stats.Type);
                Vector3 hitAt = shot.Target.transform.position;
                shot.Target.TakeDamage(damage, shot.TowerVertex); // story 074: the hit draws the unit toward this tower
                if (mods != null) ApplyHitRewards(shot.Target, hitAt, damage, mods);
                if (!shot.Target.IsAlive) AddKillMark(shot.TowerVertex); // this shot brought its health to zero: the kill is this tower's
                RetireShot(shot.Body.gameObject);
                _shots.RemoveAt(i);
            }
        }

        // Story 083: what a hit also does. Splash hurts the other units near the target for a share of the damage; fire arrows set
        // the target alight, if it survived.
        private void ApplyHitRewards(Walker target, Vector3 hitAt, float damage, RewardModifiers mods)
        {
            if (mods.SplashFraction > 0f && mods.SplashRadius > 0f)
            {
                float radius2 = mods.SplashRadius * mods.SplashRadius;
                var near = new List<Walker>();
                foreach (Walker walker in _director.Spawner.Alive)
                    if (walker != target && (walker.transform.position - hitAt).sqrMagnitude <= radius2) near.Add(walker);
                foreach (Walker walker in near) walker.TakeDamage(damage * mods.SplashFraction);
            }
            if (mods.BurnPerSecond > 0f && target.IsAlive)
                _burning[target] = new Burn { PerSecond = mods.BurnPerSecond, SecondsLeft = mods.BurnSeconds };
        }

        // Story 083: the burning units take their burn once each burn_tick_seconds. The unit's armour is added back to each tick, so
        // the burn lands whole.
        private void BurnUnits(float deltaTime)
        {
            if (_burning.Count == 0) return;
            float tickLength = _director.Rewards != null ? _director.Rewards.Settings.BurnTickSeconds : 0.5f;
            _burnTick += deltaTime;
            if (_burnTick < tickLength) return;
            float elapsed = _burnTick;
            _burnTick = 0f;
            _burnDone.Clear();
            foreach (KeyValuePair<Walker, Burn> entry in _burning)
            {
                Walker walker = entry.Key;
                Burn burn = entry.Value;
                if (walker == null || !walker.IsAlive) { _burnDone.Add(walker); continue; }
                float seconds = Mathf.Min(elapsed, burn.SecondsLeft);
                walker.TakeDamage(burn.PerSecond * seconds + walker.Stats.Armour);
                burn.SecondsLeft -= elapsed;
                if (burn.SecondsLeft <= 0f || !walker.IsAlive) _burnDone.Add(walker);
            }
            foreach (Walker walker in _burnDone) _burning.Remove(walker);
        }

        // The shot disappears at once, but its trail stops emitting and fades out over its own lifetime.
        private static void RetireShot(GameObject body)
        {
            body.GetComponent<MeshRenderer>().enabled = false;
            var trail = body.GetComponent<TrailRenderer>();
            trail.emitting = false;
            Destroy(body, trail.time);
        }

        // The motion trail of art bible 4.3: the shot's own material (Ember Gold on a tower's), tapering to nothing behind it.
        private void AddTrail(GameObject body, Material material)
        {
            var trail = body.AddComponent<TrailRenderer>();
            trail.sharedMaterial = material;
            trail.time = _look.Shot.trail_time;
            trail.widthMultiplier = _settings.ProjectileSize * _look.Shot.trail_width_ratio;
            trail.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f));
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            trail.generateLightingData = true; // the Lit material needs normals to shade the trail
        }

        // Story 045: from the middle of the tower's highest block to where its cap lets a shot toward `worldToTarget` out; zero without a cap.
        private Vector3 DrawnOffset(int vertexIndex, int heightInBlocks, Vector3 worldToTarget)
        {
            if (!_director.Placement.TryGetTowerShape(TopBlock(vertexIndex, heightInBlocks), out TowerShape shape)) return Vector3.zero;
            Vector3 local = _grid.transform.InverseTransformDirection(worldToTarget);
            return _grid.transform.TransformVector(shape.FiringOffset(new Vector2(local.x, local.z), _settings.ProjectileSize * 0.5f));
        }

        // Tower heights count the terrain under the tower (story 028), block levels do not.
        private VertexAddress TopBlock(int vertexIndex, int heightInBlocks) =>
            new VertexAddress(vertexIndex, heightInBlocks - 1 - _castle.GroundLevel(vertexIndex));

        // World position of the top of the tower's column, above its grid point.
        private Vector3 MuzzleOf(int vertexIndex, int heightInBlocks)
        {
            Vector2 centre = _grid.Data.Vertices[vertexIndex];
            return _grid.transform.TransformPoint(
                new Vector3(centre.x, heightInBlocks * _director.Placement.BlockHeight, centre.y));
        }
    }
}
