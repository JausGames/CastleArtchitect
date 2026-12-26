using System;

namespace CastleArchitect.Siege
{
    /// <summary>The three phases of a round (design/game-brief.md, core loop).</summary>
    public enum GamePhase
    {
        /// <summary>Calm: the player paints the castle.</summary>
        Build,
        /// <summary>Tense: a wave attacks, the player only watches.</summary>
        Test,
        /// <summary>Debrief: the wave is over, the player may still reshape the castle.</summary>
        Review
    }

    /// <summary>
    /// The single source of truth for the current phase (Brief MVP feature 5). Other systems read
    /// <see cref="Current"/> and subscribe to <see cref="PhaseChanged"/> instead of tracking phases themselves.
    /// Transitions are only legal along Build -> Test -> Review -> Build.
    /// </summary>
    public sealed class PhaseMachine
    {
        /// <summary>The phase the game is in. A new machine starts in Build.</summary>
        public GamePhase Current { get; private set; } = GamePhase.Build;

        /// <summary>Raised after a transition with (previous, new).</summary>
        public event Action<GamePhase, GamePhase> PhaseChanged;

        /// <summary>Whether the player may place or remove blocks: Build and Review only.</summary>
        public bool BuildingAllowed => Current != GamePhase.Test;

        /// <summary>The only phase that may follow <paramref name="phase"/>.</summary>
        public static GamePhase Next(GamePhase phase)
        {
            switch (phase)
            {
                case GamePhase.Build: return GamePhase.Test;
                case GamePhase.Test: return GamePhase.Review;
                default: return GamePhase.Build;
            }
        }

        /// <summary>
        /// Story 086: a run saved in Review resumes there without playing the wave again. Only from Build (a fresh machine);
        /// raises <see cref="PhaseChanged"/> with (Build, Review).
        /// </summary>
        public bool ResumeInReview()
        {
            if (Current != GamePhase.Build) return false;
            Current = GamePhase.Review;
            PhaseChanged?.Invoke(GamePhase.Build, GamePhase.Review);
            return true;
        }

        /// <summary>Move to <paramref name="next"/> if the transition table allows it; otherwise stay and return false.</summary>
        public bool TryTransition(GamePhase next)
        {
            if (next != Next(Current)) return false;
            GamePhase previous = Current;
            Current = next;
            PhaseChanged?.Invoke(previous, next);
            return true;
        }
    }
}
