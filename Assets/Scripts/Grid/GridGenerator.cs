using System;
using System.Collections.Generic;
using UnityEngine;

namespace CastleArchitect.Grid
{
    /// <summary>Builds a deterministic patch from hex fans, triangle pairs, quad subdivision and square relaxation.</summary>
    public static class GridGenerator
    {
        private static readonly Vector2Int[] CornerOffsets =
        {
            new Vector2Int(1, 1), new Vector2Int(0, 2), new Vector2Int(-1, 1),
            new Vector2Int(-1, -1), new Vector2Int(0, -2), new Vector2Int(1, -1)
        };

        private readonly struct Edge : IEquatable<Edge>
        {
            public readonly int A;
            public readonly int B;

            public Edge(int a, int b)
            {
                A = Math.Min(a, b);
                B = Math.Max(a, b);
            }

            public bool Equals(Edge other) => A == other.A && B == other.B;
            public override bool Equals(object obj) => obj is Edge other && Equals(other);
            public override int GetHashCode() => unchecked(A * 397) ^ B;
        }

        private readonly struct MergeCandidate
        {
            public readonly Edge Edge;
            public readonly int First;
            public readonly int Second;
            public readonly uint Priority;

            public MergeCandidate(Edge edge, int first, int second, uint priority)
            {
                Edge = edge;
                First = first;
                Second = second;
                Priority = priority;
            }
        }

        /// <summary>Generate a patch anchored at global axial hex coordinates. Repeating the same inputs gives identical vertices and quads.</summary>
        public static GridData Generate(GridSettings settings, Vector2Int regionPosition)
        {
            if (settings == null) throw new ArgumentNullException(nameof(settings));

            int radius = Math.Max(1, settings.Radius);
            float spacing = Mathf.Max(0.01f, settings.HexSpacing);
            float jitter = Mathf.Clamp(settings.Irregularity, 0f, 0.2f) * spacing;
            var vertices = new List<Vector2>();
            var sharedCorners = new Dictionary<Vector2Int, int>();
            var triangles = new List<int[]>();

            for (int r = -radius; r <= radius; r++)
            for (int q = -radius; q <= radius; q++)
            {
                if (Mathf.Abs(q + r) > radius) continue;
                int globalQ = regionPosition.x + q;
                int globalR = regionPosition.y + r;
                var centerKey = new Vector2Int(2 * globalQ + globalR, 3 * globalR);
                int center = vertices.Count;
                vertices.Add(Position(centerKey, spacing, jitter, settings.Seed));

                var corners = new int[6];
                for (int i = 0; i < 6; i++)
                {
                    Vector2Int key = centerKey + CornerOffsets[i];
                    if (!sharedCorners.TryGetValue(key, out int index))
                    {
                        index = vertices.Count;
                        vertices.Add(Position(key, spacing, jitter, settings.Seed));
                        sharedCorners.Add(key, index);
                    }
                    corners[i] = index;
                }

                for (int i = 0; i < 6; i++)
                    triangles.Add(new[] { center, corners[i], corners[(i + 1) % 6] });
            }

            var incidence = new Dictionary<Edge, List<int>>();
            for (int t = 0; t < triangles.Count; t++)
                for (int e = 0; e < 3; e++)
                {
                    var edge = new Edge(triangles[t][e], triangles[t][(e + 1) % 3]);
                    if (!incidence.TryGetValue(edge, out List<int> owners))
                    {
                        owners = new List<int>(2);
                        incidence.Add(edge, owners);
                    }
                    owners.Add(t);
                }

            var border = new HashSet<int>();
            var borderEdges = new HashSet<Edge>();
            var candidates = new List<MergeCandidate>();
            foreach (var pair in incidence)
            {
                if (pair.Value.Count == 1)
                {
                    border.Add(pair.Key.A);
                    border.Add(pair.Key.B);
                    borderEdges.Add(pair.Key);
                }
                else if (pair.Value.Count == 2)
                {
                    uint priority = Hash(pair.Key.A, pair.Key.B, settings.Seed, 29);
                    candidates.Add(new MergeCandidate(pair.Key, pair.Value[0], pair.Value[1], priority));
                }
            }
            candidates.Sort((a, b) =>
            {
                int comparison = a.Priority.CompareTo(b.Priority);
                if (comparison != 0) return comparison;
                comparison = a.Edge.A.CompareTo(b.Edge.A);
                return comparison != 0 ? comparison : a.Edge.B.CompareTo(b.Edge.B);
            });

            var used = new bool[triangles.Count];
            var polygons = new List<int[]>();
            foreach (MergeCandidate candidate in candidates)
            {
                if (used[candidate.First] || used[candidate.Second]) continue;
                int[] merged = TryMerge(triangles[candidate.First], triangles[candidate.Second], vertices);
                if (merged == null) continue;
                used[candidate.First] = true;
                used[candidate.Second] = true;
                polygons.Add(merged);
            }
            for (int i = 0; i < triangles.Count; i++)
                if (!used[i]) polygons.Add(triangles[i]);

            // Split every polygon, including merged quads, so neighbours share edge midpoints.
            // A triangle becomes three quads; a quad becomes four. No T junctions remain.
            var midpoints = new Dictionary<Edge, int>();
            var quads = new List<int[]>();
            foreach (int[] polygon in polygons)
            {
                int count = polygon.Length;
                int centre = vertices.Count;
                Vector2 average = Vector2.zero;
                for (int i = 0; i < count; i++) average += vertices[polygon[i]];
                vertices.Add(average / count);

                var mids = new int[count];
                for (int i = 0; i < count; i++)
                {
                    var edge = new Edge(polygon[i], polygon[(i + 1) % count]);
                    if (!midpoints.TryGetValue(edge, out int index))
                    {
                        index = vertices.Count;
                        vertices.Add((vertices[edge.A] + vertices[edge.B]) * 0.5f);
                        midpoints.Add(edge, index);
                        if (borderEdges.Contains(edge)) border.Add(index);
                    }
                    mids[i] = index;
                }
                for (int i = 0; i < count; i++)
                    quads.Add(new[] { polygon[i], mids[i], centre, mids[(i + count - 1) % count] });
            }

            Relax(vertices, quads, border, settings.RelaxationStrength, settings.RelaxationIterations);
            for (int i = 0; i < quads.Count; i++) Canonicalize(quads[i], vertices);
            Vector2[] vertexArray = vertices.ToArray();
            int[][] quadArray = quads.ToArray();
            if (!settings.TerrainEnabled) return new GridData(vertexArray, quadArray);
            int[] levels = TerrainLevels(settings, regionPosition, vertexArray, quadArray, out List<int>[] neighbours);
            bool[] rocks = Rocks(settings, regionPosition, vertexArray, quadArray, neighbours);
            return new GridData(vertexArray, quadArray, levels, rocks, settings.TerrainLevelHeight);
        }

