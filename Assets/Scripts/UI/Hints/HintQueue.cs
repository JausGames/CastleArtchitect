using System;
using System.Collections.Generic;
using CastleArchitect.Mode;

namespace CastleArchitect.UI
{
    /// <summary>
    /// Which hint is up (story 064): one at a time, the first unseen hint of the mode, in table order, whose condition
    /// holds. A later hint never pushes out the current one. The current hint is marked seen when it is first drawn, stays
    /// current while something hides it, and leaves when its condition stops holding or the player dismisses it. A plain
    /// class: the game reaches it through <see cref="HintDirector"/>.
    /// </summary>
    public sealed class HintQueue
    {
        private readonly IReadOnlyList<HintDef> _hints;
        private readonly SettingsStore _store;
        private readonly HintDef _forced;
        private bool _drawn;
        private bool _forcedDismissed;

        /// <summary>
        /// Make a queue over <paramref name="hints"/>. With <paramref name="forced"/> (<c>--hint</c>) that hint alone is up
        /// until dismissed, whatever its condition, the seen flags and the setting, and nothing is written.
        /// </summary>
        public HintQueue(IReadOnlyList<HintDef> hints, SettingsStore store, HintDef forced = null)
        {
            _hints = hints ?? throw new ArgumentNullException(nameof(hints));
            _store = store ?? throw new ArgumentNullException(nameof(store));
            _forced = forced;
        }

        /// <summary>The hint that is up, hidden or not; null when none is.</summary>
        public HintDef Current { get; private set; }

        /// <summary>Whether <see cref="Current"/> may be drawn now.</summary>
        public bool Showing { get; private set; }

        /// <summary>A hint was drawn for the first time (spec "Events Fired"), after it was marked seen.</summary>
        public event Action<string> HintShown;

        /// <summary>The player dismissed a hint.</summary>
        public event Action<string> HintDismissed;

        /// <summary>A drawn hint left because its condition stopped holding.</summary>
        public event Action<string> HintLeft;

        /// <summary>
        /// Take the game as it is now. <paramref name="isTrue"/> says whether a hint's condition holds.
        /// <paramref name="blocked"/>: nothing may show (menu, modal, save panel, end screen). <paramref name="pickerUp"/>:
        /// only the reward picker's own hint may show.
        /// </summary>
        public void Update(GameMode mode, Func<HintDef, bool> isTrue, bool blocked, bool pickerUp)
        {
            Showing = false;
            if (_forced != null)
            {
                Current = _forcedDismissed ? null : _forced;
            }
            else if (!_store.Hints)
            {
                Current = null;
                return;
            }
            else
            {
                if (Current != null && !(Current.ShowsIn(mode) && isTrue(Current))) Leave();
                if (blocked) return;
                if (Current == null) Pick(mode, isTrue, pickerUp);
            }
            Showing = Current != null && !blocked && (!pickerUp || Current.Trigger == HintTrigger.RewardPicker);
        }

        /// <summary>The current hint's tile was drawn: mark it seen and raise <see cref="HintShown"/>, the first time.</summary>
        public void MarkDrawn()
        {
            if (Current == null || _drawn) return;
            _drawn = true;
            if (_forced == null) _store.MarkHintSeen(Current.Id);
            HintShown?.Invoke(Current.Id);
        }

        /// <summary>"Got it": the current hint goes.</summary>
        public void Dismiss()
        {
            if (Current == null) return;
            string id = Current.Id;
            if (_forced != null) _forcedDismissed = true;
            Clear();
            HintDismissed?.Invoke(id);
        }

        /// <summary>"Hide all hints": turn the setting off (a forced hint writes nothing) and dismiss the current one.</summary>
        public void HideAll()
        {
            if (_forced == null) _store.Hints = false;
            Dismiss();
        }

        private void Pick(GameMode mode, Func<HintDef, bool> isTrue, bool pickerUp)
        {
            foreach (HintDef hint in _hints)
            {
                if (_store.IsHintSeen(hint.Id) || !hint.ShowsIn(mode)) continue;
                if (pickerUp && hint.Trigger != HintTrigger.RewardPicker) continue;
                if (hint.AfterSeen.Length > 0 && !_store.IsHintSeen(hint.AfterSeen)) continue;
                if (!isTrue(hint)) continue;
                Current = hint;
                _drawn = false;
                return;
            }
        }

        private void Leave()
        {
            string id = Current.Id;
            bool seen = _drawn;
            Clear();
            if (seen) HintLeft?.Invoke(id);
        }

        private void Clear()
        {
            Current = null;
            Showing = false;
            _drawn = false;
        }
    }
}
