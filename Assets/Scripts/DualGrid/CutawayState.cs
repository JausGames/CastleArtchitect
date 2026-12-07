using System;

namespace CastleArchitect.DualGrid
{
    /// <summary>
    /// The cutaway view by level (story 025, <c>design/game-brief.md</c> building-tool item 23): a view-only plane that hides
    /// every piece above a cut level so the floor plan of that level reads. Owned by <see cref="DualCastleView"/>, which draws
    /// it; the placement controller drives it from Q / E / X; the siege suspends it during Test. It never touches placement:
    /// only drawing and picking read it. Levels count from 0 on the ground.
    /// </summary>
    public sealed class CutawayState
    {
        /// <summary>Raised after any change to <see cref="Enabled"/>, <see cref="CutLevel"/> or <see cref="Suspended"/>.</summary>
        public event Action Changed;

        /// <summary>Whether the player has cutaway switched on (key X). Independent of <see cref="CutLevel"/>.</summary>
        public bool Enabled { get; private set; }

        /// <summary>The highest level that stays drawn when cutaway is on; <see cref="int.MaxValue"/> until the player picks one.</summary>
        public int CutLevel { get; private set; } = int.MaxValue;

        /// <summary>Whether the siege has put cutaway aside (during Test). The level and <see cref="Enabled"/> are kept.</summary>
        public bool Suspended { get; private set; }

        /// <summary>Whether the cut is applied now: switched on and not suspended.</summary>
        public bool Active => Enabled && !Suspended;

        /// <summary>The highest level still drawn: <see cref="CutLevel"/> while <see cref="Active"/>, otherwise <see cref="int.MaxValue"/> (nothing hidden).</summary>
        public int HiddenAbove => Active ? CutLevel : int.MaxValue;

        /// <summary>
        /// Switch cutaway on or off, leaving the cut level as it is. With no level picked yet, the cut starts at
        /// <paramref name="highestLevel"/>, the highest built level.
        /// </summary>
        public void Toggle(int highestLevel)
        {
            Enabled = !Enabled;
            if (CutLevel == int.MaxValue) CutLevel = highestLevel;
            Changed?.Invoke();
        }

        /// <summary>Lower the cut by one level (not below 0) and switch cutaway on. <paramref name="highestLevel"/> is the highest built level.</summary>
        public void Lower(int highestLevel) => Move(Math.Min(CutLevel, highestLevel) - 1, highestLevel);

        /// <summary>Raise the cut by one level (not above <paramref name="highestLevel"/>, the highest built level) and switch cutaway on.</summary>
        public void Raise(int highestLevel) => Move(Math.Min(CutLevel, highestLevel) + 1, highestLevel);

        /// <summary>Cut at exactly <paramref name="level"/> (at least 0) and switch cutaway on; used by the launch argument.</summary>
        public void Set(int level)
        {
            Enabled = true;
            CutLevel = Math.Max(0, level);
            Changed?.Invoke();
        }

        /// <summary>Put cutaway aside or bring it back; the siege does this around Test. Does nothing when the value is unchanged.</summary>
        public void SetSuspended(bool suspended)
        {
            if (Suspended == suspended) return;
            Suspended = suspended;
            Changed?.Invoke();
        }

        private void Move(int level, int highestLevel)
        {
            Enabled = true;
            CutLevel = Math.Clamp(level, 0, highestLevel);
            Changed?.Invoke();
        }
    }
}