        // ---- Terrain (story 028) ----

        /// <summary>
        /// Deterministic hills in whole levels (art bible 3.4: stepped terraces, never smooth slopes). Each hill is a cone
        /// cut into <c>max_terrain_levels</c> equal rings; overlapping hills take the higher level. Border quads stay at
        /// level 0 so the plinth rim is flat, and no two neighbouring quads differ by more than one level, so walkers can
        /// always climb a generated hill.
        /// </summary>
        private static int[] TerrainLevels(GridSettings settings, Vector2Int region, Vector2[] vertices, int[][] quads,
            out List<int>[] neighbours)
        {
            int count = quads.Length;
            neighbours = Neighbours(quads, vertices.Length);
            var centres = new Vector2[count];
            Vector2 middle = Vector2.zero;
            for (int q = 0; q < count; q++)
            {
                centres[q] = QuadCentre(vertices, quads[q]);
                middle += centres[q];
            }
            middle /= Mathf.Max(1, count);
            float boardRadius = 0f;
            for (int q = 0; q < count; q++) boardRadius = Mathf.Max(boardRadius, (centres[q] - middle).magnitude);

            var levels = new int[count];
            int top = settings.MaxTerrainLevels;
            if (top <= 0) return levels;
            float hillRadius = settings.HillRadius * Mathf.Max(0.01f, settings.HexSpacing);
            int regionKey = unchecked(region.x * 7919 + region.y);
            for (int hill = 0; hill < settings.HillCount; hill++)
            {
                float angle = Unit(Hash(hill, regionKey, settings.Seed, 101)) * Mathf.PI * 2f;
                float distance = Mathf.Sqrt(Unit(Hash(hill, regionKey, settings.Seed, 102))) * boardRadius * 0.45f;
                Vector2 peak = middle + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * distance;
                for (int q = 0; q < count; q++)
                {
                    float t = 1f - (centres[q] - peak).magnitude / hillRadius;
                    if (t <= 0f) continue;
                    levels[q] = Math.Max(levels[q], Math.Min(top, Mathf.FloorToInt(t * (top + 1))));
                }
            }

            for (int q = 0; q < count; q++)
                if (neighbours[q].Count < 4) levels[q] = 0;
            // Lower any quad more than one level above a neighbour until none is: only lowering, so this settles.
            bool changed = true;
            while (changed)
            {
                changed = false;
                for (int q = 0; q < count; q++)
                    foreach (int near in neighbours[q])
                        if (levels[q] > levels[near] + 1)
                        {
                            levels[q] = levels[near] + 1;
                            changed = true;
                        }
            }
            return levels;
        }

