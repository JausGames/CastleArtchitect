using System;
using System.Collections.Generic;
using CastleArchitect.DualGrid;
using CastleArchitect.Grid;
using UnityEngine;

namespace CastleArchitect.Building
{
    /// <summary>The tool a left drag paints with (story 024). The brush is the original free stroke.</summary>
    public enum BuildTool
    {
        /// <summary>Free stroke: every cell the pointer crosses (stories 002, 003a).</summary>
        Brush,
        /// <summary>Key L: the shortest cell path between the press and release cells.</summary>
        Line,
        /// <summary>Key B: the outline of the box between two cells; Alt fills it.</summary>
        Box,
        /// <summary>Key F: the enclosed empty region around the clicked cell.</summary>
        Fill
    }

    /// <summary>The mirror axis through the keep (story 024, key M cycles it).</summary>
    public enum MirrorAxis
    {
        /// <summary>No mirroring.</summary>
        Off,
        /// <summary>Reflect across the line through the keep along the board's Z axis (left and right swap).</summary>
        LeftRight,
        /// <summary>Reflect across the line through the keep along the board's X axis (front and back swap).</summary>
        FrontBack
    }

    /// <summary>
    /// Tuning for the painting tools, parsed from <c>Assets/Data/Building/BuildTools.json</c> (schema in
    /// <c>BuildTools.md</c>). A missing or non-positive value falls back to the default named here.
    /// </summary>
    public sealed class BuildToolSettings
    {
        /// <summary>Fallback for <see cref="FillMaxCells"/> when the data file is missing.</summary>
        public const int DefaultFillMaxCells = 200;
        /// <summary>Fallback for <see cref="BoxMaxCells"/> when the data file is missing.</summary>
        public const int DefaultBoxMaxCells = 400;
        /// <summary>Fallback for <see cref="ClipboardMaxCells"/> when the data file is missing.</summary>
        public const int DefaultClipboardMaxCells = 400;
        /// <summary>Fallback for <see cref="SnapDistance"/> when the data file is missing.</summary>
        public const float DefaultSnapDistance = 0.75f;

        // Wire format: field names are the snake_case JSON keys, bound by exact name.
        [Serializable]
        private sealed class FileDto
        {
            public int fill_max_cells;
            public int box_max_cells;
            public int clipboard_max_cells;
            public float snap_distance;
        }

        /// <summary>Largest region a fill click may paint; a bigger region is not enclosed and the fill is refused.</summary>
        public int FillMaxCells { get; private set; } = DefaultFillMaxCells;

        /// <summary>Largest box (filled area) a box drag or a selection may cover; a bigger one is refused.</summary>
        public int BoxMaxCells { get; private set; } = DefaultBoxMaxCells;

        /// <summary>Most blocks one copy keeps.</summary>
        public int ClipboardMaxCells { get; private set; } = DefaultClipboardMaxCells;

        /// <summary>
        /// How far, in mean cell edge lengths, a mirrored or pasted cell centre may be from the nearest quad centre before
        /// it is dropped as off the board. On grid points (story 038) it is how far a pasted block may land from the nearest
        /// grid point, in mean edge lengths.
        /// </summary>
        public float SnapDistance { get; private set; } = DefaultSnapDistance;

        /// <summary>Parse the JSON text of the build tools file. Null or empty text gives the defaults.</summary>
        public static BuildToolSettings Parse(string json)
        {
            var settings = new BuildToolSettings();
            FileDto file = string.IsNullOrEmpty(json) ? null : JsonUtility.FromJson<FileDto>(json);
            if (file == null) return settings;
            if (file.fill_max_cells > 0) settings.FillMaxCells = file.fill_max_cells;
            if (file.box_max_cells > 0) settings.BoxMaxCells = file.box_max_cells;
            if (file.clipboard_max_cells > 0) settings.ClipboardMaxCells = file.clipboard_max_cells;
            if (file.snap_distance > 0f) settings.SnapDistance = file.snap_distance;
            return settings;
        }
    }

