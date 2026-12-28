using System.Collections.Generic;
using System.Globalization;
using CastleArchitect.Building;
using CastleArchitect.Mode;
using CastleArchitect.Siege;
using UnityEngine;

namespace CastleArchitect.UI
{
    /// <summary>
    /// Next-wave panel (UX spec "Siege HUD", story 084): the boss mark (wedge and the word BOSS) and, for each unit type of the next
    /// wave, its icon and count; a click on an icon opens the unit legend on that unit. The wave is the director's
    /// <see cref="SiegeDirector.NextWaveDefinition"/>, the one Test starts. Siege Build, under the phase panel; hidden during a wave.
    /// Before a boss wave the panel ends with the challenge row (story 085): the star, the bonus and the goal
    /// (<see cref="SiegeDirector.NextChallenge"/>).
    /// </summary>
    public sealed class NextWaveSlot : IHudSlot
    {
        /// <summary>The slot's place: under the phase panel.</summary>
        public const int SlotOrder = 100;

        private const string Title = "NEXT WAVE";
        private const string Boss = "BOSS";
        private const string Challenge = "CHALLENGE";
        private const float EntryWidth = 60f; // 1080p px: the icon and a count of two digits
        private const float BossWidth = 52f;  // 1080p px: the word BOSS

        private readonly HudFrame _frame;
        private IReadOnlyList<WaveGroup> _mix; // the mix the counts and glyphs below were made for
        private string[] _counts;
        private ClayGlyph[] _glyphs;
        private UnitLegend _legend;
        private (ChallengeKind Kind, int Bonus, float Seconds) _challenge; // what the two challenge lines below say
        private string _bonus, _goal;

        /// <summary>Make the panel for <paramref name="frame"/>.</summary>
        public NextWaveSlot(HudFrame frame) => _frame = frame;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Enlist() => HudFrame.Register(frame => new NextWaveSlot(frame));

        /// <inheritdoc/>
        public HudZone Zone => HudZone.TopRightColumn;

        /// <inheritdoc/>
        public int Order => SlotOrder;

        /// <inheritdoc/>
        public bool Collapsible => false;

        /// <inheritdoc/>
        public HudFold Fold => HudFold.Auto;

        private WaveDefinition Next => _frame != null && _frame.Director != null ? _frame.Director.NextWaveDefinition : null;

        /// <summary>The phases, modes and end screens the panel belongs to: Siege Build.</summary>
        public bool InState(HudContext context) =>
            context.Mode == GameMode.Siege && context.Phase == GamePhase.Build && !context.EndScreenUp;

        /// <inheritdoc/>
        public bool Visible(HudContext context) => InState(context) && Next != null;

        /// <summary>A challenge in words, for this panel and the Review report (story 085).</summary>
        public static string GoalText(ChallengeKind kind, float killSeconds)
        {
            switch (kind)
            {
                case ChallengeKind.LoseNoTower: return "Lose no tower";
                case ChallengeKind.LoseNoHouse: return "Lose no house";
                default: return "Kill every enemy within " + killSeconds.ToString("0.#", CultureInfo.InvariantCulture) + " s";
            }
        }

        /// <inheritdoc/>
        public float Height(float width, HudContext context)
        {
            int perRow = PerRow(width);
            int rows = (Next.Mix.Count + perRow - 1) / perRow;
            float height = ClayUi.S(ClayUi.Tuning.Pad) * 2f + ClayUi.S(ClayUi.Tuning.BodyLine) +
                           rows * (ClayUi.S(ClayUi.Tuning.IconSize) + ClayUi.S(ClayUi.Tuning.Gap));
            if (_frame.Director.NextChallenge.HasValue)
                height += ClayUi.S(ClayUi.Tuning.Gap) + ClayUi.S(ClayUi.Tuning.BodyLine) * 2f;
            return height;
        }

        /// <inheritdoc/>
        public float CollapsedHeight(float width, HudContext context) => Height(width, context);

        /// <inheritdoc/>
        public void HitRects(Rect rect, HudContext context, bool collapsed, List<Rect> into) => into.Add(rect);

        /// <inheritdoc/>
        public void Tick(HudContext context) { }

