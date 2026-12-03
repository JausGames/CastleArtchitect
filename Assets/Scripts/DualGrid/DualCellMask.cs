namespace CastleArchitect.DualGrid
{
    /// <summary>
    /// The three 4-bit corner nibbles that decide a dual cell's geometry (story 031). Bit i of a nibble is the quad's
    /// canonical corner i: <see cref="Here"/> at the cell's level, <see cref="Above"/> one level up, <see cref="Below"/>
    /// one level down.
    /// </summary>
    public readonly struct DualCellMask
    {
        /// <summary>Occupied corners at the cell's level.</summary>
        public byte Here { get; }

        /// <summary>Occupied corners one level above.</summary>
        public byte Above { get; }

        /// <summary>Occupied corners one level below.</summary>
        public byte Below { get; }

        /// <summary>Build a mask from its three nibbles.</summary>
        public DualCellMask(byte here, byte above, byte below)
        {
            Here = here;
            Above = above;
            Below = below;
        }

        /// <summary>The level's own nibble and the one above it packed in a byte: <c>Here | Above &lt;&lt; 4</c>.</summary>
        public int Key8 => Here | Above << 4;

        /// <summary>Whether corner <paramref name="corner"/> (0-3) is set in <paramref name="nibble"/>.</summary>
        public static bool Has(byte nibble, int corner) => (nibble >> corner & 1) != 0;
    }
}
