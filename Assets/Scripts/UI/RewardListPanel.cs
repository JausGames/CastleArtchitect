using System;
using System.Collections.Generic;
using CastleArchitect.Siege;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace CastleArchitect.UI
{
    /// <summary>
    /// Story 079, the Sandbox reward list (UX spec <c>front-end-screens.md</c>, "Sandbox attack panel"): a centred modal with one
    /// switch per Siege reward, grouped by its category in the data file's order. The rewards that only move credits are
    /// listed greyed. A switched reward stays on until switched off. Display and requests only: the switching is
    /// <see cref="SiegeDirector.SwitchReward"/>'s. Up/Down/Tab move, Enter flips, Left/Right set off/on, Esc closes (through
    /// the front end's Esc order, at the Save/Load step).
    /// </summary>
    public sealed class RewardListPanel : MonoBehaviour
    {
        private const string TitleText = "Rewards";
        private const string OnText = "On";
        private const string OffText = "Off";
        private const string CloseText = "Close";
        private const string CloseKey = "Esc";
        private const string CreditNote = "Needs credits: not in Sandbox";
        private const string HintText = "A reward stays on until you switch it off. It applies to the next attack.";

        // Layout, in 1080p pixels.
        private const float ColumnWidth = 360f;
        private const float RowHeight = 40f;
        private const float CloseWidth = 200f;
        private const int MinColumns = 2;
        private const float DisabledTrackInset = 4f;

        private static RewardListPanel s_active;

        [SerializeField] private SiegeDirector _director;

        private readonly FocusList _focus = new FocusList();
        private readonly List<RewardDef> _focusable = new List<RewardDef>(); // the switch at each focus index
        private ClayUi _ui;
        private IDisposable _escStep;
        private bool _open;
        private bool _closeRequested;
        private bool _resumePending;
        private int _closedFrame = -1;

        /// <summary>Whether the list is up, or closed this frame (so the key that closed it is not reused).</summary>
        public static bool HoldsInput => s_active != null && (s_active._open || Time.frameCount <= s_active._closedFrame);

        /// <summary>Whether the list is up.</summary>
        public bool IsOpen => _open;

        /// <summary>Bind the director when authoring a scene through Unity Editor APIs.</summary>
        public void Configure(SiegeDirector director) => _director = director;

        /// <summary>Open the list. Does nothing while rewards cannot be switched (<see cref="SiegeDirector.CanSwitchRewards"/>).</summary>
        public void Open()
        {
            if (_open || _director == null || !_director.CanSwitchRewards) return;
            _open = true;
            _closeRequested = false;
            _resumePending = false;
            s_active = this;
            _focus.Blur();
            _director.Placement.SetEditingAllowed(false);
        }

        /// <summary>Close the list; building resumes on the next frame.</summary>
        public void Close()
        {
            if (!_open) return;
            _open = false;
            _closedFrame = Time.frameCount;
            _resumePending = true;
        }

        // Every scene with a siege director gets one list, so no scene file or scene build script needs editing.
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
            var director = FindFirstObjectByType<SiegeDirector>();
            if (director != null && director.GetComponent<RewardListPanel>() == null)
                director.gameObject.AddComponent<RewardListPanel>().Configure(director);
        }

        private void Start()
        {
            _ui = new ClayUi();
            var frontEnd = FindFirstObjectByType<FrontEndRoot>();
            if (frontEnd != null && frontEnd.Esc != null)
                _escStep = frontEnd.Esc.Register("Reward list", EscTier.SaveLoad, () => _open, Close);
        }

        private void OnDestroy()
        {
            _escStep?.Dispose();
            _ui?.Dispose();
            if (s_active == this) s_active = null;
        }

        private void Update()
        {
            if (_closeRequested)
            {
                _closeRequested = false;
                Close();
            }
            if (_open)
            {
                // An attack started, or the phase moved on, under the list: it has nothing left to do.
                if (!_director.CanSwitchRewards || !_director.Phases.BuildingAllowed)
                {
                    Close();
                    return;
                }
                if (_director.Placement.EditingAllowed) _director.Placement.SetEditingAllowed(false);
                Keyboard keyboard = Keyboard.current;
                if (_escStep == null && keyboard != null && keyboard.escapeKey.wasPressedThisFrame) Close();
            }
            else if (_resumePending && Time.frameCount > _closedFrame)
            {
                // One frame late, so the key that closed the list does not also reach the Build tools.
                _resumePending = false;
                if (_director.Phases.BuildingAllowed && _director.EndState == SiegeEndState.None)
                    _director.Placement.SetEditingAllowed(true);
            }
        }

        private void OnGUI()
        {
            GUI.depth = -50; // over the HUD, set before the first open frame too
            if (!_open || _ui == null) return;
            _focus.Begin(Event.current);
            _ui.Scrim(ClayUi.Tuning.PauseScrimAlpha);

            List<List<RewardDef>> groups = Groups();
            float pad = ClayUi.Tuning.Pad, gap = ClayUi.Tuning.Gap;
            float chrome = pad * 2f + ClayUi.Tuning.TitleRowHeight + gap + ClayUi.Tuning.BodyLine * 2f + gap +
                ClayUi.Tuning.ButtonHeight;
            List<int> columnOf = Columns(groups, Screen.height / ClayUi.Scale - ClayUi.Tuning.Margin * 2f - chrome,
                out int columns, out float body);

            float width = ClayUi.S(pad * 2f + columns * ColumnWidth + (columns - 1) * pad);
            float height = ClayUi.S(chrome + body);
            var panel = new Rect((Screen.width - width) * 0.5f, (Screen.height - height) * 0.5f, width, height);
            _ui.Tile(panel, ClayUi.Tuning.GlazeCream);

            float x = panel.x + ClayUi.S(pad);
            float inner = panel.width - ClayUi.S(pad) * 2f;
            float y = panel.y + ClayUi.S(pad);
            float icon = ClayUi.S(ClayUi.Tuning.IconSize);
            float titleRow = ClayUi.S(ClayUi.Tuning.TitleRowHeight);
            _ui.Icon(new Rect(x, y + (titleRow - icon) * 0.5f, icon, icon), ClayIcon.Selected, ClayUi.Tuning.FiredTerracotta);
            _ui.Label(new Rect(x + icon + ClayUi.S(gap), y, inner - icon - ClayUi.S(gap), titleRow), TitleText, ClayText.Heading,
                ClayUi.Tuning.KilnInk);
            y += titleRow + ClayUi.S(gap);

            _focusable.Clear();
            RewardDef described = null;
            var bottoms = new float[columns];
            for (int g = 0; g < groups.Count; g++)
            {
                int column = columnOf[g];
                float left = x + column * ClayUi.S(ColumnWidth + pad);
                described = DrawGroup(groups[g], left, y + bottoms[column], ClayUi.S(ColumnWidth)) ?? described;
                bottoms[column] += ClayUi.S(GroupHeight(groups[g]) + gap);
            }
            y += ClayUi.S(body);

            _ui.Label(new Rect(x, y, inner, ClayUi.S(ClayUi.Tuning.BodyLine * 2f)),
                described != null ? described.Name + ": " + described.Describe() : HintText, ClayText.Body, ClayUi.Tuning.KilnInk,
                TextAnchor.MiddleLeft, true);
            y += ClayUi.S(ClayUi.Tuning.BodyLine * 2f + gap);

            var close = new Rect(panel.xMax - ClayUi.S(pad + CloseWidth), y, ClayUi.S(CloseWidth),
                ClayUi.S(ClayUi.Tuning.ButtonHeight));
            FocusState focus = _focus.Add(FocusKind.Button, true, close);
            bool clicked = _ui.Button(close, "reward-list-close", CloseText, CloseKey, true);
            if (focus.Focused) _ui.FocusRing(close);
            if (clicked || focus.Activated) _closeRequested = true; // closed in Update, after this pass
        }

        // One category: its name, the note for the credit rewards, then a switch each. Returns the reward under the mouse or
        // the keyboard focus, or null.
        private RewardDef DrawGroup(List<RewardDef> group, float x, float y, float width)
        {
            float line = ClayUi.S(ClayUi.Tuning.BodyLine);
            _ui.Label(new Rect(x, y, width, line), group[0].Category.ToUpperInvariant(), ClayText.Strong, ClayUi.Tuning.KilnInk);
            y += line;
            if (!SandboxScenario.CanSwitch(group[0]))
            {
                _ui.Label(new Rect(x, y, width, line), CreditNote, ClayText.Small, ClayUi.Tuning.KilnInk);
                y += line;
            }
            RewardDef described = null;
            foreach (RewardDef def in group)
            {
                var row = new Rect(x, y, width, ClayUi.S(RowHeight));
                y += row.height;
                if (row.Contains(Event.current.mousePosition)) described = def;
                if (!SandboxScenario.CanSwitch(def))
                {
                    DrawDisabled(row, def.Name);
                    continue;
                }
                FocusState focus = _focus.Add(FocusKind.Toggle, true, row);
                _focusable.Add(def);
                if (focus.Focused) described = def;
                bool on = _director.Rewards.StacksOf(def.Id) > 0;
                bool next = _ui.Toggle(row, "reward-" + def.Id, def.Name, on, OnText, OffText, focus);
                if (next != on) _director.SwitchReward(def.Id, next);
            }
            return described;
        }

        // A switch that cannot be used: greyed name, "Off" and a flat track, no click.
        private void DrawDisabled(Rect row, string name)
        {
            float inset = ClayUi.S(ClayUi.Tuning.Gap);
            var track = new Rect(row.xMax - inset - ClayUi.S(ClayUi.Tuning.ToggleWidth),
                row.y + (row.height - ClayUi.S(ClayUi.Tuning.ToggleHeight)) * 0.5f, ClayUi.S(ClayUi.Tuning.ToggleWidth),
                ClayUi.S(ClayUi.Tuning.ToggleHeight));
            float state = _ui.Measure(OffText, ClayText.Strong);
            _ui.Label(new Rect(row.x + inset, row.y, track.x - row.x - state - inset * 3f, row.height), name, ClayText.Body,
                ClayUi.Tuning.InnerLine);
            _ui.Label(new Rect(track.x - inset - state, row.y, state, row.height), OffText, ClayText.Strong,
                ClayUi.Tuning.InnerLine, TextAnchor.MiddleRight);
            _ui.Tile(track, ClayUi.Tuning.PanelShade);
            float knobInset = ClayUi.S(DisabledTrackInset);
            float knob = track.height - knobInset * 2f;
            _ui.Tile(new Rect(track.x + knobInset, track.y + knobInset, knob, knob), ClayUi.Tuning.InvalidGrey);
        }

        // The rewards by category, categories in the order the data file first names them.
        private List<List<RewardDef>> Groups()
        {
            var groups = new List<List<RewardDef>>();
            foreach (RewardDef def in _director.Rewards.Settings.Rewards)
            {
                List<RewardDef> group = groups.Find(g => g[0].Category == def.Category);
                if (group == null) groups.Add(group = new List<RewardDef>());
                group.Add(def);
            }
            return groups;
        }

        private static float GroupHeight(List<RewardDef> group) => ClayUi.Tuning.BodyLine *
            (SandboxScenario.CanSwitch(group[0]) ? 1f : 2f) + group.Count * RowHeight;

        // Which column each group goes in: groups fill a column in order while they fit `room` (1080p pixels), in two
        // columns at least; a larger UI scale needs more.
        private static List<int> Columns(List<List<RewardDef>> groups, float room, out int columns, out float tallest)
        {
            float total = 0f;
            foreach (List<RewardDef> group in groups) total += GroupHeight(group) + ClayUi.Tuning.Gap;
            float limit = Mathf.Min(room, total / MinColumns);
            foreach (List<RewardDef> group in groups) limit = Mathf.Max(limit, GroupHeight(group));
            while (true)
            {
                var columnOf = new List<int>(groups.Count);
                int column = 0;
                float used = 0f;
                tallest = 0f;
                foreach (List<RewardDef> group in groups)
                {
                    float height = GroupHeight(group);
                    if (used > 0f && used + height > limit)
                    {
                        column++;
                        used = 0f;
                    }
                    columnOf.Add(column);
                    tallest = Mathf.Max(tallest, used + height);
                    used += height + ClayUi.Tuning.Gap;
                }
                columns = column + 1;
                // At the even split the groups may need a third column although two would fit the screen: try taller ones.
                if (columns <= MinColumns || limit >= room) return columnOf;
                limit = Mathf.Min(room, limit + RowHeight);
            }
        }
    }
}
