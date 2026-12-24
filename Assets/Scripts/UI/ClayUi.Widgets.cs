using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace CastleArchitect.UI
{
    /// <summary>What a <see cref="ClayUi.Counter"/> returned: its value, and whether its icon was clicked.</summary>
    public readonly struct CounterResult
    {
        /// <summary>The value after this pass.</summary>
        public readonly int Value;
        /// <summary>True on the pass the icon was clicked (the caller opens the unit legend, story 066).</summary>
        public readonly bool IconClicked;

        /// <summary>A counter result.</summary>
        public CounterResult(int value, bool iconClicked)
        {
            Value = value;
            IconClicked = iconClicked;
        }
    }

    // Story 058: the widgets of the front-end screens and the per-mode HUDs (design/ux/front-end-screens.md,
    // "Component Inventory"). Every label is the caller's; no widget writes words of its own.
    public sealed partial class ClayUi
    {
        private sealed class CountState
        {
            public int From;
            public int To;
            public int Shown;
            public float Start;
            public float Seconds;
            public int LastFrame = -10;
        }

        private readonly Dictionary<string, CountState> _counts = new Dictionary<string, CountState>();
        private GUIStyle _fieldStyle;

        // ---- Stepper and counter ----------------------------------------------------------------------------------

        /// <summary>
        /// ◀ value ▶ in a Panel Shade tile, with an optional fill track. A click on an arrow moves one step, Shift five;
        /// <paramref name="focus"/> brings the focus list's Left/Right. The arrows grey out at the limits. Returns the new
        /// value, snapped onto the range's step grid. <paramref name="valueText"/> is the caller's text for the value.
        /// </summary>
        public float Stepper(Rect rect, string id, float value, StepperRange range, string valueText,
            FocusState focus = default, bool track = false)
        {
            value = SnapValue(value, range);
            bool atMin = AtMin(value, range), atMax = AtMax(value, range);
            Tile(rect, Tuning.PanelShade);
            float cell = Mathf.Min(rect.height, rect.width / 3f);
            var left = new Rect(rect.x, rect.y, cell, rect.height);
            var right = new Rect(rect.xMax - cell, rect.y, cell, rect.height);
            float arrow = S(Tuning.StepperArrowSize);
            Wedge(Centred(left, arrow, arrow), ClaySide.Left, atMin ? Tuning.InvalidGrey : Tuning.KilnInk);
            Wedge(Centred(right, arrow, arrow), ClaySide.Right, atMax ? Tuning.InvalidGrey : Tuning.KilnInk);

            var middle = new Rect(left.xMax, rect.y, right.x - left.xMax, rect.height);
            if (track)
            {
                float height = S(Tuning.TrackHeight);
                var bar = new Rect(middle.x, middle.yMax - S(Tuning.Gap) - height, middle.width, height);
                FillRect(bar, Tuning.GlazeCream);
                float span = range.Max - range.Min;
                float fraction = span > 0f ? (value - range.Min) / span : 1f;
                FillRect(new Rect(bar.x, bar.y, bar.width * fraction, bar.height), Tuning.FiredTerracotta);
                middle.height -= height + S(Tuning.Gap);
            }
            Label(middle, valueText, ClayText.Body, Tuning.KilnInk, TextAnchor.MiddleCenter);
            if (focus.Focused) FocusRing(rect);

            int steps = focus.Steps;
            bool shift = Event.current.shift;
            if (!atMin && HitArea(left)) steps = PressSteps(-1, shift);
            if (!atMax && HitArea(right)) steps = PressSteps(1, shift);
            return steps != 0 ? StepValue(value, steps, range) : value;
        }

        /// <summary>
        /// One row: an icon and a name on the left, an integer stepper on the right (Sandbox attack setup, story 078).
        /// Clicking the icon raises <see cref="CounterResult.IconClicked"/>. <paramref name="valueText"/> null writes the
        /// number.
        /// </summary>
        public CounterResult Counter(Rect rect, string id, ClayGlyph glyph, string name, int value, int min, int max,
            string valueText = null, FocusState focus = default)
        {
            float inset = S(Tuning.Gap);
            float icon = S(Tuning.IconSize);
            var iconRect = new Rect(rect.x + inset, rect.y + (rect.height - icon) * 0.5f, icon, icon);
            Glyph(iconRect, glyph);
            if (iconRect.Contains(Event.current.mousePosition)) FocusRing(iconRect);

            float stepperWidth = Mathf.Min(S(Tuning.CounterStepperWidth), rect.width * 0.5f);
            var stepRect = new Rect(rect.xMax - stepperWidth, rect.y, stepperWidth, rect.height);
            float nameX = iconRect.xMax + inset;
            Label(new Rect(nameX, rect.y, stepRect.x - inset - nameX, rect.height), name, ClayText.Body, Tuning.KilnInk);

            string text = valueText ?? value.ToString(CultureInfo.InvariantCulture);
            float next = Stepper(stepRect, id, value, new StepperRange(min, max, 1f), text,
                new FocusState(false, false, focus.Steps));
            if (focus.Focused) FocusRing(rect);
            bool clicked = HitArea(iconRect);
            return new CounterResult(Mathf.RoundToInt(next), clicked);
        }

        // ---- Toggle and choice chip -------------------------------------------------------------------------------

        /// <summary>
        /// A labelled switch whose state is also written (<paramref name="onText"/> or <paramref name="offText"/>), never
        /// shown by colour alone. A click or Enter flips it; Left turns it off and Right on. Returns the new state.
        /// </summary>
        public bool Toggle(Rect rect, string id, string label, bool on, string onText, string offText,
            FocusState focus = default)
        {
            float inset = S(Tuning.Gap);
            float switchWidth = S(Tuning.ToggleWidth), switchHeight = S(Tuning.ToggleHeight);
            float stateWidth = Mathf.Max(Measure(onText, ClayText.Strong), Measure(offText, ClayText.Strong));
            var track = new Rect(rect.xMax - inset - switchWidth, rect.y + (rect.height - switchHeight) * 0.5f,
                switchWidth, switchHeight);
            var stateRect = new Rect(track.x - inset - stateWidth, rect.y, stateWidth, rect.height);
            Label(new Rect(rect.x + inset, rect.y, stateRect.x - rect.x - inset * 2f, rect.height), label,
                ClayText.Body, Tuning.KilnInk);
            Label(stateRect, on ? onText : offText, ClayText.Strong, Tuning.KilnInk, TextAnchor.MiddleRight);

            Tile(track, on ? Tuning.FiredTerracotta : Tuning.InnerLine);
            float knobInset = S(Tuning.ToggleKnobInset);
            float knob = switchHeight - knobInset * 2f;
            float knobX = on ? track.xMax - knobInset - knob : track.x + knobInset;
            Tile(new Rect(knobX, track.y + knobInset, knob, knob), Tuning.Chalk);
            if (focus.Focused) FocusRing(rect);

            bool next = on;
            if (focus.Activated) next = !on;
            if (focus.Steps < 0) next = false;
            else if (focus.Steps > 0) next = true;
            if (HitArea(rect)) next = !on;
            return next;
        }

        /// <summary>
        /// A selectable chip for a multi-select set (Sandbox sides, story 078): when on it carries the arch frame (a Fired
        /// Terracotta outline and the arch stamp); the label is always written. Returns the new state.
        /// </summary>
        public bool ChoiceChip(Rect rect, string id, string label, bool on, FocusState focus = default)
        {
            Rect drawn = Squash(rect, id);
            Tile(drawn, on ? Tuning.GlazeCream : Tuning.PanelShade);
            if (on) Ring(drawn, Tuning.FiredTerracotta);
            float inset = S(Tuning.Gap);
            float icon = S(Tuning.IconSize);
            Icon(new Rect(drawn.x + inset, drawn.y + (drawn.height - icon) * 0.5f, icon, icon), ClayIcon.Selected,
                on ? Tuning.FiredTerracotta : Tuning.PanelShade);
            float textX = drawn.x + inset * 2f + icon;
            Label(new Rect(textX, drawn.y, drawn.xMax - inset - textX, drawn.height), label,
                on ? ClayText.Strong : ClayText.Body, Tuning.KilnInk);
            if (focus.Focused || rect.Contains(Event.current.mousePosition)) FocusRing(drawn);

            bool next = on;
            if (focus.Activated) next = !on;
            if (HitArea(rect)) next = !on;
            if (next != on) _pressedAt[id] = Time.unscaledTime;
            return next;
        }

        // ---- Text field -------------------------------------------------------------------------------------------

        /// <summary>
        /// A clay text field: a recessed Kiln Ink well with Chalk text and a Chalk caret. Characters the
        /// <paramref name="filter"/> refuses never enter, typed or pasted; <paramref name="maxLength"/> holds (0: none).
        /// <paramref name="placeholder"/> shows while it is empty and unfocused. Returns the new text.
        /// </summary>
        public string TextField(Rect rect, string id, string text, ClayTextFilter filter, int maxLength, string placeholder,
            FocusState focus = default)
        {
            Event current = Event.current;
            text = text ?? string.Empty;
            Tile(rect, Tuning.PanelShade);
            float inset = S(Tuning.FieldInset);
            var well = new Rect(rect.x + inset, rect.y + inset, rect.width - inset * 2f, rect.height - inset * 2f);
            Tile(well, Tuning.KilnInk);

            bool hasFocus = GUI.GetNameOfFocusedControl() == id;
            if (focus.Focused && !hasFocus) GUI.FocusControl(id);
            else if (focus.Managed && !focus.Focused && hasFocus) GUI.FocusControl(null); // the focus list moved on
            hasFocus = GUI.GetNameOfFocusedControl() == id;
            if (hasFocus && current.type == EventType.KeyDown && current.character != '\0' &&
                !char.IsControl(current.character) && !FilterAllows(current.character, filter))
                current.Use();

            GUIStyle style = FieldStyle(well);
            GUISettings settings = GUI.skin.settings;
            Color cursor = settings.cursorColor, selection = settings.selectionColor;
            float flash = settings.cursorFlashSpeed;
            settings.cursorColor = Tuning.Chalk;
            settings.selectionColor = Tuning.FiredTerracotta; // Chalk text on it passes AA
            settings.cursorFlashSpeed = ReduceMotion ? 0f : Tuning.CaretFlashSpeed;
            GUI.SetNextControlName(id);
            string raw = maxLength > 0 ? GUI.TextField(well, text, maxLength, style) : GUI.TextField(well, text, style);
            settings.cursorColor = cursor;
            settings.selectionColor = selection;
            settings.cursorFlashSpeed = flash;

            if (raw.Length == 0 && !hasFocus && !string.IsNullOrEmpty(placeholder))
                Label(new Rect(well.x + S(Tuning.Gap), well.y, well.width - S(Tuning.Gap) * 2f, well.height), placeholder,
                    ClayText.Small, Tuning.PanelShade);
            if (focus.Focused || hasFocus) FocusRing(rect);
            return FilterText(raw, filter, maxLength);
        }

        // ---- Card -------------------------------------------------------------------------------------------------

        /// <summary>
        /// A tall tile: icon, title, wrapped body (never cut), a footer tag and one button (reward picker, story 083).
        /// Size it with <see cref="CardHeight"/>. Returns true on the pass its button is clicked or Enter activates it.
        /// </summary>
        public bool Card(Rect rect, string id, ClayGlyph glyph, string title, string body, string tag, string buttonLabel,
            string buttonHint, FocusState focus = default)
        {
            Rect drawn = Squash(rect, id);
            Tile(drawn, Tuning.GlazeCream);
            float pad = S(Tuning.Pad), gap = S(Tuning.Gap);
            float width = drawn.width - pad * 2f;
            float y = drawn.y + pad;
            float icon = S(Tuning.CardIconSize);
            Glyph(new Rect(drawn.center.x - icon * 0.5f, y, icon, icon), glyph);
            y += icon + gap;
            float titleHeight = MeasureHeight(title, ClayText.Title, width);
            Label(new Rect(drawn.x + pad, y, width, titleHeight), title, ClayText.Title, Tuning.KilnInk,
                TextAnchor.UpperCenter, true);
            y += titleHeight + gap;
            float bodyHeight = MeasureHeight(body, ClayText.Body, width);
            Label(new Rect(drawn.x + pad, y, width, bodyHeight), body, ClayText.Body, Tuning.KilnInk,
                TextAnchor.UpperCenter, true);

            float buttonHeight = S(Tuning.ButtonHeight);
            var button = new Rect(drawn.x + pad, drawn.yMax - pad - buttonHeight, width, buttonHeight);
            if (!string.IsNullOrEmpty(tag))
            {
                float tagHeight = S(Tuning.TagHeight);
                float tagWidth = Measure(tag, ClayText.Small) + gap * 2f;
                var tagRect = new Rect(drawn.center.x - tagWidth * 0.5f, button.y - gap - tagHeight, tagWidth, tagHeight);
                Tile(tagRect, Tuning.PanelShade);
                Label(tagRect, tag, ClayText.Small, Tuning.KilnInk, TextAnchor.MiddleCenter);
            }
            string buttonId = id + ".button";
            bool pressed = Button(button, buttonId, buttonLabel, buttonHint, true);
            if (focus.Focused) FocusRing(drawn);
            if (focus.Activated)
            {
                pressed = true;
                _pressedAt[buttonId] = Time.unscaledTime;
            }
            return pressed;
        }

        /// <summary>The height a <see cref="Card"/> of <paramref name="width"/> needs so nothing is cut.</summary>
        public float CardHeight(float width, string title, string body, bool hasTag)
        {
            float pad = S(Tuning.Pad), gap = S(Tuning.Gap);
            float inner = width - pad * 2f;
            return pad + S(Tuning.CardIconSize) + gap + MeasureHeight(title, ClayText.Title, inner) + gap +
                MeasureHeight(body, ClayText.Body, inner) + gap + (hasTag ? S(Tuning.TagHeight) + gap : 0f) +
                S(Tuning.ButtonHeight) + pad;
        }

        // ---- Cost label -------------------------------------------------------------------------------------------

        /// <summary>
        /// A coin and an amount, in the variant <paramref name="cost"/> names. Unaffordable greys the coin, still writes
        /// the amount and adds the Refused X. <see cref="CostForm.Suffix"/> draws it as a small chip (inside a button).
        /// Drawn from the left of <paramref name="rect"/>, centred on its height; returns the width used.
        /// </summary>
        public float CostLabel(Rect rect, CostTag cost, CostForm form = CostForm.Inline)
        {
            string text = CostText(cost.Kind, cost.Amount, cost.Words);
            ClayText kind = form == CostForm.Suffix ? ClayText.Small : ClayText.Body;
            float icon = S(form == CostForm.Suffix ? Tuning.CostSuffixIconSize : Tuning.IconSize);
            float gap = S(Tuning.Gap) * 0.5f;
            float width = CostWidth(cost, form);
            float x = rect.x;
            if (form == CostForm.Suffix)
            {
                float height = S(Tuning.KeycapHeight);
                Tile(new Rect(rect.x, rect.y + (rect.height - height) * 0.5f, width, height), Tuning.PanelShade);
                x += gap;
            }
            Icon(new Rect(x, rect.y + (rect.height - icon) * 0.5f, icon, icon), ClayIcon.Coin, CostCoinFill(cost.Kind));
            x += icon + gap;
            float textWidth = Measure(text, kind);
            Label(new Rect(x, rect.y, textWidth + 1f, rect.height), text, kind, Tuning.KilnInk);
            x += textWidth + gap;
            if (CostRefused(cost.Kind))
                Icon(new Rect(x, rect.y + (rect.height - icon) * 0.5f, icon, icon), ClayIcon.Refused, Tuning.InvalidGrey);
            return width;
        }

        /// <summary>The width <see cref="CostLabel"/> takes for <paramref name="cost"/>.</summary>
        public float CostWidth(CostTag cost, CostForm form = CostForm.Inline)
        {
            ClayText kind = form == CostForm.Suffix ? ClayText.Small : ClayText.Body;
            float icon = S(form == CostForm.Suffix ? Tuning.CostSuffixIconSize : Tuning.IconSize);
            float gap = S(Tuning.Gap) * 0.5f;
            float width = icon + gap + Measure(CostText(cost.Kind, cost.Amount, cost.Words), kind);
            if (CostRefused(cost.Kind)) width += gap + icon;
            if (form == CostForm.Suffix) width += gap * 2f;
            return width;
        }

        // ---- Pips, keys, scrim ------------------------------------------------------------------------------------

        /// <summary>Three circles, the first <paramref name="value"/> filled (a rough 0 to 3 scale, unit legend 066).</summary>
        public void PipScale(Rect rect, int value)
        {
            int filled = PipFill(value);
            float size = rect.height;
            float gap = S(Tuning.PipGap);
            for (int i = 0; i < Tuning.PipCount; i++)
                Icon(new Rect(rect.x + i * (size + gap), rect.y, size, size), ClayIcon.Info,
                    i < filled ? Tuning.KilnInk : Tuning.GlazeCream);
        }

        /// <summary><paramref name="value"/> held inside 0 to <see cref="Tuning.PipCount"/>.</summary>
        public static int PipFill(int value) => Mathf.Clamp(value, 0, Tuning.PipCount);

        /// <summary>The width of a keycap for <paramref name="key"/>.</summary>
        public float KeycapWidth(string key) => Measure(key, ClayText.Small) + S(Tuning.Gap) * 2f;

        /// <summary>A keycap: a small Panel Shade tile with the key's name (the hint every button carries).</summary>
        public void Keycap(Rect rect, string key)
        {
            Tile(rect, Tuning.PanelShade);
            Label(rect, key, ClayText.Small, Tuning.KilnInk, TextAnchor.MiddleCenter);
        }

        /// <summary>A row of keycaps then a description (controls, hints).</summary>
        public void KeyRow(Rect rect, string description, params string[] keys)
        {
            float gap = S(Tuning.Gap);
            float height = S(Tuning.KeycapHeight);
            float x = rect.x;
            foreach (string key in keys)
            {
                float width = KeycapWidth(key);
                Keycap(new Rect(x, rect.y + (rect.height - height) * 0.5f, width, height), key);
                x += width + gap * 0.5f;
            }
            x += gap * 0.5f;
            Label(new Rect(x, rect.y, rect.xMax - x, rect.height), description, ClayText.Body, Tuning.KilnInk);
        }

        /// <summary>Kiln Ink over the whole screen at <paramref name="alpha"/> (Pause: <see cref="Tuning.PauseScrimAlpha"/>).</summary>
        public void Scrim(float alpha) => Scrim(new Rect(0f, 0f, Screen.width, Screen.height), alpha);

        /// <summary>Kiln Ink over <paramref name="rect"/> at <paramref name="alpha"/>.</summary>
        public void Scrim(Rect rect, float alpha)
        {
            Color ink = Tuning.KilnInk;
            ink.a = alpha;
            FillRect(rect, ink);
        }

        // ---- Callout and display number ---------------------------------------------------------------------------

        /// <summary>
        /// A hint tile: an info stamp and wrapped text, moved to stay on screen; with <paramref name="target"/>, a wedge
        /// on the side facing it points at it. Size it with <see cref="CalloutHeight"/>. Returns the rect drawn.
        /// </summary>
        public Rect Callout(Rect rect, string text, Rect? target = null)
        {
            Rect r = ClampOnScreen(rect, new Vector2(Screen.width, Screen.height), S(Tuning.Margin));
            if (target.HasValue)
            {
                float size = S(Tuning.WedgeSize);
                float edge = S(Tuning.Pad);
                Vector2 aim = target.Value.center;
                float x = Mathf.Clamp(aim.x - size * 0.5f, r.x + edge, r.xMax - edge - size);
                float y = Mathf.Clamp(aim.y - size * 0.5f, r.y + edge, r.yMax - edge - size);
                float tuck = size * Tuning.WedgeTuck;
                ClaySide side = FacingSide(r, target.Value);
                Rect wedge;
                switch (side)
                {
                    case ClaySide.Bottom: wedge = new Rect(x, r.yMax - tuck, size, size); break;
                    case ClaySide.Top: wedge = new Rect(x, r.y - size + tuck, size, size); break;
                    case ClaySide.Left: wedge = new Rect(r.x - size + tuck, y, size, size); break;
                    default: wedge = new Rect(r.xMax - tuck, y, size, size); break;
                }
                Wedge(wedge, side, Tuning.GlazeCream);
            }
            Tile(r, Tuning.GlazeCream);
            float pad = S(Tuning.Pad);
            float icon = S(Tuning.IconSize);
            Icon(new Rect(r.x + pad, r.y + pad, icon, icon), ClayIcon.Info, Tuning.PanelShade);
            float textX = r.x + pad + icon + S(Tuning.Gap);
            Label(new Rect(textX, r.y + pad, r.xMax - pad - textX, r.height - pad * 2f), text, ClayText.Body,
                Tuning.KilnInk, TextAnchor.UpperLeft, true);
            return r;
        }

        /// <summary>The height a <see cref="Callout"/> of <paramref name="width"/> needs for <paramref name="text"/>.</summary>
        public float CalloutHeight(float width, string text)
        {
            float pad = S(Tuning.Pad);
            float textWidth = width - pad * 2f - S(Tuning.IconSize) - S(Tuning.Gap);
            return pad * 2f + Mathf.Max(S(Tuning.IconSize), MeasureHeight(text, ClayText.Body, textWidth));
        }

        /// <summary>
        /// One large number (64 px at 1080p, end of run) that counts up from 0 over
        /// <see cref="Tuning.DisplayCountSeconds"/> when it first shows; Reduce motion snaps it.
        /// </summary>
        public void DisplayNumber(Rect rect, string id, int value, TextAnchor anchor = TextAnchor.MiddleCenter)
        {
            int shown = Counted(id, value, Tuning.DisplayCountSeconds, true);
            Label(rect, shown.ToString(CultureInfo.InvariantCulture), ClayText.Display, Tuning.KilnInk, anchor);
        }

        /// <summary>
        /// The number to show for a value that counts: a rise counts up over <paramref name="seconds"/>, a fall changes at
        /// once (the credits rule: income counts, a spend is instant). <paramref name="fromZero"/> counts up from 0 each
        /// time the number reappears. Reduce motion snaps. <paramref name="id"/> is unique per number.
        /// </summary>
        public int Counted(string id, int target, float seconds, bool fromZero = false)
        {
            float now = Time.unscaledTime;
            if (!_counts.TryGetValue(id, out CountState state))
            {
                state = new CountState { From = fromZero ? 0 : target, To = target, Start = now };
                _counts[id] = state;
            }
            else if (fromZero && Time.frameCount - state.LastFrame > 1)
            {
                state.From = 0;
                state.To = target;
                state.Start = now;
            }
            else if (target != state.To)
            {
                state.From = target > state.Shown ? state.Shown : target;
                state.To = target;
                state.Start = now;
            }
            state.Seconds = seconds;
            state.LastFrame = Time.frameCount;
            float t = ReduceMotion || seconds <= 0f ? 1f : (now - state.Start) / seconds;
            state.Shown = CountValue(state.From, state.To, t);
            return state.Shown;
        }

        // ---- Gallery holds (UiGalleryStage): freeze a tween part-way so a still shows it ------------------------------

        internal void HoldPress(string id, float fraction) =>
            _pressedAt[id] = Time.unscaledTime - Tuning.PressSeconds * fraction;

        internal void HoldSlide(string slot, float fraction)
        {
            if (_slides.TryGetValue(slot, out SlideState state)) state.Start = Time.unscaledTime - Tuning.SlideSeconds * fraction;
        }

        internal void HoldCount(string id, float fraction)
        {
            if (_counts.TryGetValue(id, out CountState state)) state.Start = Time.unscaledTime - state.Seconds * fraction;
        }

        // ---- Helpers ----------------------------------------------------------------------------------------------

        /// <summary>Height in pixels of <paramref name="text"/> wrapped to <paramref name="width"/>.</summary>
        public float MeasureHeight(string text, ClayText kind, float width) =>
            Style(kind, Color.black, TextAnchor.UpperLeft, true).CalcHeight(new GUIContent(text), width);

        private static bool HitArea(Rect rect) => GUI.Button(rect, GUIContent.none, GUIStyle.none);

        private static Rect Centred(Rect rect, float width, float height) =>
            new Rect(rect.center.x - width * 0.5f, rect.center.y - height * 0.5f, width, height);

        private static void FillRect(Rect rect, Color color)
        {
            if (Event.current.type != EventType.Repaint) return;
            Color previous = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = previous;
        }

        private void Ring(Rect rect, Color color)
        {
            if (Event.current.type != EventType.Repaint) return;
            Color previous = GUI.color;
            GUI.color = color;
            _ringStyle.Draw(rect, false, false, false, false);
            GUI.color = previous;
        }

        private GUIStyle FieldStyle(Rect well)
        {
            if (_fieldStyle == null)
            {
                _fieldStyle = new GUIStyle(GUI.skin.textField);
                foreach (GUIStyleState state in new[] { _fieldStyle.normal, _fieldStyle.hover, _fieldStyle.focused,
                    _fieldStyle.active, _fieldStyle.onNormal, _fieldStyle.onHover, _fieldStyle.onFocused, _fieldStyle.onActive })
                {
                    state.background = null;
                    state.textColor = Tuning.Chalk;
                }
                _fieldStyle.alignment = TextAnchor.MiddleLeft;
                _fieldStyle.clipping = TextClipping.Clip;
                _fieldStyle.border = new RectOffset();
                _fieldStyle.margin = new RectOffset();
            }
            int padding = Mathf.RoundToInt(S(Tuning.Gap));
            _fieldStyle.padding = new RectOffset(padding, padding, 0, 0);
            _fieldStyle.font = _bodyFont;
            _fieldStyle.fontSize = FontPx(Tuning.BodyPx);
            return _fieldStyle;
        }
    }
}
