using System.Collections.Generic;
using CastleArchitect.Mode;
using CastleArchitect.Siege;
using UnityEngine;

namespace CastleArchitect.UI
{
    /// <summary>
    /// Active rewards list (UX spec "Siege HUD", bottom-left, story 083): "Rewards (n)" and one row for each reward held, with its
    /// name, how many times it was taken, and "run" or the waves it has left. Folds from its header; the spec hides it while no
    /// reward is active. Siege, every phase. It starts collapsed when it would reach the help panel (the frame's
    /// <see cref="HudFold.Auto"/>); a click on the header keeps it open or closed from then on.
    /// </summary>
    public sealed class RewardsListSlot : IHudSlot
    {
        /// <summary>The slot's place: the bottom of the bottom-left list.</summary>
        public const int SlotOrder = 0;

        private readonly HudFrame _frame;
        private HudFold _fold = HudFold.Auto;

        /// <summary>Make the list for <paramref name="frame"/>.</summary>
        public RewardsListSlot(HudFrame frame) => _frame = frame;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Enlist() => HudFrame.Register(frame => new RewardsListSlot(frame));

        /// <inheritdoc/>
        public HudZone Zone => HudZone.BottomLeft;

        /// <inheritdoc/>
        public int Order => SlotOrder;

        /// <inheritdoc/>
        public bool Collapsible => true;

        /// <inheritdoc/>
        public HudFold Fold => _fold;

        private RunRewards Rewards => _frame != null && _frame.Director != null ? _frame.Director.Rewards : null;

        /// <summary>The row's right-hand text: "run" for a reward that lasts the run, else the waves it has left ("1 wave left").</summary>
        public static string DurationText(ActiveReward reward) =>
            !reward.Def.Timed ? "run" : reward.WavesLeft + (reward.WavesLeft == 1 ? " wave left" : " waves left");

        /// <summary>The row's name: the reward's, with "×n" once it was taken more than once.</summary>
        public static string NameText(ActiveReward reward) =>
            reward.Stacks > 1 ? reward.Def.Name + " ×" + reward.Stacks : reward.Def.Name;

        /// <inheritdoc/>
        public bool Visible(HudContext context) =>
            context.Mode == GameMode.Siege && !context.EndScreenUp && Rewards != null && Rewards.Active.Count > 0;

        /// <inheritdoc/>
        public float Height(float width, HudContext context) =>
            HeaderHeight + Rewards.Active.Count * ClayUi.S(ClayUi.Tuning.SmallLine) + ClayUi.S(ClayUi.Tuning.Pad);

        /// <inheritdoc/>
        public float CollapsedHeight(float width, HudContext context) => HeaderHeight;

        /// <inheritdoc/>
        public void HitRects(Rect rect, HudContext context, bool collapsed, List<Rect> into) => into.Add(rect);

        /// <inheritdoc/>
        public void Tick(HudContext context) { }

        /// <inheritdoc/>
        public void Draw(Rect rect, HudContext context, bool collapsed)
        {
            ClayUi ui = _frame.Ui;
            float pad = ClayUi.S(ClayUi.Tuning.Pad), gap = ClayUi.S(ClayUi.Tuning.Gap);
            ui.Tile(rect, ClayUi.Tuning.GlazeCream);

            var header = new Rect(rect.x, rect.y, rect.width, HeaderHeight);
            Event current = Event.current;
            if (current != null && current.type == EventType.MouseDown && current.button == 0 && header.Contains(current.mousePosition))
            {
                _fold = collapsed ? HudFold.Open : HudFold.Closed;
                current.Use();
            }
            ui.Label(new Rect(header.x + pad, header.y, header.width - pad * 3f, header.height),
                "Rewards (" + Rewards.Active.Count + ")", ClayText.Strong, ClayUi.Tuning.KilnInk);
            ui.Label(new Rect(header.xMax - pad * 2f, header.y, pad, header.height), collapsed ? "+" : "-", ClayText.Strong,
                ClayUi.Tuning.KilnInk, TextAnchor.MiddleCenter);
            if (collapsed) return;

            float line = ClayUi.S(ClayUi.Tuning.SmallLine);
            float y = header.yMax;
            float duration = 0f;
            foreach (ActiveReward reward in Rewards.Active) duration = Mathf.Max(duration, ui.Measure(DurationText(reward), ClayText.Small));
            foreach (ActiveReward reward in Rewards.Active)
            {
                float icon = ClayUi.S(ClayUi.Tuning.StatsIconSize);
                ui.Icon(new Rect(rect.x + pad, y + (line - icon) * 0.5f, icon, icon), ClayIcon.Selected, ClayUi.Tuning.FiredTerracotta);
                float textX = rect.x + pad + icon + gap;
                ui.Label(new Rect(textX, y, rect.xMax - pad - duration - gap - textX, line), NameText(reward), ClayText.Small,
                    ClayUi.Tuning.KilnInk);
                ui.Label(new Rect(rect.xMax - pad - duration, y, duration, line), DurationText(reward), ClayText.Small,
                    ClayUi.Tuning.KilnInk, TextAnchor.MiddleRight);
                y += line;
            }
        }

        private static float HeaderHeight => ClayUi.S(ClayUi.Tuning.StatsHeaderHeight);
    }
}
