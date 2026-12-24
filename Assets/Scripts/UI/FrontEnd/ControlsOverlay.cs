using System;
using System.Collections.Generic;
using CastleArchitect.Mode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace CastleArchitect.UI
{
    /// <summary>Where the Controls overlay was opened from: closing it goes back there.</summary>
    public enum ControlsOpener
    {
        /// <summary>Not open.</summary>
        None,
        /// <summary>H or F1 in play: Pause was opened underneath (lock and attack freeze), closing resumes.</summary>
        Play,
        /// <summary>The Pause button or H on Pause: closing returns to Pause.</summary>
        Pause,
        /// <summary>The Title screen (story 061): closing returns to Title.</summary>
        Title
    }

    /// <summary>
    /// The Controls overlay (story 063; UX spec <c>front-end-screens.md</c>, Controls wireframe, "Interaction Map"): a
    /// 760 px modal over the scrim listing every control the game reads, from <see cref="ControlsTable"/>, the current
    /// mode's group first and the rest in two columns; it scrolls (Up/Down, PgUp/PgDn, the wheel) when taller than the
    /// screen. Opened by H or F1 in play, by Pause's Controls button or H, and by <see cref="Open"/> (Title, story 061).
    /// <para>
    /// Opened in play it first pauses through <see cref="FrontEndController.Pause"/>, so <see cref="FrontEndRoot"/>'s own
    /// lock and attack freeze apply unchanged, and resumes on close. It registers an <see cref="EscTier.Modal"/> step, so
    /// Esc closes it and the root neither draws Pause nor takes Pause's keys while it is open; H and Back close it too.
    /// Added to the root's GameObject after each scene load; it does nothing in a scene without a root.
    /// </para>
    /// </summary>
    [DefaultExecutionOrder(-400)]
    public sealed class ControlsOverlay : MonoBehaviour
    {
        private const string SlideSlot = "front-end.controls";
        private const float SlideFrom = 24f;
        private const float Width = 760f;
        private const float RowHeight = 32f;
        private const float HeadingGap = 4f;
        private const float GroupGap = 12f;
        private const float ColumnGap = 24f;
        private const float ScrollBarWidth = 6f;
        private const int WheelRows = 3;

        private FrontEndRoot _root;
        private ControlsTable _table;
        private ClayUi _ui;
        private IDisposable _escStep;
        private bool _warmed;
        private float _scroll; // 1080p units
        private readonly System.Diagnostics.Stopwatch _watch = new System.Diagnostics.Stopwatch();

        /// <summary>Whether the overlay is up.</summary>
        public bool IsOpen => Opener != ControlsOpener.None;

        /// <summary>Where it was opened from, or <see cref="ControlsOpener.None"/>.</summary>
        public ControlsOpener Opener { get; private set; }

        /// <summary>The frame it last opened on (the key that opened it does not also close it).</summary>
        public int OpenedFrame { get; private set; } = -1;

        /// <summary>The first frame it was drawn after it last opened, or -1 (evidence, AC-7).</summary>
        public int DrawnFrame { get; private set; } = -1;

        /// <summary>CPU milliseconds of the open itself: the pause underneath included (evidence, AC-7).</summary>
        public double OpenMs { get; private set; }

        /// <summary>CPU milliseconds of every IMGUI pass of the frame it was first drawn (evidence, AC-7).</summary>
        public double FirstDrawMs { get; private set; }

        /// <summary>The panel's rect on the last pass it was drawn (screen pixels), or empty.</summary>
        public Rect LastRect { get; private set; }

        /// <summary>The rows' content height on the last pass (screen pixels).</summary>
        public float LastContentHeight { get; private set; }

        /// <summary>The rows' viewport height on the last pass (screen pixels); less than the content when it scrolls.</summary>
        public float LastViewportHeight { get; private set; }

        /// <summary>How many columns the groups used on the last pass.</summary>
        public int LastColumns { get; private set; }

        /// <summary>The table it shows.</summary>
        public ControlsTable Table => _table;

        /// <summary>The mode whose group shows first.</summary>
        public GameMode Mode => _root != null && _root.Director != null && _root.Director.Run != null
            ? _root.Director.Run.Mode : GameMode.Siege;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            Attach();
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => Attach();

        private static void Attach()
        {
            FrontEndRoot root = FindFirstObjectByType<FrontEndRoot>();
            if (root != null && root.GetComponent<ControlsOverlay>() == null) root.gameObject.AddComponent<ControlsOverlay>();
        }

        private void Start()
        {
            _root = GetComponent<FrontEndRoot>();
            if (_root == null || _root.Esc == null)
            {
                enabled = false;
                return;
            }
            _table = ControlsTable.Load();
            _ui = new ClayUi();
            _escStep = _root.Esc.Register("Controls", EscTier.Modal, () => IsOpen, Close);
            _root.Pause.RegisterScreen(PauseEntry.Controls, Open);
        }

        private void OnDestroy()
        {
            _escStep?.Dispose();
            _ui?.Dispose();
        }

        /// <summary>
        /// Open the overlay over whatever is up: in play it pauses first (and resumes on close), over Pause or Title it
        /// returns there. Does nothing when it is already open.
        /// </summary>
        public void Open()
        {
            if (IsOpen || _root == null) return;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            FrontEndController controller = _root.Controller;
            Opener = controller.State == FrontEndState.Playing ? ControlsOpener.Play
                : controller.State == FrontEndState.Paused ? ControlsOpener.Pause : ControlsOpener.Title;
            OpenedFrame = Time.frameCount;
            DrawnFrame = -1;
            FirstDrawMs = 0d;
            _scroll = 0f;
            // Open first, then pause: the root sees the modal open when it changes state, so it never draws Pause under it.
            if (Opener == ControlsOpener.Play) controller.Pause();
            OpenMs = watch.Elapsed.TotalMilliseconds;
            Log("[front-end] Controls opened from " + Opener + " (mode " + Mode + ", phase " +
                (_root.Director != null ? _root.Director.Phases.Current.ToString() : "none") + ", time scale " + Time.timeScale + ")");
        }

        /// <summary>Close the overlay, back to its opener (play resumes when it was opened in play).</summary>
        public void Close()
        {
            if (!IsOpen) return;
            ControlsOpener opener = Opener;
            Opener = ControlsOpener.None;
            if (opener == ControlsOpener.Play && _root.Controller.State == FrontEndState.Paused) _root.Controller.Resume();
            Log("[front-end] Controls closed to " + opener + " (now " + _root.Controller.State + ", time scale " +
                Time.timeScale + ")");
        }

        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null) return;
            bool toggle = keyboard.hKey.wasPressedThisFrame || keyboard.f1Key.wasPressedThisFrame;
            if (IsOpen)
            {
                if (Time.frameCount == OpenedFrame) return;
                if (toggle)
                {
                    Close();
                    return;
                }
                Scroll(keyboard);
                return;
            }
            // In play only: on Pause the root answers H (the Controls button); the end of run and a name field take no H.
            if (toggle && _root.Controller.IsPlaying && !_root.EndOfRun && !SaveLoadPanel.IsOpen) Open();
        }

        /// <summary>
        /// Scroll <paramref name="rows"/> rows down (up when negative), as Down would; held to the content on the next draw.
        /// The keys arrive as Input System reads; captures, which send none, use this.
        /// </summary>
        public void ScrollRows(int rows) => _scroll += rows * RowHeight;

        private void Scroll(Keyboard keyboard)
        {
            float step = 0f;
            float page = Mathf.Max(RowHeight, LastViewportHeight / Mathf.Max(ClayUi.S(1f), 0.01f) - RowHeight);
            if (keyboard.downArrowKey.wasPressedThisFrame) step += RowHeight;
            if (keyboard.upArrowKey.wasPressedThisFrame) step -= RowHeight;
            if (keyboard.pageDownKey.wasPressedThisFrame) step += page;
            if (keyboard.pageUpKey.wasPressedThisFrame) step -= page;
            Mouse mouse = Mouse.current;
            if (mouse != null)
            {
                float wheel = mouse.scroll.ReadValue().y;
                if (wheel != 0f) step -= Mathf.Sign(wheel) * RowHeight * WheelRows;
            }
            _scroll += step; // clamped against the content on the next draw
        }

        private static void Log(string line) => Debug.LogFormat(LogType.Log, LogOption.NoStacktrace, null, "{0}", line);

        // The first draw of new text sizes builds their glyphs (see FrontEndRoot.WarmUpText): measure every string once on
        // the first frame instead, so opening the overlay never pays for it.
        private void WarmUpText()
        {
            _warmed = true;
            _ui.Measure(ControlsStrings.Title, ClayText.Heading);
            _ui.Measure(ControlsStrings.Back, ClayText.Strong);
            _ui.Measure(ControlsStrings.BackKey, ClayText.Small);
            foreach (ControlsTable.Group group in _table.Groups) _ui.Measure(group.title, ClayText.Strong);
            foreach (ControlsTable.Row row in _table.Rows)
            {
                _ui.Measure(row.text, ClayText.Body);
                foreach (string key in row.keys) _ui.Measure(key, ClayText.Small);
            }
            // And draw it once into a throwaway render texture: the first visible draw (text meshes, glyphs at draw time) took
            // 9 to 14 ms on the first opening during an attack, and a clipped draw is culled, so it warms nothing. Nothing
            // reaches the screen; the slide restarts on the real opening.
            RenderTexture previous = RenderTexture.active;
            RenderTexture target = RenderTexture.GetTemporary(Mathf.Max(1, Screen.width), Mathf.Max(1, Screen.height));
            RenderTexture.active = target;
            Draw();
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(target);
            LastRect = Rect.zero;
        }

        private void OnGUI()
        {
            if (_ui == null) return;
            if (!_warmed && Event.current.type == EventType.Repaint) WarmUpText();
            if (!IsOpen) return;
            GUI.depth = -110; // over the HUD and the root's panels
            _watch.Restart();
            int frame = Time.frameCount;
            if (DrawnFrame < 0 && Event.current.type == EventType.Repaint) DrawnFrame = frame;
            Draw();
            _watch.Stop();
            if (frame == DrawnFrame) FirstDrawMs += _watch.Elapsed.TotalMilliseconds;
        }

        /// <summary>The overlay's sizes for one screen and scale, in screen pixels (see <see cref="LayOut"/>).</summary>
        public readonly struct Layout
        {
            /// <summary>Each group's height, heading included.</summary>
            public readonly float[] GroupHeights;
            /// <summary>Each group's top in its column.</summary>
            public readonly float[] GroupTops;
            /// <summary>Each group's column (0 or 1).</summary>
            public readonly int[] GroupColumns;
            /// <summary>The taller column.</summary>
            public readonly float ContentHeight;
            /// <summary>The rows' visible height: the content, or less when the screen is too short.</summary>
            public readonly float ViewportHeight;
            /// <summary>How far the rows scroll (0 when everything shows).</summary>
            public readonly float ScrollRange;
            /// <summary>The whole modal's height.</summary>
            public readonly float PanelHeight;
            /// <summary>How many columns hold groups.</summary>
            public readonly int Columns;

            /// <summary>A layout.</summary>
            public Layout(float[] heights, float[] tops, int[] columns, float content, float viewport, float panel)
            {
                GroupHeights = heights;
                GroupTops = tops;
                GroupColumns = columns;
                ContentHeight = content;
                ViewportHeight = viewport;
                ScrollRange = ControlsTable.ScrollRange(content, viewport);
                PanelHeight = panel;
                int used = columns.Length > 0 ? 1 : 0;
                foreach (int column in columns) used = Mathf.Max(used, column + 1);
                Columns = used;
            }
        }

        /// <summary>
        /// Lay the overlay out for groups of <paramref name="rowCounts"/> rows at UI <paramref name="scale"/> on a screen
        /// <paramref name="screenHeight"/> pixels tall: two columns, and a viewport that scrolls when the modal would not fit.
        /// </summary>
        public static Layout LayOut(IReadOnlyList<int> rowCounts, float scale, float screenHeight)
        {
            float pad = ClayUi.Tuning.Pad * scale, gap = ClayUi.Tuning.Gap * scale;
            float heading = ClayUi.Tuning.BodyLine * scale, row = RowHeight * scale;
            var heights = new float[rowCounts.Count];
            for (int i = 0; i < rowCounts.Count; i++) heights[i] = heading + HeadingGap * scale + rowCounts[i] * row;
            float content = ControlsTable.LayOut(heights, GroupGap * scale, out int[] columns, out float[] tops);
            float chrome = pad * 2f + ClayUi.Tuning.TitleRowHeight * scale + gap * 2f + ClayUi.Tuning.ButtonHeight * scale;
            float viewport = Mathf.Max(row, Mathf.Min(content, screenHeight - ClayUi.Tuning.Margin * scale * 2f - chrome));
            return new Layout(heights, tops, columns, content, viewport, chrome + viewport);
        }

        private void Draw()
        {
            _ui.Scrim(ClayUi.Tuning.PauseScrimAlpha);
            List<ControlsTable.ShownGroup> groups = _table.Shown(Mode);
            float scale = ClayUi.S(1f);
            float pad = ClayUi.S(ClayUi.Tuning.Pad), gap = ClayUi.S(ClayUi.Tuning.Gap);
            float titleRow = ClayUi.S(ClayUi.Tuning.TitleRowHeight), button = ClayUi.S(ClayUi.Tuning.ButtonHeight);
            float heading = ClayUi.S(ClayUi.Tuning.BodyLine), row = ClayUi.S(RowHeight);
            float width = Mathf.Min(ClayUi.S(Width), Screen.width - ClayUi.S(ClayUi.Tuning.Margin) * 2f);
            float inner = width - pad * 2f;

            var rowCounts = new int[groups.Count];
            for (int i = 0; i < groups.Count; i++) rowCounts[i] = groups[i].Rows.Count;
            Layout layout = LayOut(rowCounts, scale, Screen.height);
            float[] heights = layout.GroupHeights, tops = layout.GroupTops;
            int[] columns = layout.GroupColumns;
            float content = layout.ContentHeight, viewport = layout.ViewportHeight, range = layout.ScrollRange;
            _scroll = Mathf.Clamp(_scroll, 0f, range / scale);
            float offset = _scroll * scale;
            LastContentHeight = content;
            LastViewportHeight = viewport;
            LastColumns = layout.Columns;

            float height = layout.PanelHeight;
            var home = new Rect((Screen.width - width) * 0.5f, (Screen.height - height) * 0.5f, width, height);
            Rect panel = _ui.SlideIn(SlideSlot, "open", home, new Vector2(0f, ClayUi.S(SlideFrom)));
            LastRect = panel;
            _ui.Tile(panel, ClayUi.Tuning.GlazeCream);

            float x = panel.x + pad, y = panel.y + pad;
            _ui.Label(new Rect(x, y, inner, titleRow), ControlsStrings.Title, ClayText.Heading, ClayUi.Tuning.KilnInk);
            y += titleRow + gap;

            var view = new Rect(x, y, inner, viewport);
            float bar = range > 0f ? ClayUi.S(ScrollBarWidth) + gap : 0f;
            float columnWidth = (inner - bar - ClayUi.S(ColumnGap)) * 0.5f;
            GUI.BeginGroup(view);
            for (int i = 0; i < groups.Count; i++)
            {
                float gx = columns[i] * (columnWidth + ClayUi.S(ColumnGap));
                float gy = tops[i] - offset;
                if (gy > viewport || gy + heights[i] < 0f) continue;
                _ui.Label(new Rect(gx, gy, columnWidth, heading), groups[i].Group.title, ClayText.Strong,
                    ClayUi.Tuning.FiredTerracotta);
                gy += heading + ClayUi.S(HeadingGap);
                foreach (ControlsTable.Row entry in groups[i].Rows)
                {
                    if (gy + row >= 0f && gy <= viewport) _ui.KeyRow(new Rect(gx, gy, columnWidth, row), entry.text, entry.keys);
                    gy += row;
                }
            }
            GUI.EndGroup();
            if (range > 0f)
            {
                var track = new Rect(view.xMax - ClayUi.S(ScrollBarWidth), view.y, ClayUi.S(ScrollBarWidth), viewport);
                _ui.Tile(track, ClayUi.Tuning.PanelShade);
                float thumb = Mathf.Max(ClayUi.S(RowHeight), viewport * viewport / content);
                float thumbY = track.y + (viewport - thumb) * (offset / range);
                _ui.Tile(new Rect(track.x, thumbY, track.width, thumb), ClayUi.Tuning.KilnInk);
            }
            y += viewport + gap;

            float backWidth = Mathf.Min(inner, _ui.Measure(ControlsStrings.Back, ClayText.Strong) +
                _ui.KeycapWidth(ControlsStrings.BackKey) + pad * 3f);
            var back = new Rect(panel.xMax - pad - backWidth, y, backWidth, button);
            if (_ui.Button(back, "front-end.controls.back", ControlsStrings.Back, ControlsStrings.BackKey, true) && IsOpen) Close();
        }
    }
}
