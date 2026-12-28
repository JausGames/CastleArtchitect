using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using CastleArchitect.Building;
using CastleArchitect.DualGrid;
using UnityEngine;

namespace CastleArchitect.Siege
{
    /// <summary>Where the one Siege run autosave lives (story 086). The game keeps it on disk; tests use memory.</summary>
    public interface IRunSaveStore
    {
        /// <summary>Whether a save is there.</summary>
        bool Exists { get; }

        /// <summary>The save's text. Only call it when <see cref="Exists"/>.</summary>
        string Read();

        /// <summary>Replace the save with <paramref name="text"/>.</summary>
        void Write(string text);

        /// <summary>Delete the save; nothing happens when there is none.</summary>
        void Delete();

        /// <summary>
        /// Story 086 AC-6: move the save aside, unchanged, under a new name dated <paramref name="when"/> (see
        /// <see cref="RunAutosave.SetAsideFileName"/>), so nothing writes over it. Never deletes. Returns where it went.
        /// Only call it when <see cref="Exists"/>.
        /// </summary>
        string SetAside(DateTime when);
    }

    /// <summary>A run save store in memory, for tests and checks.</summary>
    public sealed class MemoryRunSaveStore : IRunSaveStore
    {
        /// <summary>The save's text, or null when there is none.</summary>
        public string Text { get; set; }

        /// <inheritdoc/>
        public bool Exists => Text != null;

        /// <inheritdoc/>
        public string Read() => Text;

        /// <inheritdoc/>
        public void Write(string text) => Text = text ?? string.Empty;

        /// <inheritdoc/>
        public void Delete() => Text = null;

        /// <summary>The saves set aside (<see cref="SetAside"/>), by name.</summary>
        public Dictionary<string, string> SetAsideFiles { get; } = new Dictionary<string, string>();

        /// <inheritdoc/>
        public string SetAside(DateTime when)
        {
            if (Text == null) throw new InvalidOperationException("There is no save to set aside.");
            string name = RunAutosave.SetAsideFileName(FileRunSaveStore.FileName, when, 1);
            for (int n = 2; SetAsideFiles.ContainsKey(name); n++) name = RunAutosave.SetAsideFileName(FileRunSaveStore.FileName, when, n);
            SetAsideFiles.Add(name, Text);
            Text = null;
            return name;
        }
    }

    /// <summary>The run save on disk: <c>persistentDataPath/siege-run.json</c>, or a file a check names.</summary>
    public sealed class FileRunSaveStore : IRunSaveStore
    {
        /// <summary>The save's file name under <c>Application.persistentDataPath</c>.</summary>
        public const string FileName = "siege-run.json";

        private static readonly Encoding Utf8 = new UTF8Encoding(false);
        private readonly string _path;

        /// <summary>A store at the absolute <paramref name="path"/>.</summary>
        public FileRunSaveStore(string path) =>
            _path = string.IsNullOrEmpty(path) ? throw new ArgumentException("A path is required.", nameof(path)) : path;

        /// <summary>The player's own save, under <c>Application.persistentDataPath</c>.</summary>
        public static FileRunSaveStore Default() => new FileRunSaveStore(Path.Combine(Application.persistentDataPath, FileName));

        /// <summary>The file this store reads and writes.</summary>
        public string FilePath => _path;

        /// <inheritdoc/>
        public bool Exists => File.Exists(_path);

        /// <inheritdoc/>
        public string Read() => File.ReadAllText(_path, Utf8);

        /// <inheritdoc/>
        public void Write(string text)
        {
            string folder = Path.GetDirectoryName(_path);
            if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);
            // Write beside the file first, so quitting mid-write never leaves half a save in its place.
            string temporary = _path + ".tmp";
            File.WriteAllText(temporary, text ?? string.Empty, Utf8);
            File.Copy(temporary, _path, true);
            File.Delete(temporary);
        }

        /// <inheritdoc/>
        public void Delete()
        {
            if (File.Exists(_path)) File.Delete(_path);
        }

