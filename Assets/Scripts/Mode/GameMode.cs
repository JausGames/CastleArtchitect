namespace CastleArchitect.Mode
{
    /// <summary>
    /// Which game the player is in (story 070, brief item 29): the endless roguelike <see cref="Siege"/> or the free-build
    /// <see cref="Sandbox"/>. Chosen by the <c>--mode</c> launch argument until the menu exists (UX stories 058–066).
    /// </summary>
    public enum GameMode
    {
        /// <summary>The endless roguelike siege run. The default.</summary>
        Siege,

        /// <summary>Free building with optional attacks.</summary>
        Sandbox
    }

    /// <summary>Where a run's board seed came from.</summary>
    public enum SeedSource
    {
        /// <summary>No seed was given: a new random board for this run.</summary>
        Random,

        /// <summary>The player typed it (<c>--seed</c>).</summary>
        Typed,

        /// <summary>
        /// A demo, validation or lighting stage was launched without <c>--seed</c>: the scene's own seed is kept, because
        /// those stages place their castles on fixed points of that board.
        /// </summary>
        Scene
    }
}
