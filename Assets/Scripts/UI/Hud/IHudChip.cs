using UnityEngine;

namespace CastleArchitect.UI
{
    /// <summary>
    /// One chip in the phase panel's chip row (story 065): the panel splits the row's width evenly between its visible chips,
    /// in <see cref="Order"/>. A chip is its own class in its own file, registered from that file with
    /// <see cref="HudFrame.RegisterChip{T}"/>, so a story adds a chip (080: credits) without editing the phase slot.
    /// The built-in wave and enemy chips use orders 100 and 110; a chip that leads the row (credits, spec "Siege HUD")
    /// takes a lower number.
    /// </summary>
    public interface IHudChip
    {
        /// <summary>Its place in the row: lower first.</summary>
        int Order { get; }

        /// <summary>Whether the chip shows in this phase and mode.</summary>
        bool Visible(HudContext context);

        /// <summary>Draw the chip into its rect (inside <c>OnGUI</c>), usually with <see cref="ClayUi.Chip"/>.</summary>
        void Draw(Rect rect, HudContext context);
    }
}
