using System.Collections.Generic;
using CastleArchitect.UI;
using CastleArchitect.View;
using NUnit.Framework;
using UnityEngine;

namespace CastleArchitect.Tests.UI
{
    /// <summary>
    /// Story 062: each Settings row maps onto the settings store (AC-1), the ambient occlusion row locks under Constrained
    /// quality (AC-3), the focus order skips what cannot change (AC-4), and the modal fits a 1080p screen at 150 % with no
    /// text under 16 px (AC-2). Every store uses a <see cref="MemorySettingsStorage"/>, never the real file.
    /// </summary>
    public class SettingsScreenTests
    {
        private SettingsDefaults _defaults;
        private MemorySettingsStorage _storage;
        private SettingsStore _store;
        private SettingsRows _rows;

        [SetUp]
        public void SetUp()
        {
            _defaults = SettingsFixtures.Defaults();
            _storage = new MemorySettingsStorage();
            _store = new SettingsStore(_defaults, _storage, null);
            _rows = new SettingsRows(_store);
        }

        // ---- AC-1: row to store ---------------------------------------------------------------------------------

        [Test]
        public void UiScale_StepRight_TakesEachChoiceInTurnAndHoldsAtTheTop()
        {
            var seen = new List<int> { _store.UiScale };
            for (int i = 0; i < _defaults.UiScaleChoices.Count; i++)
            {
                _rows.Step(SettingsRow.UiScale, 1);
                seen.Add(_store.UiScale);
            }

            int top = _defaults.UiScaleChoices[_defaults.UiScaleChoices.Count - 1];
            var expected = new List<int>(_defaults.UiScaleChoices) { top };
            CollectionAssert.AreEqual(expected, seen);
            Assert.AreEqual(SettingsStrings.Percent(top), _rows.Text(SettingsRow.UiScale));
        }

        [Test]
        public void UiScale_StepLeftFromTheTop_GoesBackOneChoice()
        {
            int count = _defaults.UiScaleChoices.Count;
            _store.UiScale = _defaults.UiScaleChoices[count - 1];

            _rows.Step(SettingsRow.UiScale, -1);

            Assert.AreEqual(_defaults.UiScaleChoices[count - 2], _store.UiScale);
        }

        [Test]
        public void AmbientOcclusion_DefaultsToFull_AndLeftLowersToSoftThenOff()
        {
            Assert.AreEqual(AmbientOcclusionStrength.Full, _store.AmbientOcclusion);
            Assert.AreEqual(SettingsStrings.Full, _rows.Text(SettingsRow.AmbientOcclusion));

            _rows.Step(SettingsRow.AmbientOcclusion, -1);
            Assert.AreEqual(AmbientOcclusionStrength.Soft, _store.AmbientOcclusion);
            Assert.AreEqual(SettingsStrings.Soft, _rows.Text(SettingsRow.AmbientOcclusion));

            _rows.Step(SettingsRow.AmbientOcclusion, -1);
            _rows.Step(SettingsRow.AmbientOcclusion, -1);
            Assert.AreEqual(AmbientOcclusionStrength.Off, _store.AmbientOcclusion);

            _rows.Step(SettingsRow.AmbientOcclusion, 5);
            Assert.AreEqual(AmbientOcclusionStrength.Full, _store.AmbientOcclusion);
        }

        [TestCase(SettingsRow.OrbitSpeed)]
        [TestCase(SettingsRow.ZoomSpeed)]
        public void Speed_StepsByTheSpeedStep_ShiftByFive_AndHoldsInsideTheRange(SettingsRow row)
        {
            int start = Speed(row);

            _rows.Step(row, 1);
            Assert.AreEqual(start + SettingsRows.SpeedStep, Speed(row));

            _rows.Step(row, -ClayUi.Tuning.ShiftSteps);
            Assert.AreEqual(Mathf.Max(_defaults.CameraSpeedMin, start + SettingsRows.SpeedStep * (1 - ClayUi.Tuning.ShiftSteps)),
                Speed(row));

            _rows.Step(row, 1000);
            Assert.AreEqual(_defaults.CameraSpeedMax, Speed(row));
            _rows.Step(row, -1000);
            Assert.AreEqual(_defaults.CameraSpeedMin, Speed(row));
            Assert.AreEqual(SettingsStrings.Percent(_defaults.CameraSpeedMin), _rows.Text(row));
        }

