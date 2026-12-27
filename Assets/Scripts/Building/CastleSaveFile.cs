using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using CastleArchitect.DualGrid;
using CastleArchitect.Grid;
using CastleArchitect.Pathfinding;
using UnityEngine;

namespace CastleArchitect.Building
{
    /// <summary>
    /// File access for saves and blueprints (story 027). Every path is relative to the store's root, as
    /// <c>folder/file.ext</c>; the game uses <see cref="DiskSaveFileStore"/>, rooted at
    /// <c>Application.persistentDataPath</c>, and tests use an in-memory store.
    /// </summary>
    public interface ISaveFileStore
    {
        /// <summary>The file names (no folder) in <paramref name="folder"/> ending with <paramref name="extension"/>.</summary>
        IReadOnlyList<string> List(string folder, string extension);

        /// <summary>Whether the file exists.</summary>
        bool Exists(string path);

        /// <summary>Size of the file in bytes, or -1 when it does not exist.</summary>
        long Length(string path);

        /// <summary>Read a UTF-8 text file.</summary>
        string ReadText(string path);

        /// <summary>Write a UTF-8 text file, creating its folder; an existing file is replaced.</summary>
        void WriteText(string path, string text);

        /// <summary>Read a binary file.</summary>
        byte[] ReadBytes(string path);

        /// <summary>Write a binary file, creating its folder; an existing file is replaced.</summary>
        void WriteBytes(string path, byte[] bytes);
    }

    /// <summary>
    /// The save store on disk, rooted at <c>Application.persistentDataPath</c>. Every path is resolved under that root and
    /// refused if it would leave it, so nothing is ever read or written elsewhere.
    /// </summary>
    public sealed class DiskSaveFileStore : ISaveFileStore
    {
        private static readonly Encoding Utf8 = new UTF8Encoding(false);
        private readonly string _root;

        /// <summary>A store rooted at <c>Application.persistentDataPath</c>.</summary>
        public DiskSaveFileStore() : this(Application.persistentDataPath)
        {
        }

        /// <summary>
        /// A store rooted at <paramref name="root"/> (story 061: a capture's temp save folder, <c>--save-root</c>, so a
        /// broken castle file never goes into the player's own folder).
        /// </summary>
        public DiskSaveFileStore(string root)
        {
            if (string.IsNullOrEmpty(root)) throw new ArgumentException("A save folder is needed.", nameof(root));
            _root = Path.GetFullPath(root);
            if (!_root.EndsWith(Path.DirectorySeparatorChar.ToString(), StringComparison.Ordinal))
                _root += Path.DirectorySeparatorChar;
        }