    /// <summary>
    /// Grid geometry for the painting tools (story 024): quad centres, the nearest quad to a point (the grid is irregular,
    /// so mirror and paste map by nearest centre), shortest cell lines, boxes and enclosed-region floods. Pure: it reads
    /// the grid and the castle, and never edits.
    /// </summary>
    public sealed class BuildToolGeometry
    {
        private readonly GridData _grid;
        private readonly QuadTopology _topology;
        private readonly Vector2[] _centres;
        private int[] _lineDistances;
        private int _lineTarget = -1;

        /// <summary>Mean edge length of the grid's quads, the unit of <see cref="BuildToolSettings.SnapDistance"/>.</summary>
        public float MeanEdge { get; }

        /// <summary>Build the geometry for one grid and its adjacency.</summary>
        public BuildToolGeometry(GridData grid, QuadTopology topology)
        {
            _grid = grid ?? throw new ArgumentNullException(nameof(grid));
            _topology = topology ?? throw new ArgumentNullException(nameof(topology));
            _centres = new Vector2[grid.Quads.Count];
            float edges = 0f;
            for (int q = 0; q < grid.Quads.Count; q++)
            {
                int[] quad = grid.Quads[q];
                Vector2 centre = Vector2.zero;
                for (int i = 0; i < 4; i++)
                {
                    centre += grid.Vertices[quad[i]];
                    edges += Vector2.Distance(grid.Vertices[quad[i]], grid.Vertices[quad[(i + 1) % 4]]);
                }
                _centres[q] = centre * 0.25f;
            }
            MeanEdge = grid.Quads.Count > 0 ? edges / (grid.Quads.Count * 4f) : 1f;
        }

        /// <summary>Number of quads on the board.</summary>
        public int QuadCount => _centres.Length;

        /// <summary>Centre of a quad, in grid-local XZ (returned as x, y).</summary>
        public Vector2 Centre(int quad) => _centres[quad];

        /// <summary>
        /// The quad whose centre is nearest to <paramref name="point"/>, or -1 when even the nearest is farther than
        /// <paramref name="maxDistance"/> (the point is off the board).
        /// </summary>
        public int NearestQuad(Vector2 point, float maxDistance)
        {
            int best = -1;
            float bestDistance = maxDistance * maxDistance;
            for (int q = 0; q < _centres.Length; q++)
            {
                float distance = (_centres[q] - point).sqrMagnitude;
                if (distance > bestDistance) continue;
                best = q;
                bestDistance = distance;
            }
            return best;
        }

        /// <summary>Reflect a point across the mirror axis through <paramref name="pivot"/>.</summary>
        public static Vector2 Reflect(Vector2 point, Vector2 pivot, MirrorAxis axis)
        {
            switch (axis)
            {
                case MirrorAxis.LeftRight: return new Vector2(2f * pivot.x - point.x, point.y);
                case MirrorAxis.FrontBack: return new Vector2(point.x, 2f * pivot.y - point.y);
                default: return point;
            }
        }

        /// <summary>
        /// The mirrored quad of <paramref name="quad"/>: its centre reflected through <paramref name="pivot"/>, then the
        /// nearest quad. -1 when mirroring is off or the reflection lands off the board. The grid is irregular, so this is
        /// approximate and not always symmetric.
        /// </summary>
        public int MirrorQuad(int quad, Vector2 pivot, MirrorAxis axis, float maxDistance) =>
            axis == MirrorAxis.Off ? -1 : NearestQuad(Reflect(_centres[quad], pivot, axis), maxDistance);

        /// <summary>
        /// The shortest path of side-adjacent quads from <paramref name="from"/> to <paramref name="to"/>, both included.
        /// Among equally short paths it keeps closest to the straight segment between the two centres.
        /// </summary>
        public List<int> Line(int from, int to)
        {
            var path = new List<int> { from };
            if (from == to) return path;
            int[] distance = DistancesTo(to);
            if (distance[from] < 0) return path; // Not connected: only the start.
            Vector2 a = _centres[from], b = _centres[to];
            int current = from;
            while (current != to)
            {
                int next = -1;
                float bestDeviation = float.PositiveInfinity;
                for (int side = 0; side < 4; side++)
                {
                    int neighbor = _topology.GetNeighbor(current, side);
                    if (neighbor < 0 || distance[neighbor] != distance[current] - 1) continue;
                    float deviation = DistanceToSegment(_centres[neighbor], a, b);
                    if (deviation >= bestDeviation) continue;
                    bestDeviation = deviation;
                    next = neighbor;
                }
                if (next < 0) break; // Cannot happen on a consistent distance field; guards an endless loop.
                path.Add(next);
                current = next;
            }
            return path;
        }

