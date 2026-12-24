using System.Globalization;

namespace CastleArchitect.UI
{
    /// <summary>
    /// The unit legend's own strings (story 066; UX spec <c>front-end-screens.md</c>, "Strings": Units · Speed · Health ·
    /// Attacks: {text} · Back). Unit names and descriptions are data, in <c>UnitLegend.json</c>. Kept in one class per
    /// surface until a localization system exists.
    /// </summary>
    public static class UnitLegendStrings
    {
        /// <summary>The modal's title.</summary>
        public const string Title = "Units";
        /// <summary>The speed scale's label.</summary>
        public const string Speed = "Speed";
        /// <summary>The health scale's label.</summary>
        public const string Health = "Health";
        /// <summary>The Back button.</summary>
        public const string Back = "Back";
        /// <summary>The Back button's keycap.</summary>
        public const string BackKey = "Esc";

        private const string AttacksLine = "Attacks: {0}";

        /// <summary>"Attacks: {text}".</summary>
        public static string Attacks(string text) => string.Format(CultureInfo.InvariantCulture, AttacksLine, text);
    }
}
