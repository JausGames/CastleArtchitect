using System.Globalization;
using System.Text;
using UnityEngine;

namespace CastleArchitect.UI
{
    /// <summary>The characters a <see cref="ClayUi.TextField"/> lets in (story 058).</summary>
    public enum ClayTextFilter
    {
        /// <summary>Any printable character.</summary>
        Any,
        /// <summary>ASCII digits 0 to 9 only (the run seed).</summary>
        Digits
    }

    /// <summary>The five ways a <see cref="ClayUi.CostLabel"/> shows a price (spec "Credits colour and icon").</summary>
    public enum CostKind
    {
        /// <summary>A price the player can pay: the amount.</summary>
        Price,
        /// <summary>Credits given back: "+N refund".</summary>
        Refund,
        /// <summary>Costs nothing.</summary>
        Free,
        /// <summary>Removing gives nothing back (the piece faced a wave).</summary>
        NoRefund,
        /// <summary>A price the player cannot pay: the amount still written, with the Refused X and Invalid Grey.</summary>
        Unaffordable
    }

    /// <summary>Where a cost is drawn: on its own (a hover note) or as a chip inside a button.</summary>
    public enum CostForm
    {
        /// <summary>Coin and text on the caller's tile.</summary>
        Inline,
        /// <summary>A small Panel Shade chip, so it reads on a Fired Terracotta button too.</summary>
        Suffix
    }

    /// <summary>A side of a rectangle; where a <see cref="ClayUi.Callout"/> wedge sits.</summary>
    public enum ClaySide
    {
        /// <summary>Top edge.</summary>
        Top,
        /// <summary>Bottom edge.</summary>
        Bottom,
        /// <summary>Left edge.</summary>
        Left,
        /// <summary>Right edge.</summary>
        Right
    }

    /// <summary>
    /// The words a <see cref="ClayUi.CostLabel"/> writes. The caller owns them (no localization system yet, spec
    /// "Localization Considerations"): the widget never writes English of its own.
    /// </summary>
    public sealed class CostWords
    {
        /// <summary>Format of a refund, with {0} for the amount, e.g. "+{0} refund".</summary>
        public readonly string RefundFormat;
        /// <summary>The word for no cost, e.g. "free".</summary>
        public readonly string Free;
        /// <summary>The words for no refund, e.g. "no refund (faced a wave)".</summary>
        public readonly string NoRefund;

        /// <summary>Words for the refund, free and no-refund variants.</summary>
        public CostWords(string refundFormat, string free, string noRefund)
        {
            RefundFormat = refundFormat;
            Free = free;
            NoRefund = noRefund;
        }
    }

    /// <summary>A price to draw: its variant, the amount and the caller's words.</summary>
    public readonly struct CostTag
    {
        /// <summary>The variant.</summary>
        public readonly CostKind Kind;
        /// <summary>The amount in credits (unused by Free and NoRefund).</summary>
        public readonly int Amount;
        /// <summary>The caller's words.</summary>
        public readonly CostWords Words;

        /// <summary>A price of <paramref name="amount"/> shown as <paramref name="kind"/>.</summary>
        public CostTag(CostKind kind, int amount, CostWords words)
        {
            Kind = kind;
            Amount = amount;
            Words = words;
        }
    }

    /// <summary>The range of a <see cref="ClayUi.Stepper"/>: lowest and highest value, and the step between them.</summary>
    public readonly struct StepperRange
    {
        /// <summary>Lowest value.</summary>
        public readonly float Min;
        /// <summary>Highest value.</summary>
        public readonly float Max;
        /// <summary>One step (Left/Right or a click); Shift moves <see cref="ClayUi.Tuning.ShiftSteps"/> steps.</summary>
        public readonly float Step;

        /// <summary>A range from <paramref name="min"/> to <paramref name="max"/> in steps of <paramref name="step"/>.</summary>
        public StepperRange(float min, float max, float step)
        {
            Min = min;
            Max = max;
            Step = step;
        }
    }