        // Breadth-first step counts from `target` over side adjacency; cached while the target stays the same (a drag).
        private int[] DistancesTo(int target)
        {
            if (_lineTarget == target && _lineDistances != null) return _lineDistances;
            if (_lineDistances == null) _lineDistances = new int[_centres.Length];
            for (int i = 0; i < _lineDistances.Length; i++) _lineDistances[i] = -1;
            var queue = new Queue<int>();
            _lineDistances[target] = 0;
            queue.Enqueue(target);
            while (queue.Count > 0)
            {
                int quad = queue.Dequeue();
                for (int side = 0; side < 4; side++)
                {
                    int neighbor = _topology.GetNeighbor(quad, side);
                    if (neighbor < 0 || _lineDistances[neighbor] >= 0) continue;
                    _lineDistances[neighbor] = _lineDistances[quad] + 1;
                    queue.Enqueue(neighbor);
                }
            }
            _lineTarget = target;
            return _lineDistances;
        }

        private static float DistanceToSegment(Vector2 point, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float length = ab.sqrMagnitude;
            float t = length > 0f ? Mathf.Clamp01(Vector2.Dot(point - a, ab) / length) : 0f;
            return Vector2.Distance(point, a + ab * t);
        }

        /// <summary>
        /// The quads of the box between <paramref name="cornerA"/> and <paramref name="cornerB"/>: every quad whose centre
        /// lies in the board-aligned rectangle spanned by the two corner centres (both corners always included). Unless
        /// <paramref name="filled"/>, only the outline: quads with a side on the board edge or on a quad outside the box.
        /// Ordered outward from <paramref name="cornerA"/>, so air cells lean on earlier ones. Null when the filled box
        /// would exceed <paramref name="maxCells"/>.
        /// </summary>
        public List<int> Box(int cornerA, int cornerB, bool filled, int maxCells)
        {
            Vector2 a = _centres[cornerA], b = _centres[cornerB];
            float epsilon = MeanEdge * 0.01f;
            Vector2 min = Vector2.Min(a, b) - Vector2.one * epsilon, max = Vector2.Max(a, b) + Vector2.one * epsilon;
            var inside = new HashSet<int> { cornerA, cornerB };
            for (int q = 0; q < _centres.Length; q++)
            {
                Vector2 c = _centres[q];
                if (c.x < min.x || c.y < min.y || c.x > max.x || c.y > max.y) continue;
                inside.Add(q);
                if (inside.Count > maxCells) return null;
            }
            var result = new List<int>(inside.Count);
            foreach (int q in inside)
            {
                if (filled) { result.Add(q); continue; }
                for (int side = 0; side < 4; side++)
                {
                    int neighbor = _topology.GetNeighbor(q, side);
                    if (neighbor >= 0 && inside.Contains(neighbor)) continue;
                    result.Add(q);
                    break;
                }
            }
            result.Sort((left, right) =>
                (_centres[left] - a).sqrMagnitude.CompareTo((_centres[right] - a).sqrMagnitude));
            return result;
        }

        /// <summary>
        /// Flood the region of <paramref name="open"/> cells side-connected to <paramref name="start"/> on its level, in
        /// breadth-first order from the start. Returns false, with <paramref name="region"/> holding the first
        /// <paramref name="maxCells"/> + 1 cells, when the region is larger than <paramref name="maxCells"/> (not enclosed);
        /// false with an empty region when the start itself is not open.
        /// </summary>
        public bool TryFlood(CellAddress start, Func<CellAddress, bool> open, int maxCells, List<CellAddress> region)
        {
            if (open == null) throw new ArgumentNullException(nameof(open));
            if (region == null) throw new ArgumentNullException(nameof(region));
            region.Clear();
            if (start.QuadIndex < 0 || start.QuadIndex >= _centres.Length || !open(start)) return false;
            var seen = new HashSet<int> { start.QuadIndex };
            var queue = new Queue<int>();
            queue.Enqueue(start.QuadIndex);
            while (queue.Count > 0)
            {
                int quad = queue.Dequeue();
                region.Add(new CellAddress(quad, start.HeightStep));
                if (region.Count > maxCells) return false;
                for (int side = 0; side < 4; side++)
                {
                    int neighbor = _topology.GetNeighbor(quad, side);
                    if (neighbor < 0 || !seen.Add(neighbor)) continue;
                    if (open(new CellAddress(neighbor, start.HeightStep))) queue.Enqueue(neighbor);
                }
            }
            return true;
        }
    }

