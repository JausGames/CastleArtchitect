using CastleArchitect.UI;
using NUnit.Framework;

// Lives in an Editor folder: the project has no assembly definitions, so this compiles into
// Assembly-CSharp-Editor (which references NUnit) and can see the game code in Assembly-CSharp.
namespace CastleArchitect.Tests.UI
{
    /// <summary>Story 058 AC-3: the stepper's value maths (<see cref="ClayUi.StepValue(float,int,StepperRange)"/>).</summary>
    public class StepperTests
    {
        private const float Tolerance = 1e-5f;
        // The UI scale setting: 100, 125 or 150 %, a non-integer step.
        private static readonly StepperRange UiScale = new StepperRange(1f, 1.5f, 0.25f);
        private static readonly StepperRange Volume = new StepperRange(0f, 100f, 5f);

        [Test]
        public void StepValue_OneStepUp_AddsOneStep()
        {
            Assert.AreEqual(55f, ClayUi.StepValue(50f, 1, Volume), Tolerance);
        }

        [Test]
        public void StepValue_OneStepDown_TakesOneStep()
        {
            Assert.AreEqual(45f, ClayUi.StepValue(50f, -1, Volume), Tolerance);
        }

        [Test]
        public void StepValue_PastMax_ClampsAtMax()
        {
            Assert.AreEqual(100f, ClayUi.StepValue(100f, 1, Volume), Tolerance);
            Assert.AreEqual(100f, ClayUi.StepValue(90f, 5, Volume), Tolerance);
        }

        [Test]
        public void StepValue_PastMin_ClampsAtMin()
        {
            Assert.AreEqual(0f, ClayUi.StepValue(0f, -1, Volume), Tolerance);
            Assert.AreEqual(0f, ClayUi.StepValue(10f, -5, Volume), Tolerance);
        }

        [Test]
        public void PressSteps_Shift_MovesFiveSteps()
        {
            Assert.AreEqual(5, ClayUi.PressSteps(1, true));
            Assert.AreEqual(-5, ClayUi.PressSteps(-1, true));
            Assert.AreEqual(1, ClayUi.PressSteps(1, false));
            Assert.AreEqual(75f, ClayUi.StepValue(50f, ClayUi.PressSteps(1, true), Volume), Tolerance);
        }

        [Test]
        public void StepValue_NonIntegerSteps_VisitsEachUiScale()
        {
            float value = 1f;
            value = ClayUi.StepValue(value, 1, UiScale);
            Assert.AreEqual(1.25f, value, Tolerance);
            value = ClayUi.StepValue(value, 1, UiScale);
            Assert.AreEqual(1.5f, value, Tolerance);
            value = ClayUi.StepValue(value, 1, UiScale);
            Assert.AreEqual(1.5f, value, Tolerance);
            value = ClayUi.StepValue(value, -2, UiScale);
            Assert.AreEqual(1f, value, Tolerance);
        }

        [Test]
        public void SnapValue_OffGrid_SnapsToNearestStepFromMin()
        {
            Assert.AreEqual(1.25f, ClayUi.SnapValue(1.3f, UiScale), Tolerance);
            Assert.AreEqual(1.5f, ClayUi.SnapValue(1.49f, UiScale), Tolerance);
        }

        [Test]
        public void AtMinAtMax_OnTheLimits_GreyTheArrows()
        {
            Assert.IsTrue(ClayUi.AtMin(1f, UiScale));
            Assert.IsFalse(ClayUi.AtMax(1f, UiScale));
            Assert.IsTrue(ClayUi.AtMax(1.5f, UiScale));
            Assert.IsFalse(ClayUi.AtMin(1.25f, UiScale));
            Assert.IsFalse(ClayUi.AtMax(1.25f, UiScale));
        }

        [Test]
        public void StepValue_Integer_ClampsAndSteps()
        {
            Assert.AreEqual(7, ClayUi.StepValue(6, 1, 0, 40));
            Assert.AreEqual(0, ClayUi.StepValue(0, -1, 0, 40));
            Assert.AreEqual(40, ClayUi.StepValue(38, 5, 0, 40));
        }
    }
}
