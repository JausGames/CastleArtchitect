using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using UnityEngine;

namespace CastleArchitect.UI
{
    /// <summary>
    /// Widget gallery for story 058, started by <c>--ui-gallery</c>: the other HUDs are hidden and every clay widget is
    /// drawn in each of its states, in titled panels flowing down columns over the empty board. <c>--ui-gallery-scale
    /// 150</c> sets <see cref="ClayUi.UserScale"/>, <c>--reduce-motion</c> sets <see cref="ClayUi.ReduceMotion"/>, and
    /// <c>--ui-gallery-page N</c> (from 1) picks the page when the panels do not fit one screen. The Motion panel holds
    /// each tween half-way, so a still shows the motion (or, with reduce motion, its snapped end). The last panel is a
    /// live focus list for trying the keys. Gallery labels are test text, not game strings. Does nothing without the
    /// argument.
    /// </summary>
    public sealed class UiGalleryStage : MonoBehaviour
    {
        private const string Argument = "--ui-gallery";
        private const string ScaleArgument = "--ui-gallery-scale";
        private const string PageArgument = "--ui-gallery-page";
        private const string ReduceMotionArgument = "--reduce-motion";
        private const int SettleFrames = 10;

        // Gallery layout, in 1080p pixels.
        private const float ColumnWidth = 440f;
        private const float StateWidth = 120f;
        private const float HeaderHeight = 40f;
        private const float RowHeight = 48f;
        private const float ShortRow = 32f;
        // Where the Motion panel holds each tween: press squash peaks half-way; the slide's soft overshoot crosses its
        // end position half-way, so it is held at a quarter, where it is still well short of home.
        private const float HoldFraction = 0.5f;
        private const float SlideHoldFraction = 0.25f;

        private sealed class Row
        {
            public string State;
            public Func<float> Height;
            public Action<Rect> Draw;
        }

        private sealed class Section
        {
            public string Title;
            public readonly List<Row> Rows = new List<Row>();
        }

        private static readonly CostWords Words = new CostWords("+{0} refund", "free", "no refund (faced a wave)");
        private static readonly string[] UnitLetters = { "W", "R", "B", "M", "C", "S", "A" };

        private ClayUi _ui;
        private Texture2D _picture;
        private readonly List<Section> _sections = new List<Section>();
        private readonly FocusList _focus = new FocusList();
        private int _page;
        private bool _ready;

        // Live focus list panel state.
        private float _liveVolume = 60f;
        private bool _liveToggle = true;
        private bool _liveChip;
        private int _liveCount = 4;
        private string _liveSeed = string.Empty;
        private int _livePresses;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            string[] args = Environment.GetCommandLineArgs();
            if (Array.IndexOf(args, Argument) < 0) return;
            if (int.TryParse(Arg(args, ScaleArgument), NumberStyles.Integer, CultureInfo.InvariantCulture, out int percent))
                ClayUi.UserScale = percent / 100f;
            if (Array.IndexOf(args, ReduceMotionArgument) >= 0) ClayUi.ReduceMotion = true;
            Application.runInBackground = true;
            var stage = new GameObject(nameof(UiGalleryStage)).AddComponent<UiGalleryStage>();
            stage._page = int.TryParse(Arg(args, PageArgument), out int page) ? Mathf.Max(0, page - 1) : 0;
        }

