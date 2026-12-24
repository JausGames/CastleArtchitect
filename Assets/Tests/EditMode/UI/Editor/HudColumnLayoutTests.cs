using System.Collections.Generic;
using CastleArchitect.Mode;
using CastleArchitect.Siege;
using CastleArchitect.UI;
using NUnit.Framework;
using UnityEngine;

namespace CastleArchitect.Tests.UI
{
    /// <summary>
    /// Story 065 AC-3: the HUD frame's layout (<see cref="HudColumnLayout"/>): hidden slots take no space, order is stable,
    /// gaps match the spec, collapsible slots collapse and the stats panel is asked to fold exactly when the column would
    /// reach it.
    /// </summary>
    public class HudColumnLayoutTests
    {
        private const float Gap = ClayUi.Tuning.Gap;
        private const float Margin = ClayUi.Tuning.Margin;
        private const float ScreenWidth = 1920f;
        private const float ScreenHeight = 1080f;
        private static readonly HudContext Build = new HudContext(GamePhase.Build, GameMode.Siege, false);

        // The 1080p help panel (340 x 290) and an open stats panel 278 tall, at UI scale 1.
        private static readonly Rect HelpPanel = new Rect(Margin, Margin, 340f, 290f);
        private static readonly Rect StatsPanel = new Rect(ScreenWidth - Margin - 320f, ScreenHeight - Margin - 278f, 320f, 278f);

        private static HudScreen Screen(bool help = true, bool stats = true, float scale = 1f) => new HudScreen
        {
            Width = ScreenWidth, Height = ScreenHeight, Scale = scale,
            HelpPanel = help ? HelpPanel : Rect.zero, StatsPanel = stats ? StatsPanel : Rect.zero
        };

        // The column's limit: one gap above the open stats panel.
        private static float StatsLimit => StatsPanel.y - Gap;

        [Test]
        public void StackDown_HiddenSlot_TakesNoSpace()
        {
            var sizes = new List<HudSlotSize>
            {
                HudSlotSize.Fixed(100f), HudSlotSize.Fixed(50f, visible: false), HudSlotSize.Fixed(80f)
            };

            HudStack stack = HudColumnLayout.StackDown(sizes, 0f, Margin, 380f, Gap, 1000f);

            Assert.AreEqual(Rect.zero, stack.Rects[1]);
            Assert.AreEqual(Margin + 100f + Gap, stack.Rects[2].y, 1e-4f);
        }

        [Test]
        public void StackDown_VisibleSlots_AreOneSpecGapApart()
        {
            var sizes = new List<HudSlotSize> { HudSlotSize.Fixed(236f), HudSlotSize.Fixed(158f), HudSlotSize.Fixed(200f) };

            HudStack stack = HudColumnLayout.StackDown(sizes, 0f, Margin, 380f, Gap, 1000f);

            Assert.AreEqual(Margin, stack.Rects[0].y, 1e-4f);
            Assert.AreEqual(Gap, stack.Rects[1].yMin - stack.Rects[0].yMax, 1e-4f);
            Assert.AreEqual(Gap, stack.Rects[2].yMin - stack.Rects[1].yMax, 1e-4f);
        }

        [Test]
        public void Arrange_SlotsGivenOutOfOrder_StackByOrderAndKeepEqualOrdersAsGiven()
        {
            var late = new TestSlot("late", 200, 50f);
            var first = new TestSlot("first", 0, 50f);
            var middleA = new TestSlot("middleA", 100, 50f);
            var middleB = new TestSlot("middleB", 100, 50f);
            var slots = new List<IHudSlot> { late, first, middleA, middleB };

            HudArrangement arrangement = HudColumnLayout.Arrange(slots, Build, Screen(stats: false));

            float RectY(IHudSlot slot) => arrangement.Rects[slots.IndexOf(slot)].y;
            Assert.Less(RectY(first), RectY(middleA));
            Assert.Less(RectY(middleA), RectY(middleB));
            Assert.Less(RectY(middleB), RectY(late));
        }

