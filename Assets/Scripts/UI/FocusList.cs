using System.Collections.Generic;
using UnityEngine;

namespace CastleArchitect.UI
{
    /// <summary>What a focusable item is; Left/Right reach only steppers, counters and toggles.</summary>
    public enum FocusKind
    {
        /// <summary>A button: Enter activates.</summary>
        Button,
        /// <summary>A <see cref="ClayUi.Stepper"/>: Left/Right step it.</summary>
        Stepper,
        /// <summary>A <see cref="ClayUi.Counter"/>: Left/Right step it.</summary>
        Counter,
        /// <summary>A <see cref="ClayUi.Toggle"/>: Left turns it off, Right on, Enter flips it.</summary>
        Toggle,
        /// <summary>A <see cref="ClayUi.ChoiceChip"/>: Enter flips it.</summary>
        Chip,
        /// <summary>A <see cref="ClayUi.TextField"/>: Left/Right stay with the caret.</summary>
        Field,
        /// <summary>A <see cref="ClayUi.Card"/>: Enter presses its button.</summary>
        Card
    }

    /// <summary>The keys a <see cref="FocusList"/> answers.</summary>
    public enum FocusKey
    {
        /// <summary>Up arrow: previous item.</summary>
        Up,
        /// <summary>Down arrow: next item.</summary>
        Down,
        /// <summary>Tab: next item (Shift+Tab: previous).</summary>
        Tab,
        /// <summary>Enter: activate the focused item.</summary>
        Enter,
        /// <summary>Left arrow: step the focused stepper, counter or toggle down.</summary>
        Left,
        /// <summary>Right arrow: step the focused stepper, counter or toggle up.</summary>
        Right
    }

    /// <summary>What one key did: the item it acted on, and whether it was activated or stepped.</summary>
    public readonly struct FocusResult
    {
        /// <summary>The item acted on, or -1.</summary>
        public readonly int Index;
        /// <summary>Enter on the item.</summary>
        public readonly bool Activated;
        /// <summary>Signed steps from Left/Right (±1, or ±5 with Shift).</summary>
        public readonly int Steps;
        /// <summary>True when the list used the key (the caller should not pass it on).</summary>
        public readonly bool Consumed;

        /// <summary>A result for item <paramref name="index"/>.</summary>
        public FocusResult(int index, bool activated, int steps, bool consumed)
        {
            Index = index;
            Activated = activated;
            Steps = steps;
            Consumed = consumed;
        }

        /// <summary>No key, or a key the list does not use.</summary>
        public static FocusResult None => new FocusResult(-1, false, 0, false);
    }

    /// <summary>One item's focus this pass, handed to its widget.</summary>
    public readonly struct FocusState
    {
        /// <summary>True when the item has keyboard focus (the widget draws the focus ring).</summary>
        public readonly bool Focused;
        /// <summary>True on the pass Enter activated it.</summary>
        public readonly bool Activated;
        /// <summary>Signed steps from Left/Right this pass.</summary>
        public readonly int Steps;
        /// <summary>True when a <see cref="FocusList"/> made it, so "not focused" means focus is on another item.</summary>
        public readonly bool Managed;

        /// <summary>A focus state; the gallery builds them directly to show the focused look.</summary>
        public FocusState(bool focused, bool activated = false, int steps = 0, bool managed = false)
        {
            Focused = focused;
            Activated = activated;
            Steps = steps;
            Managed = managed;
        }
    }

    /// <summary>
    /// Keyboard focus order for one panel (story 058, spec "Interaction Map"). Up/Down and Tab/Shift+Tab move and wrap,
    /// skipping disabled items; Enter activates; Left/Right go to the focused stepper, counter or toggle; moving the
    /// mouse over an item focuses it. Nothing is focused until the first key, so a mouse player sees no ring.
    /// <para>IMGUI use, each OnGUI pass: <c>Begin(Event.current)</c> first (it answers the key against the items of the
    /// last pass), then <c>Add</c> each item in order while drawing and hand its <see cref="FocusState"/> to the
    /// widget. Tests call <see cref="Clear"/>, <see cref="Add(FocusKind,bool)"/> and <see cref="Press"/> directly.</para>
    /// </summary>
    public sealed class FocusList
    {
        private readonly List<FocusKind> _kinds = new List<FocusKind>();
        private readonly List<bool> _enabled = new List<bool>();
        private FocusResult _pending = FocusResult.None;
        private Vector2 _lastMouse = new Vector2(float.NaN, float.NaN);
        private bool _mouseMoved;

