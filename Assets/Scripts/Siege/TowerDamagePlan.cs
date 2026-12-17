using System;
using System.Collections.Generic;
using CastleArchitect.Building;
using CastleArchitect.DualGrid;
using CastleArchitect.Grid;
using CastleArchitect.View;
using UnityEngine;

namespace CastleArchitect.Siege
{
    /// <summary>
    /// Where the damage marks of an octagon tower go (story 045, AC-5 of <c>production/epics/castle-architect/story-045-bevelled-towers.md</c>):
    /// patches cross the surface of its free sides, shards stand out of its top, and loose pieces lie on what is under them or are left out.
    /// The plan follows from the castle and the side of the attack alone, so the same tower always gets the same marks.
    /// <see cref="HealthDamageView"/> draws it; every other shape keeps the marks that view places itself.
    /// </summary>
    internal sealed class TowerDamagePlan
    {
        /// <summary>The material of a part.</summary>
        internal enum Stone { Core, Rim, Dark }

        /// <summary>One box of the plan: its middle from the tower's point at the bottom of the damaged block, its size and its turn.</summary>
        internal readonly struct Part : IEquatable<Part>
        {
            public readonly string Name;
            public readonly Vector3 Position, Size;
            public readonly Quaternion Rotation;
            public readonly Stone Stone;

            public Part(string name, Vector3 position, Vector3 size, Quaternion rotation, Stone stone)
            {
                Name = name;
                Position = position;
                Size = size;
                Rotation = rotation;
                Stone = stone;
            }

            public bool Equals(Part other) => Name == other.Name && Position.Equals(other.Position) && Size.Equals(other.Size) &&
                Rotation.Equals(other.Rotation) && Stone == other.Stone;
        }

        private const int Tries = 16;          // places a loose piece looks for, going round the tower from where it would fall
        private const float Flat = 1e-3f;      // surfaces this close together are one

        private readonly VertexCastleState _castle;
        private readonly GridData _grid;
        private readonly SiegeLookSettings.DamageLook _look;
        private readonly float _blockHeight, _waterDepth;
        private readonly Func<VertexAddress, bool> _hasRoof;
        private readonly Func<Vector3, bool> _additionalSolid;
        private readonly Vector2[] _corners = new Vector2[4];
        private readonly List<Part> _parts = new List<Part>();
        private VertexAddress _block;
        private TowerShape _tower;
        private float _bottom, _shortest;
        private readonly HashSet<int> _quads = new HashSet<int>(); // round the tower's point and round its neighbours: nothing falls further

        /// <summary>Plan marks on the towers of <paramref name="castle"/>. <paramref name="hasRoof"/> tells which blocks carry a roof.</summary>
        internal TowerDamagePlan(VertexCastleState castle, GridData grid, SiegeLookSettings look, float blockHeight, Func<VertexAddress, bool> hasRoof,
            Func<Vector3, bool> additionalSolid = null)
        {
            _castle = castle;
            _grid = grid;
            _look = look.Damage;
            _waterDepth = look.Moat.water_depth;
            _blockHeight = blockHeight;
            _hasRoof = hasRoof;
            _additionalSolid = additionalSolid;
        }

        /// <summary>The marks of <paramref name="block"/>, a block of <paramref name="tower"/> or the place where that tower stood, hit from <paramref name="from"/>.</summary>
        internal List<Part> Compute(VertexAddress block, TowerShape tower, DamageTier tier, Vector2 from)
        {
            _parts.Clear();
            _block = block;
            _tower = tower;
            _bottom = _castle.GroundLevel(block.VertexIndex) * _grid.TerrainLevelHeight + block.Level * _blockHeight;
            _shortest = float.PositiveInfinity;
            _quads.Clear();
            _quads.UnionWith(_castle.Topology.GetVertexQuads(block.VertexIndex));
            foreach (int neighbour in _castle.Topology.GetVertexNeighbors(block.VertexIndex))
            {
                _shortest = Mathf.Min(_shortest, Vector2.Distance(tower.Shaft.Centre, _grid.Vertices[neighbour]));
                _quads.UnionWith(_castle.Topology.GetVertexQuads(neighbour));
            }
            float angle = Mathf.Atan2(from.y, from.x);
            if (tier == DamageTier.Breach) AddBreach(angle);
            else
            {
                bool crack = tier == DamageTier.Crack;
                AddPatches(tower.Shaft.SideToward(from), crack);
                if (crack) AddShards(tower.Shaft.SideToward(from));
                AddChunks(angle, crack ? _look.crack_chunk_count : _look.chip_chunk_count);
            }
            return new List<Part>(_parts);
        }

