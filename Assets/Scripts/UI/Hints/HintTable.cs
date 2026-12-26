using System;
using System.Collections.Generic;
using CastleArchitect.Mode;
using UnityEngine;

namespace CastleArchitect.UI
{
    /// <summary>The named condition that lets a hint show (<c>trigger</c> in <c>Hints.json</c>, schema <c>Hints.md</c>).</summary>
    public enum HintTrigger
    {
        /// <summary><c>first_build</c></summary>
        FirstBuild,
        /// <summary><c>blocks_built</c></summary>
        BlocksBuilt,
        /// <summary><c>price_shown</c></summary>
        PriceShown,
        /// <summary><c>build_ready</c></summary>
        BuildReady,
        /// <summary><c>attack</c></summary>
        Attack,
        /// <summary><c>reward_picker</c></summary>
        RewardPicker,
        /// <summary><c>build_damaged</c></summary>
        BuildDamaged,
        /// <summary><c>boss_preview</c></summary>
        BossPreview,
        /// <summary><c>sandbox_setup</c></summary>
        SandboxSetup,
        /// <summary><c>sandbox_report</c></summary>
        SandboxReport,
        /// <summary><c>unit_showing</c></summary>
        UnitShowing
    }

    /// <summary>What a hint's wedge points at (<c>target</c> in <c>Hints.json</c>).</summary>
    public enum HintTarget
    {
        /// <summary>Nothing: no wedge.</summary>
        None,
        /// <summary><c>help_panel</c>: the Build help panel, top-left (it holds the credits).</summary>
        HelpPanel,
        /// <summary><c>test_button</c>: the phase panel's Test button.</summary>
        TestButton,
        /// <summary><c>reward_picker</c>: the reward picker's cards and buttons.</summary>
        RewardPicker,
        /// <summary><c>between_waves</c>: the between-waves panel.</summary>
        BetweenWaves,
        /// <summary><c>next_wave</c>: the next-wave panel's slot.</summary>
        NextWave,
        /// <summary><c>attack_setup</c>: the Sandbox attack setup's slot.</summary>
        AttackSetup,
        /// <summary><c>continue_restore</c>: the phase panel's Continue and restore buttons.</summary>
        ContinueRestore
    }

    /// <summary>One hint of the table.</summary>
    public sealed class HintDef
    {
        /// <summary>The id saved as seen.</summary>
        public string Id { get; internal set; }
        /// <summary>The only mode it shows in, or null for both.</summary>
        public GameMode? Mode { get; internal set; }
        /// <summary>The condition that lets it show and stay.</summary>
        public HintTrigger Trigger { get; internal set; }
        /// <summary>What its wedge points at.</summary>
        public HintTarget Target { get; internal set; }
        /// <summary>The text; empty for a unit hint, which shows the unit legend's description.</summary>
        public string Text { get; internal set; }
        /// <summary>Block threshold of its trigger.</summary>
        public int Blocks { get; internal set; }
        /// <summary>Time threshold of its trigger.</summary>
        public float Seconds { get; internal set; }
        /// <summary>A hint id that must have been seen first, or empty.</summary>
        public string AfterSeen { get; internal set; }
        /// <summary>Whether the Enter that dismisses it also starts the test.</summary>
        public bool EnterAlsoTests { get; internal set; }
        /// <summary>The roster id of a unit hint, or null.</summary>
        public string UnitId { get; internal set; }

        /// <summary>Whether it shows in <paramref name="mode"/>.</summary>
        public bool ShowsIn(GameMode mode) => !Mode.HasValue || Mode.Value == mode;
    }

    /// <summary>
    /// The first-run hint table (story 064), read from <c>Assets/Data/UI/Resources/Hints.json</c> (schema:
    /// <c>Assets/Data/UI/Hints.md</c>). Plain C#, so EditMode tests parse the real file.
    /// </summary>
    public sealed class HintTable
    {
        /// <summary>The resource name of the table (<c>Resources/Hints.json</c>).</summary>
        public const string ResourceName = "Hints";

        [Serializable] private sealed class TileDto { public float max_width; public float bottom_offset; } // wire names
        [Serializable] private sealed class HintDto
        {
            public string id, mode, trigger, target, text, after_seen;
            public int blocks;
            public float seconds;
            public bool enter_also_tests;
        }
        [Serializable] private sealed class FileDto { public TileDto tile; public HintDto[] hints; }

