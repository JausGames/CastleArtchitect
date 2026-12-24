using System;

namespace CastleArchitect.UI
{
    /// <summary>The front-end state over the game phases (story 060, UX spec <c>front-end-screens.md</c>).</summary>
    public enum FrontEndState
    {
        /// <summary>The title screen (story 061 draws it). The phase underneath is frozen.</summary>
        Title,
        /// <summary>The game is played: the phases run and world input reaches the board.</summary>
        Playing,
        /// <summary>The Pause modal is up. The phase underneath is frozen.</summary>
        Paused
    }

    /// <summary>
    /// The front-end state machine (story 060): <see cref="FrontEndState.Title"/>, <see cref="FrontEndState.Playing"/>
    /// and <see cref="FrontEndState.Paused"/>, over the game phases. It is not a game phase and never touches the
    /// <c>PhaseMachine</c>: while it is not Playing the phase is frozen by whoever listens to
    /// <see cref="FrontEndChanged"/> (world input lock, attack freeze, HUD). Plain C#, made and owned by
    /// <see cref="FrontEndRoot"/>; not a singleton.
    /// </summary>
    public sealed class FrontEndController
    {
        /// <summary>Make a controller in <paramref name="initial"/> (Playing until story 061 opens Title at launch).</summary>
        public FrontEndController(FrontEndState initial = FrontEndState.Playing)
        {
            State = initial;
        }

        /// <summary>The current state.</summary>
        public FrontEndState State { get; private set; }

        /// <summary>Raised after every change with (old, new).</summary>
        public event Action<FrontEndState, FrontEndState> FrontEndChanged;

        /// <summary>Whether Title was opened from play (Pause → Title screen), so Resume and Esc go back to the game.</summary>
        public bool TitleFromPlay { get; private set; }

        /// <summary>Whether the phases run and world input reaches the board.</summary>
        public bool IsPlaying => State == FrontEndState.Playing;

        /// <summary>From Playing, open Pause. Returns false, changing nothing, from any other state.</summary>
        public bool Pause() => State == FrontEndState.Playing && Change(FrontEndState.Paused);

        /// <summary>
        /// Back to the game: from Pause, or from a Title that was opened from play. Returns false, changing nothing,
        /// from Playing or from a launch Title (nothing to resume).
        /// </summary>
        public bool Resume()
        {
            if (State == FrontEndState.Paused) return Change(FrontEndState.Playing);
            if (State == FrontEndState.Title && TitleFromPlay)
            {
                TitleFromPlay = false;
                return Change(FrontEndState.Playing);
            }
            return false;
        }

        /// <summary>
        /// From Pause, open Title (Pause → "Title screen"); Resume then goes back to the game. Returns false, changing
        /// nothing, from any other state. The caller hides the Title screen button during an attack.
        /// </summary>
        public bool OpenTitleFromPause()
        {
            if (State != FrontEndState.Paused) return false;
            TitleFromPlay = true;
            return Change(FrontEndState.Title);
        }

        /// <summary>
        /// From a Title, start playing a board the Title chose (story 061: Continue, New Siege run, Sandbox). The board
        /// is new, so there is nothing to resume afterwards. Returns false, changing nothing, unless on Title.
        /// </summary>
        public bool StartFromTitle()
        {
            if (State != FrontEndState.Title) return false;
            TitleFromPlay = false;
            return Change(FrontEndState.Playing);
        }

        private bool Change(FrontEndState next)
        {
            FrontEndState old = State;
            State = next;
            FrontEndChanged?.Invoke(old, next);
            return true;
        }
    }
}
