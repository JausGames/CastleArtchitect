using CastleArchitect.UI;
using NUnit.Framework;

namespace CastleArchitect.Tests.UI
{
    /// <summary>Story 058 AC-4: the keyboard focus order of one panel (<see cref="FocusList"/>).</summary>
    public class FocusListTests
    {
        private FocusList _list;

        [SetUp]
        public void SetUp()
        {
            _list = new FocusList();
        }

        private void AddButtons(int count)
        {
            for (int i = 0; i < count; i++) _list.Add(FocusKind.Button);
        }

        [Test]
        public void Down_NothingFocused_FocusesFirst()
        {
            AddButtons(3);

            FocusResult result = _list.Press(FocusKey.Down, false);

            Assert.AreEqual(0, _list.Focused);
            Assert.IsTrue(result.Consumed);
        }

        [Test]
        public void Up_NothingFocused_FocusesLast()
        {
            AddButtons(3);

            _list.Press(FocusKey.Up, false);

            Assert.AreEqual(2, _list.Focused);
        }

        [Test]
        public void Down_OnLast_WrapsToFirst()
        {
            AddButtons(3);
            _list.Hover(2);

            _list.Press(FocusKey.Down, false);

            Assert.AreEqual(0, _list.Focused);
        }

        [Test]
        public void Up_OnFirst_WrapsToLast()
        {
            AddButtons(3);
            _list.Hover(0);

            _list.Press(FocusKey.Up, false);

            Assert.AreEqual(2, _list.Focused);
        }

        [Test]
        public void Tab_MovesForwardAndWraps()
        {
            AddButtons(2);
            _list.Hover(0);

            _list.Press(FocusKey.Tab, false);
            Assert.AreEqual(1, _list.Focused);
            _list.Press(FocusKey.Tab, false);
            Assert.AreEqual(0, _list.Focused);
        }

        [Test]
        public void ShiftTab_MovesBackAndWraps()
        {
            AddButtons(3);
            _list.Hover(0);

            _list.Press(FocusKey.Tab, true);
            Assert.AreEqual(2, _list.Focused);
            _list.Press(FocusKey.Tab, true);
            Assert.AreEqual(1, _list.Focused);
        }

        [Test]
        public void Down_DisabledItems_AreSkipped()
        {
            _list.Add(FocusKind.Button);
            _list.Add(FocusKind.Button, false);
            _list.Add(FocusKind.Button, false);
            _list.Add(FocusKind.Button);
            _list.Hover(0);

            _list.Press(FocusKey.Down, false);
            Assert.AreEqual(3, _list.Focused);
            _list.Press(FocusKey.Down, false);
            Assert.AreEqual(0, _list.Focused);
            _list.Press(FocusKey.Up, false);
            Assert.AreEqual(3, _list.Focused);
        }

        [Test]
        public void Down_AllDisabled_NothingFocused()
        {
            _list.Add(FocusKind.Button, false);
            _list.Add(FocusKind.Stepper, false);

            FocusResult result = _list.Press(FocusKey.Down, false);

            Assert.AreEqual(-1, _list.Focused);
            Assert.IsFalse(result.Consumed);
        }

        [Test]
        public void Hover_DisabledItem_DoesNotTakeFocus()
        {
            _list.Add(FocusKind.Button);
            _list.Add(FocusKind.Button, false);
            _list.Hover(0);

            _list.Hover(1);

            Assert.AreEqual(0, _list.Focused);
        }

        [Test]
        public void Enter_OnFocusedItem_ActivatesIt()
        {
            AddButtons(3);
            _list.Hover(1);

            FocusResult result = _list.Press(FocusKey.Enter, false);

            Assert.AreEqual(1, result.Index);
            Assert.IsTrue(result.Activated);
            Assert.IsTrue(result.Consumed);
        }

        [Test]
        public void Enter_NothingFocused_ActivatesNothing()
        {
            AddButtons(2);

            FocusResult result = _list.Press(FocusKey.Enter, false);

            Assert.AreEqual(-1, result.Index);
            Assert.IsFalse(result.Activated);
            Assert.IsFalse(result.Consumed);
        }

        [TestCase(FocusKind.Stepper)]
        [TestCase(FocusKind.Counter)]
        [TestCase(FocusKind.Toggle)]
        public void LeftRight_OnAdjustable_ReachesIt(FocusKind kind)
        {
            _list.Add(FocusKind.Button);
            _list.Add(kind);
            _list.Hover(1);

            FocusResult right = _list.Press(FocusKey.Right, false);
            FocusResult left = _list.Press(FocusKey.Left, true);

            Assert.AreEqual(1, right.Index);
            Assert.AreEqual(1, right.Steps);
            Assert.IsTrue(right.Consumed);
            Assert.AreEqual(-5, left.Steps);
            Assert.AreEqual(1, _list.Focused, "Left/Right never move focus");
        }

        [TestCase(FocusKind.Button)]
        [TestCase(FocusKind.Chip)]
        [TestCase(FocusKind.Field)]
        [TestCase(FocusKind.Card)]
        public void LeftRight_OnOtherKinds_IsNotUsed(FocusKind kind)
        {
            _list.Add(FocusKind.Stepper);
            _list.Add(kind);
            _list.Hover(1);

            FocusResult result = _list.Press(FocusKey.Right, false);

            Assert.IsFalse(result.Consumed);
            Assert.AreEqual(0, result.Steps);
            Assert.AreEqual(1, _list.Focused);
        }

        [Test]
        public void Clear_KeepsFocusIndexForAStableLayout()
        {
            AddButtons(3);
            _list.Hover(2);

            _list.Clear();
            AddButtons(3);

            Assert.AreEqual(2, _list.Focused);
        }
    }
}