    /// <summary>
    /// The painting tools on grid points (story 038, <c>design/game-brief.md</c>): line, box, fill, mirror, eyedropper and
    /// paste mapped onto the vertex graph of a <see cref="VertexCastleState"/>. The geometry queries are pure; the
    /// <c>...Edits</c> builders return <see cref="VertexEdit"/> lists that the caller applies through one
    /// <see cref="VertexCastleState.ApplyEdits"/> call, so every tool use is a single undo step. Limits and the paste snap
    /// distance come from <see cref="BuildToolSettings"/> (<c>BuildTools.json</c>).
    /// </summary>
    public sealed class VertexBuildTools
    {
        // Slack, as a fraction of the mean edge length, so a vertex lying exactly on a box side (the drag's own corners)
        // counts as inside despite float rounding. Geometry tolerance, not a tuning value.
        private const float BoxEdgeTolerance = 0.01f;

        private readonly GridData _grid;
        private readonly VertexCastleState _state;
        private readonly BuildToolSettings _settings;
        private readonly int[][] _neighbours;
        private readonly float[] _shortestEdge;
        private readonly Vector2[] _corners = new Vector2[4];
        private int[] _lineDistances;
        private int _lineTarget = -1;

        /// <summary>Mean length of the grid's edges, the unit of <see cref="BuildToolSettings.SnapDistance"/>.</summary>
        public float MeanEdge { get; }

        /// <summary>Build the tools for one grid, its castle and the tuning.</summary>
        public VertexBuildTools(GridData grid, VertexCastleState state, BuildToolSettings settings)
        {
            _grid = grid ?? throw new ArgumentNullException(nameof(grid));
            _state = state ?? throw new ArgumentNullException(nameof(state));
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            int count = grid.Vertices.Count;
            _neighbours = new int[count][];
            _shortestEdge = new float[count];
            float total = 0f;
            int edges = 0;
            for (int v = 0; v < count; v++)
            {
                int[] ring = (int[])state.Topology.GetVertexNeighbors(v).Clone();
                Array.Sort(ring); // ascending vertex index: the deterministic tie-break of the line tool
                _neighbours[v] = ring;
                float shortest = float.PositiveInfinity;
                foreach (int neighbour in ring)
                {
                    float length = Vector2.Distance(grid.Vertices[v], grid.Vertices[neighbour]);
                    shortest = Mathf.Min(shortest, length);
                    total += length;
                    edges++;
                }
                _shortestEdge[v] = shortest;
            }
            MeanEdge = edges > 0 ? total / edges : 1f;
        }

        /// <summary>Position of a grid point in grid-local XZ (returned as x, y).</summary>
        public Vector2 Position(int vertex) => _grid.Vertices[vertex];

        /// <summary>
        /// The four corners of the board-aligned rectangle spanned by two points, counter-clockwise from the lowest corner.
        /// </summary>
        public static Vector2[] AlignedCorners(Vector2 a, Vector2 b)
        {
            Vector2 min = Vector2.Min(a, b), max = Vector2.Max(a, b);
            return new[] { min, new Vector2(max.x, min.y), max, new Vector2(min.x, max.y) };
        }

        /// <summary>
        /// The shortest run of grid points joined by grid edges from <paramref name="from"/> to <paramref name="to"/>, both
        /// included, so consecutive points always share an edge. Among equally short runs each step takes the neighbour with
        /// the lowest vertex index. Only the start when the two are not connected.
        /// </summary>
        public List<int> Line(int from, int to)
        {
            var path = new List<int> { from };
            if (from == to) return path;
            int[] distance = DistancesTo(to);
            if (distance[from] < 0) return path;
            int current = from;
            while (current != to)
            {
                int next = -1;
                foreach (int neighbour in _neighbours[current])
                    if (distance[neighbour] == distance[current] - 1) { next = neighbour; break; }
                path.Add(next);
                current = next;
            }
            return path;
        }

