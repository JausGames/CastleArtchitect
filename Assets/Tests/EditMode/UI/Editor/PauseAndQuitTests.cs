using System.Collections.Generic;
using CastleArchitect.Mode;
using CastleArchitect.UI;
using NUnit.Framework;

namespace CastleArchitect.Tests.UI
{
    /// <summary>
    /// Story 060 AC-2, AC-4 and AC-5: which Pause buttons show, the Pause status line, and the Quit confirm's line for its
    /// mode and phase (spec AC 13c).
    /// </summary>
    public class PauseAndQuitTests
    {
        [Test]
        public void Entries_BuildWithNoLaterScreens_ResumeTitleQuit()
        {
            List<PauseEntry> entries = PausePanel.Entries(false, false, false, false);

            CollectionAssert.AreEqual(new[] { PauseEntry.Resume, PauseEntry.TitleScreen, PauseEntry.Quit }, entries);
        }

        [Test]
        public void Entries_DuringAttack_NoTitleScreen()
        {
            List<PauseEntry> entries = PausePanel.Entries(true, true, true, true);

            CollectionAssert.DoesNotContain(entries, PauseEntry.TitleScreen);
            CollectionAssert.AreEqual(
                new[] { PauseEntry.Resume, PauseEntry.Settings, PauseEntry.Controls, PauseEntry.Units, PauseEntry.Quit }, entries);
        }

        [Test]
        public void Entries_AllScreens_InWireframeOrder()
        {
            List<PauseEntry> entries = PausePanel.Entries(true, true, true, false);

            CollectionAssert.AreEqual(new[]
            {
                PauseEntry.Resume, PauseEntry.Settings, PauseEntry.Controls, PauseEntry.Units, PauseEntry.TitleScreen,
                PauseEntry.Quit
            }, entries);
        }

        [Test]
        public void RegisterScreen_Settings_ShowsAndOpens()
        {
            var panel = new PausePanel();
            int opened = 0;

            panel.RegisterScreen(PauseEntry.Settings, () => opened++);
            bool result = panel.OpenScreen(PauseEntry.Settings);

            Assert.IsTrue(result);
            Assert.AreEqual(1, opened);
            CollectionAssert.Contains(panel.Entries(false), PauseEntry.Settings);
        }

        [Test]
        public void OpenScreen_NotRegistered_False()
        {
            Assert.IsFalse(new PausePanel().OpenScreen(PauseEntry.Units));
        }

        [Test]
        public void RegisterScreen_Quit_Throws()
        {
            Assert.Throws<System.ArgumentException>(() => new PausePanel().RegisterScreen(PauseEntry.Quit, () => { }));
        }

        [Test]
        public void Status_Siege_WaveAndBoard()
        {
            Assert.AreEqual("Siege · wave 7 · board 48213", PauseStrings.Status(GameMode.Siege, 7, 48213));
        }

        [Test]
        public void Status_Sandbox_BoardOnly()
        {
            Assert.AreEqual("Sandbox · board 48213", PauseStrings.Status(GameMode.Sandbox, 7, 48213));
        }

        [Test]
        public void LineFor_SiegeBuildWithAutosave_Saved()
        {
            Assert.AreEqual(QuitConfirmStrings.SiegeSaved, QuitConfirmStrings.LineFor(GameMode.Siege, false, true));
        }

        [Test]
        public void LineFor_SiegeWaveWithAutosave_RestartsWave()
        {
            Assert.AreEqual(QuitConfirmStrings.SiegeMidWave, QuitConfirmStrings.LineFor(GameMode.Siege, true, true));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void LineFor_Sandbox_NotSaved(bool duringWave)
        {
            Assert.AreEqual(QuitConfirmStrings.NotSaved, QuitConfirmStrings.LineFor(GameMode.Sandbox, duringWave, true));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void LineFor_SiegeBeforeAutosaveExists_NotSaved(bool duringWave)
        {
            Assert.AreEqual(QuitConfirmStrings.NotSaved, QuitConfirmStrings.LineFor(GameMode.Siege, duringWave, false));
        }

        [Test]
        public void QuitConfirm_Confirm_CallsQuitAndCloses()
        {
            int quits = 0;
            var confirm = new QuitConfirm(() => quits++);

            confirm.Open();
            confirm.Confirm();

            Assert.AreEqual(1, quits);
            Assert.IsFalse(confirm.IsOpen);
        }

        [Test]
        public void QuitConfirm_Close_DoesNotQuit()
        {
            int quits = 0;
            var confirm = new QuitConfirm(() => quits++);

            confirm.Open();
            confirm.Close();

            Assert.AreEqual(0, quits);
            Assert.IsFalse(confirm.IsOpen);
        }
    }
}