        private Quaternion TurnOf(int side) => Quaternion.Euler(0f, -(_tower.Shaft.Turn * Mathf.Rad2Deg + 360f * side / TowerShaft.Sides), 0f);

        // A chip shows on the side of the attack and the one across, a crack on four sides spread evenly. A side with a door, or with part of
        // the castle before it, gives its patch to the nearest free one. Where no side is wholly free, one patch goes where its middle shows.
        private void AddPatches(int attacked, bool crack)
        {
            TowerShaft shaft = _tower.Shaft;
            int count = crack ? TowerShaft.Sides / 2 : 2, taken = DoorSides();
            // Deep enough that the rim, at its share of it, is no thinner than a feature may be: else both would be drawn equally deep.
            float depth = Mathf.Max(shaft.Apothem * _look.tower_patch_depth, CastleVisualStyle.MinFeature / _look.rim_depth_fraction), width = shaft.SideLength * _look.tower_patch_width;
            float tall = _blockHeight * (crack ? _look.crack_patch_height : _look.chip_patch_height);
            float middle = _blockHeight * (crack ? _look.crack_patch_lift : _look.chip_patch_lift);
            // The foot of the tower stands before the lower part of its shaft.
            float top = middle + tall * 0.5f, low = Mathf.Max(middle - tall * 0.5f, _tower.ShaftStart - _block.Level * _blockHeight);
            bool whole = false;
            for (int side = 0; side < TowerShaft.Sides; side++) whole |= (taken >> side & 1) == 0 && IsFree(side, depth, width, (low + top) * 0.5f);
            float clear = whole ? width : 0f; // how much of a patch must show: without a free side, its middle
            for (int patch = 0; patch < (whole ? count : 1); patch++)
            {
                int wanted = attacked + patch * TowerShaft.Sides / count;
                for (int step = 0; step < TowerShaft.Sides; step++)
                {
                    int side = (wanted + (step % 2 == 1 ? step + 1 : -step) / 2 + TowerShaft.Sides) % TowerShaft.Sides;
                    if ((taken >> side & 1) != 0 || !IsFree(side, depth, clear, (low + top) * 0.5f)) continue;
                    taken |= 1 << side;
                    Vector2 outward = shaft.Normal(side) * shaft.Apothem;
                    var at = new Vector3(outward.x, (low + top) * 0.5f, outward.y);
                    _parts.Add(new Part("Kiln Core patch", at, new Vector3(depth, top - low, width), TurnOf(side), Stone.Core));
                    float border = _shortest * _look.rim_border;
                    if (crack) // the rim ends at the foot too
                        _parts.Add(new Part("Crack rim", at, new Vector3(depth * _look.rim_depth_fraction, top - low + border * 2f,
                            Mathf.Min(width + border * 2f, shaft.SideLength)), TurnOf(side), Stone.Rim));
                    break;
                }
            }
        }

        // The sides of this block with a door in them, one bit each.
        private int DoorSides()
        {
            int sides = 0, level = _castle.GroundLevel(_block.VertexIndex) + _block.Level;
            foreach (AccessRun run in _castle.Access.Runs)
                foreach (AccessDoor door in run.Doors)
                    if (door.Tower == _block.VertexIndex && _castle.GroundLevel(door.Walkway) + run.Level + 1 == level)
                        sides |= 1 << _tower.Shaft.SideToward(_grid.Vertices[door.Walkway] - _tower.Shaft.Centre);
            return sides;
        }

        private bool IsFree(int side, float depth, float width, float height)
        {
            Vector2 normal = _tower.Shaft.Normal(side), along = new Vector2(-normal.y, normal.x) * (width * 0.5f);
            Vector2 front = _tower.Shaft.Centre + normal * (_tower.Shaft.Apothem + depth);
            for (int at = -1; at <= 1; at++)
            {
                Vector2 place = front + along * at;
                if (_additionalSolid != null && _additionalSolid(new Vector3(place.x, _bottom + height, place.y))) return false;
                Vector2 patchFace = _tower.Shaft.Centre + normal * (_tower.Shaft.Apothem + depth * 0.5f) + along * at;
                Vector2 rimFace = _tower.Shaft.Centre + normal * (_tower.Shaft.Apothem + depth * _look.rim_depth_fraction * 0.5f) + along * at;
                if (_additionalSolid != null && (_additionalSolid(new Vector3(patchFace.x, _bottom + height, patchFace.y)) ||
                    _additionalSolid(new Vector3(rimFace.x, _bottom + height, rimFace.y)))) return false;
                if (!Look(place, _bottom + height, out _, out bool inside) && inside) return false;
            }
            return true;
        }