        /// <summary>
        /// <c>rock_count</c> single-quad outcrops, picked in seed-hash order from interior quads. A rock never sits on the
        /// border (walkers spawn there), on or beside the quad nearest the origin (where the keep starts), or within two
        /// steps of another rock, so rocks can never wall a quad in.
        /// </summary>
        private static bool[] Rocks(GridSettings settings, Vector2Int region, Vector2[] vertices, int[][] quads,
            List<int>[] neighbours)
        {
            int count = quads.Length;
            var rocks = new bool[count];
            if (settings.RockCount <= 0) return rocks;

            int keep = 0;
            float best = float.PositiveInfinity;
            for (int q = 0; q < count; q++)
            {
                float distance = QuadCentre(vertices, quads[q]).sqrMagnitude;
                if (distance >= best) continue;
                best = distance;
                keep = q;
            }

            int regionKey = unchecked(region.x * 7919 + region.y);
            var candidates = new List<int>();
            for (int q = 0; q < count; q++)
                if (neighbours[q].Count == 4 && q != keep && !neighbours[keep].Contains(q)) candidates.Add(q);
            var priority = new uint[count];
            foreach (int q in candidates) priority[q] = Hash(q, regionKey, settings.Seed, 131);
            candidates.Sort((a, b) =>
            {
                int comparison = priority[a].CompareTo(priority[b]);
                return comparison != 0 ? comparison : a.CompareTo(b);
            });

            var blocked = new bool[count];
            int placed = 0;
            foreach (int q in candidates)
            {
                if (placed >= settings.RockCount) break;
                if (blocked[q]) continue;
                rocks[q] = true;
                placed++;
                // Nothing within two steps may become a rock too.
                blocked[q] = true;
                foreach (int near in neighbours[q])
                {
                    blocked[near] = true;
                    foreach (int far in neighbours[near]) blocked[far] = true;
                }
            }
            return rocks;
        }

        private static List<int>[] Neighbours(int[][] quads, int vertexCount)
        {
            var neighbours = new List<int>[quads.Length];
            var owners = new Dictionary<Edge, int>();
            for (int q = 0; q < quads.Length; q++)
            {
                neighbours[q] = new List<int>(4);
                for (int i = 0; i < 4; i++)
                {
                    var edge = new Edge(quads[q][i], quads[q][(i + 1) % 4]);
                    if (owners.TryGetValue(edge, out int other))
                    {
                        neighbours[q].Add(other);
                        neighbours[other].Add(q);
                    }
                    else owners.Add(edge, q);
                }
            }
            return neighbours;
        }

        private static Vector2 QuadCentre(Vector2[] vertices, int[] quad) =>
            (vertices[quad[0]] + vertices[quad[1]] + vertices[quad[2]] + vertices[quad[3]]) * 0.25f;

        private static float Unit(uint hash) => hash / (float)uint.MaxValue;

        private static Vector2 Position(Vector2Int key, float spacing, float jitter, int seed)
        {
            float x = key.x * (Mathf.Sqrt(3f) * 0.5f) * spacing;
            float y = key.y * 0.5f * spacing;
            float dx = (Hash(key.x, key.y, seed, 1) / (float)uint.MaxValue * 2f - 1f) * jitter;
            float dy = (Hash(key.x, key.y, seed, 2) / (float)uint.MaxValue * 2f - 1f) * jitter;
            return new Vector2(x + dx, y + dy);
        }

        private static uint Hash(int x, int y, int seed, int channel)
        {
            unchecked
            {
                uint h = (uint)seed ^ 0x9e3779b9u;
                h = (h ^ (uint)x) * 0x85ebca6bu;
                h = (h ^ (uint)y) * 0xc2b2ae35u;
                h = (h ^ (uint)channel) * 0x27d4eb2fu;
                h ^= h >> 16;
                h *= 0x7feb352du;
                h ^= h >> 15;
                h *= 0x846ca68bu;
                return h ^ (h >> 16);
            }
        }