    public sealed partial class ClayUi
    {
        // ---- Scale and text size ----------------------------------------------------------------------------------

        /// <summary>The layout scale for a screen <paramref name="screenHeight"/> pixels high and a player multiplier.</summary>
        public static float ScaleFor(float screenHeight, float userScale) =>
            Mathf.Max(1f, screenHeight / 1080f) * ClampUserScale(userScale);

        /// <summary>
        /// The font size for a 1080p size on a screen <paramref name="screenHeight"/> high at a player multiplier, never
        /// below <see cref="Tuning.MinFontPx"/>.
        /// </summary>
        public static int FontPxFor(int size, float screenHeight, float userScale) =>
            Mathf.Max(Tuning.MinFontPx, Mathf.RoundToInt(size * screenHeight / 1080f * ClampUserScale(userScale)));

        /// <summary>A player multiplier held inside <see cref="Tuning.UserScaleMin"/> to <see cref="Tuning.UserScaleMax"/>.</summary>
        public static float ClampUserScale(float userScale) =>
            Mathf.Clamp(userScale, Tuning.UserScaleMin, Tuning.UserScaleMax);

        // ---- Stepper ----------------------------------------------------------------------------------------------

        /// <summary>
        /// <paramref name="value"/> moved by <paramref name="steps"/> steps, snapped onto the range's step grid (counted
        /// from its minimum) and held inside it.
        /// </summary>
        public static float StepValue(float value, int steps, StepperRange range) =>
            SnapValue(value + steps * range.Step, range);

        /// <summary><paramref name="value"/> snapped onto the step grid counted from the minimum, held inside the range.</summary>
        public static float SnapValue(float value, StepperRange range)
        {
            if (range.Step <= 0f) return Mathf.Clamp(value, range.Min, range.Max);
            float n = Mathf.Round((value - range.Min) / range.Step);
            return Mathf.Clamp(range.Min + n * range.Step, range.Min, range.Max);
        }

        /// <summary>The integer form of <see cref="StepValue(float,int,StepperRange)"/>.</summary>
        public static int StepValue(int value, int steps, int min, int max, int step = 1) =>
            Mathf.RoundToInt(StepValue(value, steps, new StepperRange(min, max, step)));

        /// <summary>True when <paramref name="value"/> sits on the range's minimum (◀ greys out).</summary>
        public static bool AtMin(float value, StepperRange range) => value <= range.Min + StepEpsilon(range);

        /// <summary>True when <paramref name="value"/> sits on the range's maximum (▶ greys out).</summary>
        public static bool AtMax(float value, StepperRange range) => value >= range.Max - StepEpsilon(range);

        /// <summary>Steps for one press: one, or <see cref="Tuning.ShiftSteps"/> with Shift, signed by direction.</summary>
        public static int PressSteps(int direction, bool shift) => direction * (shift ? Tuning.ShiftSteps : 1);

        private static float StepEpsilon(StepperRange range) => Mathf.Max(range.Step, 1e-3f) * 1e-3f;

        // ---- Text filter ------------------------------------------------------------------------------------------

        /// <summary>True when <paramref name="c"/> may enter a field with <paramref name="filter"/>.</summary>
        public static bool FilterAllows(char c, ClayTextFilter filter)
        {
            if (char.IsControl(c)) return false;
            return filter != ClayTextFilter.Digits || (c >= '0' && c <= '9');
        }

        /// <summary>
        /// <paramref name="text"/> with every character the filter refuses taken out, cut to <paramref name="maxLength"/>
        /// (0 or less: no limit). Pasted text goes through here, so refused characters never enter.
        /// </summary>
        public static string FilterText(string text, ClayTextFilter filter, int maxLength)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            var kept = new StringBuilder(text.Length);
            foreach (char c in text)
            {
                if (maxLength > 0 && kept.Length >= maxLength) break;
                if (FilterAllows(c, filter)) kept.Append(c);
            }
            return kept.ToString();
        }