        private static string Arg(string[] args, string name)
        {
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == name) return args[i + 1];
            return null;
        }

        private IEnumerator Start()
        {
            _ui = new ClayUi();
            _picture = MakePicture();
            BuildSections();
            for (int i = 0; i < SettleFrames; i++) yield return null;
            HideOtherHuds();
            _ready = true;
            Debug.Log("EVIDENCE ui-gallery: scale " + ClayUi.UserScale.ToString(CultureInfo.InvariantCulture) +
                ", reduce motion " + ClayUi.ReduceMotion + ", page " + (_page + 1) + ", screen " + Screen.width + "x" +
                Screen.height);
        }

        private void OnDestroy()
        {
            _ui?.Dispose();
            if (_picture != null) Destroy(_picture);
        }

        // As LightingHudHider: every other IMGUI behaviour off, and editing off so no placement ghost shows.
        private void HideOtherHuds()
        {
            foreach (MonoBehaviour behaviour in FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
            {
                if (behaviour == null || behaviour == this) continue;
                if (behaviour is CastleArchitect.Building.BlockPlacementController placement)
                    placement.SetEditingAllowed(false);
                MethodInfo onGui = behaviour.GetType().GetMethod("OnGUI",
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (onGui != null) behaviour.enabled = false;
            }
        }

        private void OnGUI()
        {
            if (!_ready) return;
            GUI.depth = -100;
            float margin = ClayUi.S(ClayUi.Tuning.Margin);
            float width = ClayUi.S(ColumnWidth);
            float x = margin, y = margin;
            int page = 0, pages = 1;
            foreach (Section section in _sections)
            {
                float height = SectionHeight(section);
                if (y + height > Screen.height - margin && y > margin)
                {
                    x += width + margin;
                    y = margin;
                    if (x + width > Screen.width - margin)
                    {
                        page++;
                        pages = page + 1;
                        x = margin;
                    }
                }
                if (page == _page) DrawSection(section, new Rect(x, y, width, height));
                y += height + margin;
            }
            string footer = "page " + (_page + 1) + " / " + pages + " · scale " +
                Mathf.RoundToInt(ClayUi.UserScale * 100f) + " %" + (ClayUi.ReduceMotion ? " · reduce motion" : "");
            float footerWidth = _ui.Measure(footer, ClayText.Small) + margin * 2f;
            var footerRect = new Rect(Screen.width - margin - footerWidth, Screen.height - margin - ClayUi.S(ShortRow),
                footerWidth, ClayUi.S(ShortRow));
            _ui.Tile(footerRect, ClayUi.Tuning.PanelShade);
            _ui.Label(footerRect, footer, ClayText.Small, ClayUi.Tuning.KilnInk, TextAnchor.MiddleCenter);
        }

        private float SectionHeight(Section section)
        {
            float pad = ClayUi.S(ClayUi.Tuning.Pad), gap = ClayUi.S(ClayUi.Tuning.Gap);
            float height = pad * 2f + ClayUi.S(HeaderHeight);
            foreach (Row row in section.Rows) height += row.Height() + gap;
            return height;
        }

        private void DrawSection(Section section, Rect rect)
        {
            float pad = ClayUi.S(ClayUi.Tuning.Pad), gap = ClayUi.S(ClayUi.Tuning.Gap);
            _ui.Tile(rect, ClayUi.Tuning.GlazeCream);
            _ui.Label(new Rect(rect.x + pad, rect.y + pad, rect.width - pad * 2f, ClayUi.S(HeaderHeight)), section.Title,
                ClayText.Title, ClayUi.Tuning.KilnInk);
            float y = rect.y + pad + ClayUi.S(HeaderHeight);
            float stateWidth = ClayUi.S(StateWidth);
            foreach (Row row in section.Rows)
            {
                float height = row.Height();
                float left = rect.x + pad;
                if (row.State != null)
                {
                    _ui.Label(new Rect(left, y, stateWidth, height), row.State, ClayText.Small, ClayUi.Tuning.InnerLine);
                    left += stateWidth;
                }
                row.Draw(new Rect(left, y, rect.xMax - pad - left, height));
                y += height + gap;
            }
        }

        // ---- The panels -----------------------------------------------------------------------------------------------

        private void Add(Section section, string state, float height, Action<Rect> draw) =>
            section.Rows.Add(new Row { State = state, Height = () => ClayUi.S(height), Draw = draw });

        private void BuildSections()
        {
            var range = new StepperRange(1f, 1.5f, 0.25f);
            var volume = new StepperRange(0f, 100f, 5f);
            var focused = new FocusState(true);

            Section s = Begin("Button");
            Add(s, "normal", RowHeight, r => _ui.Button(r, "g.b.normal", "Test", "Enter", true));
            Add(s, "secondary", RowHeight, r => _ui.Button(r, "g.b.second", "Hide route", "P", false));
            Add(s, "focused", RowHeight, r => { _ui.Button(r, "g.b.focus", "Test", "Enter", true); _ui.FocusRing(r); });
            Add(s, "pressed", RowHeight, r => { _ui.HoldPress("g.b.press", HoldFraction); _ui.Button(r, "g.b.press", "Test", "Enter", true); });
            Add(s, "disabled", RowHeight, r => _ui.Button(r, "g.b.off", "Repair all", "R", false, false));
            Add(s, "with price", RowHeight, r => _ui.Button(r, "g.b.price", "Reroll", "R", true, true,
                new CostTag(CostKind.Price, 40, Words)));
            Add(s, "unaffordable", RowHeight, r => _ui.Button(r, "g.b.poor", "Repair all", "R", false, true,
                new CostTag(CostKind.Unaffordable, 120, Words)));

            s = Begin("Stepper");
            Add(s, "normal", RowHeight, r => _ui.Stepper(r, "g.s.n", 1.25f, range, "125 %"));
            Add(s, "focused", RowHeight, r => _ui.Stepper(r, "g.s.f", 1.25f, range, "125 %", focused));
            Add(s, "at min", RowHeight, r => _ui.Stepper(r, "g.s.min", 1f, range, "100 %"));
            Add(s, "at max", RowHeight, r => _ui.Stepper(r, "g.s.max", 1.5f, range, "150 %"));
            Add(s, "track", RowHeight + 8f, r => _ui.Stepper(r, "g.s.t", 70f, volume, "70 %", default, true));

            s = Begin("Counter");
            Color walker = ClayUi.Tuning.PlaceholderUnitTints[0];
            Add(s, "normal", RowHeight, r => _ui.Counter(r, "g.c.n", ClayGlyph.Letter('W', walker), "Walkers", 6, 0, 40));
            Add(s, "focused", RowHeight, r => _ui.Counter(r, "g.c.f", ClayGlyph.Letter('W', walker), "Walkers", 6, 0, 40, null, focused));
            Add(s, "at limit", RowHeight, r => _ui.Counter(r, "g.c.l", ClayGlyph.Letter('R', ClayUi.Tuning.PlaceholderUnitTints[1]), "Runners", 0, 0, 40));
            Add(s, "picture", RowHeight, r => _ui.Counter(r, "g.c.p", ClayGlyph.Picture(_picture), "Rams", 40, 0, 40));

            s = Begin("Toggle");
            Add(s, "on", RowHeight, r => _ui.Toggle(r, "g.t.on", "Soft shadows", true, "On", "Off"));
            Add(s, "off", RowHeight, r => _ui.Toggle(r, "g.t.off", "Soft shadows", false, "On", "Off"));
            Add(s, "focused", RowHeight, r => _ui.Toggle(r, "g.t.f", "Soft shadows", true, "On", "Off", focused));

            s = Begin("Choice chip");
            Add(s, "on", RowHeight, r => _ui.ChoiceChip(r, "g.h.on", "North", true));
            Add(s, "off", RowHeight, r => _ui.ChoiceChip(r, "g.h.off", "South", false));
            Add(s, "focused", RowHeight, r => _ui.ChoiceChip(r, "g.h.f", "East", true, focused));
            Add(s, "pressed", RowHeight, r => { _ui.HoldPress("g.h.p", HoldFraction); _ui.ChoiceChip(r, "g.h.p", "West", true); });

            s = Begin("Text field");
            Add(s, "empty", RowHeight, r => _ui.TextField(r, "g.f.e", string.Empty, ClayTextFilter.Digits, 9, "Random board"));
            Add(s, "filled", RowHeight, r => _ui.TextField(r, "g.f.v", "1234", ClayTextFilter.Digits, 9, "Random board"));
            Add(s, "focused", RowHeight, r => _ui.TextField(r, "g.f.f", "98765", ClayTextFilter.Digits, 9, "Random board", focused));

            s = Begin("Card");
            AddCard(s, "normal", "g.k.n", default);
            AddCard(s, "focused", "g.k.f", focused);

            s = Begin("Cost label");
            Add(s, "price", ShortRow, r => _ui.CostLabel(r, new CostTag(CostKind.Price, 40, Words)));
            Add(s, "refund", ShortRow, r => _ui.CostLabel(r, new CostTag(CostKind.Refund, 20, Words)));
            Add(s, "free", ShortRow, r => _ui.CostLabel(r, new CostTag(CostKind.Free, 0, Words)));
            Add(s, "no refund", ShortRow, r => _ui.CostLabel(r, new CostTag(CostKind.NoRefund, 0, Words)));
            Add(s, "unaffordable", ShortRow, r => _ui.CostLabel(r, new CostTag(CostKind.Unaffordable, 120, Words)));
            Add(s, "suffix", ShortRow, r => _ui.CostLabel(r, new CostTag(CostKind.Refund, 20, Words), CostForm.Suffix));

            s = Begin("Pip scale");
            for (int value = 0; value <= ClayUi.Tuning.PipCount; value++)
            {
                int v = value;
                Add(s, v.ToString(CultureInfo.InvariantCulture), ShortRow - 8f, r => _ui.PipScale(new Rect(r.x, r.y, r.height, r.height), v));
            }

            s = Begin("Keys");
            Add(s, "keycap", ShortRow, r => _ui.Keycap(new Rect(r.x, r.y + (r.height - ClayUi.S(ClayUi.Tuning.KeycapHeight)) * 0.5f,
                _ui.KeycapWidth("Esc"), ClayUi.S(ClayUi.Tuning.KeycapHeight)), "Esc"));
            Add(s, "row", ShortRow, r => _ui.KeyRow(r, "Undo", "Ctrl", "Z"));
            Add(s, "row", ShortRow, r => _ui.KeyRow(r, "Start the wave", "Enter"));

            s = Begin("Icons");
            Add(s, "stamps", ShortRow, r => DrawStamps(r));
            Add(s, "picture", ShortRow, r => _ui.Icon(new Rect(r.x, r.y, r.height, r.height), _picture));
            Add(s, "letters", RowHeight, r => DrawLetters(r));

            s = Begin("Scrim and callout");
            Add(s, "scrim 40 %", RowHeight, r =>
            {
                _ui.Button(r, "g.x.under", "Under the scrim", null, true);
                _ui.Scrim(r, ClayUi.Tuning.PauseScrimAlpha);
            });
            // Callouts are cream like the gallery panels, so they get a board-dark backdrop to show the tile and wedge.
            Add(s, "callout", 120f, r =>
            {
                _ui.Tile(r, ClayUi.Tuning.InnerLine);
                r = new Rect(r.x + ClayUi.S(ClayUi.Tuning.Gap), r.y + ClayUi.S(ClayUi.Tuning.Gap),
                    r.width - ClayUi.S(ClayUi.Tuning.Gap) * 2f, r.height - ClayUi.S(ClayUi.Tuning.Gap) * 2f);
                float icon = ClayUi.S(ClayUi.Tuning.IconSize);
                var target = new Rect(r.xMax - icon, r.yMax - icon, icon, icon);
                _ui.Icon(target, ClayIcon.Threat, ClayUi.Tuning.SiegeIndigo);
                var box = new Rect(r.x, r.y, r.width - icon * 2f, r.height - icon);
                _ui.Callout(new Rect(box.x, box.y, box.width, _ui.CalloutHeight(box.width, "Walkers come from here.")),
                    "Walkers come from here.", target);
            });
            Add(s, "no wedge", 80f, r =>
            {
                _ui.Tile(r, ClayUi.Tuning.InnerLine);
                float gap = ClayUi.S(ClayUi.Tuning.Gap);
                var box = new Rect(r.x + gap, r.y + gap, r.width - gap * 2f, r.height - gap * 2f);
                _ui.Callout(new Rect(box.x, box.y, box.width, _ui.CalloutHeight(box.width, "Press U for the units.")),
                    "Press U for the units.");
            });

            s = Begin("Motion (held part-way)");
            Add(s, "slide in", RowHeight, r =>
            {
                _ui.HoldSlide("g.m.slide", SlideHoldFraction);
                Rect slid = _ui.SlideIn("g.m.slide", "on", r, new Vector2(-r.width * 0.5f, 0f));
                _ui.Chip(slid, ClayIcon.Info, ClayUi.Tuning.PanelShade, "Sliding panel");
            });
            Add(s, "press", RowHeight, r => { _ui.HoldPress("g.m.press", HoldFraction); _ui.Button(r, "g.m.press", "Pressed", "Enter", true); });
            Add(s, "count up", 80f, r => { _ui.HoldCount("g.m.count", HoldFraction); _ui.DisplayNumber(r, "g.m.count", 4800, TextAnchor.MiddleLeft); });

            s = Begin("Display number");
            Add(s, null, 80f, r => _ui.DisplayNumber(r, "g.d", 1250));

            s = Begin("Focus list (live: arrows, Tab, Enter)");
            s.Rows.Add(new Row { State = null, Height = () => ClayUi.S(RowHeight * 5f + ClayUi.Tuning.Gap * 4f), Draw = DrawLive });
        }

        private Section Begin(string title)
        {
            var section = new Section { Title = title };
            _sections.Add(section);
            return section;
        }

        private void AddCard(Section section, string state, string id, FocusState focus)
        {
            const string title = "Thick walls";
            const string body = "Walls take half damage from rams until the end of the next wave.";
            const string tag = "1 wave left";
            section.Rows.Add(new Row
            {
                State = state,
                Height = () => _ui.CardHeight(ClayUi.S(ColumnWidth - StateWidth) - ClayUi.S(ClayUi.Tuning.Pad) * 2f, title, body, true),
                Draw = r => _ui.Card(r, id, ClayGlyph.Stamp(ClayIcon.Action, ClayUi.Tuning.FiredTerracotta), title, body, tag,
                    "Take", "1", focus)
            });
        }

        private void DrawStamps(Rect r)
        {
            float gap = ClayUi.S(ClayUi.Tuning.Gap);
            var icons = (ClayIcon[])Enum.GetValues(typeof(ClayIcon));
            float size = FitSize(r, icons.Length, gap);
            for (int i = 0; i < icons.Length; i++)
            {
                Color fill = icons[i] == ClayIcon.Coin ? ClayUi.CostCoinFill(CostKind.Price) :
                    icons[i] == ClayIcon.Threat || icons[i] == ClayIcon.Boss ? ClayUi.Tuning.SiegeIndigo :
                    icons[i] == ClayIcon.Challenge ? ClayUi.Tuning.EmberGold :
                    icons[i] == ClayIcon.Refused ? ClayUi.Tuning.InvalidGrey : ClayUi.Tuning.FiredTerracotta;
                _ui.Icon(new Rect(r.x + i * (size + gap), r.y, size, size), icons[i], fill);
            }
        }

        private void DrawLetters(Rect r)
        {
            float gap = ClayUi.S(ClayUi.Tuning.Gap) * 0.5f;
            Color[] tints = ClayUi.Tuning.PlaceholderUnitTints;
            float size = FitSize(r, tints.Length, gap);
            for (int i = 0; i < tints.Length; i++)
                _ui.LetterStamp(new Rect(r.x + i * (size + gap), r.y, size, size), UnitLetters[i][0], tints[i]);
        }

        // The largest square that lets `count` icons and their gaps fit the row's width, never taller than the row.
        private static float FitSize(Rect r, int count, float gap) =>
            Mathf.Min(r.height, (r.width - gap * (count - 1)) / count);

        private void DrawLive(Rect r)
        {
            _focus.Begin(Event.current);
            float row = ClayUi.S(RowHeight), gap = ClayUi.S(ClayUi.Tuning.Gap);
            var rect = new Rect(r.x, r.y, r.width, row);
            _liveVolume = _ui.Stepper(rect, "g.l.v", _liveVolume, new StepperRange(0f, 100f, 5f),
                Mathf.RoundToInt(_liveVolume) + " %", _focus.Add(FocusKind.Stepper, true, rect), true);
            rect.y += row + gap;
            _liveToggle = _ui.Toggle(rect, "g.l.t", "Soft shadows", _liveToggle, "On", "Off", _focus.Add(FocusKind.Toggle, true, rect));
            rect.y += row + gap;
            _liveChip = _ui.ChoiceChip(rect, "g.l.c", "North", _liveChip, _focus.Add(FocusKind.Chip, true, rect));
            rect.y += row + gap;
            _liveSeed = _ui.TextField(rect, "g.l.f", _liveSeed, ClayTextFilter.Digits, 9, "Seed", _focus.Add(FocusKind.Field, true, rect));
            rect.y += row + gap;
            FocusState button = _focus.Add(FocusKind.Button, true, rect);
            if (_ui.Button(rect, "g.l.b", "Pressed " + _livePresses, "Enter", true) || button.Activated) _livePresses++;
            if (button.Focused) _ui.FocusRing(rect);
        }

        private static Texture2D MakePicture()
        {
            const int size = 64;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = new Vector2(x - size * 0.5f + 0.5f, y - size * 0.5f + 0.5f).magnitude;
                    bool check = ((x / 8) + (y / 8)) % 2 == 0;
                    Color c = check ? ClayUi.Tuning.FiredTerracotta : ClayUi.Tuning.GlazeCream;
                    c.a = Mathf.Clamp01(size * 0.5f - 1f - d);
                    pixels[y * size + x] = c;
                }
            texture.SetPixels(pixels);
            texture.Apply();
            return texture;
        }
    }
}