        // Shards stand out of the top: between the crenels of the attacked side of a crown, or out of that side of a cone or a bare top.
        private void AddShards(int side)
        {
            var above = new VertexAddress(_block.VertexIndex, _block.Level + 1);
            if (_castle.Contains(above) || _castle.IsColumn(above)) return;
            bool crown = _tower.Cap == TowerCap.Crown;
            float distance = crown ? _tower.CrenelDistance : _tower.CapApothem * _look.tower_shard_distance;
            float width = _shortest * _look.shard_width, tall = _blockHeight * _look.shard_height;
            float spread = crown ? 2f * distance * Mathf.Tan(Mathf.PI / TowerShaft.Sides) : width + _shortest * _look.shard_spacing;
            Vector2 normal = _tower.Shaft.Normal(side), tangent = new Vector2(-normal.y, normal.x);
            for (int i = 0; i < _look.crack_shard_count; i++)
            {
                Vector2 at = normal * distance + tangent * ((i - (_look.crack_shard_count - 1) * 0.5f) * spread);
                _parts.Add(new Part("Kiln Core shard", new Vector3(at.x, _blockHeight + _tower.SurfaceAt(at.magnitude) + tall * 0.2f, at.y),
                    new Vector3(width, tall, width), TurnOf(side) * Quaternion.Euler(0f, 0f, -_look.shard_tilt_degrees), Stone.Core));
            }
        }

        private void AddChunks(float angle, int count)
        {
            for (int i = 0; i < count; i++)
            {
                float along = Variant(i + 48, 100) / 100f, across = Variant(i + 80, 100) / 100f;
                float size = _shortest * _look.chunk_size * (0.7f + 0.6f * across);
                AddLoose("Kiln Core chunk", angle, _tower.FootApothem, _shortest * _look.chunk_reach * along, (across - 0.5f) * _shortest * 0.5f, size, across * 360f, Stone.Core);
            }
        }

        // The tower is gone: a scar where it stood, rubble heaped on it, and a fan of rubble on the side the attack came from.
        private void AddBreach(float angle)
        {
            float thickness = Mathf.Max(_blockHeight * _look.scar_thickness, CastleVisualStyle.MinFeature), scar = _shortest * _look.scar_size;
            _parts.Add(new Part("Kiln Core scar", Vector3.up * (thickness * 0.5f), new Vector3(scar, thickness, scar), Quaternion.identity, Stone.Core));
            for (int i = 0; i < _look.inner_rubble_chunks; i++)
            {
                float turn = Variant(i, 360), radius = _shortest * (0.10f + 0.05f * Variant(i + 16, 4)), size = Mathf.Max(_shortest * (0.08f + 0.03f * Variant(i + 32, 3)), CastleVisualStyle.MinFeature);
                _parts.Add(new Part("Rubble", new Vector3(Mathf.Cos(turn * Mathf.Deg2Rad) * radius, size * 0.5f + thickness, Mathf.Sin(turn * Mathf.Deg2Rad) * radius),
                    Vector3.one * size, Quaternion.Euler(0f, turn, 0f), i % 2 == 0 ? Stone.Dark : Stone.Core));
            }
            for (int i = 0; i < _look.apron_chunks; i++)
            {
                float reach = Variant(i + 64, 100) / 100f, spread = Variant(i + 96, 100) / 100f;
                float fan = angle + (spread * 2f - 1f) * _look.apron_spread_degrees * Mathf.Deg2Rad;
                AddLoose("Rubble apron", fan, scar * Mathf.Sqrt(0.5f), _shortest * _look.apron_length * reach, 0f, _shortest * (0.14f - 0.07f * reach), spread * 360f,
                    i % 2 == 0 ? Stone.Dark : Stone.Core);
            }
        }

        // A loose piece `beyond` the edge of the mark (the tower's foot, or the corners of its scar) in the direction `angle` and `aside` of it. Where it would lie
        // in something or on nothing level it goes further round the tower; with no place at all it is left out.
        private void AddLoose(string name, float angle, float edge, float beyond, float aside, float size, float turn, Stone stone)
        {
            size = Mathf.Max(size, CastleVisualStyle.MinFeature); // it is drawn no smaller, so it has to lie as high as that
            float half = size * 0.5f, corner = half * Mathf.Sqrt(2f);
            for (int step = 0; step < Tries; step++)
            {
                float at = angle + (step % 2 == 1 ? step + 1 : -step) / 2 * (2f * Mathf.PI / Tries);
                var outward = new Vector2(Mathf.Cos(at), Mathf.Sin(at));
                Vector2 place = outward * edge + new Vector2(-outward.y, outward.x) * aside;
                // Out to its distance from the nearest side of the octagon at that edge.
                place *= (edge + corner + beyond) / Vector2.Dot(place, _tower.Shaft.NormalToward(place));
                if (!Look(_tower.Shaft.Centre + place, _bottom, out float surface, out _)) continue;
                bool level = true;
                for (int i = 0; i < 8 && level; i++)
                    level = Look(_tower.Shaft.Centre + place + new Vector2(Mathf.Cos(i * Mathf.PI / 4f), Mathf.Sin(i * Mathf.PI / 4f)) * corner, _bottom, out float under, out _) &&
                        Mathf.Abs(under - surface) < Flat;
                if (!level) continue;
                _parts.Add(new Part(name, new Vector3(place.x, surface - _bottom + half, place.y), Vector3.one * size, Quaternion.Euler(0f, turn, 0f), stone));
                return;
            }
        }

