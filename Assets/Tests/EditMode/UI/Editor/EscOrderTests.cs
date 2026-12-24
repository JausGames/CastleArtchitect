using System;
using System.Collections.Generic;
using CastleArchitect.UI;
using NUnit.Framework;

namespace CastleArchitect.Tests.UI
{
    /// <summary>
    /// Story 060 AC-1: the Esc order (UX spec <c>front-end-screens.md</c>, "Entry &amp; Exit Points"). Every combination of
    /// open layers, front-end state and end of run resolves to exactly the one action the spec's order gives.
    /// </summary>
    public class EscOrderTests
    {
        private const string Modal = "Quit confirm";
        private const string Picker = "Reward picker";
        private const string SaveLoad = "Save/Load";
        private const string Build = "Build tool";

        /// <summary>One combination: which layers are open, the state, whether Title came from play, end of run.</summary>
        public readonly struct Layers
        {
            public readonly bool Modal, Picker, SaveLoad, Build, TitleFromPlay, EndOfRun;
            public readonly FrontEndState State;

            public Layers(bool modal, bool picker, bool saveLoad, bool build, FrontEndState state, bool titleFromPlay,
                bool endOfRun)
            {
                Modal = modal;
                Picker = picker;
                SaveLoad = saveLoad;
                Build = build;
                State = state;
                TitleFromPlay = titleFromPlay;
                EndOfRun = endOfRun;
            }

            public override string ToString() =>
                State + (TitleFromPlay ? "(from play)" : "") + (EndOfRun ? " end-of-run" : "") + " open:" +
                (Modal ? " modal" : "") + (Picker ? " picker" : "") + (SaveLoad ? " save/load" : "") + (Build ? " build" : "");
        }

        /// <summary>Every combination: 16 sets of open layers × launch Title, Title from play, Paused, Playing × end of run.</summary>
        public static IEnumerable<Layers> AllCombinations()
        {
            var states = new[]
            {
                (FrontEndState.Title, false), (FrontEndState.Title, true), (FrontEndState.Paused, false),
                (FrontEndState.Playing, false)
            };
            for (int open = 0; open < 16; open++)
            foreach ((FrontEndState state, bool fromPlay) in states)
            foreach (bool end in new[] { false, true })
                yield return new Layers((open & 1) != 0, (open & 2) != 0, (open & 4) != 0, (open & 8) != 0, state, fromPlay, end);
        }

        // The spec's order, written out on its own: 1 modals close; end of run ignores the rest; while playing 2 picker,
        // 3 Save/Load, 4 build tool, 5 Pause; Paused resumes; Title resumes only when opened from play.
        private static string Expected(Layers layers)
        {
            if (layers.Modal) return "Step " + Modal;
            if (layers.EndOfRun) return "Nothing";
            if (layers.State == FrontEndState.Paused) return "Resume";
            if (layers.State == FrontEndState.Title) return layers.TitleFromPlay ? "Resume" : "Nothing";
            if (layers.Picker) return "Step " + Picker;
            if (layers.SaveLoad) return "Step " + SaveLoad;
            if (layers.Build) return "Step " + Build;
            return "Pause";
        }

        private static EscOrder OrderWith(Layers layers)
        {
            var order = new EscOrder();
            // Registered out of tier order on purpose: the tier decides, not the order of registration.
            order.Register(Build, EscTier.BuildTool, () => layers.Build, () => { });
            order.Register(SaveLoad, EscTier.SaveLoad, () => layers.SaveLoad, () => { });
            order.Register(Modal, EscTier.Modal, () => layers.Modal, () => { });
            order.Register(Picker, EscTier.Picker, () => layers.Picker, () => { });
            return order;
        }

        private static string Describe(EscOutcome outcome) =>
            outcome.Action == EscAction.Step ? "Step " + outcome.StepName : outcome.Action.ToString();

        [TestCaseSource(nameof(AllCombinations))]
        public void Resolve_EveryCombination_GivesTheOneActionOfTheOrder(Layers layers)
        {
            EscOrder order = OrderWith(layers);

            EscOutcome outcome = order.Resolve(layers.State, layers.TitleFromPlay, layers.EndOfRun);

            Assert.AreEqual(Expected(layers), Describe(outcome), layers.ToString());
        }