        [Test]
        public void Toggles_WriteTheStore()
        {
            _rows.SetOn(SettingsRow.ReduceMotion, true);
            _rows.SetOn(SettingsRow.Hints, false);

            Assert.IsTrue(_store.ReduceMotion);
            Assert.IsFalse(_store.Hints);
            Assert.IsTrue(_rows.IsOn(SettingsRow.ReduceMotion));
            Assert.IsFalse(_rows.IsOn(SettingsRow.Hints));
        }

        [Test]
        public void EachChange_WritesTheFileAndRaisesItsKeyOnce()
        {
            var raised = new List<SettingKey>();
            _store.SettingsChanged += raised.Add;

            _rows.Step(SettingsRow.UiScale, 1);
            _rows.Step(SettingsRow.AmbientOcclusion, -1);
            _rows.Step(SettingsRow.OrbitSpeed, 1);
            _rows.Step(SettingsRow.ZoomSpeed, -1);
            _rows.SetOn(SettingsRow.ReduceMotion, true);
            _rows.SetOn(SettingsRow.Hints, false);

            CollectionAssert.AreEqual(new[]
            {
                SettingKey.UiScale, SettingKey.AmbientOcclusion, SettingKey.OrbitSpeed, SettingKey.ZoomSpeed,
                SettingKey.ReduceMotion, SettingKey.Hints
            }, raised);
            Assert.AreEqual(6, _storage.Writes);
        }

        [Test]
        public void Values_SurviveARestart()
        {
            _rows.Step(SettingsRow.UiScale, 1);
            _rows.Step(SettingsRow.AmbientOcclusion, -1);
            _rows.Step(SettingsRow.OrbitSpeed, 3);
            _rows.Step(SettingsRow.ZoomSpeed, -2);
            _rows.SetOn(SettingsRow.ReduceMotion, true);
            _rows.SetOn(SettingsRow.Hints, false);

            var restarted = new SettingsStore(_defaults, _storage, null);

            Assert.IsTrue(restarted.LoadedFromFile);
            Assert.AreEqual(_store.UiScale, restarted.UiScale);
            Assert.AreEqual(AmbientOcclusionStrength.Soft, restarted.AmbientOcclusion);
            Assert.AreEqual(_store.OrbitSpeed, restarted.OrbitSpeed);
            Assert.AreEqual(_store.ZoomSpeed, restarted.ZoomSpeed);
            Assert.IsTrue(restarted.ReduceMotion);
            Assert.IsFalse(restarted.Hints);
        }

        [Test]
        public void RestoreDefaults_ReturnsTheDataFileValues_AoFull()
        {
            _rows.Step(SettingsRow.UiScale, 2);
            _rows.Step(SettingsRow.AmbientOcclusion, -2);
            _rows.Step(SettingsRow.OrbitSpeed, 4);
            _rows.Step(SettingsRow.ZoomSpeed, -3);
            _rows.SetOn(SettingsRow.ReduceMotion, true);
            _rows.SetOn(SettingsRow.Hints, false);

            _rows.RestoreDefaults();

            Assert.AreEqual(_defaults.UiScale, _store.UiScale);
            Assert.AreEqual(AmbientOcclusionStrength.Full, _store.AmbientOcclusion);
            Assert.AreEqual(_defaults.AmbientOcclusion, _store.AmbientOcclusion);
            Assert.AreEqual(_defaults.OrbitSpeed, _store.OrbitSpeed);
            Assert.AreEqual(_defaults.ZoomSpeed, _store.ZoomSpeed);
            Assert.AreEqual(_defaults.ReduceMotion, _store.ReduceMotion);
            Assert.AreEqual(_defaults.Hints, _store.Hints);
        }

        [Test]
        public void ShowAgain_ClearsTheSeenFlags_AndTurnsHintsOn()
        {
            _store.MarkHintSeen("build-first-block");
            _store.MarkHintSeen(SettingsStore.UnitHintId("runner"));
            _rows.SetOn(SettingsRow.Hints, false);
            Assert.IsTrue(_rows.IsEnabled(SettingsRow.ShowAgain));

            _rows.ShowAgain();

            Assert.AreEqual(0, _store.SeenHints.Count);
            Assert.IsTrue(_store.Hints);
            Assert.IsFalse(_rows.IsEnabled(SettingsRow.ShowAgain), "nothing left to show again");
        }