        [Test]
        public void Arrange_HiddenColumnSlot_TakesNoSpaceAndIsNotVisible()
        {
            var top = new TestSlot("top", 0, 120f);
            var hidden = new TestSlot("hidden", 100, 300f) { Shown = false };
            var below = new TestSlot("below", 200, 80f);
            var slots = new List<IHudSlot> { top, hidden, below };

            HudArrangement arrangement = HudColumnLayout.Arrange(slots, Build, Screen());

            Assert.IsFalse(arrangement.Visible[1]);
            Assert.AreEqual(Rect.zero, arrangement.Rects[1]);
            Assert.AreEqual(arrangement.Rects[0].yMax + Gap, arrangement.Rects[2].y, 1e-4f);
        }

        [Test]
        public void Arrange_ColumnSlot_SitsTopRightAtPanelWidth()
        {
            var slots = new List<IHudSlot> { new TestSlot("phase", 0, 236f) };

            Rect rect = HudColumnLayout.Arrange(slots, Build, Screen()).Rects[0];

            Assert.AreEqual(ClayUi.Tuning.PanelWidth, rect.width, 1e-4f);
            Assert.AreEqual(ScreenWidth - Margin, rect.xMax, 1e-4f);
            Assert.AreEqual(Margin, rect.y, 1e-4f);
        }

        [Test]
        public void StackDown_ColumnFits_NothingCollapsesAndNoFold()
        {
            var sizes = new List<HudSlotSize> { HudSlotSize.Fixed(236f), HudSlotSize.Folding(400f, 120f) };

            HudStack stack = HudColumnLayout.StackDown(sizes, 0f, Margin, 380f, Gap, StatsLimit);

            Assert.IsFalse(stack.Collapsed[1]);
            Assert.IsFalse(stack.Reaches);
        }

        [Test]
        public void StackDown_ColumnWouldReachStats_AutoSlotCollapsesAndNoFold()
        {
            var sizes = new List<HudSlotSize> { HudSlotSize.Fixed(236f), HudSlotSize.Folding(736f, 180f) };

            HudStack stack = HudColumnLayout.StackDown(sizes, 0f, Margin, 380f, Gap, StatsLimit);

            Assert.IsTrue(stack.Collapsed[1]);
            Assert.AreEqual(180f, stack.Rects[1].height, 1e-4f);
            Assert.IsFalse(stack.Reaches);
        }

        [Test]
        public void StackDown_PlayerOpenedSlotWouldReachStats_StaysOpenAndReaches()
        {
            var sizes = new List<HudSlotSize> { HudSlotSize.Fixed(236f), HudSlotSize.Folding(736f, 180f, HudFold.Open) };

            HudStack stack = HudColumnLayout.StackDown(sizes, 0f, Margin, 380f, Gap, StatsLimit);

            Assert.IsFalse(stack.Collapsed[1]);
            Assert.IsTrue(stack.Reaches);
        }

        [Test]
        public void StackDown_PlayerClosedSlot_CollapsedEvenWithRoom()
        {
            var sizes = new List<HudSlotSize> { HudSlotSize.Folding(132f, 58f, HudFold.Closed) };

            HudStack stack = HudColumnLayout.StackDown(sizes, 0f, Margin, 380f, Gap, StatsLimit);

            Assert.IsTrue(stack.Collapsed[0]);
            Assert.AreEqual(58f, stack.Rects[0].height, 1e-4f);
        }

        [Test]
        public void Arrange_ColumnBottomExactlyAtStatsLimit_NoFold()
        {
            // Margin + height lands exactly one gap above the stats panel: touching the limit is not reaching it.
            float height = StatsLimit - Margin;
            var slots = new List<IHudSlot> { new TestSlot("exact", 0, height) };

            Assert.IsFalse(HudColumnLayout.Arrange(slots, Build, Screen()).FoldStats);
        }

        [Test]
        public void Arrange_ColumnOnePixelPastStatsLimit_FoldRequested()
        {
            float height = StatsLimit - Margin + 1f;
            var slots = new List<IHudSlot> { new TestSlot("past", 0, height) };

            Assert.IsTrue(HudColumnLayout.Arrange(slots, Build, Screen()).FoldStats);
        }

        [Test]
        public void Arrange_CollapsingMakesRoom_NoFold()
        {
            var phase = new TestSlot("phase", 0, 236f);
            var setup = new TestSlot("setup", 100, 736f) { Folds = true, FoldedHeight = 180f };
            var slots = new List<IHudSlot> { phase, setup };

            HudArrangement arrangement = HudColumnLayout.Arrange(slots, Build, Screen());

            Assert.IsTrue(arrangement.Collapsed[1]);
            Assert.IsFalse(arrangement.FoldStats);
        }

