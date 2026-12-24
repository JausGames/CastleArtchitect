using System;
using System.Collections.Generic;

namespace CastleArchitect.UI
{
    /// <summary>The layers Esc reaches, innermost first (UX spec <c>front-end-screens.md</c>, "Esc order").</summary>
    public enum EscTier
    {
        /// <summary>1. Quit confirm, new-board confirm, Settings, Controls, Unit legend: Esc closes it.</summary>
        Modal = 1,
        /// <summary>2. The reward picker: Esc hides it ("Look at the castle").</summary>
        Picker = 2,
        /// <summary>3. The Save/Load panel: Esc closes it.</summary>
        SaveLoad = 3,
        /// <summary>4. The build tool back-out (paste, drag, selection, non-brush tool).</summary>
        BuildTool = 4
    }

    /// <summary>What one Esc does.</summary>
    public enum EscAction
    {
        /// <summary>Nothing (launch Title, end of run).</summary>
        Nothing,
        /// <summary>A registered step acts (closes, hides or backs out).</summary>
        Step,
        /// <summary>5. Open Pause.</summary>
        Pause,
        /// <summary>Back to the game from Pause, or from a Title opened from play.</summary>
        Resume
    }

    /// <summary>The one thing an Esc resolves to.</summary>
    public readonly struct EscOutcome
    {
        /// <summary>What happens.</summary>
        public readonly EscAction Action;
        /// <summary>The step that acts, for <see cref="EscAction.Step"/>; otherwise null.</summary>
        public readonly string StepName;
        /// <summary>The step's tier, for <see cref="EscAction.Step"/>.</summary>
        public readonly EscTier Tier;

        /// <summary>An outcome.</summary>
        public EscOutcome(EscAction action, string stepName = null, EscTier tier = 0)
        {
            Action = action;
            StepName = stepName;
            Tier = tier;
        }

        /// <inheritdoc />
        public override string ToString() => Action == EscAction.Step ? Action + " " + StepName + " (" + Tier + ")" : Action.ToString();
    }

    /// <summary>
    /// The one place Esc is answered (story 060). Every layer that closes or backs out on Esc registers a step here
    /// instead of reading the key itself; <see cref="FrontEndRoot"/> reads Esc once a frame and calls <see cref="Press"/>.
    /// One Esc does exactly one thing, innermost first:
    /// <list type="number">
    /// <item>an open <see cref="EscTier.Modal"/> closes (on any state; the latest registered wins if several are open);</item>
    /// <item>at the end of run, nothing else happens;</item>
    /// <item>while Playing: the reward picker hides, else Save/Load closes, else the build tool backs out, else Pause opens;</item>
    /// <item>while Paused: Resume (the play layers under Pause are not reached);</item>
    /// <item>on Title: Resume when Title was opened from play, else nothing.</item>
    /// </list>
    /// Plain C#, owned by the root; tests use <see cref="Resolve"/> directly.
    /// </summary>
    public sealed class EscOrder
    {
        private sealed class Step
        {
            public string Name;
            public EscTier Tier;
            public Func<bool> IsOpen;
            public Action Act;
        }

        private sealed class Registration : IDisposable
        {
            private EscOrder _order;
            private Step _step;

            public Registration(EscOrder order, Step step)
            {
                _order = order;
                _step = step;
            }

            public void Dispose()
            {
                _order?._steps.Remove(_step);
                _order = null;
                _step = null;
            }
        }

        private readonly List<Step> _steps = new List<Step>();

        /// <summary>The number of registered steps.</summary>
        public int Count => _steps.Count;

        /// <summary>
        /// Register a layer: <paramref name="isOpen"/> says whether it would act now, <paramref name="act"/> closes, hides
        /// or backs it out. Dispose the result to unregister (a panel being destroyed).
        /// </summary>
        public IDisposable Register(string name, EscTier tier, Func<bool> isOpen, Action act)
        {
            if (isOpen == null) throw new ArgumentNullException(nameof(isOpen));
            if (act == null) throw new ArgumentNullException(nameof(act));
            var step = new Step { Name = name, Tier = tier, IsOpen = isOpen, Act = act };
            _steps.Add(step);
            return new Registration(this, step);
        }

        /// <summary>Whether any step of <paramref name="tier"/> is open (a modal over Pause takes Pause's keys).</summary>
        public bool IsOpen(EscTier tier) => Innermost(tier) != null;

        /// <summary>What one Esc would do now, changing nothing.</summary>
        /// <param name="state">The front-end state.</param>
        /// <param name="titleFromPlay">Whether a Title was opened from play.</param>
        /// <param name="endOfRun">Whether an end-of-run screen is up.</param>
        public EscOutcome Resolve(FrontEndState state, bool titleFromPlay, bool endOfRun)
        {
            Step modal = Innermost(EscTier.Modal);
            if (modal != null) return new EscOutcome(EscAction.Step, modal.Name, modal.Tier);
            if (endOfRun) return new EscOutcome(EscAction.Nothing);
            switch (state)
            {
                case FrontEndState.Playing:
                    for (EscTier tier = EscTier.Picker; tier <= EscTier.BuildTool; tier++)
                    {
                        Step step = Innermost(tier);
                        if (step != null) return new EscOutcome(EscAction.Step, step.Name, step.Tier);
                    }
                    return new EscOutcome(EscAction.Pause);
                case FrontEndState.Paused:
                    return new EscOutcome(EscAction.Resume);
                default:
                    return new EscOutcome(titleFromPlay ? EscAction.Resume : EscAction.Nothing);
            }
        }

        /// <summary>Answer one Esc: resolve it and do it (a step acts, or <paramref name="controller"/> pauses or resumes).</summary>
        public EscOutcome Press(FrontEndController controller, bool endOfRun)
        {
            if (controller == null) throw new ArgumentNullException(nameof(controller));
            EscOutcome outcome = Resolve(controller.State, controller.TitleFromPlay, endOfRun);
            switch (outcome.Action)
            {
                case EscAction.Step:
                    Innermost(outcome.Tier)?.Act();
                    break;
                case EscAction.Pause:
                    controller.Pause();
                    break;
                case EscAction.Resume:
                    controller.Resume();
                    break;
            }
            return outcome;
        }

        private Step Innermost(EscTier tier)
        {
            for (int i = _steps.Count - 1; i >= 0; i--)
                if (_steps[i].Tier == tier && _steps[i].IsOpen()) return _steps[i];
            return null;
        }
    }
}