        private static readonly Dictionary<string, HintTrigger> Triggers = new Dictionary<string, HintTrigger>
        {
            { "first_build", HintTrigger.FirstBuild }, { "blocks_built", HintTrigger.BlocksBuilt },
            { "price_shown", HintTrigger.PriceShown }, { "build_ready", HintTrigger.BuildReady },
            { "attack", HintTrigger.Attack }, { "reward_picker", HintTrigger.RewardPicker },
            { "build_damaged", HintTrigger.BuildDamaged }, { "boss_preview", HintTrigger.BossPreview },
            { "sandbox_setup", HintTrigger.SandboxSetup }, { "sandbox_report", HintTrigger.SandboxReport },
            { "unit_showing", HintTrigger.UnitShowing }
        };

        private static readonly Dictionary<string, HintTarget> Targets = new Dictionary<string, HintTarget>
        {
            { "", HintTarget.None }, { "help_panel", HintTarget.HelpPanel }, { "test_button", HintTarget.TestButton },
            { "reward_picker", HintTarget.RewardPicker }, { "between_waves", HintTarget.BetweenWaves },
            { "next_wave", HintTarget.NextWave }, { "attack_setup", HintTarget.AttackSetup },
            { "continue_restore", HintTarget.ContinueRestore }
        };

        /// <summary>The hints, in the order they show.</summary>
        public IReadOnlyList<HintDef> Hints { get; private set; }

        /// <summary>The tile's widest width, 1080p pixels.</summary>
        public float MaxWidth { get; private set; }

        /// <summary>The space under the tile, 1080p pixels.</summary>
        public float BottomOffset { get; private set; }

        /// <summary>The hint with this id, or null.</summary>
        public HintDef Find(string id)
        {
            foreach (HintDef hint in Hints)
                if (hint.Id == id) return hint;
            return null;
        }

        /// <summary>Parse the table. Throws <see cref="FormatException"/> on anything the game could not show.</summary>
        public static HintTable Parse(string json)
        {
            FileDto file = JsonUtility.FromJson<FileDto>(json);
            if (file?.tile == null || file.hints == null) throw new FormatException("Hints.json needs \"tile\" and \"hints\".");

            var hints = new List<HintDef>(file.hints.Length);
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (HintDto dto in file.hints)
            {
                string id = dto.id;
                if (string.IsNullOrEmpty(id) || !ids.Add(id))
                    throw new FormatException("Hints.json: a hint has no id or repeats one ('" + id + "').");
                if (!Triggers.TryGetValue(dto.trigger ?? "", out HintTrigger trigger))
                    throw new FormatException("Hints.json: '" + id + "' has unknown trigger '" + dto.trigger + "'.");
                if (!Targets.TryGetValue(dto.target ?? "", out HintTarget target))
                    throw new FormatException("Hints.json: '" + id + "' has unknown target '" + dto.target + "'.");
                string unitId = trigger == HintTrigger.UnitShowing && id.StartsWith(SettingsStore.UnitHintPrefix, StringComparison.Ordinal)
                    ? id.Substring(SettingsStore.UnitHintPrefix.Length) : null;
                if (unitId == null && string.IsNullOrEmpty(dto.text))
                    throw new FormatException("Hints.json: '" + id + "' has no text.");
                hints.Add(new HintDef
                {
                    Id = id, Mode = ParseMode(id, dto.mode), Trigger = trigger, Target = target, Text = dto.text ?? "",
                    Blocks = dto.blocks, Seconds = dto.seconds, AfterSeen = dto.after_seen ?? "",
                    EnterAlsoTests = dto.enter_also_tests, UnitId = unitId
                });
            }
            return new HintTable { Hints = hints, MaxWidth = file.tile.max_width, BottomOffset = file.tile.bottom_offset };
        }

        private static GameMode? ParseMode(string id, string mode)
        {
            switch (mode)
            {
                case "both": return null;
                case "siege": return GameMode.Siege;
                case "sandbox": return GameMode.Sandbox;
                default: throw new FormatException("Hints.json: '" + id + "' has unknown mode '" + mode + "'.");
            }
        }
    }
}