        /// <inheritdoc/>
        public string SetAside(DateTime when)
        {
            string folder = Path.GetDirectoryName(_path) ?? string.Empty;
            string name = Path.GetFileName(_path);
            string target = Path.Combine(folder, RunAutosave.SetAsideFileName(name, when, 1));
            for (int n = 2; File.Exists(target); n++) target = Path.Combine(folder, RunAutosave.SetAsideFileName(name, when, n));
            File.Move(_path, target); // a rename: the bytes stay as they were, and an existing file is never replaced
            return target;
        }
    }

    /// <summary>The phase a run was saved in: Build (between waves, or at a wave's start), or Review (just after a wave).</summary>
    public enum SavedRunPhase
    {
        /// <summary>Build: the next wave has not started. A run saved as a wave began resumes here, before that wave.</summary>
        Build,
        /// <summary>Review: the wave just played is counted; its reward offer may still be open.</summary>
        Review
    }

    /// <summary>
    /// The live pieces of a Siege run, read by <see cref="RunAutosave.Write"/> and written by <see cref="RunAutosave.Apply"/>.
    /// Null pieces are left out (a scene without credits or rewards).
    /// </summary>
    public sealed class RunParts
    {
        /// <summary>The run's board seed.</summary>
        public int Seed;
        /// <summary>The castle.</summary>
        public VertexCastleState Castle;
        /// <summary>The board the castle stands on (a save from another board is refused).</summary>
        public GridIdentity Board;
        /// <summary>The phase to save the run in.</summary>
        public SavedRunPhase Phase;
        /// <summary>Zero-based index of the next wave (or the one about to start).</summary>
        public int WaveIndex;
        /// <summary>The score (waves survived, the best).</summary>
        public SiegeRun Score;
        /// <summary>The credits and what has faced a wave; null without credits.</summary>
        public CreditLedger Ledger;
        /// <summary>Damage, rubble and the keep's health.</summary>
        public HealthModel Health;
        /// <summary>The rewards held; null without the reward file.</summary>
        public RunRewards Rewards;
        /// <summary>The reward offer, open or picked; null for none.</summary>
        public RewardOffer Offer;
        /// <summary>Story 085: how the last wave's challenge ended, for the Review report; null for none.</summary>
        public ChallengeResult? Challenge;
    }

    /// <summary>What a run save holds once read and checked; nothing of it has been applied.</summary>
    public sealed class RunLoadResult
    {
        /// <summary>Whether the save can be applied. When false, <see cref="Message"/> says why and nothing else is set.</summary>
        public bool Success { get; internal set; }
        /// <summary>Why the save was refused, or empty.</summary>
        public string Message { get; internal set; } = string.Empty;
        /// <summary>When it was saved (UTC).</summary>
        public DateTime SavedUtc { get; internal set; }
        /// <summary>The board seed.</summary>
        public int Seed { get; internal set; }
        /// <summary>The phase it resumes in.</summary>
        public SavedRunPhase Phase { get; internal set; }
        /// <summary>Zero-based index of the next wave.</summary>
        public int WaveIndex { get; internal set; }
        /// <summary>Waves survived.</summary>
        public int WavesSurvived { get; internal set; }
        /// <summary>The best score when it was saved (the best itself lives in its own file).</summary>
        public int BestScore { get; internal set; }
        /// <summary>The castle: every block, the keep and the water.</summary>
        public VertexCastleSnapshot Castle { get; internal set; }
        /// <summary>Whether the run had credits.</summary>
        public bool HasCredits { get; internal set; }
        /// <summary>The credits.</summary>
        public int Credits { get; internal set; }
        /// <summary>Blocks that had faced a wave.</summary>
        public IReadOnlyList<VertexAddress> FacedBlocks { get; internal set; } = Array.Empty<VertexAddress>();
        /// <summary>Support columns that had faced a wave.</summary>
        public IReadOnlyList<VertexAddress> FacedColumns { get; internal set; } = Array.Empty<VertexAddress>();
        /// <summary>Gatehouse points that had faced a wave.</summary>
        public IReadOnlyList<int> FacedGatehouses { get; internal set; } = Array.Empty<int>();
        /// <summary>Water points that had faced a wave.</summary>
        public IReadOnlyList<int> FacedWater { get; internal set; } = Array.Empty<int>();
        /// <summary>Damaged pieces still standing.</summary>
        public IReadOnlyList<(VertexAddress Vertex, float Fraction, CellShape Derived)> Damage { get; internal set; } =
            Array.Empty<(VertexAddress, float, CellShape)>();
        /// <summary>Rubble points and what stood there.</summary>
        public IReadOnlyList<KeyValuePair<VertexAddress, CellShape>> Rubble { get; internal set; } =
            Array.Empty<KeyValuePair<VertexAddress, CellShape>>();
        /// <summary>The keep's health as a fraction of its full health.</summary>
        public float KeepFraction { get; internal set; } = 1f;
        /// <summary>The rewards held, with stacks and waves left.</summary>
        public IReadOnlyList<ActiveReward> Rewards { get; internal set; } = Array.Empty<ActiveReward>();
        /// <summary>Whether a reward offer was open or picked after the last wave.</summary>
        public bool HasOffer { get; internal set; }
        /// <summary>The offer's number.</summary>
        public int OfferIndex { get; internal set; }
        /// <summary>Rerolls made in it.</summary>
        public int OfferRerolls { get; internal set; }
        /// <summary>Whether a card was taken.</summary>
        public bool OfferPicked { get; internal set; }
        /// <summary>
        /// Story 085: how the last wave's challenge ended, or null. Shown again in Review; its bonus is already in
        /// <see cref="Credits"/> and is never paid again.
        /// </summary>
        public ChallengeResult? Challenge { get; internal set; }

        internal static RunLoadResult Refuse(string message) => new RunLoadResult { Success = false, Message = message };
    }

    /// <summary>What the title screen needs to know about the save before a board exists (story 086, UX spec "Title").</summary>
    public sealed class RunSavePeek
    {
        /// <summary>Whether a save file is there at all.</summary>
        public bool Exists { get; internal set; }
        /// <summary>Whether it is a Siege run save of this format: Continue can be offered. The board is checked on load.</summary>
        public bool Loadable { get; internal set; }
        /// <summary>Why it cannot be continued, or empty.</summary>
        public string Refusal { get; internal set; } = string.Empty;
        /// <summary>
        /// Story 086 AC-6: whether the save is broken (empty, truncated, corrupted, not a run save, or unreadable from disk), so it
        /// is set aside. A save of an older or newer format is not broken: it is refused and left where it is.
        /// </summary>
        public bool Damaged { get; internal set; }
        /// <summary>Story 086 AC-6: where a broken save was set aside (<see cref="RunAutosave.PeekAndSetAside"/>), or null.</summary>
        public string SetAsideAs { get; internal set; }
        /// <summary>Story 086 AC-6: why setting a broken save aside failed (it is then still in place), or null.</summary>
        public string SetAsideError { get; internal set; }
        /// <summary>The board seed.</summary>
        public int Seed { get; internal set; }
        /// <summary>Waves survived.</summary>
        public int WavesSurvived { get; internal set; }
        /// <summary>The wave the run goes on with, counted from 1 (the title's "Continue — wave N").</summary>
        public int NextWave { get; internal set; }
        /// <summary>The phase it resumes in.</summary>
        public SavedRunPhase Phase { get; internal set; }
        /// <summary>When it was saved (UTC).</summary>
        public DateTime SavedUtc { get; internal set; }
    }

    /// <summary>
    /// The one autosave slot of a Siege run (story 086, brief item 42). <see cref="Write"/> turns the live run into JSON,
    /// <see cref="Read"/> checks every field of a save before anything is applied (a save of another format, another board or
    /// with anything out of range is refused whole, with a reason), and <see cref="Apply"/> puts a checked save back.
    /// The castle part is the castle save's own JSON (<see cref="CastleSaveFile.WriteCastleJson"/>), with its board check.
    /// </summary>
    public static class RunAutosave
    {
        /// <summary>
        /// The run save's format. Raise it when a field is added (stories 084, 085): older saves are then refused. 2 added the
        /// last wave's challenge result (story 085).
        /// </summary>
        public const int FormatVersion = 2;

        /// <summary>Why a save of an older format is refused.</summary>
        public const string OlderRunMessage = "This run was saved by an older version of the game and cannot be continued.";

        /// <summary>Why a save of a newer format is refused.</summary>
        public const string NewerRunMessage = "This run was saved by a newer version of the game and cannot be continued.";

        /// <summary>Why a save that cannot be parsed is refused.</summary>
        public const string DamagedMessage = "The saved run is damaged and cannot be read.";

        /// <summary>The most rerolls a save may list (a reroll is replayed on load).</summary>
        public const int MaxRerolls = 1000;

        private const string Kind = "siege-run";
        private const string BuildPhase = "build";
        private const string ReviewPhase = "review";
        private const long MaxBytes = CastleSaveFile.MaxFileBytes * 2;

        // ---- File layout ----

        [Serializable]
        private sealed class PointDto
        {
            public int vertex;
            public int level;
        }

        [Serializable]
        private sealed class DamageDto
        {
            public int vertex;
            public int level;
            public float fraction;
            public string derived;
        }

        [Serializable]
        private sealed class RubbleDto
        {
            public int vertex;
            public int level;
            public string shape;
        }

        [Serializable]
        private sealed class RewardDto
        {
            public string id;
            public int stacks;
            public int waves_left;
        }

        [Serializable]
        private sealed class RunDto
        {
            public int format_version;
            public string kind;
            public string saved_utc;
            public int seed;
            public string phase;
            public int wave_index;
            public int waves_survived;
            public int best_score;
            public bool has_credits;
            public int credits;
            public PointDto[] faced_blocks;
            public PointDto[] faced_columns;
            public int[] faced_gatehouses;
            public int[] faced_water;
            public DamageDto[] damage;
            public RubbleDto[] rubble;
            public float keep_fraction = 1f;
            public RewardDto[] rewards;
            public bool has_offer;
            public int offer_index;
            public int offer_rerolls;
            public bool offer_picked;
            public bool has_challenge;
            public string challenge_kind;
            public bool challenge_met;
            public int challenge_paid;
            public string castle;
        }

        // ---- Write ----

        /// <summary>
        /// The JSON text of the run <paramref name="parts"/> describe, saved at <paramref name="savedUtc"/>. Lists are sorted, so
        /// the same run always gives the same text. A picked offer is saved as picked; its cards are not needed again.
        /// </summary>
        public static string Write(RunParts parts, DateTime savedUtc)
        {
            if (parts == null) throw new ArgumentNullException(nameof(parts));
            if (parts.Castle == null) throw new ArgumentException("A run save needs the castle.", nameof(parts));
            if (parts.Board == null) throw new ArgumentException("A run save needs the board.", nameof(parts));
            if (parts.Health == null) throw new ArgumentException("A run save needs the health model.", nameof(parts));
            var file = new RunDto
            {
                format_version = FormatVersion,
                kind = Kind,
                saved_utc = savedUtc.ToUniversalTime().ToString("o", CultureInfo.InvariantCulture),
                seed = parts.Seed,
                phase = parts.Phase == SavedRunPhase.Review ? ReviewPhase : BuildPhase,
                wave_index = parts.WaveIndex,
                waves_survived = parts.Score?.WavesSurvived ?? 0,
                best_score = parts.Score?.Best ?? 0,
                castle = CastleSaveFile.WriteCastleJson(parts.Castle, parts.Board, "Siege run", savedUtc)
            };
            if (parts.Ledger != null)
            {
                file.has_credits = true;
                file.credits = parts.Ledger.Credits;
                file.faced_blocks = Points(parts.Ledger.FacedBlocks);
                file.faced_columns = Points(parts.Ledger.FacedColumns);
                file.faced_gatehouses = Sorted(parts.Ledger.FacedGatehouses);
                file.faced_water = Sorted(parts.Ledger.FacedWater);
            }
            var damage = new List<DamageDto>();
            foreach ((VertexAddress vertex, float fraction, CellShape derived) in parts.Health.DamageEntries)
                damage.Add(new DamageDto { vertex = vertex.VertexIndex, level = vertex.Level, fraction = fraction, derived = derived.ToString() });
            damage.Sort((a, b) => a.vertex != b.vertex ? a.vertex.CompareTo(b.vertex) : a.level.CompareTo(b.level));
            file.damage = damage.ToArray();
            var rubble = new List<RubbleDto>();
            foreach (KeyValuePair<VertexAddress, CellShape> breach in parts.Health.RubbleEntries)
                rubble.Add(new RubbleDto { vertex = breach.Key.VertexIndex, level = breach.Key.Level, shape = breach.Value.ToString() });
            rubble.Sort((a, b) => a.vertex != b.vertex ? a.vertex.CompareTo(b.vertex) : a.level.CompareTo(b.level));
            file.rubble = rubble.ToArray();
            file.keep_fraction = parts.Health.KeepFraction;
            var rewards = new List<RewardDto>();
            if (parts.Rewards != null)
                foreach (ActiveReward reward in parts.Rewards.Active) // in the order taken: the modifiers add up the same way
                    rewards.Add(new RewardDto { id = reward.Def.Id, stacks = reward.Stacks, waves_left = reward.WavesLeft });
            file.rewards = rewards.ToArray();
            if (parts.Offer != null)
            {
                file.has_offer = true;
                file.offer_index = parts.Offer.Index;
                file.offer_rerolls = parts.Offer.RerollsDone;
                file.offer_picked = parts.Offer.Picked;
            }
            if (parts.Challenge is ChallengeResult challenge)
            {
                file.has_challenge = true;
                file.challenge_kind = challenge.Kind.ToString();
                file.challenge_met = challenge.Met;
                file.challenge_paid = challenge.Bonus;
            }
            return JsonUtility.ToJson(file, true);
        }

        private static PointDto[] Points(IEnumerable<VertexAddress> points)
        {
            var list = new List<PointDto>();
            foreach (VertexAddress point in points) list.Add(new PointDto { vertex = point.VertexIndex, level = point.Level });
            list.Sort((a, b) => a.vertex != b.vertex ? a.vertex.CompareTo(b.vertex) : a.level.CompareTo(b.level));
            return list.ToArray();
        }

        private static int[] Sorted(IEnumerable<int> values)
        {
            var list = new List<int>(values);
            list.Sort();
            return list.ToArray();
        }

        // ---- Read ----

        /// <summary>
        /// The header of a save, for the title screen: whether it is a Siege run save this version can read, and what run it
        /// is. The board and every field are checked only by <see cref="Read"/>, once the board exists.
        /// </summary>
        public static RunSavePeek Peek(IRunSaveStore store)
        {
            if (store == null) throw new ArgumentNullException(nameof(store));
            if (!store.Exists) return new RunSavePeek();
            string text;
            try { text = store.Read(); }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                return new RunSavePeek { Exists = true, Damaged = true, Refusal = "The saved run could not be read." };
            }
            string refusal = ParseHeader(text, out RunDto file);
            if (refusal != null)
                return new RunSavePeek
                {
                    Exists = true,
                    Refusal = refusal,
                    Damaged = refusal != OlderRunMessage && refusal != NewerRunMessage
                };
            return new RunSavePeek
            {
                Exists = true,
                Loadable = true,
                Seed = file.seed,
                WavesSurvived = file.waves_survived,
                NextWave = Math.Max(1, file.wave_index + 1),
                Phase = file.phase == ReviewPhase ? SavedRunPhase.Review : SavedRunPhase.Build,
                SavedUtc = ParseUtc(file.saved_utc)
            };
        }

        /// <summary>
        /// Story 086 AC-6: <see cref="Peek"/>, and when the save is broken (<see cref="RunSavePeek.Damaged"/>), set it aside under a
        /// name dated <paramref name="when"/> (local time) before anything can write over it. The peek returned still describes
        /// the save as it was found (there, not loadable), with <see cref="RunSavePeek.SetAsideAs"/> saying where it went, so the
        /// title shows its error once and the next peek finds no save. A failed move leaves the save in place, with
        /// <see cref="RunSavePeek.SetAsideError"/> set. An older- or newer-format save is left untouched.
        /// </summary>
        public static RunSavePeek PeekAndSetAside(IRunSaveStore store, DateTime when)
        {
            RunSavePeek peek = Peek(store);
            if (!peek.Damaged) return peek;
            try { peek.SetAsideAs = store.SetAside(when); }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                peek.SetAsideError = exception.Message;
            }
            return peek;
        }

        /// <summary>
        /// Story 086 AC-6: the name a broken save <paramref name="fileName"/> is set aside under, dated <paramref name="when"/>:
        /// <c>siege-run.unreadable-yyyyMMdd-HHmmss.json</c>, with <c>-2</c>, <c>-3</c>… added when <paramref name="copy"/> is
        /// above 1 (two in the same second).
        /// </summary>
        public static string SetAsideFileName(string fileName, DateTime when, int copy)
        {
            string extension = Path.GetExtension(fileName);
            if (string.IsNullOrEmpty(extension)) extension = ".json";
            string stem = Path.GetFileNameWithoutExtension(fileName);
            string stamp = when.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
            return stem + ".unreadable-" + stamp + (copy > 1 ? "-" + copy.ToString(CultureInfo.InvariantCulture) : string.Empty) +
                extension;
        }

        // Parse the text and check what needs no board: size, kind, format and phase. Null when it is a readable save.
        private static string ParseHeader(string json, out RunDto file)
        {
            file = null;
            if (string.IsNullOrWhiteSpace(json)) return "The saved run is empty.";
            if (json.Length > MaxBytes) return "The saved run is too large to load.";
            try { file = JsonUtility.FromJson<RunDto>(json); }
            catch (Exception) { return DamagedMessage; }
            if (file == null) return DamagedMessage;
            if (file.kind != Kind) return "This is not a saved Siege run.";
            if (file.format_version < FormatVersion) return OlderRunMessage;
            if (file.format_version > FormatVersion) return NewerRunMessage;
            if (file.phase != BuildPhase && file.phase != ReviewPhase) return DamagedMessage;
            return null;
        }

        /// <summary>
        /// Read and check the save <paramref name="json"/> against the board and castle <paramref name="rules"/> and the reward list
        /// <paramref name="rewards"/> (null: this scene has none). Every field is checked before the result says it can be
        /// applied: an older or newer format (<see cref="OlderRunMessage"/>, <see cref="NewerRunMessage"/>), another board, a
        /// block or water point the castle would leave out, a point off the board, an unknown reward or any value out of range
        /// refuses the whole save, so a run is never half-loaded.
        /// </summary>
        public static RunLoadResult Read(string json, SaveLoadRules rules, RewardSettings rewards)
        {
            if (rules == null) throw new ArgumentNullException(nameof(rules));
            string refusal = ParseHeader(json, out RunDto file);
            if (refusal != null) return RunLoadResult.Refuse(refusal);

            CastleLoadResult castle = CastleSaveFile.ReadCastleJson(file.castle, rules);
            if (!castle.Success) return RunLoadResult.Refuse("The saved castle cannot be loaded: " + castle.Message);
            if (castle.SkippedBlocks > 0 || castle.SkippedWater > 0 || castle.NewerVersion)
                return RunLoadResult.Refuse("The saved castle does not fit this game: " + castle.Message);
            if (file.wave_index < 0 || file.waves_survived < 0 || file.best_score < 0) return RunLoadResult.Refuse(DamagedMessage);
            if (file.has_credits && file.credits < 0) return RunLoadResult.Refuse(DamagedMessage);
            if (!(file.keep_fraction > 0f && file.keep_fraction <= 1f)) return RunLoadResult.Refuse(DamagedMessage);

            var result = new RunLoadResult
            {
                Success = true,
                SavedUtc = ParseUtc(file.saved_utc),
                Seed = file.seed,
                Phase = file.phase == ReviewPhase ? SavedRunPhase.Review : SavedRunPhase.Build,
                WaveIndex = file.wave_index,
                WavesSurvived = file.waves_survived,
                BestScore = file.best_score,
                Castle = castle.Snapshot,
                HasCredits = file.has_credits,
                Credits = file.has_credits ? file.credits : 0,
                KeepFraction = file.keep_fraction
            };

            if (file.has_credits)
            {
                if (!TryPoints(file.faced_blocks, rules, out List<VertexAddress> blocks) ||
                    !TryPoints(file.faced_columns, rules, out List<VertexAddress> columns) ||
                    !TryIndices(file.faced_gatehouses, rules, out List<int> gatehouses) ||
                    !TryIndices(file.faced_water, rules, out List<int> water))
                    return RunLoadResult.Refuse(DamagedMessage);
                result.FacedBlocks = blocks;
                result.FacedColumns = columns;
                result.FacedGatehouses = gatehouses;
                result.FacedWater = water;
            }

            var damage = new List<(VertexAddress, float, CellShape)>();
            var seen = new HashSet<VertexAddress>();
            foreach (DamageDto entry in file.damage ?? Array.Empty<DamageDto>())
            {
                if (entry == null || !TryPoint(entry.vertex, entry.level, rules, out VertexAddress vertex) || !seen.Add(vertex) ||
                    !(entry.fraction > 0f && entry.fraction < 1f) || !TryName(entry.derived, out CellShape derived))
                    return RunLoadResult.Refuse(DamagedMessage);
                damage.Add((vertex, entry.fraction, derived));
            }
            result.Damage = damage;

            var rubble = new List<KeyValuePair<VertexAddress, CellShape>>();
            seen.Clear();
            foreach (RubbleDto entry in file.rubble ?? Array.Empty<RubbleDto>())
            {
                if (entry == null || !TryPoint(entry.vertex, entry.level, rules, out VertexAddress vertex) || !seen.Add(vertex) ||
                    !TryName(entry.shape, out CellShape shape))
                    return RunLoadResult.Refuse(DamagedMessage);
                rubble.Add(new KeyValuePair<VertexAddress, CellShape>(vertex, shape));
            }
            result.Rubble = rubble;

            RewardDto[] savedRewards = file.rewards ?? Array.Empty<RewardDto>();
            if (rewards == null && (savedRewards.Length > 0 || file.has_offer))
                return RunLoadResult.Refuse("The saved run holds rewards, and this game has no reward list.");
            var active = new List<ActiveReward>();
            var ids = new HashSet<string>();
            foreach (RewardDto entry in savedRewards)
            {
                RewardDef def = entry == null ? null : rewards.Find(entry.id);
                if (def == null) return RunLoadResult.Refuse("The saved run holds a reward this game does not know: " + entry?.id);
                if (!ids.Add(def.Id) || entry.stacks < 1 || entry.stacks > def.MaxStacks ||
                    (def.Timed ? entry.waves_left < 1 || entry.waves_left > def.Waves : entry.waves_left != 0))
                    return RunLoadResult.Refuse(DamagedMessage);
                active.Add(new ActiveReward(def, entry.stacks, entry.waves_left));
            }
            result.Rewards = active;

            if (file.has_offer && (file.offer_index < 0 || file.offer_rerolls < 0 || file.offer_rerolls > MaxRerolls))
                return RunLoadResult.Refuse(DamagedMessage);
            result.HasOffer = file.has_offer;
            result.OfferIndex = file.offer_index;
            result.OfferRerolls = file.offer_rerolls;
            result.OfferPicked = file.offer_picked;

            if (file.has_challenge)
            {
                // A missed challenge paid nothing.
                if (!TryName(file.challenge_kind, out ChallengeKind kind) || file.challenge_paid < 0 ||
                    (!file.challenge_met && file.challenge_paid != 0))
                    return RunLoadResult.Refuse(DamagedMessage);
                result.Challenge = new ChallengeResult(kind, file.challenge_met, file.challenge_paid);
            }
            return result;
        }

        private static bool TryPoint(int vertexIndex, int level, SaveLoadRules rules, out VertexAddress vertex)
        {
            vertex = new VertexAddress(vertexIndex, level);
            return vertexIndex >= 0 && vertexIndex < rules.VertexCount && level >= 0 && level < rules.MaximumHeightSteps;
        }

        private static bool TryPoints(PointDto[] points, SaveLoadRules rules, out List<VertexAddress> list)
        {
            list = new List<VertexAddress>();
            if (points != null && points.Length > CastleSaveFile.MaxEntries) return false;
            foreach (PointDto point in points ?? Array.Empty<PointDto>())
            {
                if (point == null || !TryPoint(point.vertex, point.level, rules, out VertexAddress vertex)) return false;
                list.Add(vertex);
            }
            return true;
        }

        private static bool TryIndices(int[] indices, SaveLoadRules rules, out List<int> list)
        {
            list = new List<int>();
            if (indices != null && indices.Length > CastleSaveFile.MaxEntries) return false;
            foreach (int index in indices ?? Array.Empty<int>())
            {
                if (index < 0 || index >= rules.VertexCount) return false;
                list.Add(index);
            }
            return true;
        }

        // An enum value saved by its name; a number is not a name.
        private static bool TryName<T>(string text, out T value) where T : struct, Enum =>
            Enum.TryParse(text, false, out value) && Enum.IsDefined(typeof(T), value) &&
            !int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out _);

        private static DateTime ParseUtc(string text) =>
            !string.IsNullOrEmpty(text) && text.Length <= 64 && DateTime.TryParse(text, CultureInfo.InvariantCulture,
                DateTimeStyles.RoundtripKind, out DateTime parsed) ? parsed.ToUniversalTime() : DateTime.MinValue;

        // ---- Apply ----

        /// <summary>
        /// Put the checked save <paramref name="save"/> back into the live run <paramref name="parts"/>: the castle (with no undo
        /// history left, so the load cannot be undone), the credits and their marks, the rewards with the waves they had left,
        /// the damage, the rubble and the keep's health, and the waves survived. The wave number and phase are the caller's to
        /// set; set the wave number first, because <paramref name="unitAppears"/> reads it. Returns the reward offer that was
        /// open and not yet picked, rebuilt from its seed and replayed through its rerolls (the same cards), or null.
        /// </summary>
        public static RewardOffer Apply(RunLoadResult save, RunParts parts, Func<string, bool> unitAppears)
        {
            if (save == null) throw new ArgumentNullException(nameof(save));
            if (!save.Success) throw new ArgumentException("A refused save cannot be applied: " + save.Message, nameof(save));
            if (parts?.Castle == null || parts.Health == null) throw new ArgumentException("The run has no castle yet.", nameof(parts));

            parts.Castle.Restore(save.Castle);
            parts.Castle.ClearHistory();
            if (parts.Ledger != null && save.HasCredits)
                parts.Ledger.Restore(save.Credits, save.FacedBlocks, save.FacedColumns, save.FacedGatehouses, save.FacedWater);
            else if (parts.Ledger != null) parts.Ledger.MarkWaveFaced(parts.Castle); // no credits saved: nothing loaded refunds
            if (parts.Rewards != null) parts.Rewards.Restore(save.Rewards);
            parts.Health.RestoreState(save.Damage, save.Rubble, save.KeepFraction);
            parts.Score?.RestoreWavesSurvived(save.WavesSurvived);

            if (!save.HasOffer || save.OfferPicked || parts.Rewards == null) return null;
            var offer = new RewardOffer(parts.Rewards, parts.Seed, save.OfferIndex, unitAppears);
            for (int i = 0; i < save.OfferRerolls; i++)
                if (!offer.TryReroll(null, out _)) break; // a reroll that was refused then is refused now: the count stays
            return offer.Cards.Count == 0 ? null : offer;
        }
    }
}