        private int Variant(int salt, int choices) => CastleVisualStyle.EdgeVariant(_block.VertexIndex, salt, _block.Level, choices);

        // What lies under a place outside the tower, looking down from a height: the ground, the water or the flat top of a wall. False with
        // `inside` set when the place is in something solid, and false without it where nothing level is known to lie there: off the board,
        // on a roof, another tower, the keep, a stair, a gate, a rock or the sloped foot of a wall.
        private bool Look(Vector2 place, float from, out float surface, out bool inside)
        {
            surface = 0f;
            inside = false;
            int quad = -1;
            foreach (int around in _quads)
                if (QuadMath.ContainsPoint(_grid, around, place)) { quad = around; break; }
            if (quad < 0) return false;
            int[] points = _grid.Quads[quad];
            for (int i = 0; i < 4; i++) _corners[i] = _grid.Vertices[points[i]];
            Vector2 unit = QuadMath.InverseBilinear(_corners, place);
            int corner = QuadMath.NearestCorner(unit.x, unit.y), point = points[corner];
            // A tower leaves its quarter to the necks of its neighbours: each has the half next to it, up to the line through the quad's middle.
            Vector2 fromCorner = unit - QuadMath.UnitCorner(corner), toNext = QuadMath.UnitCorner((corner + 1) % 4) - QuadMath.UnitCorner(corner);
            bool nearNext = Mathf.Abs(Vector2.Dot(fromCorner, toNext)) > fromCorner.magnitude * Mathf.Sqrt(0.5f);
            int beside = points[(corner + (nearNext ? 1 : 3)) % 4];

            surface = _grid.TerrainHeight(quad) - (_castle.IsWater(point) ? _waterDepth : 0f);
            if (surface > from + Flat)
            {
                inside = true;
                return false;
            }
            bool known = true, octagon = false;
            for (int level = 0; level < _castle.LevelCap; level++)
            {
                var block = new VertexAddress(point, level);
                bool tower = IsTower(block);
                octagon |= tower && point != _block.VertexIndex; // another tower, whose edge is not worked out here
                if (tower && point == _block.VertexIndex) block = new VertexAddress(beside, level + _castle.GroundLevel(point) - _castle.GroundLevel(beside));
                if (block.Level < 0 || (!_castle.Contains(block) && !_castle.IsColumn(block))) continue;
                float top = _castle.GroundLevel(block.VertexIndex) * _grid.TerrainLevelHeight + (block.Level + 1) * _blockHeight;
                CellShape shape = _castle.Classify(block);
                bool roofed = _hasRoof(block);
                if (top - _blockHeight < from + Flat && (top > from + Flat || (roofed && top > from - Flat)))
                {
                    inside = true;
                    return false;
                }
                if (top > from + Flat || top < surface) continue;
                surface = top;
                known = !roofed && (shape == CellShape.Wall || _castle.IsColumn(block));
            }
            if (!known || octagon) return false;
            // On the ground, the things that stand there without being blocks, and the flares of walls.
            if (surface > _grid.TerrainHeight(quad) + Flat) return true;
            foreach (int each in points)
            {
                var ground = new VertexAddress(each, 0);
                if (_castle.IsRock(each) || _castle.IsStair(ground) || _castle.IsDrawbridge(ground) || VertexClassifier.IsGateway(_castle.Classify(ground)))
                {
                    inside = each == beside || each == point;
                    return false;
                }
                if (each == _block.VertexIndex || !_castle.IsBattered(each)) continue;
                // The flare of a wall reaches `batter_width` past its half of the quad; the foot of a tower is an octagon across it.
                Vector2 away = unit - QuadMath.UnitCorner(Array.IndexOf(points, each));
                if (IsTower(ground) || Mathf.Max(Mathf.Abs(away.x), Mathf.Abs(away.y)) < 0.5f * (1f + _castle.Batter.Width) + Flat) return false;
            }
            return true;
        }

        private bool IsTower(VertexAddress block) => _castle.Contains(block) && _castle.Classify(block) == CellShape.Tower;
    }
}
