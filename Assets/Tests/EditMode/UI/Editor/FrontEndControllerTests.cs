using System.Collections.Generic;
using CastleArchitect.UI;
using NUnit.Framework;

namespace CastleArchitect.Tests.UI
{
    /// <summary>Story 060 AC-6: the front-end state machine's transitions and its <c>FrontEndChanged</c> event.</summary>
    public class FrontEndControllerTests
    {
        private FrontEndController _controller;
        private List<string> _events;

        [SetUp]
        public void SetUp()
        {
            _controller = new FrontEndController();
            _events = new List<string>();
            _controller.FrontEndChanged += (old, now) => _events.Add(old + ">" + now);
        }

        [Test]
        public void New_StartsPlaying()
        {
            Assert.AreEqual(FrontEndState.Playing, _controller.State);
            Assert.IsTrue(_controller.IsPlaying);
        }

        [Test]
        public void New_WithTitle_StartsOnTitleNotFromPlay()
        {
            var controller = new FrontEndController(FrontEndState.Title);

            Assert.AreEqual(FrontEndState.Title, controller.State);
            Assert.IsFalse(controller.TitleFromPlay);
        }

        [Test]
        public void Pause_FromPlaying_PausesAndRaisesOnce()
        {
            bool changed = _controller.Pause();

            Assert.IsTrue(changed);
            Assert.AreEqual(FrontEndState.Paused, _controller.State);
            CollectionAssert.AreEqual(new[] { "Playing>Paused" }, _events);
        }

        [Test]
        public void Pause_WhenPaused_ChangesNothing()
        {
            _controller.Pause();
            _events.Clear();

            Assert.IsFalse(_controller.Pause());
            Assert.AreEqual(FrontEndState.Paused, _controller.State);
            Assert.IsEmpty(_events);
        }

        [Test]
        public void Resume_FromPaused_Plays()
        {
            _controller.Pause();

            Assert.IsTrue(_controller.Resume());
            Assert.AreEqual(FrontEndState.Playing, _controller.State);
            CollectionAssert.AreEqual(new[] { "Playing>Paused", "Paused>Playing" }, _events);
        }

        [Test]
        public void Resume_WhenPlaying_ChangesNothing()
        {
            Assert.IsFalse(_controller.Resume());
            Assert.IsEmpty(_events);
        }

        [Test]
        public void OpenTitleFromPause_SetsTitleFromPlay()
        {
            _controller.Pause();

            Assert.IsTrue(_controller.OpenTitleFromPause());
            Assert.AreEqual(FrontEndState.Title, _controller.State);
            Assert.IsTrue(_controller.TitleFromPlay);
            CollectionAssert.AreEqual(new[] { "Playing>Paused", "Paused>Title" }, _events);
        }

        [Test]
        public void OpenTitleFromPause_WhenPlaying_ChangesNothing()
        {
            Assert.IsFalse(_controller.OpenTitleFromPause());
            Assert.AreEqual(FrontEndState.Playing, _controller.State);
            Assert.IsEmpty(_events);
        }

        [Test]
        public void Resume_FromTitleOpenedFromPlay_PlaysAndClearsFlag()
        {
            _controller.Pause();
            _controller.OpenTitleFromPause();

            Assert.IsTrue(_controller.Resume());
            Assert.AreEqual(FrontEndState.Playing, _controller.State);
            Assert.IsFalse(_controller.TitleFromPlay);
        }

        [Test]
        public void Resume_FromLaunchTitle_ChangesNothing()
        {
            var controller = new FrontEndController(FrontEndState.Title);
            int raised = 0;
            controller.FrontEndChanged += (old, now) => raised++;

            Assert.IsFalse(controller.Resume());
            Assert.AreEqual(FrontEndState.Title, controller.State);
            Assert.AreEqual(0, raised);
        }

        [Test]
        public void Pause_OnTitle_ChangesNothing()
        {
            var controller = new FrontEndController(FrontEndState.Title);

            Assert.IsFalse(controller.Pause());
            Assert.AreEqual(FrontEndState.Title, controller.State);
        }

        [Test]
        public void StartFromTitle_PlaysWithNothingToResume()
        {
            _controller.Pause();
            _controller.OpenTitleFromPause();

            Assert.IsTrue(_controller.StartFromTitle());
            Assert.AreEqual(FrontEndState.Playing, _controller.State);
            Assert.IsFalse(_controller.TitleFromPlay);
        }

        [Test]
        public void StartFromTitle_WhenNotOnTitle_ChangesNothing()
        {
            _controller.Pause();

            Assert.IsFalse(_controller.StartFromTitle());
            Assert.AreEqual(FrontEndState.Paused, _controller.State);
        }
    }
}
