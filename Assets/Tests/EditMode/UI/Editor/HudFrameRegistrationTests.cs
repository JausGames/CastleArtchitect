using System.Collections.Generic;
using CastleArchitect.Mode;
using CastleArchitect.Siege;
using CastleArchitect.UI;
using NUnit.Framework;
using UnityEngine;

namespace CastleArchitect.Tests.UI
{
    /// <summary>
    /// Story 065 AC-5: a new slot is added by one new class and one <see cref="HudFrame.Register{T}"/> call, with no edit to
    /// <see cref="HudFrame"/> or <see cref="PhaseSlot"/>; chips join the phase panel's row the same way.
    /// </summary>
    public class HudFrameRegistrationTests
    {
        private static readonly HudContext Build = new HudContext(GamePhase.Build, GameMode.Siege, false);

        private static readonly HudScreen Screen = new HudScreen
        {
            Width = 1920f, Height = 1080f, Scale = 1f, HelpPanel = Rect.zero, StatsPanel = Rect.zero
        };

        [TearDown]
        public void TearDown()
        {
            HudFrame.Unregister<ExtraSlot>();
            HudFrame.UnregisterChip<EarlyChip>();
            HudFrame.UnregisterChip<LateChip>();
        }

        [Test]
        public void Register_NewSlotType_FrameMakesOneOfIt()
        {
            HudFrame.Register(frame => new ExtraSlot());

            List<IHudSlot> slots = HudFrame.CreateSlots(null);

            Assert.AreEqual(1, slots.FindAll(slot => slot is ExtraSlot).Count);
        }

        [Test]
        public void Register_SameTypeTwice_StillOneSlot()
        {
            HudFrame.Register(frame => new ExtraSlot());
            HudFrame.Register(frame => new ExtraSlot());

            List<IHudSlot> slots = HudFrame.CreateSlots(null);

            Assert.AreEqual(1, slots.FindAll(slot => slot is ExtraSlot).Count);
        }

        [Test]
        public void Register_NewSlot_IsLaidOutInItsZone()
        {
            HudFrame.Register(frame => new ExtraSlot());
            List<IHudSlot> slots = HudFrame.CreateSlots(null);
            // Only the test slot: real slots need a running scene to size themselves.
            slots.RemoveAll(slot => !(slot is ExtraSlot));

            HudArrangement arrangement = HudColumnLayout.Arrange(slots, Build, Screen);

            Assert.IsTrue(arrangement.Visible[0]);
            Assert.AreEqual(ExtraSlot.SlotHeight, arrangement.Rects[0].height, 1e-4f);
            Assert.AreEqual(Screen.Width - ClayUi.Tuning.Margin, arrangement.Rects[0].xMax, 1e-4f);
        }

        [Test]
        public void Unregister_SlotType_FrameNoLongerMakesIt()
        {
            HudFrame.Register(frame => new ExtraSlot());

            HudFrame.Unregister<ExtraSlot>();

            Assert.IsFalse(HudFrame.CreateSlots(null).Exists(slot => slot is ExtraSlot));
        }

        [Test]
        public void RegisterChip_TwoChips_ComeSortedByOrder()
        {
            HudFrame.RegisterChip(frame => new LateChip());
            HudFrame.RegisterChip(frame => new EarlyChip());

            List<IHudChip> chips = HudFrame.CreateChips(null);
            int early = chips.FindIndex(chip => chip is EarlyChip);
            int late = chips.FindIndex(chip => chip is LateChip);

            Assert.GreaterOrEqual(early, 0);
            Assert.Less(early, late);
        }

        /// <summary>The whole cost of a new slot: this class and its Register call.</summary>
        private sealed class ExtraSlot : IHudSlot
        {
            public const float SlotHeight = 120f;
            public HudZone Zone => HudZone.TopRightColumn;
            public int Order => 300;
            public bool Collapsible => false;
            public HudFold Fold => HudFold.Auto;
            public bool Visible(HudContext context) => context.Mode == GameMode.Siege;
            public float Height(float width, HudContext context) => SlotHeight;
            public float CollapsedHeight(float width, HudContext context) => SlotHeight;
            public void Draw(Rect rect, HudContext context, bool collapsed) { }
            public void HitRects(Rect rect, HudContext context, bool collapsed, List<Rect> into) => into.Add(rect);
            public void Tick(HudContext context) { }
        }

        private sealed class EarlyChip : IHudChip
        {
            public int Order => 0;
            public bool Visible(HudContext context) => true;
            public void Draw(Rect rect, HudContext context) { }
        }

        private sealed class LateChip : IHudChip
        {
            public int Order => 500;
            public bool Visible(HudContext context) => true;
            public void Draw(Rect rect, HudContext context) { }
        }
    }
}