        [Test]
        public void AllCombinations_Count_Is128()
        {
            int count = 0;
            foreach (Layers unused in AllCombinations()) count++;

            Assert.AreEqual(128, count);
        }

        [Test]
        public void Press_StepOpen_ActsThatStepOnlyAndKeepsState()
        {
            var controller = new FrontEndController();
            var order = new EscOrder();
            int saveLoadClosed = 0, buildBackedOut = 0;
            order.Register(SaveLoad, EscTier.SaveLoad, () => true, () => saveLoadClosed++);
            order.Register(Build, EscTier.BuildTool, () => true, () => buildBackedOut++);

            EscOutcome outcome = order.Press(controller, false);

            Assert.AreEqual(EscAction.Step, outcome.Action);
            Assert.AreEqual(1, saveLoadClosed);
            Assert.AreEqual(0, buildBackedOut);
            Assert.AreEqual(FrontEndState.Playing, controller.State);
        }

        [Test]
        public void Press_NothingOpenWhilePlaying_Pauses()
        {
            var controller = new FrontEndController();

            EscOutcome outcome = new EscOrder().Press(controller, false);

            Assert.AreEqual(EscAction.Pause, outcome.Action);
            Assert.AreEqual(FrontEndState.Paused, controller.State);
        }

        [Test]
        public void Press_Paused_Resumes()
        {
            var controller = new FrontEndController();
            controller.Pause();

            EscOutcome outcome = new EscOrder().Press(controller, false);

            Assert.AreEqual(EscAction.Resume, outcome.Action);
            Assert.AreEqual(FrontEndState.Playing, controller.State);
        }

        [Test]
        public void Press_Paused_DoesNotBackOutBuildTool()
        {
            var controller = new FrontEndController();
            controller.Pause();
            var order = new EscOrder();
            int backedOut = 0;
            order.Register(Build, EscTier.BuildTool, () => true, () => backedOut++);

            order.Press(controller, false);

            Assert.AreEqual(0, backedOut);
            Assert.AreEqual(FrontEndState.Playing, controller.State);
        }

        [Test]
        public void Press_EndOfRun_DoesNothing()
        {
            var controller = new FrontEndController();

            EscOutcome outcome = new EscOrder().Press(controller, true);

            Assert.AreEqual(EscAction.Nothing, outcome.Action);
            Assert.AreEqual(FrontEndState.Playing, controller.State);
        }

        [Test]
        public void Press_LaunchTitle_DoesNothing()
        {
            var controller = new FrontEndController(FrontEndState.Title);

            EscOutcome outcome = new EscOrder().Press(controller, false);

            Assert.AreEqual(EscAction.Nothing, outcome.Action);
            Assert.AreEqual(FrontEndState.Title, controller.State);
        }

        [Test]
        public void Resolve_TwoModalsOpen_LatestRegisteredWins()
        {
            var order = new EscOrder();
            order.Register("Settings", EscTier.Modal, () => true, () => { });
            order.Register("Quit confirm", EscTier.Modal, () => true, () => { });

            EscOutcome outcome = order.Resolve(FrontEndState.Paused, false, false);

            Assert.AreEqual("Quit confirm", outcome.StepName);
        }

        [Test]
        public void Register_Disposed_StepNoLongerReached()
        {
            var order = new EscOrder();
            IDisposable step = order.Register(SaveLoad, EscTier.SaveLoad, () => true, () => { });

            step.Dispose();

            Assert.AreEqual(0, order.Count);
            Assert.AreEqual(EscAction.Pause, order.Resolve(FrontEndState.Playing, false, false).Action);
        }

        [Test]
        public void IsOpen_ModalOpen_True()
        {
            var order = new EscOrder();
            bool open = false;
            order.Register(Modal, EscTier.Modal, () => open, () => { });

            Assert.IsFalse(order.IsOpen(EscTier.Modal));
            open = true;
            Assert.IsTrue(order.IsOpen(EscTier.Modal));
        }
    }
}
