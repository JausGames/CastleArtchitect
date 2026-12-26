using System;
using System.Collections.Generic;
using CastleArchitect.Pathfinding;

namespace CastleArchitect.Siege
{
    /// <summary>One group of a wave's formation (story 075): the side of the board it comes from.</summary>
    public sealed class FormationGroup
    {
        /// <summary>The side the group comes from, 0 to 5 (<see cref="BoardSides"/>), or <see cref="BoardSides.Any"/> for any side.</summary>
        public int Side { get; }

        /// <summary>Create a group from <paramref name="side"/> (0 to 5, or <see cref="BoardSides.Any"/>).</summary>
        public FormationGroup(int side)
        {
            if (side != BoardSides.Any && !BoardSides.IsSide(side))
                throw new ArgumentOutOfRangeException(nameof(side), side, "a side is 0 to 5, or BoardSides.Any");
            Side = side;
        }
    }

    /// <summary>
    /// How a wave arrives (story 075, brief item 34): one big column, or several groups at once, never one group after another. Every
    /// group starts within <see cref="Window"/> seconds of the wave's start: group g at <see cref="StartTime"/>. Each type of the wave's
    /// mix is split evenly over the groups (<see cref="ShareOf"/>), and each group spawns at the wave's spawn rate divided by the number
    /// of groups, so the wave's whole pace stays its spawn rate. A wave without a formation is <see cref="Column"/>.
    /// Story 084's wave generator builds waves with <c>new WaveDefinition(mix, spawnRate, formation)</c>.
    /// </summary>
    public sealed class WaveFormation
    {
        /// <summary>One column from any side, with no window: the wave as it spawned before story 075.</summary>
        public static readonly WaveFormation Column = new WaveFormation(new[] { new FormationGroup(BoardSides.Any) }, 0f);

        /// <summary>The groups, in order; group 0 starts first.</summary>
        public IReadOnlyList<FormationGroup> Groups { get; }

        /// <summary>Seconds within which every group starts (<c>formation_window</c>); 0 starts them all at once.</summary>
        public float Window { get; }

        /// <summary>
        /// Create a formation of <paramref name="groups"/> (at least one) that all start within <paramref name="window"/> seconds
        /// (0 or more).
        /// </summary>
        public WaveFormation(IReadOnlyList<FormationGroup> groups, float window)
        {
            if (groups == null || groups.Count == 0) throw new ArgumentException("a formation has at least one group", nameof(groups));
            if (!(window >= 0f)) throw new ArgumentOutOfRangeException(nameof(window), window, "the window is 0 seconds or more");
            Groups = groups;
            Window = window;
        }

        /// <summary>
        /// A formation of one group per side of <paramref name="sides"/> (each 0 to 5, or <see cref="BoardSides.Any"/>), starting within
        /// <paramref name="window"/> seconds.
        /// </summary>
        public static WaveFormation FromSides(IReadOnlyList<int> sides, float window)
        {
            if (sides == null) throw new ArgumentNullException(nameof(sides));
            var groups = new FormationGroup[sides.Count];
            for (int i = 0; i < groups.Length; i++) groups[i] = new FormationGroup(sides[i]);
            return new WaveFormation(groups, window);
        }

        /// <summary>Whether the wave comes as one column (one group).</summary>
        public bool IsColumn => Groups.Count == 1;

        /// <summary>Seconds after the wave's start at which group <paramref name="group"/> starts: <c>group * Window / groups</c>.</summary>
        public float StartTime(int group) => group * Window / Groups.Count;

        /// <summary>
        /// How many of <paramref name="count"/> units of one type go to group <paramref name="group"/>: an even split, the remainder to
        /// the first groups (<c>count / groups + (group &lt; count % groups ? 1 : 0)</c>).
        /// </summary>
        public int ShareOf(int count, int group) => count / Groups.Count + (group < count % Groups.Count ? 1 : 0);
    }
}