        [Test]
        public void Arrange_StatsPanelHidden_NeverFolds()
        {
            var slots = new List<IHudSlot> { new TestSlot("tall", 0, 1200f) };

            Assert.IsFalse(HudColumnLayout.Arrange(slots, Build, Screen(stats: false)).FoldStats);
        }

        [Test]
        public void Arrange_AtScale150_GapsAndWidthScale()
        {
            var slots = new List<IHudSlot> { new TestSlot("a", 0, 100f), new TestSlot("b", 1, 100f) };

            HudArrangement arrangement = HudColumnLayout.Arrange(slots, Build, Screen(stats: false, scale: 1.5f));

            Assert.AreEqual(ClayUi.Tuning.PanelWidth * 1.5f, arrangement.Rects[0].width, 1e-3f);
            Assert.AreEqual(Margin * 1.5f, arrangement.Rects[0].y, 1e-3f);
            Assert.AreEqual(Gap * 1.5f, arrangement.Rects[1].yMin - arrangement.Rects[0].yMax, 1e-3f);
        }

        [Test]
        public void StackUp_FirstSlotSitsAtTheBottom()
        {
            var sizes = new List<HudSlotSize> { HudSlotSize.Fixed(100f), HudSlotSize.Fixed(60f) };

            HudStack stack = HudColumnLayout.StackUp(sizes, Margin, ScreenHeight - Margin, 320f, Gap, 0f);

            Assert.AreEqual(ScreenHeight - Margin, stack.Rects[0].yMax, 1e-4f);
            Assert.AreEqual(Gap, stack.Rects[0].yMin - stack.Rects[1].yMax, 1e-4f);
        }

        [Test]
        public void Arrange_BottomLeftListWouldReachHelpPanel_Collapses()
        {
            var rewards = new TestSlot("rewards", 0, 900f) { Zone = HudZone.BottomLeft, Folds = true, FoldedHeight = 58f };
            var slots = new List<IHudSlot> { rewards };

            HudArrangement arrangement = HudColumnLayout.Arrange(slots, Build, Screen());

            Assert.IsTrue(arrangement.Collapsed[0]);
            Assert.Greater(arrangement.Rects[0].yMin, HelpPanel.yMax);
            Assert.AreEqual(Margin, arrangement.Rects[0].x, 1e-4f);
        }

        [Test]
        public void Arrange_CentreSlot_ClearOfHelpPanelAndColumnAndCentred()
        {
            var phase = new TestSlot("phase", 0, 236f);
            var picker = new TestSlot("picker", 0, 416f) { Zone = HudZone.Centre };
            var slots = new List<IHudSlot> { phase, picker };

            HudArrangement arrangement = HudColumnLayout.Arrange(slots, Build, Screen());
            Rect centre = arrangement.Rects[1];

            Assert.GreaterOrEqual(centre.xMin, HelpPanel.xMax + Gap - 1e-3f);
            Assert.LessOrEqual(centre.xMax, arrangement.Rects[0].xMin - Gap + 1e-3f);
            Assert.AreEqual(ScreenWidth * 0.5f, centre.center.x, 1e-3f);
            Assert.AreEqual(ScreenHeight * 0.5f, centre.center.y, 1e-3f);
        }

        /// <summary>A slot with fixed sizes, for layout tests.</summary>
        private sealed class TestSlot : IHudSlot
        {
            private readonly string _name;
            private readonly float _height;

            public TestSlot(string name, int order, float height)
            {
                _name = name;
                Order = order;
                _height = height;
            }

            public bool Shown = true;
            public bool Folds;
            public float FoldedHeight;
            public HudZone Zone { get; set; } = HudZone.TopRightColumn;
            public int Order { get; }
            public bool Collapsible => Folds;
            public HudFold Fold => HudFold.Auto;
            public bool Visible(HudContext context) => Shown;
            public float Height(float width, HudContext context) => _height;
            public float CollapsedHeight(float width, HudContext context) => FoldedHeight;
            public void Draw(Rect rect, HudContext context, bool collapsed) { }
            public void HitRects(Rect rect, HudContext context, bool collapsed, List<Rect> into) => into.Add(rect);
            public void Tick(HudContext context) { }
            public override string ToString() => _name;
        }
    }
}
