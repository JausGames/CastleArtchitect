using System;
using System.Collections.Generic;
using System.Text;
using CastleArchitect.DualGrid;
using CastleArchitect.Grid;
using UnityEngine;

namespace CastleArchitect.Building
{
    /// <summary>How the walls of one house block are drawn (story 048).</summary>
    public enum HouseStyle
    {
        /// <summary>Plain plaster in the player's house colour.</summary>
        Plaster,
        /// <summary>A full stone storey: levels 0 and 1 of a house that has a framed storey above and a wall or tower beside it.</summary>
        Stone,
        /// <summary>Plaster panels between timber beams: every storey from block level 2 up.</summary>
        Framed
    }

    /// <summary>
    /// House styles (story 048, <c>design/game-brief.md</c> item 20), derived from the castle only. Pure and static like
    /// <see cref="DecorRule"/>: nothing is saved, nothing enters undo, and the player cannot choose a style.
    /// A house is one connected group of House blocks (same point level, neighbouring points, or the same point one level up
    /// or down), as for the door of story 047. Levels are block levels: the ground is level 0.
    /// <list type="bullet">
    /// <item>Level 2 and above: <see cref="HouseStyle.Framed"/>.</item>
    /// <item>Level 0 and 1: stone when the house reaches level 2 or higher (it has a framed storey) and a Wall or Tower block at level 1 or higher stands beside any point of the house, otherwise plaster.
    /// The stone belongs to the whole house.</item>
    /// <item>A stone storey is the house's own plaster piece drawn in the wall's stone material, with stone corner blocks, a stone window and a ledge where the storey above starts.</item>
    /// </list>
    /// Keeps, gates, columns and stairs are never walls or towers here.
    /// </summary>
    public static class HouseStyleRule
    {
        /// <summary>First block level that is timber framed.</summary>
        public const int FirstFramedLevel = 2;

        /// <summary>First block level of a wall or tower beside a house that gives the house a stone base.</summary>
        public const int FirstStoneBaseNeighbourLevel = 1;

        /// <summary>The style of every House block of <paramref name="castle"/>, using <paramref name="classify"/> for shapes.</summary>
        /// <param name="castle">The castle to read; never changed.</param>
        /// <param name="classify">Shape of a block; defaults to the castle's own classification.</param>
        public static Dictionary<VertexAddress, HouseStyle> Compute(VertexCastleState castle, Func<VertexAddress, CellShape> classify = null) =>
            Compute(castle, classify, new Workspace(), new Dictionary<VertexAddress, HouseStyle>());

        /// <summary>
        /// The same, reusing the collections of <paramref name="workspace"/> and filling <paramref name="styles"/> (cleared first): the view
        /// computes the styles after every edit (story 048 AC-10).
        /// </summary>
        public static Dictionary<VertexAddress, HouseStyle> Compute(VertexCastleState castle, Func<VertexAddress, CellShape> classify,
            Workspace workspace, Dictionary<VertexAddress, HouseStyle> styles)
        {
            classify ??= castle.Classify;
            styles.Clear();
            List<VertexAddress> houses = workspace.Houses, group = workspace.Group;
            HashSet<VertexAddress> isHouse = workspace.IsHouse, seen = workspace.Seen;
            Queue<VertexAddress> pending = workspace.Pending;
            houses.Clear();
            isHouse.Clear();
            seen.Clear();
            foreach (var block in castle.Blocks)
                if (classify(block.Key) == CellShape.House) houses.Add(block.Key);
            houses.Sort(Order);
            foreach (var house in houses) isHouse.Add(house);
            foreach (var first in houses)
            {
                if (!seen.Add(first)) continue;
                group.Clear();
                pending.Enqueue(first);
                while (pending.Count > 0)
                {
                    var at = pending.Dequeue();
                    group.Add(at);
                    foreach (int next in castle.Topology.GetVertexNeighbors(at.VertexIndex)) Visit(new VertexAddress(next, at.Level), isHouse, seen, pending);
                    Visit(new VertexAddress(at.VertexIndex, at.Level - 1), isHouse, seen, pending);
                    Visit(new VertexAddress(at.VertexIndex, at.Level + 1), isHouse, seen, pending);
                }
                bool stoneBase = false, framed = false;
                foreach (var at in group) if (at.Level >= FirstFramedLevel) framed = true;
                // A stone base needs a framed storey as well: without one the wall beside it changes nothing.
                if (framed)
                    foreach (var at in group)
                    {
                        if (stoneBase) break;
                        foreach (int next in castle.Topology.GetVertexNeighbors(at.VertexIndex))
                        {
                            for (int level = FirstStoneBaseNeighbourLevel; level < castle.LevelCap && !stoneBase; level++)
                            {
                                var beside = new VertexAddress(next, level);
                                if (!castle.Contains(beside)) continue;
                                CellShape shape = classify(beside);
                                stoneBase = shape == CellShape.Wall || shape == CellShape.Tower;
                            }
                            if (stoneBase) break;
                        }
                    }
                foreach (var at in group)
                {
                    HouseStyle style;
                    if (at.Level >= FirstFramedLevel) style = HouseStyle.Framed;
                    else if (!(stoneBase && framed)) style = HouseStyle.Plaster;
                    else style = HouseStyle.Stone;
                    styles[at] = style;
                }
            }
            return styles;
        }

        private static void Visit(VertexAddress next, HashSet<VertexAddress> isHouse, HashSet<VertexAddress> seen, Queue<VertexAddress> pending)
        {
            if (isHouse.Contains(next) && seen.Add(next)) pending.Enqueue(next);
        }

        private static readonly Comparison<VertexAddress> Order = (a, b) =>
            a.VertexIndex == b.VertexIndex ? a.Level.CompareTo(b.Level) : a.VertexIndex.CompareTo(b.VertexIndex);

        /// <summary>The scratch collections of <see cref="Compute(VertexCastleState, Func{VertexAddress, CellShape}, Workspace, Dictionary{VertexAddress, HouseStyle})"/>; keep one per caller.</summary>
        public sealed class Workspace
        {
            internal readonly List<VertexAddress> Houses = new List<VertexAddress>(), Group = new List<VertexAddress>();
            internal readonly HashSet<VertexAddress> IsHouse = new HashSet<VertexAddress>(), Seen = new HashSet<VertexAddress>();
            internal readonly Queue<VertexAddress> Pending = new Queue<VertexAddress>();
        }

        /// <summary>One line per house block, sorted by point then level, for a sample's log.</summary>
        public static string Describe(IReadOnlyDictionary<VertexAddress, HouseStyle> styles)
        {
            var keys = new List<VertexAddress>(styles.Keys);
            keys.Sort((a, b) => a.VertexIndex == b.VertexIndex ? a.Level.CompareTo(b.Level) : a.VertexIndex.CompareTo(b.VertexIndex));
            var text = new StringBuilder();
            foreach (var key in keys) text.Append(key.VertexIndex).Append('@').Append(key.Level).Append('=').Append(styles[key]).Append(' ');
            return text.ToString().TrimEnd();
        }

        /// <summary>Compute the styles of a sample castle and log them under <paramref name="sample"/>.</summary>
        public static Dictionary<VertexAddress, HouseStyle> ComputeAndLog(VertexCastleState castle, string sample, Func<VertexAddress, CellShape> classify = null)
        {
            var styles = Compute(castle, classify);
            Debug.Log("[house-styles] " + sample + ": " + styles.Count + " blocks: " + Describe(styles));
            return styles;
        }
    }
}