        /// <summary>The focused item, or -1.</summary>
        public int Focused { get; private set; } = -1;

        /// <summary>The number of items added since the last <see cref="Clear"/> or <see cref="Begin"/>.</summary>
        public int Count => _kinds.Count;

        /// <summary>Forget the items (the focus index is kept, so a stable layout keeps its focus).</summary>
        public void Clear()
        {
            _kinds.Clear();
            _enabled.Clear();
        }

        /// <summary>Add an item; returns its index.</summary>
        public int Add(FocusKind kind, bool enabled = true)
        {
            _kinds.Add(kind);
            _enabled.Add(enabled);
            return _kinds.Count - 1;
        }

        /// <summary>Focus item <paramref name="index"/> if it exists and is enabled (mouse hover).</summary>
        public void Hover(int index)
        {
            if (index >= 0 && index < _kinds.Count && _enabled[index]) Focused = index;
        }

        /// <summary>Drop focus (a panel closing).</summary>
        public void Blur() => Focused = -1;

        /// <summary>Answer one key against the current items.</summary>
        public FocusResult Press(FocusKey key, bool shift)
        {
            switch (key)
            {
                case FocusKey.Down: return Move(+1);
                case FocusKey.Up: return Move(-1);
                case FocusKey.Tab: return Move(shift ? -1 : +1);
                case FocusKey.Enter:
                    if (!IsUsable(Focused)) return FocusResult.None;
                    return new FocusResult(Focused, true, 0, true);
                default:
                    if (!IsUsable(Focused)) return FocusResult.None;
                    FocusKind kind = _kinds[Focused];
                    if (kind != FocusKind.Stepper && kind != FocusKind.Counter && kind != FocusKind.Toggle)
                        return FocusResult.None;
                    return new FocusResult(Focused, false, ClayUi.PressSteps(key == FocusKey.Right ? 1 : -1, shift), true);
            }
        }

        /// <summary>
        /// Start an IMGUI pass: answer a key-down against the last pass's items (and use the event if the list took the
        /// key), note whether the mouse moved, then clear the items for this pass.
        /// </summary>
        public void Begin(Event e)
        {
            _pending = FocusResult.None;
            if (e.type == EventType.KeyDown && TryKey(e.keyCode, out FocusKey key))
            {
                _pending = Press(key, e.shift);
                if (_pending.Consumed) e.Use();
            }
            _mouseMoved = e.mousePosition != _lastMouse && !float.IsNaN(_lastMouse.x);
            _lastMouse = e.mousePosition;
            Clear();
        }

        /// <summary>Add an item drawn at <paramref name="rect"/>; returns its state for this pass.</summary>
        public FocusState Add(FocusKind kind, bool enabled, Rect rect)
        {
            int index = Add(kind, enabled);
            if (_mouseMoved && rect.Contains(_lastMouse)) Hover(index);
            bool targeted = _pending.Index == index;
            return new FocusState(Focused == index, targeted && _pending.Activated, targeted ? _pending.Steps : 0, true);
        }

        private FocusResult Move(int direction)
        {
            int count = _kinds.Count;
            if (count == 0) return FocusResult.None;
            int start = Focused >= 0 && Focused < count ? Focused : (direction > 0 ? -1 : count);
            for (int i = 1; i <= count; i++)
            {
                int index = ((start + direction * i) % count + count) % count;
                if (!_enabled[index]) continue;
                Focused = index;
                return new FocusResult(index, false, 0, true);
            }
            return FocusResult.None;
        }

        private bool IsUsable(int index) => index >= 0 && index < _kinds.Count && _enabled[index];

        private static bool TryKey(KeyCode code, out FocusKey key)
        {
            switch (code)
            {
                case KeyCode.UpArrow: key = FocusKey.Up; return true;
                case KeyCode.DownArrow: key = FocusKey.Down; return true;
                case KeyCode.Tab: key = FocusKey.Tab; return true;
                case KeyCode.Return:
                case KeyCode.KeypadEnter: key = FocusKey.Enter; return true;
                case KeyCode.LeftArrow: key = FocusKey.Left; return true;
                case KeyCode.RightArrow: key = FocusKey.Right; return true;
                default: key = FocusKey.Up; return false;
            }
        }
    }
}
