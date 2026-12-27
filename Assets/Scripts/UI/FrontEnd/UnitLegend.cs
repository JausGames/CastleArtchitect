using System;
using System.Collections.Generic;
using CastleArchitect.Siege;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CastleArchitect.UI
{
    /// <summary>Where the unit legend was opened from: closing goes back there.</summary>
    public enum UnitLegendOpener
    {
        /// <summary>U in play, or a unit icon in a play panel: the legend paused the game and closing resumes it.</summary>
        Play,
        /// <summary>The Units button (or U) on Pause: closing shows Pause again.</summary>
        Pause,
        /// <summary>The Units entry on Title (story 061): closing shows Title again.</summary>
        Title
    }

    /// <summary>
    /// The unit legend (story 066; UX spec <c>front-end-screens.md</c>, Unit legend): a centred 760 px modal over the scrim
    /// with one row per roster unit type — its silhouette (the authored icon once story 076 provides it, until then a
    /// letter stamp in the unit's board tint), name, description, speed and health as three-pip scales, and what it
    /// attacks. Opens from U in play, the Units button on Pause, Title (061) and any unit icon (<see cref="Open"/>),
    /// scrolled to and focused on that unit. Up/Down move between units, Esc, U or Back close to the opener.
    /// <para>
    /// Opened from play it opens Pause underneath first (<see cref="FrontEndController.Pause"/>), so an attack freezes,
    /// world input locks and the HUD hides exactly as under Pause (story 060), and closing resumes. It registers its Esc
    /// step as an <see cref="EscTier.Modal"/> (the root then stops drawing Pause and its keys) and its Pause button. It
    /// adds itself to the <see cref="FrontEndRoot"/>'s object when the scene loads, so no scene carries it.
    /// </para>
    /// </summary>
    public sealed class UnitLegend : MonoBehaviour
    {
        private const string SlideSlot = "front-end.units";
        private const float SlideFrom = 24f;     // px down at 1080p, as Pause; Reduce motion snaps (ClayUi.SlideIn)
        private const float LegendWidth = 760f;  // spec: modal 760
        private const float StampSize = 64f;     // art bible 8.1 icon size 64
        private const float NameLine = 32f;      // a Title (24 px) line
        private const float PipSize = 16f;
        private const float BackWidth = 200f;

        private readonly FocusList _focus = new FocusList();
        private readonly Dictionary<string, Texture2D> _icons = new Dictionary<string, Texture2D>();
        private readonly System.Diagnostics.Stopwatch _watch = new System.Diagnostics.Stopwatch();
        private FrontEndRoot _root;
        private ClayUi _ui;
        private IDisposable _escStep;
        private List<UnitLegendRow> _rows;
        private bool _open;
        private int _openedFrame = -1;
        private int _pendingFocus = -1;
        private float _scroll;
        private float _warmScale = -1f;

        // Row layout, rebuilt when the width or the UI scale changes.
        private float _layoutWidth = -1f, _layoutScale = -1f;
        private float[] _rowTops = new float[0], _rowHeights = new float[0], _descHeights = new float[0];
        private bool[] _attacksOwnLine = new bool[0];
        private float _contentHeight;

        /// <summary>Whether the legend is open.</summary>
        public bool IsOpen => _open;

        /// <summary>Where it was last opened from.</summary>
        public UnitLegendOpener Opener { get; private set; }

        /// <summary>The rows, once the roster is loaded; null before.</summary>
        public IReadOnlyList<UnitLegendRow> Rows => _rows;

        /// <summary>The first frame the legend was drawn after it last opened, or -1 (evidence, AC-8).</summary>
        public int DrawnFrame { get; private set; } = -1;

        /// <summary>The frame it last opened in.</summary>
        public int OpenedFrame => _openedFrame;

        /// <summary>CPU milliseconds of the legend's IMGUI passes in the frame it was first drawn (evidence, AC-8).</summary>
        public double FirstDrawMs { get; private set; }

        /// <summary>The focused item: a row index, <see cref="Rows"/>.Count for Back, or -1.</summary>
        public int FocusedIndex => _focus.Focused;

        /// <summary>The panel's rect on the last pass (screen pixels).</summary>
        public Rect LastRect { get; private set; }

        /// <summary>The scrolling list's rect on the last pass (screen pixels).</summary>
        public Rect ListRect { get; private set; }

        /// <summary>How far the list is scrolled, in pixels.</summary>
        public float Scroll => _scroll;

        /// <summary>The furthest the list scrolls, in pixels (0 when every row fits).</summary>
        public float MaxScroll { get; private set; }

        /// <summary>Row <paramref name="index"/>'s rect on screen at the current scroll (it may lie outside <see cref="ListRect"/>).</summary>
        public Rect RowRect(int index) => index < 0 || index >= _rowTops.Length ? Rect.zero
            : new Rect(ListRect.x, ListRect.y + _rowTops[index] - _scroll, ListRect.width, _rowHeights[index]);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Attach()
        {
            FrontEndRoot root = FindFirstObjectByType<FrontEndRoot>();
            if (root != null && root.GetComponent<UnitLegend>() == null) root.gameObject.AddComponent<UnitLegend>();
        }

        /// <summary>
        /// Open the legend, scrolled to and focused on <paramref name="unitId"/> when given (a unit icon: next-wave panel
        /// 084, attack setup 078, unit hint 064). From play it pauses the game first; closing resumes it. Already open:
        /// moves to that unit.
        /// </summary>
        public void Open(string unitId = null)
        {
            if (_root == null) return;
            EnsureRows();
            _pendingFocus = UnitLegendData.IndexOf(_rows, unitId);
            if (_open) return;
            FrontEndController controller = _root.Controller;
            Opener = controller.State == FrontEndState.Playing ? UnitLegendOpener.Play
                : controller.State == FrontEndState.Paused ? UnitLegendOpener.Pause : UnitLegendOpener.Title;
            _open = true; // before Pause, so the root already sees a modal over it
            _openedFrame = Time.frameCount;
            DrawnFrame = -1;
            FirstDrawMs = 0d;
            _scroll = 0f;
            _focus.Blur();
            if (Opener == UnitLegendOpener.Play) controller.Pause();
            Log("[front-end] Unit legend opened from " + Opener + (unitId != null ? " on " + unitId : "") +
                " (now " + controller.State + ", time scale " + Time.timeScale + ")");
        }

        /// <summary>
        /// The silhouette the legend draws for <paramref name="unitId"/> (its authored icon, else its letter stamp), for the unit icons
        /// of the play panels (next-wave panel, story 084). False while the roster is not loaded or has no such type.
        /// </summary>
        public bool TryGetGlyph(string unitId, out ClayGlyph glyph)
        {
            glyph = default;
            if (_root == null || !EnsureRows()) return false;
            int index = UnitLegendData.IndexOf(_rows, unitId);
            if (index < 0) return false;
            UnitLegendRow row = _rows[index];
            glyph = _icons.TryGetValue(row.Id, out Texture2D texture) ? ClayGlyph.Picture(texture) : ClayGlyph.Letter(row.Letter, row.Tint);
            return true;
        }

        /// <summary>Close to the opener: Pause or Title stay, play resumes.</summary>
        public void Close()
        {
            if (!_open) return;
            _open = false;
            _focus.Blur();
            if (Opener == UnitLegendOpener.Play) _root.Controller.Resume();
            Log("[front-end] Unit legend closed to " + Opener + " (now " + _root.Controller.State + ", time scale " +
                Time.timeScale + "; its first draw took " +
                FirstDrawMs.ToString("F2", System.Globalization.CultureInfo.InvariantCulture) + " ms CPU)");
        }

        /// <summary>Move the focus ring as Down (<paramref name="steps"/> &gt; 0) or Up would (captures, which send no IMGUI keys).</summary>
        public void MoveFocus(int steps)
        {
            int before = _focus.Focused;
            for (int i = 0; i < Mathf.Abs(steps); i++) _focus.Press(steps > 0 ? FocusKey.Down : FocusKey.Up, false);
            if (_focus.Focused != before) ScrollTo(_focus.Focused, false);
        }

        private void Start()
        {
            _root = GetComponent<FrontEndRoot>();
            if (_root == null) _root = FindFirstObjectByType<FrontEndRoot>();
            if (_root == null) return;
            _ui = new ClayUi();
            _escStep = _root.Esc.Register("Unit legend", EscTier.Modal, () => _open, Close);
            _root.Pause.RegisterScreen(PauseEntry.Units, () => Open());
            _root.Controller.FrontEndChanged += OnFrontEndChanged;
        }

        private void OnDestroy()
        {
            _escStep?.Dispose();
            if (_root != null && _root.Controller != null) _root.Controller.FrontEndChanged -= OnFrontEndChanged;
            _ui?.Dispose();
        }

        // Something else took the game back to play (a Title start): the legend has nothing left to sit over.
        private void OnFrontEndChanged(FrontEndState old, FrontEndState now)
        {
            if (_open && now == FrontEndState.Playing) _open = false;
        }

        private void Update()
        {
            if (_root == null) return;
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null || keyboard.escapeKey.wasPressedThisFrame) return; // Esc is the root's
            if (!keyboard.uKey.wasPressedThisFrame) return;
            if (_open)
            {
                // The root (earlier in the frame) opens the legend on Pause's U: that same press must not close it.
                if (Time.frameCount != _openedFrame) Close();
                return;
            }
            // U in play, unless a modal is up, or Save/Load (its name field takes letters) is open.
            if (_root.Controller.IsPlaying && !_root.Esc.IsOpen(EscTier.Modal) && !_root.Esc.IsOpen(EscTier.SaveLoad)) Open();
        }

        private bool EnsureRows()
        {
            if (_rows != null) return true;
            UnitRoster roster = _root != null && _root.Director != null ? _root.Director.Units : null;
            if (roster == null) return false;
            var facts = new List<UnitFacts>();
            foreach (string id in UnitRoster.TypeNames)
                if (roster.Has(id)) facts.Add(new UnitFacts(id, roster[id].Speed, roster[id].Health));
            var text = Resources.Load<TextAsset>(UnitLegendData.ResourcePath);
            List<UnitLegendEntry> entries = UnitLegendData.Parse(text != null ? text.text : null, Warn);
            _rows = UnitLegendData.BuildRows(entries, facts, TintOf, Warn);
            foreach (UnitLegendRow row in _rows)
            {
                if (string.IsNullOrEmpty(row.IconPath)) continue;
                var icon = Resources.Load<Texture2D>(row.IconPath);
                if (icon != null) _icons[row.Id] = icon;
                else Warn("Unit legend: icon \"" + row.IconPath + "\" of \"" + row.Id + "\" does not load; a letter stamp is drawn");
            }
            _layoutWidth = -1f;
            return true;
        }

        // The unit's colour on the board: SiegeLookData.json unit_looks, else the placeholder tint (the walker's is Siege Indigo).
        private Color TintOf(string id)
        {
            SiegeLookSettings look = _root.Director != null ? _root.Director.Look : null;
            if (look != null && look.TryGetTint(id, out Color tint)) return tint;
            int index = Array.IndexOf(UnitRoster.TypeNames, id);
            Color[] placeholders = ClayUi.Tuning.PlaceholderUnitTints;
            return index >= 0 && index < placeholders.Length ? placeholders[index] : ClayUi.Tuning.SiegeIndigo;
        }

        // The first draw of new text sizes builds their glyphs (18 to 28 ms, story 060's measure): do it on the first frame
        // the roster exists, and again when the UI scale changes, so opening the legend never pays for it (AC-8).
        private bool WarmUp()
        {
            if (!EnsureRows()) return false;
            _warmScale = ClayUi.Scale;
            _ui.Measure(UnitLegendStrings.Title, ClayText.Heading);
            _ui.Measure(UnitLegendStrings.Speed + UnitLegendStrings.Health + UnitLegendStrings.BackKey, ClayText.Small);
            _ui.Measure(UnitLegendStrings.Back, ClayText.Strong);
            foreach (UnitLegendRow row in _rows)
            {
                _ui.Measure(row.Name + row.Letter, ClayText.Title);
                _ui.Measure(row.Letter.ToString(), ClayText.Strong);
                _ui.Measure(row.Description + UnitLegendStrings.Attacks(row.Attacks), ClayText.Body);
            }
            return true;
        }

        private static void Warn(string line) => Debug.LogWarning(line);

        private static void Log(string line) => Debug.LogFormat(LogType.Log, LogOption.NoStacktrace, null, "{0}", line);

        private void OnGUI()
        {
            if (_ui == null) return;
            Event e = Event.current;
            if (!_open && e.type == EventType.Repaint && !Mathf.Approximately(_warmScale, ClayUi.Scale) && WarmUp())
            {
                // One whole pass off the right edge of the screen, never seen: part of the first draw's cost is IMGUI
                // building each string's text the first time (measuring alone does not). Measured on this PC: the first
                // open's own CPU went from 8.6-10.4 ms to 5.4-6.6 ms; later opens take 1.5-3.1 ms.
                Draw(e, true);
                return;
            }
            if (!_open) return;
            GUI.depth = -110; // over the front end's own -100
            _watch.Restart();
            int frame = Time.frameCount;
            if (DrawnFrame < 0 && e.type == EventType.Repaint)
            {
                DrawnFrame = frame;
                FirstDrawMs = 0d;
            }
            bool back = Draw(e, false);
            _watch.Stop();
            if (frame == DrawnFrame) FirstDrawMs += _watch.Elapsed.TotalMilliseconds;
            if (back) Close();
        }

        // Draws the scrim and the modal; returns whether Back was clicked or activated. `warming`: the warm-up pass, off the
        // right edge of the screen, with no scrim and no effect.
        private bool Draw(Event e, bool warming)
        {
            EnsureRows();
            int count = _rows?.Count ?? 0;
            if (!warming) _ui.Scrim(ClayUi.Tuning.PauseScrimAlpha);
            float pad = ClayUi.S(ClayUi.Tuning.Pad), gap = ClayUi.S(ClayUi.Tuning.Gap);
            float margin = ClayUi.S(ClayUi.Tuning.Margin);
            float width = Mathf.Min(ClayUi.S(LegendWidth), Screen.width - margin * 2f);
            float titleRow = ClayUi.S(ClayUi.Tuning.TitleRowHeight), button = ClayUi.S(ClayUi.Tuning.ButtonHeight);
            float inner = width - pad * 2f;
            Layout(inner);
            float chrome = pad * 2f + titleRow + gap * 2f + button;
            float list = Mathf.Max(0f, Mathf.Min(_contentHeight, Screen.height - margin * 2f - chrome));
            float height = chrome + list;
            var home = new Rect((Screen.width - width) * 0.5f, (Screen.height - height) * 0.5f, width, height);
            if (warming)
            {
                home.x += Screen.width; // off screen; skips SlideIn, so the real open still slides
                DrawPanel(e, home, inner, list, pad, gap, titleRow, button, count);
                return false;
            }
            Rect panel = _ui.SlideIn(SlideSlot, "open", home, new Vector2(0f, ClayUi.S(SlideFrom)));
            return DrawPanel(e, panel, inner, list, pad, gap, titleRow, button, count);
        }

        private bool DrawPanel(Event e, Rect panel, float inner, float list, float pad, float gap, float titleRow, float button,
            int count)
        {
            LastRect = panel;
            var view = new Rect(panel.x + pad, panel.y + pad + titleRow + gap, inner, list);
            ListRect = view;
            MaxScroll = Mathf.Max(0f, _contentHeight - list);

            if (e.type == EventType.ScrollWheel && panel.Contains(e.mousePosition))
            {
                _scroll += e.delta.y * ClayUi.S(ClayUi.Tuning.BodyLine);
                e.Use();
            }
            int before = _focus.Focused;
            _focus.Begin(e);
            if (_focus.Focused != before) ScrollTo(_focus.Focused, false); // keys scroll; mouse hover does not
            _scroll = Mathf.Clamp(_scroll, 0f, MaxScroll);

            _ui.Tile(panel, ClayUi.Tuning.GlazeCream);
            float x = panel.x + pad, y = panel.y + pad;
            float icon = ClayUi.S(ClayUi.Tuning.IconSize);
            _ui.Icon(new Rect(x, y + (titleRow - icon) * 0.5f, icon, icon), ClayIcon.Info, ClayUi.Tuning.PanelShade);
            _ui.Label(new Rect(x + icon + gap, y, inner - icon - gap, titleRow), UnitLegendStrings.Title, ClayText.Heading,
                ClayUi.Tuning.KilnInk);

            var focusStates = new FocusState[count];
            for (int i = 0; i < count; i++)
            {
                Rect row = RowRect(i);
                Rect seen = Rect.MinMaxRect(row.xMin, Mathf.Max(row.yMin, view.yMin), row.xMax, Mathf.Min(row.yMax, view.yMax));
                focusStates[i] = _focus.Add(FocusKind.Button, true, seen.height > 0f ? seen : Rect.zero);
            }
            var backRect = new Rect(panel.xMax - pad - ClayUi.S(BackWidth), view.yMax + gap, ClayUi.S(BackWidth), button);
            FocusState backFocus = _focus.Add(FocusKind.Button, true, backRect);
            if (_pendingFocus >= 0 && _pendingFocus < count)
            {
                _focus.Hover(_pendingFocus);
                ScrollTo(_pendingFocus, true);
                _pendingFocus = -1;
            }

            if (e.type == EventType.Repaint && count > 0)
            {
                GUI.BeginClip(view);
                for (int i = 0; i < count; i++)
                {
                    var local = new Rect(0f, _rowTops[i] - _scroll, view.width, _rowHeights[i]);
                    if (local.yMax < 0f || local.yMin > view.height) continue;
                    DrawRow(local, i);
                    if (focusStates[i].Focused)
                        _ui.FocusRing(new Rect(local.x + RingRoom, local.y, local.width - RingRoom * 2f, local.height));
                }
                GUI.EndClip();
            }

            bool clicked = _ui.Button(backRect, "front-end.units.back", UnitLegendStrings.Back, UnitLegendStrings.BackKey, true);
            if (backFocus.Focused) _ui.FocusRing(backRect);
            return clicked || backFocus.Activated;
        }

        // Bring row `index` into the list: to the top for an opened-on unit, else just far enough.
        private void ScrollTo(int index, bool toTop)
        {
            if (index < 0 || index >= _rowTops.Length) return;
            float view = ListRect.height, top = _rowTops[index] - RingRoom, bottom = _rowTops[index] + _rowHeights[index] + RingRoom;
            if (toTop || top < _scroll) _scroll = top;
            else if (bottom > _scroll + view) _scroll = bottom - view;
            _scroll = Mathf.Clamp(_scroll, 0f, MaxScroll);
        }

        // Room around a row for its focus ring, so the list's clip never cuts the ring.
        private static float RingRoom => ClayUi.S(ClayUi.Tuning.FocusOutset + ClayUi.Tuning.RingThickness + 1f);

        private float PipWidth => 3f * ClayUi.S(PipSize) + 2f * ClayUi.S(ClayUi.Tuning.PipGap);

        private void Layout(float inner)
        {
            int count = _rows?.Count ?? 0;
            if (Mathf.Approximately(_layoutWidth, inner) && Mathf.Approximately(_layoutScale, ClayUi.Scale) &&
                _rowTops.Length == count) return;
            _layoutWidth = inner;
            _layoutScale = ClayUi.Scale;
            _rowTops = new float[count];
            _rowHeights = new float[count];
            _descHeights = new float[count];
            _attacksOwnLine = new bool[count];
            float gap = ClayUi.S(ClayUi.Tuning.Gap), pad = ClayUi.S(ClayUi.Tuning.Pad), line = ClayUi.S(ClayUi.Tuning.BodyLine);
            float stamp = ClayUi.S(StampSize), ring = RingRoom;
            float text = inner - ring * 2f - stamp - pad;
            float stats = _ui.Measure(UnitLegendStrings.Speed, ClayText.Small) + _ui.Measure(UnitLegendStrings.Health, ClayText.Small) +
                          gap + PipWidth * 2f + gap * 4f;
            float y = ring;
            for (int i = 0; i < count; i++)
            {
                UnitLegendRow row = _rows[i];
                _descHeights[i] = row.Description.Length > 0 ? _ui.MeasureHeight(row.Description, ClayText.Body, text) : 0f;
                _attacksOwnLine[i] = stats + _ui.Measure(UnitLegendStrings.Attacks(row.Attacks), ClayText.Body) > text;
                _rowTops[i] = y;
                _rowHeights[i] = Mathf.Max(stamp, ClayUi.S(NameLine) + _descHeights[i] + line * (_attacksOwnLine[i] ? 2f : 1f));
                y += _rowHeights[i] + gap + ring;
            }
            _contentHeight = count > 0 ? y - gap : 0f;
        }

        private void DrawRow(Rect rect, int index)
        {
            UnitLegendRow row = _rows[index];
            float ring = RingRoom, gap = ClayUi.S(ClayUi.Tuning.Gap), pad = ClayUi.S(ClayUi.Tuning.Pad);
            float line = ClayUi.S(ClayUi.Tuning.BodyLine), stampSize = ClayUi.S(StampSize), pip = ClayUi.S(PipSize);
            Color ink = ClayUi.Tuning.KilnInk;
            var stamp = new Rect(rect.x + ring, rect.y, stampSize, stampSize);
            if (_icons.TryGetValue(row.Id, out Texture2D texture)) _ui.Icon(stamp, texture);
            else _ui.LetterStamp(stamp, row.Letter, row.Tint);

            float x = stamp.xMax + pad, right = rect.xMax - ring, width = right - x, y = rect.y;
            _ui.Label(new Rect(x, y, width, ClayUi.S(NameLine)), row.Name, ClayText.Title, ink);
            y += ClayUi.S(NameLine);
            if (_descHeights[index] > 0f)
                _ui.Label(new Rect(x, y, width, _descHeights[index]), row.Description, ClayText.Body, ink, TextAnchor.UpperLeft, true);
            y += _descHeights[index];

            float sx = x;
            sx = Scale(sx, y, line, pip, gap, UnitLegendStrings.Speed, row.SpeedPips);
            sx = Scale(sx, y, line, pip, gap, UnitLegendStrings.Health, row.HealthPips);
            if (_attacksOwnLine[index])
            {
                sx = x;
                y += line;
            }
            if (row.Attacks.Length > 0)
                _ui.Label(new Rect(sx, y, right - sx, line), UnitLegendStrings.Attacks(row.Attacks), ClayText.Body, ink);
        }

        // "Speed ●●○": a label and a pip scale; returns where the next item starts.
        private float Scale(float x, float y, float line, float pip, float gap, string label, int pips)
        {
            float labelWidth = _ui.Measure(label, ClayText.Small);
            _ui.Label(new Rect(x, y, labelWidth, line), label, ClayText.Small, ClayUi.Tuning.KilnInk);
            x += labelWidth + gap * 0.5f;
            _ui.PipScale(new Rect(x, y + (line - pip) * 0.5f, PipWidth, pip), pips);
            return x + PipWidth + gap * 2f;
        }
    }
}