        // Breadth-first edge counts from `target`; cached while the target stays the same (a drag).
        private int[] DistancesTo(int target)
        {
            if (_lineTarget == target && _lineDistances != null) return _lineDistances;
            if (_lineDistances == null) _lineDistances = new int[_neighbours.Length];
            for (int i = 0; i < _lineDistances.Length; i++) _lineDistances[i] = -1;
            var queue = new Queue<int>();
            _lineDistances[target] = 0;
            queue.Enqueue(target);
            while (queue.Count > 0)
            {
                int vertex = queue.Dequeue();
                foreach (int neighbour in _neighbours[vertex])
                {
                    if (_lineDistances[neighbour] >= 0) continue;
                    _lineDistances[neighbour] = _lineDistances[vertex] + 1;
                    queue.Enqueue(neighbour);
                }
            }
            _lineTarget = target;
            return _lineDistances;
        }

        /// <summary>
        /// Grid points whose position lies inside the convex quadrilateral <paramref name="corners"/> (four points, either
        /// winding; a point on a side counts as inside), in ascending vertex index. Unless <paramref name="filled"/>, only the
        /// outline: points on the board border or with an edge neighbour outside the box. Null when the filled box would
        /// exceed <see cref="BuildToolSettings.BoxMaxCells"/>.
        /// </summary>
        public List<int> Box(IReadOnlyList<Vector2> corners, bool filled)
        {
            if (corners == null || corners.Count != 4) throw new ArgumentException("A box has four corners.", nameof(corners));
            float twiceArea = 0f;
            for (int i = 0; i < 4; i++) twiceArea += Cross(corners[i], corners[(i + 1) % 4]);
            float side = twiceArea >= 0f ? 1f : -1f;
            float tolerance = MeanEdge * BoxEdgeTolerance;

            var inside = new List<int>();
            var insideSet = new HashSet<int>();
            for (int v = 0; v < _grid.Vertices.Count; v++)
            {
                if (!IsInside(corners, side, tolerance, _grid.Vertices[v])) continue;
                inside.Add(v);
                insideSet.Add(v);
                if (inside.Count > _settings.BoxMaxCells) return null;
            }
            if (filled) return inside;

            var outline = new List<int>();
            foreach (int v in inside)
            {
                bool edge = _state.Topology.IsBorderVertex(v);
                foreach (int neighbour in _neighbours[v]) edge |= !insideSet.Contains(neighbour);
                if (edge) outline.Add(v);
            }
            return outline;
        }

        private static bool IsInside(IReadOnlyList<Vector2> corners, float side, float tolerance, Vector2 point)
        {
            for (int i = 0; i < 4; i++)
            {
                Vector2 a = corners[i], edge = corners[(i + 1) % 4] - a;
                float length = edge.magnitude;
                if (length <= 0f) continue; // a collapsed side (a one-point-wide drag) constrains nothing
                if (side * Cross(edge, point - a) / length < -tolerance) return false;
            }
            return true;
        }

        /// <summary>
        /// Flood the grid points edge-connected to <paramref name="start"/> on its level that have the same occupancy as
        /// the start (all filled, or all empty), in breadth-first order into <paramref name="region"/>. Returns false, with
        /// <paramref name="region"/> holding the first <see cref="BuildToolSettings.FillMaxCells"/> + 1 points, when the
        /// region is larger than that (not enclosed). The flood stops at occupancy changes and at the board border.
        /// </summary>
        public bool TryFlood(VertexAddress start, List<int> region)
        {
            if (region == null) throw new ArgumentNullException(nameof(region));
            region.Clear();
            bool wanted = _state.Contains(start);
            var seen = new HashSet<int> { start.VertexIndex };
            var queue = new Queue<int>();
            queue.Enqueue(start.VertexIndex);
            while (queue.Count > 0)
            {
                int vertex = queue.Dequeue();
                region.Add(vertex);
                if (region.Count > _settings.FillMaxCells) return false;
                foreach (int neighbour in _neighbours[vertex])
                    if (seen.Add(neighbour) && _state.Contains(new VertexAddress(neighbour, start.Level)) == wanted)
                        queue.Enqueue(neighbour);
            }
            return true;
        }

