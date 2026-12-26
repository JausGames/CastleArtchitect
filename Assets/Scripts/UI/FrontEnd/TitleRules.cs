using System;
using System.Collections.Generic;
using System.Globalization;
using CastleArchitect.Mode;
using UnityEngine.InputSystem;

namespace CastleArchitect.UI
{
    /// <summary>The buttons of the Title column, top to bottom (the seed field sits between Sandbox and Load castle).</summary>
    public enum TitleEntry
    {
        /// <summary>Back to the game (Esc); only when Title was opened from play.</summary>
        Resume,
        /// <summary>Continue the autosaved Siege run (Enter); only when story 086's save query finds one.</summary>
        Continue,
        /// <summary>A new Siege run on the board shown in the seed field (N).</summary>
        NewSiege,
        /// <summary>Sandbox on the board shown in the seed field (B).</summary>
        Sandbox,
        /// <summary>Open a saved castle in Sandbox, on the board it was built on (Ctrl+O).</summary>
        LoadCastle,
        /// <summary>The Settings screen (S, story 062).</summary>
        Settings,
        /// <summary>The Controls screen (H, story 063).</summary>
        Controls,
        /// <summary>The Unit legend (U, story 066).</summary>
        Units,
        /// <summary>The Quit confirm (Q).</summary>
        Quit
    }

    /// <summary>What story 086's save query says about the Siege autosave.</summary>
    public enum RunSaveState
    {
        /// <summary>No autosave: Continue is hidden.</summary>
        None,
        /// <summary>An autosave that can be read: Continue shows with its wave.</summary>
        Readable,
        /// <summary>An autosave that cannot be read: Continue is replaced by a line with the Refused X.</summary>
        Unreadable
    }

    /// <summary>The Siege autosave as Title sees it.</summary>
    public readonly struct RunSave
    {
        /// <summary>Whether there is one and whether it can be read.</summary>
        public readonly RunSaveState State;
        /// <summary>The wave the saved run is at (counted from 1), when <see cref="RunSaveState.Readable"/>.</summary>
        public readonly int Wave;

        private RunSave(RunSaveState state, int wave)
        {
            State = state;
            Wave = wave;
        }

        /// <summary>No autosave (always, until story 086).</summary>
        public static RunSave None => new RunSave(RunSaveState.None, 0);

        /// <summary>A readable autosave at <paramref name="wave"/>.</summary>
        public static RunSave Readable(int wave) => new RunSave(RunSaveState.Readable, Math.Max(1, wave));

        /// <summary>An autosave that cannot be read.</summary>
        public static RunSave Unreadable => new RunSave(RunSaveState.Unreadable, 0);

        /// <inheritdoc />
        public override string ToString() => State == RunSaveState.Readable ? "autosave at wave " + Wave
            : State == RunSaveState.Unreadable ? "autosave unreadable" : "no autosave";
    }

    /// <summary>Which new-board confirm a Title button needs.</summary>
    public enum BoardConfirmKind
    {
        /// <summary>None: nothing would be lost.</summary>
        None,
        /// <summary>"Start a new run? Your run at wave {n} will be lost."</summary>
        RunLost,
        /// <summary>"Start an empty board? This castle is not saved. Ctrl+S saves it first."</summary>
        CastleUnsaved
    }

    /// <summary>A new-board confirm to show, or none.</summary>
    public readonly struct BoardConfirmNeed
    {
        /// <summary>Which confirm.</summary>
        public readonly BoardConfirmKind Kind;
        /// <summary>The wave of the run that would be lost, for <see cref="BoardConfirmKind.RunLost"/>.</summary>
        public readonly int Wave;

        /// <summary>A confirm.</summary>
        public BoardConfirmNeed(BoardConfirmKind kind, int wave = 0)
        {
            Kind = kind;
            Wave = wave;
        }

        /// <summary>Whether a confirm shows.</summary>
        public bool Asks => Kind != BoardConfirmKind.None;

        /// <summary>The confirm's line.</summary>
        public string Line => Kind == BoardConfirmKind.RunLost ? TitleStrings.RunLost(Wave)
            : Kind == BoardConfirmKind.CastleUnsaved ? TitleStrings.CastleUnsaved : string.Empty;

        /// <inheritdoc />
        public override string ToString() => Kind == BoardConfirmKind.RunLost ? "RunLost (wave " + Wave + ")" : Kind.ToString();
    }

    /// <summary>What the Title's rules read about the game under it.</summary>
    public struct TitleContext
    {
        /// <summary>Whether Title was opened from play (Pause → Title screen).</summary>
        public bool FromPlay;
        /// <summary>The mode being played under a Title opened from play.</summary>
        public GameMode PlayMode;
        /// <summary>The wave the run under it is at (counted from 1).</summary>
        public int PlayWave;
        /// <summary>Whether the Siege run under it is autosaved (story 086; false until then).</summary>
        public bool RunAutosaved;
        /// <summary>Whether the castle under it changed since it was saved or loaded (Sandbox).</summary>
        public bool CastleUnsaved;
        /// <summary>The Siege autosave.</summary>
        public RunSave Save;
    }

    /// <summary>
    /// The Title's rules (story 061; UX spec <c>front-end-screens.md</c>, "States &amp; Variants" and "Interaction Map"):
    /// which buttons show, which is primary, which keys choose them, when a new-board confirm is needed, and the run a
    /// mode button asks for. Plain C# so the EditMode tests read it directly.
    /// </summary>
    public static class TitleRules
    {
        /// <summary>The seed field takes at most this many digits, so every typed seed is a whole number.</summary>
        public const int SeedMaxDigits = 9;

