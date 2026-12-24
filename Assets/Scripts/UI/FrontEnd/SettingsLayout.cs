using UnityEngine;

namespace CastleArchitect.UI
{
    /// <summary>
    /// Where everything of the Settings modal sits for a screen size and UI scale (story 062, AC-2): a 640 px modal at
    /// 1080p, centred, with the title, the three group headings, one row per setting, the ambient occlusion help line, the
    /// reserved colourblind slot (not drawn) and the Restore defaults / Back row. Recomputed on every pass, so the modal
    /// re-lays itself out the moment UI scale changes. When it would not fit the screen, the row heights and gaps shrink
    /// (never below the body text's height); text sizes never change, and never go under 16 px. Pure, so tests compute it
    /// for any screen.
    /// </summary>
    public sealed class SettingsLayout
    {
        /// <summary>Modal width at 1080p and 100 %.</summary>
        public const float Width = 640f;

        /// <summary>Height of a setting row at 1080p and 100 %.</summary>
        public const float RowHeight = 44f;

        /// <summary>Width of the control column (steppers, the Show again button) at 1080p and 100 %.</summary>
        public const float ControlWidth = 280f;

        private readonly Rect[] _rows = new Rect[SettingsRows.Order.Length];
        private readonly Rect[] _labels = new Rect[SettingsRows.Order.Length];

        /// <summary>The modal's home rect (before its slide-in).</summary>
        public Rect Panel { get; private set; }

        /// <summary>The title row.</summary>
        public Rect Title { get; private set; }

        /// <summary>The Display, Camera and Comfort headings.</summary>
        public Rect DisplayHeading { get; private set; }

        /// <inheritdoc cref="DisplayHeading"/>
        public Rect CameraHeading { get; private set; }

        /// <inheritdoc cref="DisplayHeading"/>
        public Rect ComfortHeading { get; private set; }

        /// <summary>The help line under the ambient occlusion row.</summary>
        public Rect AmbientOcclusionHelp { get; private set; }

        /// <summary>The colourblind row's slot: kept so that row lands later without moving the rest. Not drawn.</summary>
        public Rect ColourblindSlot { get; private set; }

        /// <summary>The layout scale (<see cref="ClayUi.ScaleFor"/>).</summary>
        public float Scale { get; private set; }

        /// <summary>1 when everything fits at full size; below 1 when row heights and gaps were shrunk to fit.</summary>
        public float Fit { get; private set; }

        /// <summary>The smallest text size drawn (the help line's), in pixels.</summary>
        public int SmallestFontPx { get; private set; }

        /// <summary>The height of a setting row as laid out.</summary>
        public float RowPx { get; private set; }

        /// <summary>The control rect of a row: the stepper, the whole toggle row, or the button.</summary>
        public Rect Row(SettingsRow row) => _rows[(int)row];

        /// <summary>The label rect of a stepper row (left of its stepper); empty for the others.</summary>
        public Rect Label(SettingsRow row) => _labels[(int)row];

        /// <summary>Lay the modal out on a screen of <paramref name="screenWidth"/> × <paramref name="screenHeight"/> at a player UI scale.</summary>
        public static SettingsLayout For(float screenWidth, float screenHeight, float userScale)
        {
            var layout = new SettingsLayout();
            layout.Build(screenWidth, screenHeight, userScale);
            return layout;
        }

        private void Build(float screenWidth, float screenHeight, float userScale)
        {
            float s = ClayUi.ScaleFor(screenHeight, userScale);
            Scale = s;
            SmallestFontPx = ClayUi.FontPxFor(ClayUi.Tuning.SmallPx, screenHeight, userScale);
            float pad = ClayUi.Tuning.Pad * s, line = ClayUi.Tuning.BodyLine * s, title = ClayUi.Tuning.TitleRowHeight * s;
            float margin = pad;

            // Fixed: text lines and the padding. Flexible: the rows, the button row and the gaps.
            const int settingRows = 8; // UI scale, AO, orbit, zoom, reduce motion, hints, Show again, colourblind slot
            const int gaps = 10;
            float fixedHeight = pad * 2f + title + line * 4f; // three headings and the help line
            float flexHeight = (settingRows * RowHeight + ClayUi.Tuning.ButtonHeight + gaps * ClayUi.Tuning.Gap) * s;
            float available = screenHeight - margin * 2f;
            Fit = flexHeight > 0f ? Mathf.Clamp01((available - fixedHeight) / flexHeight) : 1f;
            float minRow = ClayUi.FontPxFor(18, screenHeight, userScale) * 1.5f;
            float row = Mathf.Max(RowHeight * s * Fit, minRow);
            float button = Mathf.Max(ClayUi.Tuning.ButtonHeight * s * Fit, minRow);
            float gap = ClayUi.Tuning.Gap * s * Fit;
            RowPx = row;

            float width = Mathf.Min(Width * s, screenWidth - margin * 2f);
            float height = fixedHeight + settingRows * row + button + gaps * gap;
            float top = Mathf.Max(margin, (screenHeight - height) * 0.5f);
            Panel = new Rect((screenWidth - width) * 0.5f, top, width, height);

            float x = Panel.x + pad, inner = width - pad * 2f;
            float control = Mathf.Min(ControlWidth * s, inner * 0.55f);
            float controlX = x + inner - control;
            float y = Panel.y + pad;

            Title = new Rect(x, y, inner, title);
            y += title + gap;

            DisplayHeading = new Rect(x, y, inner, line);
            y += line;
            Stepper(SettingsRow.UiScale, x, controlX, control, y, row);
            y += row + gap;
            Stepper(SettingsRow.AmbientOcclusion, x, controlX, control, y, row);
            y += row;
            AmbientOcclusionHelp = new Rect(x, y, inner, line);
            y += line + gap;

            CameraHeading = new Rect(x, y, inner, line);
            y += line;
            Stepper(SettingsRow.OrbitSpeed, x, controlX, control, y, row);
            y += row + gap;
            Stepper(SettingsRow.ZoomSpeed, x, controlX, control, y, row);
            y += row + gap;

            ComfortHeading = new Rect(x, y, inner, line);
            y += line;
            // The toggle insets its label and switch by one gap: widen its row by that, so the label lines up with the
            // stepper labels and the switch with the steppers' right edge.
            float toggleInset = ClayUi.Tuning.Gap * s;
            _rows[(int)SettingsRow.ReduceMotion] = new Rect(x - toggleInset, y, inner + toggleInset * 2f, row);
            y += row + gap;
            _rows[(int)SettingsRow.Hints] = new Rect(x - toggleInset, y, inner + toggleInset * 2f, row);
            y += row + gap;
            _rows[(int)SettingsRow.ShowAgain] = new Rect(controlX, y, control, row);
            y += row + gap;
            ColourblindSlot = new Rect(x, y, inner, row);
            y += row + gap * 2f;

            float half = (inner - gap) * 0.5f;
            _rows[(int)SettingsRow.RestoreDefaults] = new Rect(x, y, half, button);
            _rows[(int)SettingsRow.Back] = new Rect(x + half + gap, y, half, button);
        }

        private void Stepper(SettingsRow row, float x, float controlX, float control, float y, float height)
        {
            _rows[(int)row] = new Rect(controlX, y, control, height);
            _labels[(int)row] = new Rect(x, y, controlX - x, height);
        }
    }
}