        /// <summary>
        /// The grid point a block at <paramref name="vertex"/> mirrors to: its position reflected across the axis through
        /// the keep, snapped to the nearest corner of the quad that contains the reflection. -1 (skip) when mirroring is
        /// off, the reflection leaves the board, the snap lands on the vertex itself, or the snapped point is farther from
        /// the reflection than half the shortest edge at that point.
        /// </summary>
        public int MirrorVertex(int vertex, MirrorAxis axis)
        {
            if (axis == MirrorAxis.Off) return -1;
            Vector2 reflected = BuildToolGeometry.Reflect(Position(vertex), Position(_state.KeepVertex.VertexIndex), axis);
            for (int quad = 0; quad < _grid.Quads.Count; quad++)
            {
                if (!QuadMath.ContainsPoint(_grid, quad, reflected)) continue;
                int[] corners = _grid.Quads[quad];
                for (int i = 0; i < 4; i++) _corners[i] = _grid.Vertices[corners[i]];
                Vector2 unit = QuadMath.InverseBilinear(_corners, reflected);
                int snapped = corners[QuadMath.NearestCorner(unit.x, unit.y)];
                if (snapped == vertex) return -1;
                return Vector2.Distance(Position(snapped), reflected) > 0.5f * _shortestEdge[snapped] ? -1 : snapped;
            }
            return -1;
        }

        /// <summary>
        /// The grid point nearest <paramref name="point"/> (lowest index on a tie), or -1 when even the nearest is farther
        /// than <paramref name="maxDistance"/>.
        /// </summary>
        public int NearestVertex(Vector2 point, float maxDistance)
        {
            int best = -1;
            float bestDistance = maxDistance * maxDistance;
            for (int v = 0; v < _grid.Vertices.Count; v++)
            {
                float distance = (_grid.Vertices[v] - point).sqrMagnitude;
                if (distance >= bestDistance && best >= 0 || distance > bestDistance) continue;
                best = v;
                bestDistance = distance;
            }
            return best;
        }

        /// <summary>
        /// Placement edits for <paramref name="vertices"/> on <paramref name="level"/>, each followed by its mirror image
        /// when <paramref name="mirror"/> is on. A grid point is edited at most once.
        /// </summary>
        public List<VertexEdit> PlaceEdits(IEnumerable<int> vertices, int level, string typeId, int colorIndex,
            MirrorAxis mirror)
        {
            if (vertices == null) throw new ArgumentNullException(nameof(vertices));
            var edits = new List<VertexEdit>();
            var seen = new HashSet<VertexAddress>();
            foreach (int vertex in vertices)
                AddEdit(edits, seen, VertexEdit.Place(new VertexAddress(vertex, level), typeId, colorIndex), mirror);
            return edits;
        }

        /// <summary>
        /// Removal edits for <paramref name="vertices"/> on <paramref name="level"/> and their mirror images; only points
        /// holding a removable block (not the keep) are kept.
        /// </summary>
        public List<VertexEdit> RemoveEdits(IEnumerable<int> vertices, int level, MirrorAxis mirror)
        {
            if (vertices == null) throw new ArgumentNullException(nameof(vertices));
            var edits = new List<VertexEdit>();
            var seen = new HashSet<VertexAddress>();
            foreach (int vertex in vertices)
                AddEdit(edits, seen, VertexEdit.Remove(new VertexAddress(vertex, level)), mirror);
            edits.RemoveAll(edit => !_state.TryGetBlock(edit.Vertex, out BlockRecord block) ||
                block.TypeId == _state.KeepTypeId);
            return edits;
        }

