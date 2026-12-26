using System;
using System.Collections.Generic;
using CastleArchitect.Building;
using CastleArchitect.Mode;
using CastleArchitect.Siege;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CastleArchitect.UI
{
    /// <summary>
    /// Reward picker (UX spec "Reward picker", story 083): three cards, Reroll and Look at the castle, centred over the Review
    /// scene with no scrim. Siege Review, from the survived wave until a card is taken. The slot is given the centre's width, the
    /// room the help panel and the column leave; at UI scale 150 % on 1080p that is about 700 px, narrower than three 300 px cards
    /// scaled to 450, so the cards shrink to fit (<see cref="CardWidthFor"/>) and only the cards and buttons are hit rects.
    /// Keys: 1, 2 and 3 pick, R rerolls, Esc hides the picker to look at the castle (the phase panel's "Choose reward" brings it back).
    /// The keys wait while the Save/Load panel holds the keyboard (its name field), and Esc goes through the front end's Esc order
    /// (step 2, <see cref="EscTier.Picker"/>) when the scene has one, so one Esc never both hides the picker and opens Pause.
    /// Never decides anything itself: it asks <see cref="RewardOffer"/> to pick and reroll and draws what is left.
    /// </summary>
    public sealed class RewardPickerSlot : IHudSlot
    {
        /// <summary>The slot's place in the centre group.</summary>
        public const int SlotOrder = 0;

        /// <summary>The card width at 1080p and UI scale 100 %, before it shrinks to fit (UX spec: 300 × 360).</summary>
        public const float DesignCardWidth = 300f;

        private const float DesignCardHeight = 360f;
        private const float RerollWidth = 300f;
        private const float LookWidth = 300f;
        private const string KeyHint = "123";

        private readonly HudFrame _frame;
        private float _lastHeight;
        private IDisposable _escStep; // the front end's Esc order hides the picker (story 060, step 2)
        private bool _escLooked;      // looked for the front end once

        /// <summary>Make the picker for <paramref name="frame"/>.</summary>
        public RewardPickerSlot(HudFrame frame) => _frame = frame;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Enlist() => HudFrame.Register(frame => new RewardPickerSlot(frame));

        /// <inheritdoc/>
        public HudZone Zone => HudZone.Centre;

        /// <inheritdoc/>
        public int Order => SlotOrder;

        /// <inheritdoc/>
        public bool Collapsible => false;

        /// <inheritdoc/>
        public HudFold Fold => HudFold.Auto;

        private SiegeDirector Director => _frame != null ? _frame.Director : null;

        private ClayUi Ui => _frame.Ui;

        /// <summary>
        /// The width of one card in a row of <paramref name="count"/> that must fit <paramref name="available"/> pixels with
        /// <paramref name="gap"/> between them: the design width (scaled) unless that would overflow. Pure; the tests call it.
        /// </summary>
        public static float CardWidthFor(float available, int count, float gap, float scaledDesignWidth) =>
            Mathf.Max(0f, Mathf.Min(scaledDesignWidth, (available - gap * Mathf.Max(0, count - 1)) / Mathf.Max(1, count)));

        /// <inheritdoc/>
        public bool Visible(HudContext context) =>
            context.Mode == GameMode.Siege && context.Phase == GamePhase.Review && !context.EndScreenUp &&
            Director != null && Director.RewardPending && !Director.PickerHidden;

        /// <inheritdoc/>
        public float Height(float width, HudContext context)
        {
            // The text is measured with IMGUI's styles, which are only there inside OnGUI; outside it the last height stands.
            if (Event.current == null) return _lastHeight > 0f ? _lastHeight : ClayUi.S(DesignCardHeight + ClayUi.Tuning.ButtonHeight);
            RewardOffer offer = Director.Offer;
            float gap = ClayUi.S(ClayUi.Tuning.Gap);
            float cardWidth = CardWidthFor(width, offer.Cards.Count, gap, ClayUi.S(DesignCardWidth));
            float cards = ClayUi.S(DesignCardHeight);
            foreach (RewardDef def in offer.Cards)
                cards = Mathf.Max(cards, Ui.CardHeight(cardWidth, def.Name, def.Describe(), true));
            _lastHeight = cards + gap + ClayUi.S(ClayUi.Tuning.ButtonHeight);
            return _lastHeight;
        }

        /// <inheritdoc/>
        public float CollapsedHeight(float width, HudContext context) => Height(width, context);

        /// <inheritdoc/>
        public void HitRects(Rect rect, HudContext context, bool collapsed, List<Rect> into)
        {
            Layout(rect, Director.Offer, out Rect[] cards, out Rect reroll, out Rect look);
            into.AddRange(cards);
            into.Add(reroll);
            into.Add(look);
        }

        /// <inheritdoc/>
        public void Tick(HudContext context)
        {
            RewardOffer offer = Director.Offer;
            Keyboard keyboard = Keyboard.current;
            if (offer == null || keyboard == null) return;
            RegisterEsc();
            // The Save/Load panel (story 027) holds the keyboard while open: 1, 2, 3 and R are letters in its name field there.
            if (SaveLoadPanel.IsOpen) return;
            if (keyboard.digit1Key.wasPressedThisFrame) Pick(0);
            else if (keyboard.digit2Key.wasPressedThisFrame) Pick(1);
            else if (keyboard.digit3Key.wasPressedThisFrame) Pick(2);
            else if (keyboard.rKey.wasPressedThisFrame && !keyboard.leftCtrlKey.isPressed && !keyboard.rightCtrlKey.isPressed) Reroll();
            else if (_escStep == null && keyboard.escapeKey.wasPressedThisFrame) Director.PickerHidden = true; // no front end: ours
        }

        // With a front end in the scene, Esc reaches the picker through its Esc order, which reads the key once a frame; the step is
        // open while the picker shows. The step lives as long as the scene: the frame, the slot and the root go with it.
        private void RegisterEsc()
        {
            if (_escLooked) return;
            _escLooked = true;
            FrontEndRoot root = UnityEngine.Object.FindFirstObjectByType<FrontEndRoot>();
            if (root == null || root.Esc == null) return;
            _escStep = root.Esc.Register("Reward picker", EscTier.Picker, () => _frame != null && Visible(_frame.Context),
                () => Director.PickerHidden = true);
        }

        /// <inheritdoc/>
        public void Draw(Rect rect, HudContext context, bool collapsed)
        {
            RewardOffer offer = Director.Offer;
            Layout(rect, offer, out Rect[] cards, out Rect reroll, out Rect look);
            ClayUi ui = Ui;
            string key = offer.Index + ":" + offer.RerollsDone;
            float rise = ClayUi.S(ClayUi.Tuning.Margin) * 4f;
            for (int i = 0; i < cards.Length; i++)
            {
                RewardDef def = offer.Cards[i];
                Rect card = ui.SlideIn("reward.card." + i, key, cards[i], new Vector2(0f, rise));
                ClayGlyph glyph = ClayGlyph.Letter(def.Name.Length > 0 ? def.Name[0] : '?', TintOf(def));
                if (ui.Card(card, "reward.card." + i, glyph, def.Name, def.Describe(), def.Tag, "Pick", (i + 1).ToString()))
                    Pick(i);
            }

            int price = offer.RerollPrice;
            bool affordable = Director.Ledger == null || Director.Ledger.Credits >= price;
            bool canReroll = offer.CanReroll;
            CostTag cost = new CostTag(price == 0 ? CostKind.Free : affordable ? CostKind.Price : CostKind.Unaffordable, price, Words);
            string label = !canReroll ? "No more rewards" : affordable ? "Reroll" : "Not enough credits";
            if (ui.Button(reroll, "reward.reroll", label, "R", false, canReroll && affordable, cost)) Reroll();
            if (ui.Button(look, "reward.look", "Look at the castle", "Esc", false)) Director.PickerHidden = true;
        }

        private static readonly CostWords Words = new CostWords("+{0} refund", "free", "no refund (faced a wave)");

        // The glyph's tint, by category, until the reward icons exist (UX spec: letter stamps as the fallback).
        private static Color TintOf(RewardDef def)
        {
            if (def.Timed) return ClayUi.Tuning.KilnCore;
            switch (def.Category)
            {
                case "Attack": return ClayUi.Tuning.FiredTerracotta;
                case "Defence": return ClayUi.Tuning.SiegeIndigo;
                default: return ClayUi.Tuning.EmberGold;
            }
        }

        private void Pick(int index) => Director.Offer?.Pick(index);

        private void Reroll() => Director.Offer?.TryReroll(Director.Ledger, out _);

        // Cards in a row, centred in the rect's width and shrunk to fit it; the two buttons side by side under them, centred too.
        private static void Layout(Rect rect, RewardOffer offer, out Rect[] cards, out Rect reroll, out Rect look)
        {
            float gap = ClayUi.S(ClayUi.Tuning.Gap);
            int count = offer.Cards.Count;
            float cardWidth = CardWidthFor(rect.width, count, gap, ClayUi.S(DesignCardWidth));
            float rowWidth = cardWidth * count + gap * Mathf.Max(0, count - 1);
            float buttonHeight = ClayUi.S(ClayUi.Tuning.ButtonHeight);
            float cardHeight = rect.height - gap - buttonHeight;
            cards = new Rect[count];
            float x = rect.center.x - rowWidth * 0.5f;
            for (int i = 0; i < count; i++)
            {
                cards[i] = new Rect(x, rect.y, cardWidth, cardHeight);
                x += cardWidth + gap;
            }
            float rerollWidth = Mathf.Min(ClayUi.S(RerollWidth), (rect.width - gap) * 0.5f);
            float lookWidth = Mathf.Min(ClayUi.S(LookWidth), (rect.width - gap) * 0.5f);
            float buttonsX = rect.center.x - (rerollWidth + gap + lookWidth) * 0.5f;
            reroll = new Rect(buttonsX, rect.yMax - buttonHeight, rerollWidth, buttonHeight);
            look = new Rect(buttonsX + rerollWidth + gap, rect.yMax - buttonHeight, lookWidth, buttonHeight);
        }
    }
}
