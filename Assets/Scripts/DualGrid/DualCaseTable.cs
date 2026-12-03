using System;

namespace CastleArchitect.DualGrid
{
    /// <summary>The six shapes a quad's <c>Here</c> nibble takes under rotation of its four corners (story 031).</summary>
    public enum DualCase
    {
        /// <summary>No corner occupied.</summary>
        Empty,
        /// <summary>One corner.</summary>
        Corner,
        /// <summary>Two adjacent corners.</summary>
        Edge,
        /// <summary>Two opposite corners: two quarters that touch only at the quad centre.</summary>
        Diagonal,
        /// <summary>Three corners (a concave corner).</summary>
        Inner,
        /// <summary>All four corners.</summary>
        Full
    }

    /// <summary>Maps each of the 16 <c>Here</c> values to its canonical case and rotation (story 031).</summary>
    public static class DualCaseTable
    {
        private static readonly (DualCase Case, int Rotation)[] Table = BuildTable();

        /// <summary>
        /// The case of <paramref name="here"/> and the smallest rotation r (0-3) for which
        /// <c>Rotate(Canonical(case), r) == here</c>. Only the low four bits are read.
        /// </summary>
        public static (DualCase Case, int Rotation) Classify(byte here) => Table[here & 0xF];

        /// <summary>The representative nibble of a case: the one whose rotation is 0.</summary>
        public static byte Canonical(DualCase dualCase)
        {
            switch (dualCase)
            {
                case DualCase.Corner: return 0b0001;
                case DualCase.Edge: return 0b0011;
                case DualCase.Diagonal: return 0b0101;
                case DualCase.Inner: return 0b0111;
                case DualCase.Full: return 0b1111;
                default: return 0;
            }
        }

        /// <summary>Rotate a nibble so that corner i moves to corner (i + rotation) mod 4.</summary>
        public static byte Rotate(byte nibble, int rotation)
        {
            int turn = ((rotation % 4) + 4) % 4;
            return (byte)(((nibble << turn) | (nibble >> (4 - turn))) & 0xF);
        }

        private static (DualCase Case, int Rotation)[] BuildTable()
        {
            var table = new (DualCase, int)[16];
            var assigned = new bool[16];
            foreach (DualCase dualCase in Enum.GetValues(typeof(DualCase)))
                for (int rotation = 0; rotation < 4; rotation++)
                {
                    byte value = Rotate(Canonical(dualCase), rotation);
                    if (assigned[value]) continue;
                    assigned[value] = true;
                    table[value] = (dualCase, rotation);
                }
            return table;
        }
    }
}
