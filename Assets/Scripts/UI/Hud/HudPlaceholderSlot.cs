using System.Collections.Generic;
using UnityEngine;

namespace CastleArchitect.UI
{
    /// <summary>
    /// A reserved place in the HUD frame for a panel a later story builds (story 065). It knows its zone, its order and
    /// the spec's states for the panel (<see cref="InState"/>), and stays hidden because it has nothing to draw yet. The
    /// owner story replaces the body of its file (it may implement <see cref="IHudSlot"/> directly) and keeps the file,
    /// the zone, the order and the registration, so no other file changes. Demo stages wrap a placeholder in stub content
    /// to check the layout (<see cref="HudDemoStage"/>).
    /// </summary>
    public abstract class HudPlaceholderSlot : IHudSlot
    {
        /// <inheritdoc/>
        public abstract HudZone Zone { get; }

        /// <inheritdoc/>
        public abstract int Order { get; }

        /// <summary>The story that fills this slot, for logs and stub labels.</summary>
        public abstract string OwnerStory { get; }

        /// <summary>The phases, modes and end screens the panel belongs to (UX spec "States &amp; Variants").</summary>
        public abstract bool InState(HudContext context);

        /// <summary>Whether the slot has anything to draw: false until its owner story fills it.</summary>
        protected virtual bool HasContent => false;

        /// <inheritdoc/>
        public bool Visible(HudContext context) => HasContent && InState(context);

        /// <inheritdoc/>
        public virtual float Height(float width, HudContext context) => 0f;

        /// <inheritdoc/>
        public virtual bool Collapsible => false;

        /// <inheritdoc/>
        public virtual float CollapsedHeight(float width, HudContext context) => Height(width, context);

        /// <inheritdoc/>
        public HudFold Fold => HudFold.Auto;

        /// <inheritdoc/>
        public virtual void Draw(Rect rect, HudContext context, bool collapsed) { }

        /// <inheritdoc/>
        public virtual void HitRects(Rect rect, HudContext context, bool collapsed, List<Rect> into) => into.Add(rect);

        /// <inheritdoc/>
        public virtual void Tick(HudContext context) { }
    }
}