        private static int[] TryMerge(int[] first, int[] second, List<Vector2> vertices)
        {
            var corners = new List<int>(4);
            for (int i = 0; i < 3; i++) corners.Add(first[i]);
            for (int i = 0; i < 3; i++) if (!corners.Contains(second[i])) corners.Add(second[i]);
            if (corners.Count != 4) return null;
            Vector2 centre = Vector2.zero;
            for (int i = 0; i < 4; i++) centre += vertices[corners[i]];
            centre *= 0.25f;
            corners.Sort((a, b) =>
            {
                Vector2 pa = vertices[a] - centre;
                Vector2 pb = vertices[b] - centre;
                int angle = Mathf.Atan2(pa.y, pa.x).CompareTo(Mathf.Atan2(pb.y, pb.x));
                return angle != 0 ? angle : a.CompareTo(b);
            });
            for (int i = 0; i < 4; i++)
            {
                Vector2 a = vertices[corners[i]];
                Vector2 b = vertices[corners[(i + 1) % 4]];
                Vector2 c = vertices[corners[(i + 2) % 4]];
                if (Cross(b - a, c - b) <= 0.00001f) return null;
            }
            return corners.ToArray();
        }

        private static void Relax(List<Vector2> vertices, List<int[]> quads, HashSet<int> border, float strength, int iterations)
        {
            strength = Mathf.Clamp01(strength);
            iterations = Math.Max(0, iterations);
            if (strength <= 0f) return;
            for (int pass = 0; pass < iterations; pass++)
            {
                var sums = new Vector2[vertices.Count];
                var counts = new int[vertices.Count];
                foreach (int[] quad in quads)
                {
                    Vector2 a = vertices[quad[0]], b = vertices[quad[1]];
                    Vector2 c = vertices[quad[2]], d = vertices[quad[3]];
                    Vector2 centre = (a + b + c + d) * 0.25f;
                    Vector2 horizontal = ((b - a) + (c - d)) * 0.5f;
                    Vector2 vertical = ((d - a) + (c - b)) * 0.5f;
                    if (horizontal.sqrMagnitude < 0.000001f) continue;
                    float side = (horizontal.magnitude + vertical.magnitude) * 0.5f;
                    Vector2 halfX = horizontal.normalized * (side * 0.5f);
                    Vector2 halfY = new Vector2(-halfX.y, halfX.x);
                    Vector2[] target =
                    {
                        centre - halfX - halfY, centre + halfX - halfY,
                        centre + halfX + halfY, centre - halfX + halfY
                    };
                    for (int i = 0; i < 4; i++)
                    {
                        sums[quad[i]] += target[i];
                        counts[quad[i]]++;
                    }
                }

                var next = new Vector2[vertices.Count];
                float step = strength;
                bool valid = false;
                for (int attempt = 0; attempt < 12; attempt++)
                {
                    for (int i = 0; i < vertices.Count; i++)
                        next[i] = border.Contains(i) || counts[i] == 0
                            ? vertices[i] : Vector2.Lerp(vertices[i], sums[i] / counts[i], step);
                    valid = AllConvex(quads, next);
                    if (valid) break;
                    step *= 0.5f;
                }
                if (!valid) break;
                for (int i = 0; i < vertices.Count; i++) vertices[i] = next[i];
            }
        }

        private static bool AllConvex(List<int[]> quads, Vector2[] vertices)
        {
            foreach (int[] quad in quads)
                for (int i = 0; i < 4; i++)
                {
                    Vector2 a = vertices[quad[i]], b = vertices[quad[(i + 1) % 4]];
                    Vector2 c = vertices[quad[(i + 2) % 4]];
                    if (Cross(b - a, c - b) <= 0.000001f) return false;
                }
            return true;
        }

        private static void Canonicalize(int[] quad, List<Vector2> vertices)
        {
            int start = 0;
            for (int i = 1; i < 4; i++)
            {
                Vector2 current = vertices[quad[i]], best = vertices[quad[start]];
                if (current.x < best.x || (current.x == best.x && current.y < best.y)) start = i;
            }
            if (start == 0) return;
            int[] copy = (int[])quad.Clone();
            for (int i = 0; i < 4; i++) quad[i] = copy[(start + i) % 4];
        }

        private static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;
    }
}