        /// <summary>
        /// Placement edits for pasting <paramref name="clipboard"/> with its anchor on <paramref name="target"/>: each
        /// entry's offset is added to the target's position and snapped to the nearest grid point; an entry that lands
        /// farther than <see cref="BuildToolSettings.SnapDistance"/> mean edges from any point is dropped. Mirrored when
        /// <paramref name="mirror"/> is on.
        /// </summary>
        public List<VertexEdit> PasteEdits(BuildClipboard clipboard, VertexAddress target, MirrorAxis mirror)
        {
            if (clipboard == null) throw new ArgumentNullException(nameof(clipboard));
            var edits = new List<VertexEdit>();
            var seen = new HashSet<VertexAddress>();
            Vector2 origin = Position(target.VertexIndex);
            float reach = _settings.SnapDistance * MeanEdge;
            foreach (BuildClipboard.Entry entry in clipboard.Entries)
            {
                int vertex = NearestVertex(origin + entry.Offset, reach);
                if (vertex < 0) continue;
                var address = new VertexAddress(vertex, target.Level + entry.LevelOffset);
                AddEdit(edits, seen, VertexEdit.Place(address, entry.TypeId, entry.ColorIndex), mirror);
            }
            return edits;
        }

        /// <summary>Read the type and colour of the block at <paramref name="vertex"/>; false for nothing or the keep.</summary>
        public bool TryEyedrop(VertexAddress vertex, out BlockRecord block) =>
            _state.TryGetBlock(vertex, out block) && block.TypeId != _state.KeepTypeId;

        private void AddEdit(List<VertexEdit> edits, HashSet<VertexAddress> seen, VertexEdit edit, MirrorAxis mirror)
        {
            if (seen.Add(edit.Vertex)) edits.Add(edit);
            int mirrored = MirrorVertex(edit.Vertex.VertexIndex, mirror);
            if (mirrored < 0) return;
            var address = new VertexAddress(mirrored, edit.Vertex.Level);
            if (seen.Add(address)) edits.Add(edit.At(address));
        }

        private static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;
    }

    /// <summary>
    /// The copied blocks of a box selection (story 024, Ctrl+C / Ctrl+V). Each entry keeps its offset from the
    /// selection's centre and its level above the selection's lowest level; a paste re-maps them by nearest quad.
    /// </summary>
    public sealed class BuildClipboard
    {
        /// <summary>One copied block.</summary>
        public readonly struct Entry
        {
            /// <summary>Offset of the block's quad centre from the copy's centre, in grid-local XZ.</summary>
            public Vector2 Offset { get; }
            /// <summary>Levels above the copy's lowest level.</summary>
            public int LevelOffset { get; }
            /// <summary>Copied block type.</summary>
            public string TypeId { get; }
            /// <summary>Copied façade colour.</summary>
            public int ColorIndex { get; }

            /// <summary>Create a copied block.</summary>
            public Entry(Vector2 offset, int levelOffset, string typeId, int colorIndex)
            {
                Offset = offset;
                LevelOffset = levelOffset;
                TypeId = typeId;
                ColorIndex = colorIndex;
            }
        }

        private readonly List<Entry> _entries = new List<Entry>();

        /// <summary>The copied blocks, nearest the copy's centre first.</summary>
        public IReadOnlyList<Entry> Entries => _entries;

        /// <summary>Whether nothing has been copied.</summary>
        public bool IsEmpty => _entries.Count == 0;

        /// <summary>
        /// Copy the non-keep blocks of <paramref name="cells"/> from <paramref name="state"/>, at most
        /// <paramref name="maxCells"/> of them. Returns how many were copied; with none, the clipboard keeps what it had.
        /// </summary>
        public int Copy(CastleState state, IEnumerable<CellAddress> cells, BuildToolGeometry geometry, int maxCells)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            if (cells == null) throw new ArgumentNullException(nameof(cells));
            if (geometry == null) throw new ArgumentNullException(nameof(geometry));
            var blocks = new List<KeyValuePair<CellAddress, BlockRecord>>();
            foreach (CellAddress cell in cells)
                if (state.TryGetBlock(cell, out BlockRecord block) && block.TypeId != state.KeepTypeId)
                    blocks.Add(new KeyValuePair<CellAddress, BlockRecord>(cell, block));
            if (blocks.Count == 0) return 0;

