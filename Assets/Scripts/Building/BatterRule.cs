using CastleArchitect.DualGrid;

namespace CastleArchitect.Building
{
    /// <summary>
    /// The tuning of battered bases (story 019, <c>design/game-brief.md</c> expansion item 17), from the flat <c>batter_*</c>
    /// keys of <c>WaveData.json</c> (schema in <c>WaveData.md</c>).
    /// </summary>
    public sealed class BatterSettings
    {
        /// <summary>The widest foot allowed, as a fraction of the empty quarter, so flares facing each other never meet.</summary>
        public const float MaxWidth = 0.45f;

        /// <summary>A base is battered when more than this many blocks stand on it without a gap. At least 0.</summary>
        public int Height { get; }

        /// <summary>How far the foot reaches into the empty quarter, as a fraction of that quarter, from 0 to <see cref="MaxWidth"/>.</summary>
        public float Width { get; }

        /// <summary>Extra maximum health of a battered level-0 block, as a fraction of its health (0.5 is +50%). At least 0.</summary>
        public float HealthBonus { get; }

        /// <summary>Create the settings; the height is raised to 0, the width clamped to [0, <see cref="MaxWidth"/>], the bonus raised to 0.</summary>
        public BatterSettings(int height, float width, float healthBonus)
        {
            Height = height < 0 ? 0 : height;
            Width = width < 0f ? 0f : width > MaxWidth ? MaxWidth : width;
            HealthBonus = healthBonus < 0f ? 0f : healthBonus;
        }
    }

    /// <summary>
    /// The battered-base rule (story 019). Pure and static, so the view and the health model read the same answer. A ground
    /// point is battered when its level-0 block is a Wall or a Tower and more than <see cref="BatterSettings.Height"/> blocks stand
    /// on it without a gap. Support columns are not blocks and do not count; houses, the keep, gates and columns are never battered.
    /// </summary>
    public static class BatterRule
    {
        /// <summary>Whether the ground point <paramref name="vertex"/> is battered. False when <paramref name="settings"/> is null.</summary>
        public static bool IsBattered(VertexCastleState state, int vertex, BatterSettings settings)
        {
            if (settings == null) return false;
            var ground = new VertexAddress(vertex, 0);
            if (!state.Contains(ground)) return false;
            CellShape shape = VertexClassifier.Classify(state, ground);
            if (shape != CellShape.Wall && shape != CellShape.Tower) return false;
            int stack = 0;
            while (stack < state.LevelCap && state.Contains(new VertexAddress(vertex, stack))) stack++;
            return stack > settings.Height;
        }

        /// <summary>
        /// Whether the flare of battered point <paramref name="vertex"/> reaches toward its grid neighbour: the neighbour's
        /// level-0 quarter is empty (no block, column or stair), is dry (story 029: the wall meets the moat with a straight face,
        /// so no foot hangs over the water) and is not a gate or gatehouse.
        /// </summary>
        public static bool FlaresToward(VertexCastleState state, int vertex, int neighbor, BatterSettings settings)
        {
            if (!IsBattered(state, vertex, settings)) return false;
            var other = new VertexAddress(neighbor, 0);
            return !state.Contains(other) && !state.IsColumn(other) && !state.IsStair(other) && !state.IsWater(neighbor) &&
                !VertexClassifier.IsGateway(VertexClassifier.Classify(state, other));
        }
    }
}