        // ---- Cost label -------------------------------------------------------------------------------------------

        /// <summary>The text a cost label writes for <paramref name="kind"/>; Price and Unaffordable write the amount.</summary>
        public static string CostText(CostKind kind, int amount, CostWords words)
        {
            switch (kind)
            {
                case CostKind.Refund: return string.Format(CultureInfo.InvariantCulture, words.RefundFormat, amount);
                case CostKind.Free: return words.Free;
                case CostKind.NoRefund: return words.NoRefund;
                default: return amount.ToString(CultureInfo.InvariantCulture);
            }
        }

        /// <summary>True when the label carries the Refused X stamp (unaffordable: never colour alone).</summary>
        public static bool CostRefused(CostKind kind) => kind == CostKind.Unaffordable;

        /// <summary>The coin's fill: Invalid Grey when unaffordable, else Panel Shade.</summary>
        public static Color CostCoinFill(CostKind kind) =>
            kind == CostKind.Unaffordable ? Tuning.InvalidGrey : Tuning.PanelShade;

        // ---- Contrast ---------------------------------------------------------------------------------------------

        /// <summary>WCAG 2 relative luminance of an sRGB colour.</summary>
        public static float RelativeLuminance(Color color) =>
            0.2126f * Linear(color.r) + 0.7152f * Linear(color.g) + 0.0722f * Linear(color.b);

        /// <summary>WCAG 2 contrast ratio between two colours, 1 to 21.</summary>
        public static float ContrastRatio(Color a, Color b)
        {
            float la = RelativeLuminance(a), lb = RelativeLuminance(b);
            return (Mathf.Max(la, lb) + 0.05f) / (Mathf.Min(la, lb) + 0.05f);
        }

        /// <summary>
        /// The ink for a letter stamp on <paramref name="tint"/>: Kiln Ink or Chalk, whichever has the higher contrast.
        /// The letter is 24 px bold (WCAG large text), so AA asks 3:1, which one of the two always reaches.
        /// </summary>
        public static Color LetterInk(Color tint) =>
            ContrastRatio(Tuning.KilnInk, tint) >= ContrastRatio(Tuning.Chalk, tint) ? Tuning.KilnInk : Tuning.Chalk;

        private static float Linear(float channel) =>
            channel <= 0.04045f ? channel / 12.92f : Mathf.Pow((channel + 0.055f) / 1.055f, 2.4f);

        // ---- Counting and callouts ----------------------------------------------------------------------------------

        /// <summary>A count from <paramref name="from"/> to <paramref name="to"/> at time fraction <paramref name="t"/>, eased out.</summary>
        public static int CountValue(int from, int to, float t)
        {
            t = Mathf.Clamp01(t);
            float eased = 1f - (1f - t) * (1f - t);
            return Mathf.RoundToInt(Mathf.Lerp(from, to, eased));
        }

        /// <summary><paramref name="rect"/> moved, not resized, to stay <paramref name="margin"/> inside a screen of <paramref name="screen"/> size.</summary>
        public static Rect ClampOnScreen(Rect rect, Vector2 screen, float margin)
        {
            float x = Mathf.Clamp(rect.x, margin, Mathf.Max(margin, screen.x - margin - rect.width));
            float y = Mathf.Clamp(rect.y, margin, Mathf.Max(margin, screen.y - margin - rect.height));
            return new Rect(x, y, rect.width, rect.height);
        }

        /// <summary>The side of <paramref name="rect"/> that faces <paramref name="target"/>'s centre.</summary>
        public static ClaySide FacingSide(Rect rect, Rect target)
        {
            Vector2 c = target.center;
            if (c.y > rect.yMax) return ClaySide.Bottom;
            if (c.y < rect.yMin) return ClaySide.Top;
            return c.x < rect.center.x ? ClaySide.Left : ClaySide.Right;
        }
    }
}