        [Test]
        public void ShowAgain_WithNothingSeenAndHintsOn_IsDisabled()
        {
            Assert.AreEqual(0, _store.SeenHints.Count);
            Assert.IsTrue(_store.Hints);

            Assert.IsFalse(_rows.IsEnabled(SettingsRow.ShowAgain));
        }

        [Test]
        public void SpeedOffTheStepGrid_IsShownAsStored()
        {
            _store.OrbitSpeed = _defaults.CameraSpeedMin + SettingsRows.SpeedStep / 2;

            Assert.AreEqual(SettingsStrings.Percent(_store.OrbitSpeed), _rows.Text(SettingsRow.OrbitSpeed));
        }

        // ---- AC-3: AO locked under Constrained quality --------------------------------------------------------------

        [Test]
        public void AmbientOcclusion_Locked_ReadsSetByQuality_AndCannotChange()
        {
            _store.AmbientOcclusion = AmbientOcclusionStrength.Soft;
            _store.AmbientOcclusionFor(LightingQuality.Constrained, out bool locked);
            _rows.AmbientOcclusionLocked = locked;
            int writes = _storage.Writes;

            _rows.Step(SettingsRow.AmbientOcclusion, 1);
            _rows.Set(SettingsRow.AmbientOcclusion, 0f);

            Assert.IsTrue(locked);
            Assert.AreEqual("Off (set by quality)", _rows.Text(SettingsRow.AmbientOcclusion));
            Assert.AreEqual(AmbientOcclusionStrength.Soft, _store.AmbientOcclusion, "the player's choice is kept");
            Assert.AreEqual(writes, _storage.Writes);
            Assert.IsFalse(_rows.IsEnabled(SettingsRow.AmbientOcclusion));
        }

        // ---- AC-4: focus order ------------------------------------------------------------------------------------

        [Test]
        public void FocusOrder_DownWalksEveryRowInOrder_AndWraps()
        {
            _store.MarkHintSeen("build-first-block");
            FocusList focus = Focus();
            var order = new List<SettingsRow>();

            for (int i = 0; i <= SettingsRows.Order.Length; i++)
            {
                focus.Press(FocusKey.Down, false);
                order.Add(SettingsRows.Order[focus.Focused]);
            }

            var expected = new List<SettingsRow>(SettingsRows.Order) { SettingsRow.UiScale };
            CollectionAssert.AreEqual(expected, order);
        }

        [Test]
        public void FocusOrder_Locked_SkipsAmbientOcclusion()
        {
            _rows.AmbientOcclusionLocked = true;
            FocusList focus = Focus();

            focus.Press(FocusKey.Down, false);
            focus.Press(FocusKey.Down, false);

            Assert.AreEqual(SettingsRow.OrbitSpeed, SettingsRows.Order[focus.Focused]);
        }

        [Test]
        public void FocusKeys_LeftRightStepSteppers_EnterFlipsToggles_EnterPressesButtons()
        {
            FocusList focus = Focus();
            focus.Press(FocusKey.Down, false);

            FocusResult right = focus.Press(FocusKey.Right, false);
            FocusResult shiftLeft = focus.Press(FocusKey.Left, true);
            Assert.AreEqual(1, right.Steps);
            Assert.AreEqual(-ClayUi.Tuning.ShiftSteps, shiftLeft.Steps);

            for (int i = 0; i < 4; i++) focus.Press(FocusKey.Down, false);
            Assert.AreEqual(SettingsRow.ReduceMotion, SettingsRows.Order[focus.Focused]);
            Assert.IsTrue(focus.Press(FocusKey.Enter, false).Activated);

            focus.Press(FocusKey.Down, false);
            focus.Press(FocusKey.Down, false); // Show again is disabled: skipped
            Assert.AreEqual(SettingsRow.RestoreDefaults, SettingsRows.Order[focus.Focused]);
            Assert.IsTrue(focus.Press(FocusKey.Enter, false).Activated);
            Assert.IsFalse(focus.Press(FocusKey.Right, false).Consumed, "Left/Right never reach a button");
        }