        // The absolute path of a relative one, refused when it is rooted or resolves outside the root.
        private string Resolve(string relative)
        {
            if (string.IsNullOrEmpty(relative) || Path.IsPathRooted(relative))
                throw new ArgumentException("Save paths are relative to the save folder.", nameof(relative));
            string full = Path.GetFullPath(Path.Combine(_root, relative));
            if (!full.StartsWith(_root, StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("Save paths must stay inside the save folder.", nameof(relative));
            return full;
        }

        /// <inheritdoc/>
        public IReadOnlyList<string> List(string folder, string extension)
        {
            var names = new List<string>();
            string directory = Resolve(folder);
            if (!Directory.Exists(directory)) return names;
            foreach (string file in Directory.GetFiles(directory, "*" + extension, SearchOption.TopDirectoryOnly))
                if (file.EndsWith(extension, StringComparison.OrdinalIgnoreCase)) names.Add(Path.GetFileName(file));
            names.Sort(StringComparer.OrdinalIgnoreCase);
            return names;
        }

        /// <inheritdoc/>
        public bool Exists(string path) => File.Exists(Resolve(path));

        /// <inheritdoc/>
        public long Length(string path)
        {
            var info = new FileInfo(Resolve(path));
            return info.Exists ? info.Length : -1;
        }

        /// <inheritdoc/>
        public string ReadText(string path) => File.ReadAllText(Resolve(path), Utf8);

        /// <inheritdoc/>
        public void WriteText(string path, string text) => WriteBytes(path, Utf8.GetBytes(text ?? string.Empty));

        /// <inheritdoc/>
        public byte[] ReadBytes(string path) => File.ReadAllBytes(Resolve(path));

        /// <inheritdoc/>
        public void WriteBytes(string path, byte[] bytes)
        {
            string full = Resolve(path);
            Directory.CreateDirectory(Path.GetDirectoryName(full));
            // Write beside the file first, so a crash mid-write never leaves a half-written save in its place.
            string temporary = full + ".tmp";
            File.WriteAllBytes(temporary, bytes ?? Array.Empty<byte>());
            File.Copy(temporary, full, true);
            File.Delete(temporary);
        }
    }

    /// <summary>
    /// Which board a castle was built on (story 027): the grid settings with the seed, and a checksum of the generated
    /// grid. Vertex indices only mean the same grid points on the same board, so a castle from another board is refused.
    /// </summary>
    public sealed class GridIdentity
    {
        /// <summary>Whether the generator settings (seed included) are known; when not, only the checksum is compared.</summary>
        public bool HasSettings { get; private set; }
        /// <summary>The map seed (<see cref="GridSettings.Seed"/>).</summary>
        public int Seed { get; private set; }
        /// <summary>Hex rings (<see cref="GridSettings.Radius"/>).</summary>
        public int Radius { get; private set; }
        /// <summary>Hex spacing (<see cref="GridSettings.HexSpacing"/>).</summary>
        public float HexSpacing { get; private set; }
        /// <summary>Corner jitter (<see cref="GridSettings.Irregularity"/>).</summary>
        public float Irregularity { get; private set; }
        /// <summary>Relaxation strength (<see cref="GridSettings.RelaxationStrength"/>).</summary>
        public float RelaxationStrength { get; private set; }
        /// <summary>Relaxation passes (<see cref="GridSettings.RelaxationIterations"/>).</summary>
        public int RelaxationIterations { get; private set; }
        /// <summary>The generated region's global position.</summary>
        public Vector2Int Region { get; private set; }
        /// <summary>Number of quads on the board.</summary>
        public int QuadCount { get; private set; }
        /// <summary><see cref="GridData.ComputeChecksum"/> of the generated board.</summary>
        public ulong Checksum { get; private set; }

        private GridIdentity() { }

        /// <summary>
        /// The identity of a generated board. <paramref name="settings"/> may be null when the generator settings are not
        /// available; the seed is then unknown and only the board checksum is compared.
        /// </summary>
        public static GridIdentity From(GridData data, GridSettings settings, Vector2Int region)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));
            var identity = new GridIdentity
            {
                QuadCount = data.Quads.Count,
                Checksum = data.ComputeChecksum(),
                Region = region
            };
            if (settings == null) return identity;
            identity.HasSettings = true;
            identity.Seed = settings.Seed;
            identity.Radius = settings.Radius;
            identity.HexSpacing = settings.HexSpacing;
            identity.Irregularity = settings.Irregularity;
            identity.RelaxationStrength = settings.RelaxationStrength;
            identity.RelaxationIterations = settings.RelaxationIterations;
            return identity;
        }
    }

    /// <summary>What a load checks a file against: the current board, castle limits and the known block types.</summary>
    public sealed class SaveLoadRules
    {
        /// <summary>The board the castle will be loaded onto; null skips the board check (blueprints).</summary>
        public GridIdentity Grid { get; }
        /// <summary>The castle's keep type, which a block entry may not use.</summary>
        public string KeepTypeId { get; }
        /// <summary>Number of grid vertices on the board; a block's vertex index must be below it.</summary>
        public int VertexCount { get; }
        /// <summary>Number of buildable levels.</summary>
        public int MaximumHeightSteps { get; }
        /// <summary>Number of façade colours; a colour index must be below it.</summary>
        public int ColourCount { get; }
        /// <summary>Whether a block type exists in the palette; null accepts every non-keep type.</summary>
        public Func<string, bool> IsKnownType { get; }
        /// <summary>Whether the board's ground can hold water at a vertex (story 029); null accepts every vertex on the board.</summary>
        public Func<int, bool> CanHoldWater { get; private set; }

        /// <summary>Rules for an explicit board and castle.</summary>
        public SaveLoadRules(GridIdentity grid, string keepTypeId, int vertexCount, int maximumHeightSteps,
            Func<string, bool> isKnownType, int colourCount = CastleSaveFile.DefaultColourCount)
        {
            Grid = grid;
            KeepTypeId = string.IsNullOrWhiteSpace(keepTypeId)
                ? throw new ArgumentException("A keep type identifier is required.", nameof(keepTypeId)) : keepTypeId;
            VertexCount = Math.Max(0, vertexCount);
            MaximumHeightSteps = Math.Max(1, maximumHeightSteps);
            ColourCount = Math.Max(1, colourCount);
            IsKnownType = isKnownType;
        }

        /// <summary>
        /// Rules for loading onto <paramref name="state"/>, whose grid has <paramref name="vertexCount"/> vertices, built on
        /// the board <paramref name="grid"/>.
        /// </summary>
        public static SaveLoadRules For(VertexCastleState state, int vertexCount, GridIdentity grid,
            Func<string, bool> isKnownType, int colourCount = CastleSaveFile.DefaultColourCount)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            return new SaveLoadRules(grid, state.KeepTypeId, vertexCount, state.LevelCap, isKnownType, colourCount)
            {
                CanHoldWater = vertex => MoatRule.CheckGround(state.Topology, vertex) == PlacementRefusal.None
            };
        }
    }

    /// <summary>Story 079: how many units of one type a saved scenario's attack holds.</summary>
    public readonly struct ScenarioUnit
    {
        /// <summary>The unit type's id, as the roster names it.</summary>
        public readonly string Type;
        /// <summary>Units of that type.</summary>
        public readonly int Count;

        /// <summary>A count of one unit type.</summary>
        public ScenarioUnit(string type, int count)
        {
            Type = type;
            Count = count;
        }
    }

    /// <summary>
    /// Story 079: what a scenario adds to a castle file: the Sandbox attack setup (units per type, from any side or a set of
    /// board sides) and the rewards switched on. Plain data: which unit types and reward ids exist is checked where it is
    /// applied, not here.
    /// </summary>
    public sealed class CastleScenario
    {
        /// <summary>The attack's units per type; a type that is not listed has none.</summary>
        public IReadOnlyList<ScenarioUnit> Units { get; }
        /// <summary>Whether the attack comes from any side.</summary>
        public bool AnySide { get; }
        /// <summary>The chosen board sides, 0 to 5; unused when <see cref="AnySide"/>.</summary>
        public IReadOnlyList<int> Sides { get; }
        /// <summary>The ids of the rewards switched on.</summary>
        public IReadOnlyList<string> Rewards { get; }

        /// <summary>A scenario's extras; null lists read as empty.</summary>
        public CastleScenario(IReadOnlyList<ScenarioUnit> units, bool anySide, IReadOnlyList<int> sides,
            IReadOnlyList<string> rewards)
        {
            Units = units ?? Array.Empty<ScenarioUnit>();
            AnySide = anySide;
            Sides = sides ?? Array.Empty<int>();
            Rewards = rewards ?? Array.Empty<string>();
        }
    }

    /// <summary>The outcome of reading a castle file: a snapshot to restore, or why the file was refused.</summary>
    public sealed class CastleLoadResult
    {
        /// <summary>Whether the castle can be loaded; false means refused, with the reason in <see cref="Message"/>.</summary>
        public bool Success { get; internal set; }
        /// <summary>The refusal, or notes on a successful load (skipped blocks, newer format); empty when clean.</summary>
        public string Message { get; internal set; } = string.Empty;
        /// <summary>The castle's name.</summary>
        public string Name { get; internal set; } = string.Empty;
        /// <summary>When the castle was saved (UTC), or <see cref="DateTime.MinValue"/> when unknown.</summary>
        public DateTime SavedUtc { get; internal set; }
        /// <summary>Every loaded block, the keep included, for <see cref="VertexCastleState.Restore"/>; null when refused.</summary>
        public VertexCastleSnapshot Snapshot { get; internal set; }
        /// <summary>The keep's vertex and level.</summary>
        public VertexAddress KeepVertex { get; internal set; }
        /// <summary>How many block entries were invalid or unknown and left out.</summary>
        public int SkippedBlocks { get; internal set; }
        /// <summary>How many water points were invalid and left out (story 029).</summary>
        public int SkippedWater { get; internal set; }
        /// <summary>Whether the file came from a newer minor format version (loaded as far as this version reads it).</summary>
        public bool NewerVersion { get; internal set; }
        /// <summary>Story 079: the attack setup and rewards of a scenario file; null for a plain castle.</summary>
        public CastleScenario Scenario { get; internal set; }
        /// <summary>Story 079: how many of the scenario's unit, side or reward entries were invalid and left out.</summary>
        public int SkippedScenarioEntries { get; internal set; }

        internal static CastleLoadResult Refuse(string reason) => new CastleLoadResult { Message = reason };
    }

    /// <summary>The outcome of reading a blueprint file: its entries, or why the file was refused.</summary>
    public sealed class BlueprintLoadResult
    {
        /// <summary>Whether the blueprint can be pasted; false means refused, with the reason in <see cref="Message"/>.</summary>
        public bool Success { get; internal set; }
        /// <summary>The refusal, or notes on a successful load; empty when clean.</summary>
        public string Message { get; internal set; } = string.Empty;
        /// <summary>The blueprint's name.</summary>
        public string Name { get; internal set; } = string.Empty;
        /// <summary>The blueprint's blocks, in clipboard form (offset from the centre, level above the lowest).</summary>
        public IReadOnlyList<BuildClipboard.Entry> Entries { get; internal set; } = Array.Empty<BuildClipboard.Entry>();
        /// <summary>How many entries were invalid or unknown and left out.</summary>
        public int SkippedEntries { get; internal set; }
        /// <summary>Whether the file came from a newer minor format version.</summary>
        public bool NewerVersion { get; internal set; }

        internal static BlueprintLoadResult Refuse(string reason) => new BlueprintLoadResult { Message = reason };
    }

    /// <summary>One saved castle or blueprint, for the load list.</summary>
    public sealed class SavedFileInfo
    {
        /// <summary>File name inside its folder, e.g. <c>My castle.json</c>.</summary>
        public string FileName { get; internal set; }
        /// <summary>The name shown in the list.</summary>
        public string Name { get; internal set; }
        /// <summary>When it was saved (UTC), or <see cref="DateTime.MinValue"/> when unknown.</summary>
        public DateTime SavedUtc { get; internal set; }
        /// <summary>Number of blocks (castles: the keep excluded; blueprints: entries).</summary>
        public int BlockCount { get; internal set; }
        /// <summary>Relative path of the thumbnail captured at save time, or null when there is none.</summary>
        public string ThumbnailPath { get; internal set; }
        /// <summary>Whether the file could not be read at all; it is still listed, and loading it gives the reason.</summary>
        public bool Unreadable { get; internal set; }
        /// <summary>Story 079: whether the castle file also holds an attack setup and rewards (a scenario).</summary>
        public bool IsScenario { get; internal set; }
    }

    /// <summary>
    /// Save and load of whole castles and of blueprints (story 027, brief building-tool item 25), as JSON under
    /// <c>Application.persistentDataPath</c>: <c>castles/</c> and <c>blueprints/</c>. Format 2 (story 035, dual grid): a
    /// castle file holds the format version, the board identity (grid seed, settings and checksum), the keep vertex and
    /// every block (vertex, level, type, colour), sorted by vertex then level so the same castle writes the same bytes, and since
    /// format 2.1 (story 029) the dug points, sorted. It loads into a <see cref="VertexCastleState"/> through <see cref="VertexCastleState.Restore"/>. Derived state (shapes,
    /// gates, drawbridges) is never saved: the castle recomputes it. Format 1 (cell-based, story 027) files are refused, not converted.
    /// Story 079 (format 2.2): a scenario is a castle file with one more field, the Sandbox attack setup and the rewards switched
    /// on (<see cref="CastleScenario"/>); it lives beside the castles. A castle without one is still written as format 2.1.
    /// A blueprint holds the copied blocks of a box selection in clipboard form, so it pastes onto any board.
    /// </summary>
    public static class CastleSaveFile
    {
        /// <summary>Format major version: a file with another major version is refused. 2 = dual grid (story 035).</summary>
        public const int FormatMajor = 2;
        /// <summary>
        /// The newest format minor version this game reads: a newer minor loads what this version reads; unknown fields are
        /// ignored. 1 = water (story 029), 2 = scenario (story 079).
        /// </summary>
        public const int FormatMinor = 2;
        /// <summary>The minor version a castle without a scenario, and a blueprint, are written as (nothing in them is newer).</summary>
        public const int PlainFormatMinor = 1;
        /// <summary>Why a castle file from an older major version (the cell grid, story 027) is refused.</summary>
        public const string OlderCastleMessage =
            "This castle was saved before the dual-grid update and can't be opened.";
        /// <summary>Why a blueprint file from an older major version (the cell grid, story 027) is refused.</summary>
        public const string OlderBlueprintMessage =
            "This blueprint was saved before the dual-grid update and can't be opened.";
        /// <summary>Folder of saved castles, under the save root.</summary>
        public const string CastleFolder = "castles";
        /// <summary>Folder of blueprints, under the save root.</summary>
        public const string BlueprintFolder = "blueprints";
        /// <summary>Extension of castle and blueprint files.</summary>
        public const string JsonExtension = ".json";
        /// <summary>Extension of a castle's thumbnail, saved beside it.</summary>
        public const string ThumbnailExtension = ".png";
        /// <summary>Façade colours the Build tools cycle through (the C key, story 003c).</summary>
        public const int DefaultColourCount = 4;
        /// <summary>Longest name kept, in characters.</summary>
        public const int MaxNameLength = 40;
        /// <summary>Longest block type identifier accepted on load.</summary>
        public const int MaxTypeIdLength = 64;
        /// <summary>Largest castle or blueprint file read, in bytes.</summary>
        public const long MaxFileBytes = 4L * 1024 * 1024;
        /// <summary>Largest thumbnail read or written, in bytes.</summary>
        public const long MaxThumbnailBytes = 1024 * 1024;
        /// <summary>Most entries a file may list; more is refused before anything is loaded.</summary>
        public const int MaxEntries = 100000;
        /// <summary>Most files the load list reads per folder.</summary>
        public const int MaxListedFiles = 200;
        /// <summary>Largest blueprint offset accepted, in grid units.</summary>
        public const float MaxBlueprintOffset = 1000f;

        private const string CastleKind = "castle";
        private const string BlueprintKind = "blueprint";
        private const string DefaultCastleName = "Castle";
        private const string DefaultBlueprintName = "Blueprint";

        // ---- Wire format: field names are the snake_case JSON keys, bound by exact name (JsonUtility). ----

        [Serializable]
        private sealed class HeaderDto
        {
            public int format_major;
            public int format_minor;
            public string kind;
            public string name;
            public string saved_utc;
            public int block_count;
            public ScenarioDto scenario;
        }

        [Serializable]
        private sealed class UnitCountDto
        {
            public string type;
            public int count;
        }

        // is_set tells a scenario from a missing field, which JsonUtility may read as an empty object.
        [Serializable]
        private sealed class ScenarioDto
        {
            public bool is_set;
            public UnitCountDto[] units;
            public bool any_side;
            public int[] sides;
            public string[] rewards;
        }

        [Serializable]
        private sealed class GridDto
        {
            public bool has_settings;
            public int seed;
            public int radius;
            public float hex_spacing;
            public float irregularity;
            public float relaxation_strength;
            public int relaxation_iterations;
            public int region_x;
            public int region_y;
            public int quad_count;
            public string checksum;
        }

        [Serializable]
        private sealed class BlockDto
        {
            public int vertex;
            public int level;
            public string type;
            public int colour;
        }

        [Serializable]
        private class CastleDto
        {
            public int format_major;
            public int format_minor;
            public string kind;
            public string name;
            public string saved_utc;
            public int block_count;
            public GridDto grid;
            public int keep_vertex;
            public int keep_level;
            public BlockDto[] blocks;
            public int[] water;
        }

        // A plain castle is written from the base class, so its file has no scenario field at all.
        [Serializable]
        private sealed class ScenarioCastleDto : CastleDto
        {
            public ScenarioDto scenario;
        }

        [Serializable]
        private sealed class EntryDto
        {
            public float x;
            public float z;
            public int level;
            public string type;
            public int colour;
        }

        [Serializable]
        private sealed class BlueprintDto
        {
            public int format_major;
            public int format_minor;
            public string kind;
            public string name;
            public string saved_utc;
            public int block_count;
            public EntryDto[] entries;
        }

        // ---- Names ----

        /// <summary>
        /// A safe display and file name: letters, digits, spaces, '-' and '_' only, trimmed, at most
        /// <see cref="MaxNameLength"/> characters, never a reserved Windows device name. Empty input gives
        /// <paramref name="fallback"/>.
        /// </summary>
        public static string SanitizeName(string name, string fallback = DefaultCastleName)
        {
            var text = new StringBuilder();
            if (!string.IsNullOrEmpty(name))
                foreach (char c in name)
                {
                    if (text.Length >= MaxNameLength) break;
                    if (char.IsLetterOrDigit(c) || c == '-' || c == '_') text.Append(c);
                    else if (c == ' ' && text.Length > 0 && text[text.Length - 1] != ' ') text.Append(' ');
                }
            string clean = text.ToString().Trim();
            if (clean.Length == 0) clean = string.IsNullOrEmpty(fallback) ? DefaultCastleName : fallback;
            string upper = clean.ToUpperInvariant();
            bool reserved = upper == "CON" || upper == "PRN" || upper == "AUX" || upper == "NUL" ||
                (upper.Length == 4 && (upper.StartsWith("COM", StringComparison.Ordinal) ||
                    upper.StartsWith("LPT", StringComparison.Ordinal)) && char.IsDigit(upper[3]));
            return reserved ? clean + "_" : clean;
        }

        // A file name from the list, refused unless it is a plain name in the folder with the expected extension.
        private static bool IsPlainFileName(string fileName, string extension) =>
            !string.IsNullOrEmpty(fileName) && fileName.Length <= MaxNameLength + extension.Length + 1 &&
            fileName.EndsWith(extension, StringComparison.OrdinalIgnoreCase) &&
            fileName.IndexOfAny(new[] { '/', '\\', ':' }) < 0 && !fileName.Contains("..") &&
            SanitizeName(Path.GetFileNameWithoutExtension(fileName), "\0") ==
                Path.GetFileNameWithoutExtension(fileName);

        private static string Combine(string folder, string fileName) => folder + "/" + fileName;

        private static string FormatUtc(DateTime utc) =>
            utc.ToUniversalTime().ToString("o", CultureInfo.InvariantCulture);

        private static DateTime ParseUtc(string text) =>
            !string.IsNullOrEmpty(text) && text.Length <= 64 && DateTime.TryParse(text, CultureInfo.InvariantCulture,
                DateTimeStyles.RoundtripKind, out DateTime parsed) ? parsed.ToUniversalTime() : DateTime.MinValue;

        // ---- Castles ----

        /// <summary>
        /// The JSON text of a castle file: format version, board identity, keep vertex, every block but the keep, in
        /// vertex then level order, and the water points in order, so the same castle (same name and time) always gives the same text. Derived state is
        /// not written. With a <paramref name="scenario"/> (story 079) the file also holds its attack setup and rewards.
        /// </summary>
        public static string WriteCastleJson(VertexCastleState state, GridIdentity grid, string name, DateTime savedUtc,
            CastleScenario scenario = null)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            if (grid == null) throw new ArgumentNullException(nameof(grid));
            var blocks = new List<BlockDto>();
            foreach (KeyValuePair<VertexAddress, BlockRecord> block in state.Blocks)
            {
                if (block.Key.Equals(state.KeepVertex)) continue;
                blocks.Add(new BlockDto
                {
                    vertex = block.Key.VertexIndex,
                    level = block.Key.Level,
                    type = block.Value.TypeId,
                    colour = block.Value.ColorIndex
                });
            }
            blocks.Sort((a, b) => a.vertex != b.vertex ? a.vertex.CompareTo(b.vertex) : a.level.CompareTo(b.level));
            var water = new List<int>(state.Water);
            water.Sort();
            CastleDto file = scenario == null ? new CastleDto() : new ScenarioCastleDto { scenario = ToDto(scenario) };
            file.format_major = FormatMajor;
            file.format_minor = scenario == null ? PlainFormatMinor : FormatMinor;
            file.kind = CastleKind;
            file.name = SanitizeName(name, DefaultCastleName);
            file.saved_utc = FormatUtc(savedUtc);
            file.block_count = blocks.Count;
            file.grid = new GridDto
            {
                has_settings = grid.HasSettings,
                seed = grid.Seed,
                radius = grid.Radius,
                hex_spacing = grid.HexSpacing,
                irregularity = grid.Irregularity,
                relaxation_strength = grid.RelaxationStrength,
                relaxation_iterations = grid.RelaxationIterations,
                region_x = grid.Region.x,
                region_y = grid.Region.y,
                quad_count = grid.QuadCount,
                checksum = grid.Checksum.ToString("X16", CultureInfo.InvariantCulture)
            };
            file.keep_vertex = state.KeepVertex.VertexIndex;
            file.keep_level = state.KeepVertex.Level;
            file.blocks = blocks.ToArray();
            file.water = water.ToArray();
            return JsonUtility.ToJson(file, true);
        }

        /// <summary>
        /// Read and validate the JSON text of a castle file against <paramref name="rules"/>. A file from another board
        /// (grid seed or shape), with an older major format version (<see cref="OlderCastleMessage"/>) or a newer one, with
        /// too many entries or a keep off the board is refused. Individual blocks that are invalid (off the board, above
        /// the level cap, unknown type, bad colour, duplicate) are left out and counted, and so are water points where the ground
        /// cannot hold water or a loaded block stands (story 029); a file without water loads with none. A newer minor version
        /// loads what this version reads.
        /// </summary>
        public static CastleLoadResult ReadCastleJson(string json, SaveLoadRules rules)
        {
            if (rules == null) throw new ArgumentNullException(nameof(rules));
            if (string.IsNullOrWhiteSpace(json)) return CastleLoadResult.Refuse("The castle file is empty.");
            if (json.Length > MaxFileBytes) return CastleLoadResult.Refuse("The castle file is too large to load.");
            ScenarioCastleDto file;
            try { file = JsonUtility.FromJson<ScenarioCastleDto>(json); }
            catch (Exception) { return CastleLoadResult.Refuse("The castle file is damaged and cannot be read."); }
            if (file == null) return CastleLoadResult.Refuse("The castle file is damaged and cannot be read.");
            if (file.kind == BlueprintKind) return CastleLoadResult.Refuse("This is a blueprint, not a castle.");
            if (file.kind != CastleKind) return CastleLoadResult.Refuse("This is not a castle file.");
            string versionRefusal = CheckVersion(file.format_major, file.format_minor, OlderCastleMessage, out bool newer);
            if (versionRefusal != null) return CastleLoadResult.Refuse(versionRefusal);

            string boardRefusal = CheckBoard(file.grid, rules.Grid);
            if (boardRefusal != null) return CastleLoadResult.Refuse(boardRefusal);

            var keep = new VertexAddress(file.keep_vertex, file.keep_level);
            if (!OnBoard(keep, rules)) return CastleLoadResult.Refuse("The castle's keep is off this board.");
            BlockDto[] entries = file.blocks ?? Array.Empty<BlockDto>();
            if (entries.Length > MaxEntries || entries.Length > (long)rules.VertexCount * rules.MaximumHeightSteps)
                return CastleLoadResult.Refuse("The castle file lists more blocks than the board can hold.");

            var blocks = new Dictionary<VertexAddress, BlockRecord> { { keep, new BlockRecord(rules.KeepTypeId) } };
            int skipped = 0;
            foreach (BlockDto entry in entries)
            {
                var vertex = new VertexAddress(entry?.vertex ?? -1, entry?.level ?? -1);
                if (entry == null || !OnBoard(vertex, rules) || !IsUsableType(entry.type, rules) ||
                    entry.colour < 0 || entry.colour >= rules.ColourCount || blocks.ContainsKey(vertex))
                {
                    skipped++;
                    continue;
                }
                blocks.Add(vertex, new BlockRecord(entry.type, entry.colour));
            }

            var built = new HashSet<int>();
            foreach (VertexAddress block in blocks.Keys) built.Add(block.VertexIndex);
            var water = new HashSet<int>();
            int skippedWater = 0;
            foreach (int point in file.water ?? Array.Empty<int>())
                if (point < 0 || point >= rules.VertexCount || built.Contains(point) ||
                    (rules.CanHoldWater != null && !rules.CanHoldWater(point)) || !water.Add(point)) skippedWater++;

            int skippedScenario = 0;
            CastleScenario scenario = ReadScenario(file.scenario, ref skippedScenario);

            return new CastleLoadResult
            {
                Success = true,
                Scenario = scenario,
                SkippedScenarioEntries = skippedScenario,
                Message = (Notes(skipped, false, "block") + " " + Notes(skippedWater, newer, "water point")).Trim(),
                Name = SanitizeName(file.name, DefaultCastleName),
                SavedUtc = ParseUtc(file.saved_utc),
                Snapshot = new VertexCastleSnapshot(blocks, water),
                KeepVertex = keep,
                SkippedBlocks = skipped,
                SkippedWater = skippedWater,
                NewerVersion = newer
            };
        }

        private static ScenarioDto ToDto(CastleScenario scenario)
        {
            var units = new UnitCountDto[scenario.Units.Count];
            for (int i = 0; i < units.Length; i++)
                units[i] = new UnitCountDto { type = scenario.Units[i].Type, count = scenario.Units[i].Count };
            return new ScenarioDto
            {
                is_set = true,
                units = units,
                any_side = scenario.AnySide,
                sides = new List<int>(scenario.Sides).ToArray(),
                rewards = new List<string>(scenario.Rewards).ToArray()
            };
        }

        // Null for a plain castle. Entries that cannot be meant (no id, a negative count, a side off the board, a repeat)
        // are left out and counted.
        private static CastleScenario ReadScenario(ScenarioDto dto, ref int skipped)
        {
            if (dto == null || !dto.is_set) return null;
            var units = new List<ScenarioUnit>();
            var types = new HashSet<string>();
            foreach (UnitCountDto unit in dto.units ?? Array.Empty<UnitCountDto>())
                if (unit == null || !IsUsableId(unit.type) || unit.count < 0 || !types.Add(unit.type)) skipped++;
                else units.Add(new ScenarioUnit(unit.type, unit.count));
            var sides = new List<int>();
            foreach (int side in dto.sides ?? Array.Empty<int>())
                if (!BoardSides.IsSide(side) || sides.Contains(side)) skipped++;
                else sides.Add(side);
            var rewards = new List<string>();
            var ids = new HashSet<string>();
            foreach (string id in dto.rewards ?? Array.Empty<string>())
                if (!IsUsableId(id) || !ids.Add(id)) skipped++;
                else rewards.Add(id);
            return new CastleScenario(units, dto.any_side, sides, rewards);
        }

        private static bool IsUsableId(string id) => !string.IsNullOrWhiteSpace(id) && id.Length <= MaxTypeIdLength;

        /// <summary>
        /// Save a castle as <c>castles/NAME.json</c> and, when given, its thumbnail as <c>castles/NAME.png</c>. A castle of
        /// the same name is replaced. With a <paramref name="scenario"/> the file is a scenario (story 079). Returns the file
        /// name written.
        /// </summary>
        public static string SaveCastle(ISaveFileStore store, VertexCastleState state, GridIdentity grid, string name,
            DateTime savedUtc, byte[] thumbnailPng, CastleScenario scenario = null)
        {
            if (store == null) throw new ArgumentNullException(nameof(store));
            string safe = SanitizeName(name, DefaultCastleName);
            string fileName = safe + JsonExtension;
            store.WriteText(Combine(CastleFolder, fileName), WriteCastleJson(state, grid, safe, savedUtc, scenario));
            if (thumbnailPng != null && thumbnailPng.Length > 0 && thumbnailPng.Length <= MaxThumbnailBytes)
                store.WriteBytes(Combine(CastleFolder, safe + ThumbnailExtension), thumbnailPng);
            return fileName;
        }

        /// <summary>Read and validate <c>castles/FILE</c>; see <see cref="ReadCastleJson"/>.</summary>
        public static CastleLoadResult LoadCastle(ISaveFileStore store, string fileName, SaveLoadRules rules)
        {
            if (store == null) throw new ArgumentNullException(nameof(store));
            if (!IsPlainFileName(fileName, JsonExtension)) return CastleLoadResult.Refuse("That is not a saved castle.");
            string path = Combine(CastleFolder, fileName);
            string refusal = CheckReadable(store, path, "castle");
            if (refusal != null) return CastleLoadResult.Refuse(refusal);
            try { return ReadCastleJson(store.ReadText(path), rules); }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                return CastleLoadResult.Refuse("The castle file could not be read.");
            }
        }

        /// <summary>
        /// Story 061: which board seed a castle file was built on, without loading it, so Title's Load castle can start
        /// Sandbox on that board first. Returns null and the seed when the file is a readable castle of a format this
        /// version loads, with a record of its board; otherwise the refusal (the same words <see cref="ReadCastleJson"/>
        /// uses), and the current castle is not touched.
        /// </summary>
        public static string ReadCastleSeedJson(string json, out int seed)
        {
            seed = 0;
            if (string.IsNullOrWhiteSpace(json)) return "The castle file is empty.";
            if (json.Length > MaxFileBytes) return "The castle file is too large to load.";
            CastleDto file;
            try { file = JsonUtility.FromJson<CastleDto>(json); }
            catch (Exception) { return "The castle file is damaged and cannot be read."; }
            if (file == null) return "The castle file is damaged and cannot be read.";
            if (file.kind == BlueprintKind) return "This is a blueprint, not a castle.";
            if (file.kind != CastleKind) return "This is not a castle file.";
            string versionRefusal = CheckVersion(file.format_major, file.format_minor, OlderCastleMessage, out bool _);
            if (versionRefusal != null) return versionRefusal;
            if (file.grid == null || !file.grid.has_settings || string.IsNullOrEmpty(file.grid.checksum))
                return "The castle file has no record of its board.";
            seed = file.grid.seed;
            return null;
        }

        /// <summary>Read the board seed of <c>castles/FILE</c>; see <see cref="ReadCastleSeedJson"/>.</summary>
        public static string ReadCastleSeed(ISaveFileStore store, string fileName, out int seed)
        {
            if (store == null) throw new ArgumentNullException(nameof(store));
            seed = 0;
            if (!IsPlainFileName(fileName, JsonExtension)) return "That is not a saved castle.";
            string path = Combine(CastleFolder, fileName);
            string refusal = CheckReadable(store, path, "castle");
            if (refusal != null) return refusal;
            try { return ReadCastleSeedJson(store.ReadText(path), out seed); }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                return "The castle file could not be read.";
            }
        }

        /// <summary>The saved castles, newest first, with their thumbnails' paths.</summary>
        public static IReadOnlyList<SavedFileInfo> ListCastles(ISaveFileStore store) =>
            List(store, CastleFolder, CastleKind, true);

        /// <summary>
        /// The thumbnail bytes of a listed castle, or null when it has none or the file is missing or too large.
        /// </summary>
        public static byte[] LoadThumbnail(ISaveFileStore store, SavedFileInfo info)
        {
            if (store == null) throw new ArgumentNullException(nameof(store));
            if (info?.ThumbnailPath == null) return null;
            long length = store.Length(info.ThumbnailPath);
            if (length <= 0 || length > MaxThumbnailBytes) return null;
            try { return store.ReadBytes(info.ThumbnailPath); }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                return null;
            }
        }

        // ---- Blueprints ----

        /// <summary>The JSON text of a blueprint file: format version, name and the clipboard entries.</summary>
        public static string WriteBlueprintJson(string name, IReadOnlyList<BuildClipboard.Entry> entries,
            DateTime savedUtc)
        {
            if (entries == null) throw new ArgumentNullException(nameof(entries));
            var list = new EntryDto[entries.Count];
            for (int i = 0; i < entries.Count; i++)
                list[i] = new EntryDto
                {
                    x = entries[i].Offset.x,
                    z = entries[i].Offset.y,
                    level = entries[i].LevelOffset,
                    type = entries[i].TypeId,
                    colour = entries[i].ColorIndex
                };
            var file = new BlueprintDto
            {
                format_major = FormatMajor,
                format_minor = PlainFormatMinor,
                kind = BlueprintKind,
                name = SanitizeName(name, DefaultBlueprintName),
                saved_utc = FormatUtc(savedUtc),
                block_count = list.Length,
                entries = list
            };
            return JsonUtility.ToJson(file, true);
        }

        /// <summary>
        /// Read and validate the JSON text of a blueprint. Blueprints are not tied to a board. Another major format
        /// version, or more than <paramref name="maxEntries"/> entries, is refused; invalid entries are left out.
        /// </summary>
        public static BlueprintLoadResult ReadBlueprintJson(string json, SaveLoadRules rules, int maxEntries)
        {
            if (rules == null) throw new ArgumentNullException(nameof(rules));
            if (string.IsNullOrWhiteSpace(json)) return BlueprintLoadResult.Refuse("The blueprint file is empty.");
            if (json.Length > MaxFileBytes) return BlueprintLoadResult.Refuse("The blueprint file is too large to load.");
            BlueprintDto file;
            try { file = JsonUtility.FromJson<BlueprintDto>(json); }
            catch (Exception) { return BlueprintLoadResult.Refuse("The blueprint file is damaged and cannot be read."); }
            if (file == null) return BlueprintLoadResult.Refuse("The blueprint file is damaged and cannot be read.");
            if (file.kind == CastleKind) return BlueprintLoadResult.Refuse("This is a castle, not a blueprint.");
            if (file.kind != BlueprintKind) return BlueprintLoadResult.Refuse("This is not a blueprint file.");
            string versionRefusal = CheckVersion(file.format_major, file.format_minor, OlderBlueprintMessage,
                out bool newer);
            if (versionRefusal != null) return BlueprintLoadResult.Refuse(versionRefusal);
            EntryDto[] entries = file.entries ?? Array.Empty<EntryDto>();
            if (entries.Length > MaxEntries || entries.Length > Math.Max(0, maxEntries))
                return BlueprintLoadResult.Refuse("The blueprint has more blocks than one paste can place.");

            var loaded = new List<BuildClipboard.Entry>(entries.Length);
            int skipped = 0;
            foreach (EntryDto entry in entries)
            {
                if (entry == null || !IsFiniteOffset(entry.x) || !IsFiniteOffset(entry.z) || entry.level < 0 ||
                    entry.level >= rules.MaximumHeightSteps || !IsUsableType(entry.type, rules) ||
                    entry.colour < 0 || entry.colour >= rules.ColourCount)
                {
                    skipped++;
                    continue;
                }
                loaded.Add(new BuildClipboard.Entry(new Vector2(entry.x, entry.z), entry.level, entry.type,
                    entry.colour));
            }
            if (loaded.Count == 0) return BlueprintLoadResult.Refuse("The blueprint has no blocks this game can place.");
            return new BlueprintLoadResult
            {
                Success = true,
                Message = Notes(skipped, newer, "block"),
                Name = SanitizeName(file.name, DefaultBlueprintName),
                Entries = loaded,
                SkippedEntries = skipped,
                NewerVersion = newer
            };
        }

        /// <summary>
        /// Save clipboard entries as <c>blueprints/NAME.json</c>; a blueprint of the same name is replaced. Returns the
        /// file name written.
        /// </summary>
        public static string SaveBlueprint(ISaveFileStore store, string name, IReadOnlyList<BuildClipboard.Entry> entries,
            DateTime savedUtc)
        {
            if (store == null) throw new ArgumentNullException(nameof(store));
            string safe = SanitizeName(name, DefaultBlueprintName);
            string fileName = safe + JsonExtension;
            store.WriteText(Combine(BlueprintFolder, fileName), WriteBlueprintJson(safe, entries, savedUtc));
            return fileName;
        }

        /// <summary>Read and validate <c>blueprints/FILE</c>; see <see cref="ReadBlueprintJson"/>.</summary>
        public static BlueprintLoadResult LoadBlueprint(ISaveFileStore store, string fileName, SaveLoadRules rules,
            int maxEntries)
        {
            if (store == null) throw new ArgumentNullException(nameof(store));
            if (!IsPlainFileName(fileName, JsonExtension))
                return BlueprintLoadResult.Refuse("That is not a saved blueprint.");
            string path = Combine(BlueprintFolder, fileName);
            string refusal = CheckReadable(store, path, "blueprint");
            if (refusal != null) return BlueprintLoadResult.Refuse(refusal);
            try { return ReadBlueprintJson(store.ReadText(path), rules, maxEntries); }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                return BlueprintLoadResult.Refuse("The blueprint file could not be read.");
            }
        }

        /// <summary>The saved blueprints, newest first.</summary>
        public static IReadOnlyList<SavedFileInfo> ListBlueprints(ISaveFileStore store) =>
            List(store, BlueprintFolder, BlueprintKind, false);

        // ---- Shared checks ----

        // Null when this version reads the file; otherwise the refusal. An older major is a pre-dual-grid (cell) file.
        private static string CheckVersion(int major, int minor, string olderMessage, out bool newer)
        {
            newer = false;
            if (major < FormatMajor) return olderMessage;
            if (major != FormatMajor)
                return "Saved in format version " + major + "." + minor + "; this game reads version " + FormatMajor +
                    ".x only.";
            newer = minor > FormatMinor;
            return null;
        }

        // Null when the castle's board is the current one; otherwise the refusal.
        private static string CheckBoard(GridDto saved, GridIdentity current)
        {
            if (current == null) return null;
            if (saved == null || string.IsNullOrEmpty(saved.checksum) || saved.checksum.Length > 32 ||
                !ulong.TryParse(saved.checksum, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out ulong checksum))
                return "The castle file has no record of its board.";
            if (saved.has_settings && current.HasSettings && saved.seed != current.Seed)
                return "This castle was built on another map (seed " + saved.seed + "; this map is seed " +
                    current.Seed + ").";
            if (saved.quad_count != current.QuadCount || checksum != current.Checksum)
                return "This castle was built on a board of a different shape.";
            return null;
        }

        private static bool OnBoard(VertexAddress vertex, SaveLoadRules rules) =>
            vertex.VertexIndex >= 0 && vertex.VertexIndex < rules.VertexCount &&
            vertex.Level >= 0 && vertex.Level < rules.MaximumHeightSteps;

        private static bool IsUsableType(string type, SaveLoadRules rules) =>
            !string.IsNullOrWhiteSpace(type) && type.Length <= MaxTypeIdLength && type != rules.KeepTypeId &&
            (rules.IsKnownType == null || rules.IsKnownType(type));

        private static bool IsFiniteOffset(float value) =>
            !float.IsNaN(value) && !float.IsInfinity(value) && Math.Abs(value) <= MaxBlueprintOffset;

        private static string Notes(int skipped, bool newer, string noun)
        {
            var notes = new StringBuilder();
            if (skipped > 0)
                notes.Append(skipped).Append(' ').Append(noun).Append(skipped == 1 ? "" : "s")
                    .Append(" could not be loaded.");
            if (newer)
            {
                if (notes.Length > 0) notes.Append(' ');
                notes.Append("Saved by a newer version: some details may be missing.");
            }
            return notes.ToString();
        }

        private static string CheckReadable(ISaveFileStore store, string path, string noun)
        {
            long length = store.Length(path);
            if (length < 0) return "The " + noun + " file is missing.";
            if (length > MaxFileBytes) return "The " + noun + " file is too large to load.";
            return null;
        }

        private static IReadOnlyList<SavedFileInfo> List(ISaveFileStore store, string folder, string kind,
            bool thumbnails)
        {
            if (store == null) throw new ArgumentNullException(nameof(store));
            var listed = new List<SavedFileInfo>();
            IReadOnlyList<string> files;
            try { files = store.List(folder, JsonExtension); }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                return listed;
            }
            foreach (string fileName in files)
            {
                if (listed.Count >= MaxListedFiles) break;
                if (!IsPlainFileName(fileName, JsonExtension)) continue;
                string stem = Path.GetFileNameWithoutExtension(fileName);
                var info = new SavedFileInfo { FileName = fileName, Name = stem, SavedUtc = DateTime.MinValue };
                string path = Combine(folder, fileName);
                HeaderDto header = null;
                try
                {
                    long length = store.Length(path);
                    if (length > 0 && length <= MaxFileBytes) header = JsonUtility.FromJson<HeaderDto>(store.ReadText(path));
                }
                catch (Exception) { header = null; }
                if (header == null || header.kind != kind) info.Unreadable = true;
                else
                {
                    info.Name = SanitizeName(header.name, stem);
                    info.SavedUtc = ParseUtc(header.saved_utc);
                    info.BlockCount = Math.Max(0, header.block_count);
                    info.IsScenario = header.scenario != null && header.scenario.is_set;
                }
                string thumbnail = Combine(folder, stem + ThumbnailExtension);
                if (thumbnails && store.Exists(thumbnail)) info.ThumbnailPath = thumbnail;
                listed.Add(info);
            }
            listed.Sort((a, b) => b.SavedUtc != a.SavedUtc ? b.SavedUtc.CompareTo(a.SavedUtc) :
                string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
            return listed;
        }
    }
}
