using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using CastleArchitect.Building;
using CastleArchitect.DualGrid;
using CastleArchitect.Mode;
using CastleArchitect.Siege;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace CastleArchitect.UI
{
    /// <summary>
    /// HUD frame demo for story 065 (AC-4), started by <c>--hud-demo &lt;state&gt;</c>: fills every placeholder slot with
    /// stub content at the UX spec's wireframe sizes, so the layout of the mode screens can be seen and checked before
    /// their stories build them. States: <c>siege-build</c>, <c>siege-wave</c>, <c>siege-review</c>, <c>sandbox-build</c>,
    /// <c>sandbox-attack</c>, <c>sandbox-report</c>. The mode comes from the state; a <c>-wave</c> or <c>-attack</c> state
    /// starts the wave; a <c>-review</c> or <c>-report</c> state needs <c>--siege-demo damage-review</c> beside it (ending
    /// a wave is the director's own). <c>--ui-gallery-scale 150</c> (story 058) sets <see cref="ClayUi.UserScale"/>. Once
    /// the panels have settled it logs one <c>EVIDENCE hud-demo</c> line: every panel's rect, whether any two panels
    /// overlap (slots, help panel, stats panel) and whether any leaves the screen. <c>--hud-click-check</c> then clicks
    /// the centre of every panel with a virtual mouse (never the real desktop), logs whether the castle changed
    /// (<c>EVIDENCE hud-click-check</c>) and quits. Stub labels are test text, not game strings. Does nothing without the
    /// argument.
    /// </summary>
    public sealed class HudDemoStage : MonoBehaviour
    {
        private const string Argument = "--hud-demo";
        private const string ScaleArgument = "--ui-gallery-scale";
        private const string ClickCheckArgument = "--hud-click-check";
        private const int CheckFrame = 100;
        private const int ClickSettleFrames = 4;
        private const int ControlGrid = 8;

        // Stub sizes in 1080p pixels, from the spec's wireframes: padding 16 each side, title line 26, chip rows 40,
        // buttons 48, small lines 22, gaps 8.
        private const float NextWaveHeight = 158f;         // title, unit icon row, challenge line and bonus line
        private const float BetweenWavesHeight = 200f;     // title, two buttons, counts line
        private const float AttackSetupHeight = 736f;      // title row, heading, 7 counters, sides, extras, Attack
        private const float AttackSetupFolded = 180f;      // title row, summary row, Attack
        private const float RewardsListHeight = 132f;      // header, three rewards
        private const float RewardsListFolded = 58f;       // header
        private const float CardWidth = 300f;
        private const float CardHeight = 360f;
        private const float EndOfRunWidth = 520f;
        private const float EndOfRunHeight = 428f;         // title, 64 px number, words, best, report, board, 3 buttons

        private enum StubKind { Panel, Picker, Modal }

        private string _state;
        private HudFrame _frame;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            string[] args = Environment.GetCommandLineArgs();
            string state = Arg(args, Argument);
            if (state == null) return;
            if (int.TryParse(Arg(args, ScaleArgument), NumberStyles.Integer, CultureInfo.InvariantCulture, out int percent))
                ClayUi.UserScale = percent / 100f;
            Application.runInBackground = true;
            new GameObject(nameof(HudDemoStage)).AddComponent<HudDemoStage>()._state = state;
        }

        private static string Arg(string[] args, string name)
        {
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == name) return args[i + 1];
            return null;
        }

        private IEnumerator Start()
        {
            // The frame makes its slots in its own Start.
            while (_frame == null || _frame.Slots.Count == 0)
            {
                _frame = FindFirstObjectByType<HudFrame>();
                yield return null;
            }
            SiegeDirector director = _frame.Director;
            while (director.Spawner == null) yield return null;

            bool sandbox = _state.StartsWith("sandbox", StringComparison.Ordinal);
            _frame.OverrideMode(sandbox ? GameMode.Sandbox : GameMode.Siege);
            AttackSetupSlot.ReplacesPhasePanel = sandbox;
            var places = new List<HudPlaceholderSlot>();
            foreach (IHudSlot slot in _frame.Slots)
                if (slot is HudPlaceholderSlot place) places.Add(place);
            foreach (HudPlaceholderSlot place in places) _frame.AddSlot(Stub(place));

            if ((_state.EndsWith("-wave", StringComparison.Ordinal) || _state.EndsWith("-attack", StringComparison.Ordinal)) &&
                director.Phases.Current == GamePhase.Build)
                director.StartWave();

            for (int i = 0; i < CheckFrame; i++) yield return null;
            Debug.Log(Check());
            if (Array.IndexOf(Environment.GetCommandLineArgs(), ClickCheckArgument) < 0) yield break;
            yield return ClickCheck();
            Application.Quit();
        }

        private void OnDestroy() => AttackSetupSlot.ReplacesPhasePanel = false;

        private StubSlot Stub(HudPlaceholderSlot place)
        {
            switch (place)
            {
                case NextWaveSlot _: return new StubSlot(_frame, place, StubKind.Panel, "NEXT WAVE", NextWaveHeight, 0f);
                case BetweenWavesSlot _:
                    return new StubSlot(_frame, place, StubKind.Panel, "BETWEEN WAVES", BetweenWavesHeight, 0f);
                case AttackSetupSlot _:
                    return new StubSlot(_frame, place, StubKind.Panel, "SANDBOX · ATTACK SETUP", AttackSetupHeight,
                        AttackSetupFolded);
                case RewardsListSlot _:
                    return new StubSlot(_frame, place, StubKind.Panel, "REWARDS", RewardsListHeight, RewardsListFolded);
                case RewardPickerSlot _:
                    return new StubSlot(_frame, place, StubKind.Picker, "REWARD", CardHeight, 0f);
                case EndOfRunSlot _:
                    return new StubSlot(_frame, place, StubKind.Modal, "THE KEEP HAS FALLEN", EndOfRunHeight, 0f);
                default: return new StubSlot(_frame, place, StubKind.Panel, place.GetType().Name, BetweenWavesHeight, 0f);
            }
        }

        // Every panel's footprint, then any pair of different panels that overlap and any panel off the screen.
        private string Check()
        {
            var names = new List<string>();
            var rects = new List<Rect>();
            Footprints(names, rects);
            HudContext context = _frame.Context;

            var line = new StringBuilder();
            line.Append("EVIDENCE hud-demo ").Append(_state).Append(": scale ")
                .Append(ClayUi.UserScale.ToString(CultureInfo.InvariantCulture)).Append(", screen ")
                .Append(Screen.width).Append('x').Append(Screen.height).Append(", phase ").Append(context.Phase)
                .Append(", mode ").Append(context.Mode).Append(", panels:");
            for (int i = 0; i < rects.Count; i++)
                line.Append(' ').Append(names[i]).Append(' ').Append(Describe(rects[i])).Append(';');
            var overlaps = new List<string>();
            var offScreen = new List<string>();
            for (int i = 0; i < rects.Count; i++)
            {
                Rect r = rects[i];
                if (r.xMin < 0f || r.yMin < 0f || r.xMax > Screen.width || r.yMax > Screen.height) offScreen.Add(names[i]);
                for (int j = i + 1; j < rects.Count; j++)
                    if (names[i] != names[j] && r.Overlaps(rects[j])) overlaps.Add(names[i] + " / " + names[j]);
            }
            line.Append(" overlaps ").Append(overlaps.Count == 0 ? "none" : string.Join(", ", overlaps))
                .Append("; off-screen ").Append(offScreen.Count == 0 ? "none" : string.Join(", ", offScreen));
            return line.ToString();
        }

        // AC-2 without the real desktop: a virtual Input System mouse clicks the centre of every panel and the block count
        // must not change. A control click on open board must place a block, or the check proves nothing (logged).
        private IEnumerator ClickCheck()
        {
            var names = new List<string>();
            var rects = new List<Rect>();
            Footprints(names, rects);
            BlockPlacementController placement = _frame.Director.Placement;
            var mouse = InputSystem.AddDevice<Mouse>();
            mouse.MakeCurrent();
            var line = new StringBuilder();
            line.Append("EVIDENCE hud-click-check ").Append(_state).Append(": phase ").Append(_frame.Context.Phase)
                .Append(", editing ").Append(placement.EditingAllowed ? "on" : "off").Append(';');
            bool anyChanged = false;
            for (int i = 0; i < rects.Count; i++)
            {
                int before = BlockCount(placement);
                yield return Click(mouse, rects[i].center);
                int after = BlockCount(placement);
                anyChanged |= after != before;
                line.Append(' ').Append(names[i]).Append(after == before ? " no change;" : " CHANGED " + (after - before) + ";");
            }

            // Control: the first board point clear of every panel where a click does place a block.
            bool controlPlaced = false;
            for (int gx = 1; gx < ControlGrid && !controlPlaced; gx++)
            for (int gy = 1; gy < ControlGrid && !controlPlaced; gy++)
            {
                var point = new Vector2(Screen.width * gx / (float)ControlGrid, Screen.height * gy / (float)ControlGrid);
                bool clear = true;
                foreach (Rect rect in rects) clear &= !rect.Contains(point);
                if (!clear) continue;
                int before = BlockCount(placement);
                yield return Click(mouse, point);
                if (BlockCount(placement) == before) continue;
                controlPlaced = true;
                line.Append(" control board click at ").Append(Describe(new Rect(point, Vector2.zero))).Append(" placed a block;");
            }
            if (!controlPlaced) line.Append(" control: no board click placed a block (editing off or no free point);");
            line.Append(" result ").Append(anyChanged ? "FAIL: a panel click changed the castle" : "no panel click changed the castle");
            Debug.Log(line.ToString());
            InputSystem.RemoveDevice(mouse);
        }

        private static IEnumerator Click(Mouse mouse, Vector2 gui)
        {
            var position = new Vector2(gui.x, Screen.height - gui.y);
            InputSystem.QueueStateEvent(mouse, new MouseState { position = position });
            yield return null;
            InputSystem.QueueStateEvent(mouse, new MouseState { position = position }.WithButton(MouseButton.Left));
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(mouse, new MouseState { position = position }.WithButton(MouseButton.Left, false));
            for (int i = 0; i < ClickSettleFrames; i++) yield return null;
        }

        private static int BlockCount(BlockPlacementController placement)
        {
            int count = 0;
            foreach (KeyValuePair<VertexAddress, BlockRecord> unused in placement.VertexState.Blocks) count++;
            return count;
        }

        // Every visible slot's click rects, then the help panel and the stats panel as drawn.
        private void Footprints(List<string> names, List<Rect> rects)
        {
            HudArrangement arrangement = _frame.Arrange();
            HudContext context = _frame.Context;
            var hits = new List<Rect>();
            for (int i = 0; i < arrangement.Slots.Count; i++)
            {
                if (!arrangement.Visible[i]) continue;
                hits.Clear();
                arrangement.Slots[i].HitRects(arrangement.Rects[i], context, arrangement.Collapsed[i], hits);
                string name = arrangement.Slots[i] is StubSlot stub ? "stub " + stub.Place.GetType().Name
                    : arrangement.Slots[i].GetType().Name;
                if (arrangement.Collapsed[i]) name += " (collapsed)";
                foreach (Rect hit in hits)
                {
                    names.Add(name);
                    rects.Add(hit);
                }
            }
            if (_frame.Director.Placement.EditingAllowed)
            {
                names.Add("help panel");
                rects.Add(_frame.Director.Placement.HelpPanel);
            }
            if (StatsPanel.DrawnRect.height > 0f)
            {
                names.Add(StatsPanel.FoldRequested ? "stats panel (folded)" : "stats panel");
                rects.Add(StatsPanel.DrawnRect);
            }
        }

        private static string Describe(Rect r) =>
            string.Format(CultureInfo.InvariantCulture, "({0:0},{1:0} {2:0}x{3:0})", r.x, r.y, r.width, r.height);

        /// <summary>Stub content in a placeholder's place: its zone, order, fold and states, at a wireframe size.</summary>
        private sealed class StubSlot : IHudSlot
        {
            private readonly HudFrame _frame;
            private readonly StubKind _kind;
            private readonly string _title;
            private readonly float _height;
            private readonly float _folded;

            public readonly HudPlaceholderSlot Place;

            public StubSlot(HudFrame frame, HudPlaceholderSlot place, StubKind kind, string title, float height,
                float folded)
            {
                _frame = frame;
                Place = place;
                _kind = kind;
                _title = title;
                _height = height;
                _folded = folded;
            }

            public HudZone Zone => Place.Zone;
            public int Order => Place.Order;
            public bool Collapsible => Place.Collapsible;
            public HudFold Fold => HudFold.Auto;
            public bool Visible(HudContext context) => Place.InState(context);
            public void Tick(HudContext context) { }

            public float Height(float width, HudContext context) => _kind == StubKind.Picker
                ? ClayUi.S(CardHeight + ClayUi.Tuning.Gap + ClayUi.Tuning.ButtonHeight)
                : ClayUi.S(_height);

            public float CollapsedHeight(float width, HudContext context) => ClayUi.S(_folded);

            public void HitRects(Rect rect, HudContext context, bool collapsed, List<Rect> into)
            {
                switch (_kind)
                {
                    case StubKind.Picker:
                        foreach (Rect card in Cards(rect)) into.Add(card);
                        into.Add(ButtonRow(rect));
                        break;
                    case StubKind.Modal: into.Add(Modal(rect)); break;
                    default: into.Add(rect); break;
                }
            }

            public void Draw(Rect rect, HudContext context, bool collapsed)
            {
                ClayUi ui = _frame.Ui;
                string note = "stub · story " + Place.OwnerStory + (collapsed ? " · collapsed" : string.Empty);
                switch (_kind)
                {
                    case StubKind.Picker:
                        Rect[] cards = Cards(rect);
                        for (int i = 0; i < cards.Length; i++)
                            Panel(ui, cards[i], _title + " " + (i + 1), note);
                        Rect row = ButtonRow(rect);
                        float gap = ClayUi.S(ClayUi.Tuning.Gap);
                        float half = (row.width - gap) * 0.5f;
                        ui.Tile(new Rect(row.x, row.y, half, row.height), ClayUi.Tuning.PanelShade);
                        ui.Tile(new Rect(row.x + half + gap, row.y, half, row.height), ClayUi.Tuning.PanelShade);
                        break;
                    case StubKind.Modal:
                        Panel(ui, Modal(rect), _title, note);
                        break;
                    default:
                        Panel(ui, rect, _title, note);
                        break;
                }
            }

            // A cream tile with its title, the stub note and Panel Shade bars where the rows will be.
            private static void Panel(ClayUi ui, Rect rect, string title, string note)
            {
                ui.Tile(rect, ClayUi.Tuning.GlazeCream);
                float pad = ClayUi.S(ClayUi.Tuning.Pad);
                float gap = ClayUi.S(ClayUi.Tuning.Gap);
                float line = ClayUi.S(ClayUi.Tuning.BodyLine);
                float x = rect.x + pad;
                float width = rect.width - pad * 2f;
                float y = rect.y + pad;
                ui.Label(new Rect(x, y, width, line), title, ClayText.Strong, ClayUi.Tuning.KilnInk);
                if (y + line * 2f <= rect.yMax - pad)
                {
                    y += line;
                    ui.Label(new Rect(x, y, width, line), note, ClayText.Small, ClayUi.Tuning.InnerLine);
                }
                y += line + gap;
                float bar = ClayUi.S(ClayUi.Tuning.ChipHeight);
                while (y + bar <= rect.yMax - pad)
                {
                    ui.Tile(new Rect(x, y, width, bar), ClayUi.Tuning.PanelShade);
                    y += bar + gap;
                }
            }

            // Three cards in a row at their spec width, narrowed to fit the width the centre gives.
            private static Rect[] Cards(Rect rect)
            {
                float gap = ClayUi.S(ClayUi.Tuning.Gap);
                float width = Mathf.Min(ClayUi.S(CardWidth), (rect.width - gap * 2f) / 3f);
                float total = width * 3f + gap * 2f;
                float x = rect.center.x - total * 0.5f;
                var cards = new Rect[3];
                for (int i = 0; i < 3; i++) cards[i] = new Rect(x + i * (width + gap), rect.y, width, ClayUi.S(CardHeight));
                return cards;
            }

            private static Rect ButtonRow(Rect rect)
            {
                Rect[] cards = Cards(rect);
                float top = cards[0].yMax + ClayUi.S(ClayUi.Tuning.Gap);
                return new Rect(cards[0].x, top, cards[2].xMax - cards[0].x, ClayUi.S(ClayUi.Tuning.ButtonHeight));
            }

            private static Rect Modal(Rect rect)
            {
                float width = Mathf.Min(ClayUi.S(EndOfRunWidth), rect.width);
                return new Rect(rect.center.x - width * 0.5f, rect.y, width, rect.height);
            }
        }
    }
}
