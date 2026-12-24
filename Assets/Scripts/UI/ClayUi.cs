using System;
using System.Collections.Generic;
using System.Text;
using CastleArchitect.Building;
using CastleArchitect.Siege;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CastleArchitect.UI
{
    /// <summary>The four stamp icon shapes of the UI grammar (art bible 3.5).</summary>
    public enum ClayIcon
    {
        /// <summary>Circle: status or information.</summary>
        Info,
        /// <summary>Rounded square: an action.</summary>
        Action,
        /// <summary>Downward wedge: a threat (echoes the enemy point).</summary>
        Threat,
        /// <summary>Arch frame: the selected or primary context (echoes the gate).</summary>
        Selected,
        /// <summary>X stamp: a refused placement (art bible 4.3, the non-colour backup for invalid; story 016).</summary>
        Refused,
        /// <summary>Coin: credits (a circle with an engraved ring; Panel Shade fill, Kiln Ink rim; story 058).</summary>
        Coin,
        /// <summary>Heavy wedge: a boss wave or unit (story 058).</summary>
        Boss,
        /// <summary>Star: a challenge (story 058).</summary>
        Challenge
    }

    /// <summary>The text hierarchy at 1080p: 32 / 24 / 18 / 16 px (art bible 7.1).</summary>
    public enum ClayText
    {
        /// <summary>32 px bold.</summary>
        Heading,
        /// <summary>24 px bold.</summary>
        Title,
        /// <summary>18 px medium.</summary>
        Body,
        /// <summary>18 px bold (buttons and emphasis).</summary>
        Strong,
        /// <summary>16 px medium (the minimum).</summary>
        Small,
        /// <summary>64 px bold: one large number (end of run; story 058, art direction to confirm).</summary>
        Display
    }

    /// <summary>
    /// Shared clay-tile drawing for the IMGUI HUDs (story 011, art bible 3.5, 4.5, 7.1 to 7.3): palette, one rounded tile
    /// texture drawn 9-sliced, stamp icons, scaled humanist text, buttons with a Chalk focus outline, and the two UI
    /// tweens (press squash, slide on). One instance per HUD; it owns its generated textures and must be disposed from
    /// the owner's OnDestroy. IMGUI only: every draw call belongs in OnGUI.
    /// The widgets of story 058 sit in ClayUi.Widgets.cs, the extra stamps and letter stamps in ClayUi.Icons.cs, and the
    /// pure logic the tests reach without IMGUI in ClayUi.Logic.cs.
    /// </summary>
    public sealed partial class ClayUi : IDisposable
    {
        /// <summary>Every tunable of the clay UI in one place: sizes in 1080p pixels, times in seconds.</summary>
        public static class Tuning
        {
            // Palette (art bible 4.5).
            public static readonly Color GlazeCream = Hex("F2E8D8");
            public static readonly Color KilnInk = Hex("2E2622");
            public static readonly Color FiredTerracotta = Hex("96523D");
            public static readonly Color PanelShade = Hex("D9CBB6");
            public static readonly Color Chalk = Hex("FFF6E5");
            // World meanings allowed in the UI (art bible 4.1, 4.5): enemy and wave counts, damage report, invalid.
            public static readonly Color SiegeIndigo = Hex("2E3A8F");
            public static readonly Color KilnCore = Hex("8C2A1C");
            public static readonly Color InnerLine = Hex("6B5E52");
            public static readonly Color InvalidGrey = Hex("8C8580");
            // Tower fire (art bible 4.1): used as an icon fill only, never as text (about 1.6:1 on cream).
            public static readonly Color EmberGold = Hex("FFB43C");

            // Text (art bible 7.1). Never below MinFontPx, at any resolution.
            public const int HeadingPx = 32;
            public const int TitlePx = 24;
            public const int BodyPx = 18;
            public const int SmallPx = 16;
            public const int DisplayPx = 64;
            public const int MinFontPx = 16;
            // The player's UI scale (story 058, set from Settings by story 059): a multiplier on Scale.
            public const float UserScaleMin = 1f;
            public const float UserScaleMax = 1.5f;
            public static readonly string[] HeadingFonts =
                { "Nunito", "Segoe UI", "Trebuchet MS", "Verdana", "Arial" };
            public static readonly string[] BodyFonts =
                { "Nunito Medium", "Nunito", "Segoe UI Semibold", "Segoe UI", "Trebuchet MS", "Verdana", "Arial" };

            // Layout.
            public const float Margin = 16f;
            public const float Pad = 16f;
            public const float Gap = 8f;
            public const float PanelWidth = 380f;
            public const float ModalWidth = 520f;
            public const float ButtonHeight = 48f;
            public const float ChipHeight = 40f;
            public const float KeycapHeight = 28f;
            public const float IconSize = 28f;
            public const float TitleRowHeight = 44f;
            public const float BodyLine = 26f;
            public const float SmallLine = 22f;

            // Castle stats panel (story 026), bottom-right. Sizes in 1080p pixels.
            public const float StatsWidth = 320f;
            public const float StatsIconSize = 20f;
            public const float StatsHeaderHeight = 40f;
            public const bool StatsStartsCollapsed = false;
            // Eight compass names of the board's own axes, from +X (east) counter-clockwise in 45 degree steps (+Y of the grid is north).
            public static readonly string[] StatsCompass =
                { "east", "north-east", "north", "north-west", "west", "south-west", "south", "south-east" };

            // Tile texture (pixels of the generated texture, not scaled).
            public const int TileTextureSize = 32;
            public const float TileRadius = 10f;
            public const int TileBorder = 12;
            public const float BevelWidth = 3f;
            public const float BevelShade = 0.16f;
            public const float RingThickness = 3f;
            public const float FocusKeylineOffset = 2f;
            public const float FocusOutset = 3f;

            // Icon textures.
            public const int IconTextureSize = 64;
            public const float IconStroke = 4f;

            // Motion (art bible 7.1). Nothing flashes faster than 3 Hz.
            public const float PressSeconds = 0.12f;
            public const float PressSquash = 0.06f;
            public const float SlideSeconds = 0.20f;
            public const float SlideOvershoot = 1.0f;
            public const float HoverPulseHz = 1f;
            public const float HoverPulseDepth = 0.15f;

            // Invalid placement ghost (art bible 4.3, story 016): InvalidGrey at this alpha, hatched with diagonal bands.
            public const float InvalidGhostAlpha = 0.5f;
            public const int HatchTextureSize = 32;
            public const float HatchBandFraction = 0.5f;
            public const float HatchGapAlpha = 0.25f;
            public const float HatchStripesPerFace = 3f;
            // X stamp: arm length and half-width in icon texture pixels, before the outline stroke.
            public const float RefusedArmHalfLength = 26f;
            public const float RefusedArmHalfWidth = 9f;
            // Coin stamp: the engraved ring inside the rim, in icon texture pixels.
            public const float CoinRingRadius = 16f;
            public const float CoinRingHalfWidth = 2f;

            // Story 058 widgets, in 1080p pixels.
            public const int ShiftSteps = 5;
            public const float StepperArrowSize = 18f;
            public const float TrackHeight = 6f;
            public const float CounterStepperWidth = 160f;
            public const float ToggleWidth = 56f;
            public const float ToggleHeight = 30f;
            public const float ToggleKnobInset = 4f;
            public const float FieldInset = 4f;
            public const float CardIconSize = 64f;
            public const float TagHeight = 28f;
            public const float CostSuffixIconSize = 20f;
            public const int PipCount = 3;
            public const float PipGap = 6f;
            public const float WedgeSize = 20f;
            public const float WedgeTuck = 0.3f;
            public const int WedgeTextureSize = 32;
            public const float LetterTitleMinSize = 40f;
            public const float PauseScrimAlpha = 0.4f;
            // Caret flashes per second; 1 Hz keeps it under the 3 Hz limit (art bible 7.1). Reduce motion: steady.
            public const float CaretFlashSpeed = 1f;
            // Count-ups (spec "Transitions & Animations"): end-of-run display number, credits income.
            public const float DisplayCountSeconds = 0.6f;
            public const float CreditsCountSeconds = 0.3f;

            /// <summary>
            /// Placeholder tints of the seven unit types (walker, runner, brute, ram, climber, sapper, archer), for letter
            /// stamps until the roster carries tints (story 071 data, used by 066). Each passes AA 4.5:1 with its ink.
            /// </summary>
            public static readonly Color[] PlaceholderUnitTints =
            {
                SiegeIndigo, Hex("3A5BC0"), Hex("5A2E78"), Hex("7A4E2C"), Hex("2F7A5C"), Hex("C99A30"), Hex("9C3B5A")
            };

            private static Color Hex(string hex)
            {
                ColorUtility.TryParseHtmlString("#" + hex, out Color color);
                return color;
            }
        }

        private sealed class SlideState
        {
            public string Key;
            public float Start;
            public int LastFrame;
        }

        /// <summary>When true all UI tweens snap to their end state (no motion setting exists in the game yet).</summary>
        public static bool ReduceMotion;

        private static readonly int IconKinds = Enum.GetValues(typeof(ClayIcon)).Length;
        private static float s_userScale = Tuning.UserScaleMin;

        private readonly Texture2D _tileTexture;
        private readonly Texture2D _ringTexture;
        private readonly Texture2D[] _iconOutline;
        private readonly Texture2D[] _iconFill;
        private readonly GUIStyle _tileStyle;
        private readonly GUIStyle _ringStyle;
        private readonly Font _headingFont;
        private readonly Font _bodyFont;
        private readonly GUIStyle _text = new GUIStyle();
        private readonly Dictionary<string, SlideState> _slides = new Dictionary<string, SlideState>();
        private readonly Dictionary<string, float> _pressedAt = new Dictionary<string, float>();
        private int _reportLost = -1;
        private int _reportBreaches = -1;
        private int _reportBridges = -1;
        private string _report;

        /// <summary>
        /// The player's UI scale, a multiplier on <see cref="Scale"/> held inside 1.0 to 1.5 (default 1.0; story 058,
        /// set from the settings file by story 059).
        /// </summary>
        public static float UserScale
        {
            get => s_userScale;
            set => s_userScale = ClampUserScale(value);
        }

        /// <summary>Screen scale for layout: 1 at or below 1080p, growing with resolution, times <see cref="UserScale"/>.</summary>
        public static float Scale => ScaleFor(Screen.height, UserScale);

        /// <summary>A 1080p layout size in screen pixels.</summary>
        public static float S(float size) => size * Scale;

        /// <summary>A 1080p font size scaled by <c>Screen.height / 1080</c> and <see cref="UserScale"/>, never below 16 px.</summary>
        public static int FontPx(int size) => FontPxFor(size, Screen.height, UserScale);

        /// <summary>Build the generated textures and resolve the fonts.</summary>
        public ClayUi()
        {
            _iconOutline = new Texture2D[IconKinds];
            _iconFill = new Texture2D[IconKinds];
            _tileTexture = BakeTile(false);
            _ringTexture = BakeTile(true);
            for (int i = 0; i < IconKinds; i++)
            {
                _iconOutline[i] = BakeIcon((ClayIcon)i, 0f);
                _iconFill[i] = BakeIcon((ClayIcon)i, Tuning.IconStroke);
            }
            var border = new RectOffset(Tuning.TileBorder, Tuning.TileBorder, Tuning.TileBorder, Tuning.TileBorder);
            _tileStyle = new GUIStyle { border = border };
            _tileStyle.normal.background = _tileTexture;
            _ringStyle = new GUIStyle { border = border };
            _ringStyle.normal.background = _ringTexture;
            _headingFont = FindFont(Tuning.HeadingFonts);
            _bodyFont = FindFont(Tuning.BodyFonts);
            BakeWedges();
        }

        /// <summary>Destroy every generated texture and font. Call from the owner's OnDestroy.</summary>
        public void Dispose()
        {
            Object.Destroy(_tileTexture);
            Object.Destroy(_ringTexture);
            for (int i = 0; i < IconKinds; i++)
            {
                Object.Destroy(_iconOutline[i]);
                Object.Destroy(_iconFill[i]);
            }
            if (_headingFont != null) Object.Destroy(_headingFont);
            if (_bodyFont != null && _bodyFont != _headingFont) Object.Destroy(_bodyFont);
            DisposeWedges();
        }

        // ---- Drawing -------------------------------------------------------------------------------------------

        /// <summary>An opaque rounded clay tile with a bevel inset.</summary>
        public void Tile(Rect rect, Color color)
        {
            if (Event.current.type != EventType.Repaint) return;
            Color previous = GUI.color;
            GUI.color = color;
            _tileStyle.Draw(rect, false, false, false, false);
            GUI.color = previous;
        }

        /// <summary>The focus and hover outline: a Chalk ring with a Kiln Ink keyline so it reads on cream as well.</summary>
        public void FocusRing(Rect rect)
        {
            if (Event.current.type != EventType.Repaint) return;
            Color previous = GUI.color;
            GUI.color = Tuning.KilnInk;
            _ringStyle.Draw(Outset(rect, Tuning.FocusOutset + Tuning.FocusKeylineOffset), false, false, false, false);
            GUI.color = Tuning.Chalk;
            _ringStyle.Draw(Outset(rect, Tuning.FocusOutset), false, false, false, false);
            GUI.color = previous;
        }

        /// <summary>A stamp icon: Kiln Ink outline around a silhouette filled with <paramref name="fill"/>.</summary>
        public void Icon(Rect rect, ClayIcon icon, Color fill)
        {
            if (Event.current.type != EventType.Repaint) return;
            Color previous = GUI.color;
            GUI.color = Tuning.KilnInk;
            GUI.DrawTexture(rect, _iconOutline[(int)icon], ScaleMode.StretchToFill, true);
            GUI.color = fill;
            GUI.DrawTexture(rect, _iconFill[(int)icon], ScaleMode.StretchToFill, true);
            GUI.color = previous;
        }

        /// <summary>Text in the clay font at the scaled size for <paramref name="kind"/>.</summary>
        public void Label(Rect rect, string text, ClayText kind, Color color,
            TextAnchor anchor = TextAnchor.MiddleLeft, bool wrap = false)
        {
            GUI.Label(rect, text, Style(kind, color, anchor, wrap));
        }

        /// <summary>Width in pixels of <paramref name="text"/> on one line.</summary>
        public float Measure(string text, ClayText kind) =>
            Style(kind, Color.black, TextAnchor.MiddleLeft, false).CalcSize(new GUIContent(text)).x;

        /// <summary>A status chip: Panel Shade tile, a stamp icon and text (colour, icon and number together).</summary>
        public void Chip(Rect rect, ClayIcon icon, Color iconColor, string text)
        {
            Tile(rect, Tuning.PanelShade);
            float inset = S(Tuning.Gap);
            float size = S(Tuning.IconSize);
            Icon(new Rect(rect.x + inset, rect.y + (rect.height - size) * 0.5f, size, size), icon, iconColor);
            float textX = rect.x + inset * 2f + size;
            Label(new Rect(textX, rect.y, rect.xMax - textX - inset, rect.height), text, ClayText.Body,
                Tuning.KilnInk);
        }

        /// <summary>
        /// A clay button with a keyboard hint keycap. Hover or keyboard focus draws the Chalk outline; a click squashes it
        /// for 120 ms. Returns true on the frame it is clicked. <paramref name="id"/> must be unique per button.
        /// </summary>
        public bool Button(Rect rect, string id, string label, string hint, bool primary) =>
            DrawButton(rect, id, label, hint, primary, true, null);

        /// <summary>
        /// A clay button that can be disabled (story 058): disabled, it draws a Panel Shade face with Inner Line text,
        /// takes no outline and no click.
        /// </summary>
        public bool Button(Rect rect, string id, string label, string hint, bool primary, bool enabled) =>
            DrawButton(rect, id, label, hint, primary, enabled, null);

        /// <summary>
        /// A clay button with a price chip before its keycap (story 058: Repair all, Reroll). The price is drawn in the
        /// <see cref="CostForm.Suffix"/> form, so it reads on a Fired Terracotta face too.
        /// </summary>
        public bool Button(Rect rect, string id, string label, string hint, bool primary, bool enabled, CostTag cost) =>
            DrawButton(rect, id, label, hint, primary, enabled, cost);

        private bool DrawButton(Rect rect, string id, string label, string hint, bool primary, bool enabled, CostTag? cost)
        {
            Event current = Event.current;
            bool outlined = enabled && (rect.Contains(current.mousePosition) || GUI.GetNameOfFocusedControl() == id);
            Rect drawn = Squash(rect, id);
            Color face = primary && enabled ? Tuning.FiredTerracotta : Tuning.PanelShade;
            Color ink = !enabled ? Tuning.InnerLine : primary ? Tuning.GlazeCream : Tuning.KilnInk;
            Tile(drawn, face);

            float inset = S(Tuning.Gap);
            float textRight = drawn.xMax - inset;
            if (!string.IsNullOrEmpty(hint))
            {
                float keyHeight = S(Tuning.KeycapHeight);
                float keyWidth = KeycapWidth(hint);
                var keycap = new Rect(drawn.xMax - inset - keyWidth, drawn.y + (drawn.height - keyHeight) * 0.5f,
                    keyWidth, keyHeight);
                Keycap(keycap, hint);
                textRight = keycap.x - inset;
            }
            if (cost.HasValue)
            {
                float costWidth = CostWidth(cost.Value, CostForm.Suffix);
                CostLabel(new Rect(textRight - costWidth, drawn.y, costWidth, drawn.height), cost.Value, CostForm.Suffix);
                textRight -= costWidth + inset;
            }
            Label(new Rect(drawn.x + inset, drawn.y, textRight - drawn.x - inset, drawn.height), label,
                ClayText.Strong, ink, TextAnchor.MiddleCenter);
            if (outlined) FocusRing(drawn);

            if (!enabled) return false;
            GUI.SetNextControlName(id);
            if (!GUI.Button(rect, GUIContent.none, GUIStyle.none)) return false;
            _pressedAt[id] = Time.unscaledTime;
            GUI.FocusControl(null);
            return true;
        }

        // ---- Motion --------------------------------------------------------------------------------------------

        /// <summary>
        /// The rect of a panel that slides on (about 200 ms, soft overshoot) from <paramref name="from"/> pixels away
        /// whenever <paramref name="key"/> changes for <paramref name="slot"/>, or the panel was not drawn last frame.
        /// </summary>
        public Rect SlideIn(string slot, string key, Rect rect, Vector2 from)
        {
            if (!_slides.TryGetValue(slot, out SlideState state))
            {
                state = new SlideState { Key = null };
                _slides[slot] = state;
            }
            if (state.Key != key || Time.frameCount - state.LastFrame > 1)
            {
                state.Key = key;
                state.Start = Time.unscaledTime;
            }
            state.LastFrame = Time.frameCount;
            float t = ReduceMotion ? 1f : Mathf.Clamp01((Time.unscaledTime - state.Start) / Tuning.SlideSeconds);
            float back = t - 1f;
            float eased = 1f + (Tuning.SlideOvershoot + 1f) * back * back * back +
                Tuning.SlideOvershoot * back * back;
            rect.position += from * (1f - eased);
            return rect;
        }

        private Rect Squash(Rect rect, string id)
        {
            if (ReduceMotion || !_pressedAt.TryGetValue(id, out float pressed)) return rect;
            float t = (Time.unscaledTime - pressed) / Tuning.PressSeconds;
            if (t >= 1f) return rect;
            float scale = 1f - Tuning.PressSquash * Mathf.Sin(t * Mathf.PI);
            Vector2 centre = rect.center;
            return new Rect(centre.x - rect.width * scale * 0.5f, centre.y - rect.height * scale * 0.5f,
                rect.width * scale, rect.height * scale);
        }

        // ---- Review report -------------------------------------------------------------------------------------

        /// <summary>
        /// What failed in the last wave in words, e.g. "Breach at gate · 3 pieces lost" or "No breach · 0 pieces lost".
        /// A fallen drawbridge is no breach: "No breach, bridge down · 1 piece lost" (story 029).
        /// Rebuilt only when the director's numbers change.
        /// </summary>
        public string ReviewReport(SiegeDirector director)
        {
            int lost = director.PiecesLost;
            int breaches = director.BreachShapes.Count;
            int bridges = director.BridgesFallen;
            if (_report != null && lost == _reportLost && breaches == _reportBreaches && bridges == _reportBridges) return _report;
            _reportLost = lost;
            _reportBreaches = breaches;
            _reportBridges = bridges;
            var text = new StringBuilder();
            if (breaches == 0) text.Append("No breach");
            else
            {
                text.Append(breaches == 1 ? "Breach" : breaches + " breaches").Append(" at ");
                var seen = new List<CellShape>();
                foreach (CellShape shape in director.BreachShapes)
                {
                    if (seen.Contains(shape)) continue;
                    if (seen.Count > 0) text.Append(", ");
                    seen.Add(shape);
                    text.Append(shape.ToString().ToLowerInvariant());
                }
            }
            if (bridges > 0) text.Append(bridges == 1 ? ", bridge down" : ", " + bridges + " bridges down");
            text.Append(" · ").Append(lost).Append(lost == 1 ? " piece lost" : " pieces lost");
            _report = text.ToString();
            return _report;
        }

        /// <summary>The colour of the report icon: Kiln Core when something broke, else a quiet ink grey.</summary>
        public static Color ReportColor(SiegeDirector director) =>
            director.BreachShapes.Count > 0 || director.BridgesFallen > 0 ? Tuning.KilnCore : Tuning.InnerLine;

        // ---- Internals -----------------------------------------------------------------------------------------

        private static Rect Outset(Rect rect, float amount) =>
            new Rect(rect.x - amount, rect.y - amount, rect.width + amount * 2f, rect.height + amount * 2f);

        private static Font FindFont(string[] candidates)
        {
            string[] installed = Font.GetOSInstalledFontNames();
            foreach (string name in candidates)
                if (Array.IndexOf(installed, name) >= 0) return Font.CreateDynamicFontFromOSFont(name, Tuning.HeadingPx);
            return null; // none installed: IMGUI falls back to its default font
        }

        private GUIStyle Style(ClayText kind, Color color, TextAnchor anchor, bool wrap)
        {
            bool bold = kind == ClayText.Heading || kind == ClayText.Title || kind == ClayText.Strong ||
                kind == ClayText.Display;
            int size = kind == ClayText.Display ? Tuning.DisplayPx :
                kind == ClayText.Heading ? Tuning.HeadingPx :
                kind == ClayText.Title ? Tuning.TitlePx :
                kind == ClayText.Small ? Tuning.SmallPx : Tuning.BodyPx;
            _text.font = bold ? _headingFont : _bodyFont;
            _text.fontSize = FontPx(size);
            _text.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            _text.alignment = anchor;
            _text.wordWrap = wrap;
            _text.clipping = TextClipping.Overflow;
            _text.normal.textColor = color;
            return _text;
        }

        // A white rounded rectangle whose bevel band is shaded from a top-left light, or (ring) just its outline.
        private static Texture2D BakeTile(bool ring)
        {
            int size = Tuning.TileTextureSize;
            var texture = NewTexture(size);
            var pixels = new Color[size * size];
            float half = size * 0.5f - 0.5f;
            var light = new Vector2(-0.7071f, 0.7071f);
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    var p = new Vector2(x + 0.5f - size * 0.5f, y + 0.5f - size * 0.5f);
                    float d = RoundBox(p, half - Tuning.TileRadius, Tuning.TileRadius, out Vector2 normal);
                    float cover = Mathf.Clamp01(0.5f - d);
                    float depth = -d;
                    if (ring)
                    {
                        pixels[y * size + x] = new Color(1f, 1f, 1f, cover * Mathf.Clamp01(Tuning.RingThickness - depth + 0.5f));
                        continue;
                    }
                    float band = Mathf.Clamp01(1f - depth / Tuning.BevelWidth);
                    float shade = 1f - band * Tuning.BevelShade * (1f - Vector2.Dot(normal, light)) * 0.5f;
                    pixels[y * size + x] = new Color(shade, shade, shade, cover);
                }
            texture.SetPixels(pixels);
            texture.Apply();
            return texture;
        }

        // Two bakes per icon: stroke 0 is the whole silhouette (the outline layer), stroke > 0 the silhouette pulled in by
        // the stroke width (the fill layer), so a single heavy outline of constant weight is left around it.
        private static Texture2D BakeIcon(ClayIcon icon, float stroke)
        {
            int size = Tuning.IconTextureSize;
            var texture = NewTexture(size);
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    var p = new Vector2(x + 0.5f - size * 0.5f, y + 0.5f - size * 0.5f);
                    float d = IconDistance(icon, p) + stroke;
                    float alpha = Mathf.Clamp01(0.5f - d);
                    if (stroke > 0f) alpha *= IconFillMask(icon, p);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
                }
            texture.SetPixels(pixels);
            texture.Apply();
            return texture;
        }

        private static Texture2D NewTexture(int size) =>
            new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

        // Signed distance to a rounded box of inner half-size `inner` grown by `radius`; the outward normal is the unit
        // vector of the nearest edge or corner.
        private static float RoundBox(Vector2 p, float inner, float radius, out Vector2 normal)
        {
            var q = new Vector2(Mathf.Abs(p.x) - inner, Mathf.Abs(p.y) - inner);
            var sign = new Vector2(p.x < 0f ? -1f : 1f, p.y < 0f ? -1f : 1f);
            if (q.x > 0f && q.y > 0f) normal = new Vector2(q.x * sign.x, q.y * sign.y).normalized;
            else normal = q.x > q.y ? new Vector2(sign.x, 0f) : new Vector2(0f, sign.y);
            float outside = new Vector2(Mathf.Max(q.x, 0f), Mathf.Max(q.y, 0f)).magnitude;
            return outside + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - radius;
        }

        private static float RoundBox(Vector2 p, Vector2 centre, Vector2 half, float radius)
        {
            Vector2 q = new Vector2(Mathf.Abs(p.x - centre.x), Mathf.Abs(p.y - centre.y)) - (half - Vector2.one * radius);
            return new Vector2(Mathf.Max(q.x, 0f), Mathf.Max(q.y, 0f)).magnitude +
                Mathf.Min(Mathf.Max(q.x, q.y), 0f) - radius;
        }

        // Texture y points up, so +y is the top of the icon.
        private static float IconDistance(ClayIcon icon, Vector2 p)
        {
            switch (icon)
            {
                case ClayIcon.Info:
                    return p.magnitude - 27f;
                case ClayIcon.Action:
                    return RoundBox(p, Vector2.zero, new Vector2(25f, 25f), 10f);
                case ClayIcon.Threat:
                    return Triangle(p, new Vector2(-21f, 17f), new Vector2(21f, 17f), new Vector2(0f, -23f)) - 6f;
                case ClayIcon.Refused:
                {
                    // Two rounded bars crossed at 45 degrees.
                    float reach = Tuning.RefusedArmHalfLength * 0.7071f;
                    return Mathf.Min(
                        SegmentDistance(p, new Vector2(-reach, -reach), new Vector2(reach, reach)),
                        SegmentDistance(p, new Vector2(-reach, reach), new Vector2(reach, -reach))) - Tuning.RefusedArmHalfWidth;
                }
                case ClayIcon.Coin:
                case ClayIcon.Boss:
                case ClayIcon.Challenge:
                    return ExtraIconDistance(icon, p);
                default:
                    float outer = Mathf.Min(RoundBox(p, new Vector2(0f, -11.5f), new Vector2(24f, 15.5f), 4f),
                        (p - new Vector2(0f, 4f)).magnitude - 24f);
                    float hole = Mathf.Min(RoundBox(p, new Vector2(0f, -18.5f), new Vector2(8f, 21.5f), 0f),
                        (p - new Vector2(0f, 3f)).magnitude - 8f);
                    return Mathf.Max(outer, -hole);
            }
        }

        private static float Triangle(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            float distance = Mathf.Min(SegmentDistance(p, a, b), Mathf.Min(SegmentDistance(p, b, c), SegmentDistance(p, c, a)));
            float s1 = Cross(b - a, p - a), s2 = Cross(c - b, p - b), s3 = Cross(a - c, p - c);
            bool inside = (s1 >= 0f && s2 >= 0f && s3 >= 0f) || (s1 <= 0f && s2 <= 0f && s3 <= 0f);
            return inside ? -distance : distance;
        }

        private static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;

        private static float SegmentDistance(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return (p - (a + ab * t)).magnitude;
        }
    }
}