        /// <summary>The buttons that show, top to bottom, for the variant and the screens that exist (062, 063, 066).</summary>
        public static List<TitleEntry> Entries(bool fromPlay, RunSave save, bool settings, bool controls, bool units)
        {
            var entries = new List<TitleEntry>();
            if (fromPlay) entries.Add(TitleEntry.Resume);
            if (save.State == RunSaveState.Readable) entries.Add(TitleEntry.Continue);
            entries.Add(TitleEntry.NewSiege);
            entries.Add(TitleEntry.Sandbox);
            entries.Add(TitleEntry.LoadCastle);
            if (settings) entries.Add(TitleEntry.Settings);
            if (controls) entries.Add(TitleEntry.Controls);
            if (units) entries.Add(TitleEntry.Units);
            entries.Add(TitleEntry.Quit);
            return entries;
        }

        /// <summary>The primary (terracotta, Enter): Resume, else Continue, else New Siege run.</summary>
        public static TitleEntry Primary(bool fromPlay, RunSave save) => fromPlay ? TitleEntry.Resume
            : save.State == RunSaveState.Readable ? TitleEntry.Continue : TitleEntry.NewSiege;

        /// <summary>Whether the button starts a board (and so locks the column and may show the loading line).</summary>
        public static bool StartsBoard(TitleEntry entry) => entry == TitleEntry.Continue || entry == TitleEntry.NewSiege ||
                                                            entry == TitleEntry.Sandbox || entry == TitleEntry.LoadCastle;

        /// <summary>
        /// The confirm <paramref name="entry"/> needs: exactly when work would be lost. New Siege run over a readable
        /// autosave loses that run. From play, leaving an unsaved Sandbox castle loses it, and leaving a Siege run that is
        /// not autosaved (every run until story 086) loses it; Continue keeps a Siege run. An unreadable autosave needs no
        /// confirm.
        /// </summary>
        public static BoardConfirmNeed ConfirmFor(TitleEntry entry, TitleContext context)
        {
            if (!StartsBoard(entry)) return new BoardConfirmNeed(BoardConfirmKind.None);
            if (entry == TitleEntry.NewSiege && context.Save.State == RunSaveState.Readable)
                return new BoardConfirmNeed(BoardConfirmKind.RunLost, context.Save.Wave);
            if (!context.FromPlay) return new BoardConfirmNeed(BoardConfirmKind.None);
            if (context.PlayMode == GameMode.Sandbox)
                return new BoardConfirmNeed(context.CastleUnsaved ? BoardConfirmKind.CastleUnsaved : BoardConfirmKind.None);
            if (entry == TitleEntry.Continue || context.RunAutosaved) return new BoardConfirmNeed(BoardConfirmKind.None);
            return new BoardConfirmNeed(BoardConfirmKind.RunLost, Math.Max(1, context.PlayWave));
        }

        /// <summary>
        /// The entry a key chooses, if it shows in <paramref name="shown"/>: N, B, Ctrl+O, S, H, U, Q. With Ctrl held only
        /// O counts, so Ctrl+S (save) is never Settings. Enter (the primary) and Esc (the Esc order) are not here.
        /// </summary>
        public static TitleEntry? EntryForKey(Key key, bool control, IReadOnlyList<TitleEntry> shown)
        {
            TitleEntry? entry;
            if (control) entry = key == Key.O ? TitleEntry.LoadCastle : (TitleEntry?)null;
            else
            {
                switch (key)
                {
                    case Key.N: entry = TitleEntry.NewSiege; break;
                    case Key.B: entry = TitleEntry.Sandbox; break;
                    case Key.S: entry = TitleEntry.Settings; break;
                    case Key.H: entry = TitleEntry.Controls; break;
                    case Key.U: entry = TitleEntry.Units; break;
                    case Key.Q: entry = TitleEntry.Quit; break;
                    default: entry = null; break;
                }
            }
            if (!entry.HasValue || shown == null) return entry;
            for (int i = 0; i < shown.Count; i++)
                if (shown[i] == entry.Value) return entry;
            return null;
        }

        /// <summary>
        /// The seed typed in the field, or null for Random (an empty field). The field takes digits only and at most
        /// <see cref="SeedMaxDigits"/>, so any text it holds parses; anything else is Random.
        /// </summary>
        public static int? TypedSeed(string seedText)
        {
            if (string.IsNullOrEmpty(seedText) || seedText.Length > SeedMaxDigits) return null;
            for (int i = 0; i < seedText.Length; i++)
                if (seedText[i] < '0' || seedText[i] > '9') return null;
            return int.Parse(seedText, NumberStyles.None, CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// The run a mode button asks for: the typed seed (the same board in either mode), or a new random seed from
        /// <paramref name="randomSeed"/> when the field shows Random.
        /// </summary>
        public static RunSettings RunFor(GameMode mode, string seedText, Func<int> randomSeed)
        {
            if (randomSeed == null) throw new ArgumentNullException(nameof(randomSeed));
            int? typed = TypedSeed(seedText);
            return typed.HasValue ? new RunSettings(mode, typed.Value, SeedSource.Typed)
                : new RunSettings(mode, randomSeed(), SeedSource.Random);
        }

        /// <summary>
        /// Whether the loading line shows: after <paramref name="threshold"/> seconds of building, or at once when the last
        /// board took longer than that to build (<paramref name="lastBuildSeconds"/>; its build blocks the frames, so the
        /// line must already be up when it starts).
        /// </summary>
        public static bool ShowsLoading(float elapsed, float threshold, float lastBuildSeconds) =>
            elapsed > threshold || lastBuildSeconds > threshold;
    }
}