        // ---- AC-2: layout ---------------------------------------------------------------------------------------

        [TestCase(100)]
        [TestCase(125)]
        [TestCase(150)]
        public void Layout_1080p_FitsTheWholeModalAtFullSize_TextAtLeast16px(int percent)
        {
            SettingsLayout layout = SettingsLayout.For(1920f, 1080f, percent / 100f);

            AssertInside(layout, 1920f, 1080f);
            Assert.AreEqual(1f, layout.Fit, 1e-4f, "no shrinking needed on 1080p");
            Assert.AreEqual(SettingsLayout.Width * percent / 100f, layout.Panel.width, 0.01f);
            Assert.GreaterOrEqual(layout.SmallestFontPx, 16);
        }

        [Test]
        public void Layout_SmallScreenAt150_ShrinksRowsToFit_NeverBelowTheBodyText()
        {
            SettingsLayout layout = SettingsLayout.For(1280f, 720f, 1.5f);

            AssertInside(layout, 1280f, 720f);
            Assert.Less(layout.Fit, 1f);
            Assert.GreaterOrEqual(layout.RowPx, ClayUi.FontPxFor(18, 720f, 1.5f));
            Assert.GreaterOrEqual(layout.SmallestFontPx, 16);
        }

        [Test]
        public void Layout_RowsAreInOrderAndDoNotOverlap()
        {
            SettingsLayout layout = SettingsLayout.For(1920f, 1080f, 1.5f);
            var rects = new List<Rect> { layout.Title, layout.DisplayHeading };
            rects.Add(layout.Row(SettingsRow.UiScale));
            rects.Add(layout.Row(SettingsRow.AmbientOcclusion));
            rects.Add(layout.AmbientOcclusionHelp);
            rects.Add(layout.CameraHeading);
            rects.Add(layout.Row(SettingsRow.OrbitSpeed));
            rects.Add(layout.Row(SettingsRow.ZoomSpeed));
            rects.Add(layout.ComfortHeading);
            rects.Add(layout.Row(SettingsRow.ReduceMotion));
            rects.Add(layout.Row(SettingsRow.Hints));
            rects.Add(layout.Row(SettingsRow.ShowAgain));
            rects.Add(layout.ColourblindSlot);
            rects.Add(layout.Row(SettingsRow.Back));

            for (int i = 1; i < rects.Count; i++)
                Assert.GreaterOrEqual(rects[i].yMin + 0.01f, rects[i - 1].yMax, "item " + i + " overlaps the one above");
            Assert.AreEqual(layout.Row(SettingsRow.RestoreDefaults).y, layout.Row(SettingsRow.Back).y, 0.01f);
            Assert.LessOrEqual(layout.Row(SettingsRow.RestoreDefaults).xMax, layout.Row(SettingsRow.Back).xMin);
            Assert.LessOrEqual(layout.Label(SettingsRow.UiScale).xMax, layout.Row(SettingsRow.UiScale).xMin + 0.01f);
        }

        // ---- Helpers ------------------------------------------------------------------------------------------

        private int Speed(SettingsRow row) => row == SettingsRow.OrbitSpeed ? _store.OrbitSpeed : _store.ZoomSpeed;

        private FocusList Focus()
        {
            var focus = new FocusList();
            foreach (SettingsRow row in SettingsRows.Order) focus.Add(SettingsRows.Kind(row), _rows.IsEnabled(row));
            return focus;
        }

        private static void AssertInside(SettingsLayout layout, float width, float height)
        {
            Rect panel = layout.Panel;
            Assert.GreaterOrEqual(panel.xMin, 0f);
            Assert.GreaterOrEqual(panel.yMin, 0f);
            Assert.LessOrEqual(panel.xMax, width);
            Assert.LessOrEqual(panel.yMax, height);
            foreach (SettingsRow row in SettingsRows.Order)
            {
                Rect r = layout.Row(row);
                Assert.IsTrue(r.yMax <= panel.yMax + 0.01f && r.xMax <= panel.xMax + 0.01f, row + " leaves the modal");
            }
        }
    }
}