        /// <inheritdoc/>
        public void Draw(Rect rect, HudContext context, bool collapsed)
        {
            WaveDefinition wave = Next;
            if (!ReferenceEquals(wave.Mix, _mix)) Read(wave.Mix);
            ClayUi ui = _frame.Ui;
            float pad = ClayUi.S(ClayUi.Tuning.Pad), gap = ClayUi.S(ClayUi.Tuning.Gap), icon = ClayUi.S(ClayUi.Tuning.IconSize);
            ui.Tile(rect, ClayUi.Tuning.GlazeCream);

            var title = new Rect(rect.x + pad, rect.y + pad, rect.width - pad * 2f, ClayUi.S(ClayUi.Tuning.BodyLine));
            ui.Label(title, Title, ClayText.Strong, ClayUi.Tuning.KilnInk);
            if (wave.IsBoss)
            {
                var word = new Rect(title.xMax - ClayUi.S(BossWidth), title.y, ClayUi.S(BossWidth), title.height);
                ui.Icon(new Rect(word.x - gap - icon, title.y + (title.height - icon) * 0.5f, icon, icon), ClayIcon.Boss,
                    ClayUi.Tuning.FiredTerracotta);
                ui.Label(word, Boss, ClayText.Strong, ClayUi.Tuning.KilnInk, TextAnchor.MiddleRight);
            }

            int perRow = PerRow(rect.width);
            float entry = ClayUi.S(EntryWidth);
            for (int i = 0; i < _mix.Count; i++)
            {
                var stamp = new Rect(title.x + i % perRow * (entry + gap), title.yMax + gap + i / perRow * (icon + gap), icon, icon);
                ui.Glyph(stamp, _glyphs[i]);
                ui.Label(new Rect(stamp.xMax + gap * 0.5f, stamp.y, entry - icon - gap * 0.5f, icon), _counts[i], ClayText.Strong,
                    ClayUi.Tuning.KilnInk);
                if (stamp.Contains(Event.current.mousePosition)) ui.FocusRing(stamp);
                if (GUI.Button(stamp, GUIContent.none, GUIStyle.none) && _legend != null) _legend.Open(_mix[i].Type);
            }

            if (!(_frame.Director.NextChallenge is ChallengeKind kind)) return;
            EconomySettings economy = _frame.Director.Ledger.Economy;
            var shown = (kind, economy.ChallengeBonus, economy.ChallengeKillSeconds);
            if (_goal == null || shown != _challenge)
            {
                _challenge = shown;
                _bonus = "+" + economy.ChallengeBonus.ToString(CultureInfo.InvariantCulture) + " credits";
                _goal = GoalText(kind, economy.ChallengeKillSeconds);
            }
            float line = ClayUi.S(ClayUi.Tuning.BodyLine);
            float y = title.yMax + (_mix.Count + perRow - 1) / perRow * (icon + gap) + gap;
            ui.Icon(new Rect(title.x, y + (line - icon) * 0.5f, icon, icon), ClayIcon.Challenge, ClayUi.Tuning.EmberGold);
            var head = new Rect(title.x + icon + gap, y, title.width - icon - gap, line);
            ui.Label(head, Challenge, ClayText.Strong, ClayUi.Tuning.KilnInk);
            ui.Label(head, _bonus, ClayText.Strong, ClayUi.Tuning.KilnInk, TextAnchor.MiddleRight);
            ui.Label(new Rect(head.x, head.yMax, head.width, line), _goal, ClayText.Body, ClayUi.Tuning.KilnInk);
        }

        private static int PerRow(float width)
        {
            float gap = ClayUi.S(ClayUi.Tuning.Gap);
            float inner = width - ClayUi.S(ClayUi.Tuning.Pad) * 2f;
            return Mathf.Max(1, Mathf.FloorToInt((inner + gap) / (ClayUi.S(EntryWidth) + gap)));
        }

        // The counts and unit icons of a new mix, made once so drawing allocates nothing for them.
        private void Read(IReadOnlyList<WaveGroup> mix)
        {
            _mix = mix;
            _counts = new string[mix.Count];
            _glyphs = new ClayGlyph[mix.Count];
            if (_legend == null) _legend = Object.FindFirstObjectByType<UnitLegend>();
            for (int i = 0; i < mix.Count; i++)
            {
                _counts[i] = mix[i].Count.ToString(CultureInfo.InvariantCulture);
                // The legend's own icon. A scene without a legend gets a plain letter stamp.
                if (_legend == null || !_legend.TryGetGlyph(mix[i].Type, out _glyphs[i]))
                    _glyphs[i] = ClayGlyph.Letter(char.ToUpperInvariant(mix[i].Type[0]), ClayUi.Tuning.SiegeIndigo);
            }
        }
    }
}