            Vector2 centre = Vector2.zero;
            int lowest = int.MaxValue;
            foreach (KeyValuePair<CellAddress, BlockRecord> block in blocks)
            {
                centre += geometry.Centre(block.Key.QuadIndex);
                lowest = Math.Min(lowest, block.Key.HeightStep);
            }
            centre /= blocks.Count;

            _entries.Clear();
            foreach (KeyValuePair<CellAddress, BlockRecord> block in blocks)
                _entries.Add(new Entry(geometry.Centre(block.Key.QuadIndex) - centre, block.Key.HeightStep - lowest,
                    block.Value.TypeId, block.Value.ColorIndex));
            // Nearest the centre first, lowest level first: a paste then grows outward and upward, so air cells lean on
            // cells placed before them.
            _entries.Sort(PasteOrder);
            if (_entries.Count > maxCells) _entries.RemoveRange(maxCells, _entries.Count - maxCells);
            return _entries.Count;
        }

        // Lowest level first, then nearest the copy's centre.
        private static int PasteOrder(Entry p, Entry q) => p.LevelOffset != q.LevelOffset
            ? p.LevelOffset.CompareTo(q.LevelOffset)
            : p.Offset.sqrMagnitude.CompareTo(q.Offset.sqrMagnitude);

        /// <summary>
        /// Copy the non-keep blocks standing on <paramref name="vertices"/> at <paramref name="level"/> (story 038), at most
        /// <paramref name="maxCells"/> of them. Each entry's offset is measured from the copied vertex nearest the copied
        /// blocks' centre (lowest index on a tie), so pasting at a vertex reproduces the layout exactly on a regular grid;
        /// its level offset is 0 (the selection is one level). Returns how many were copied; with none, the clipboard keeps
        /// what it had.
        /// </summary>
        public int CopyVertices(VertexCastleState state, IEnumerable<int> vertices, int level, VertexBuildTools tools,
            int maxCells)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            if (vertices == null) throw new ArgumentNullException(nameof(vertices));
            if (tools == null) throw new ArgumentNullException(nameof(tools));
            var blocks = new List<KeyValuePair<int, BlockRecord>>();
            foreach (int vertex in vertices)
                if (state.TryGetBlock(new VertexAddress(vertex, level), out BlockRecord block) &&
                    block.TypeId != state.KeepTypeId)
                    blocks.Add(new KeyValuePair<int, BlockRecord>(vertex, block));
            if (blocks.Count == 0) return 0;

            Vector2 centre = Vector2.zero;
            foreach (KeyValuePair<int, BlockRecord> block in blocks) centre += tools.Position(block.Key);
            centre /= blocks.Count;
            int anchor = blocks[0].Key;
            foreach (KeyValuePair<int, BlockRecord> block in blocks)
            {
                float distance = (tools.Position(block.Key) - centre).sqrMagnitude;
                float best = (tools.Position(anchor) - centre).sqrMagnitude;
                if (distance < best || (distance == best && block.Key < anchor)) anchor = block.Key;
            }

            _entries.Clear();
            Vector2 origin = tools.Position(anchor);
            foreach (KeyValuePair<int, BlockRecord> block in blocks)
                _entries.Add(new Entry(tools.Position(block.Key) - origin, 0, block.Value.TypeId,
                    block.Value.ColorIndex));
            _entries.Sort(PasteOrder);
            if (_entries.Count > maxCells) _entries.RemoveRange(maxCells, _entries.Count - maxCells);
            return _entries.Count;
        }

        /// <summary>
        /// Replace the clipboard with <paramref name="entries"/>, as loaded from a blueprint (story 027), at most
        /// <paramref name="maxCells"/> of them. Entries are re-sorted lowest level first, nearest the centre first, as
        /// <see cref="Copy"/> sorts them. Returns how many were kept; with none, the clipboard keeps what it had.
        /// </summary>
        public int Load(IEnumerable<Entry> entries, int maxCells)
        {
            if (entries == null) throw new ArgumentNullException(nameof(entries));
            var loaded = new List<Entry>(entries);
            if (loaded.Count == 0) return 0;
            loaded.Sort(PasteOrder);
            if (loaded.Count > maxCells) loaded.RemoveRange(maxCells, loaded.Count - maxCells);
            _entries.Clear();
            _entries.AddRange(loaded);
            return _entries.Count;
        }
    }
}
