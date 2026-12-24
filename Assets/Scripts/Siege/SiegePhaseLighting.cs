using CastleArchitect.View;
using UnityEngine;

namespace CastleArchitect.Siege
{
    /// <summary>
    /// Feeds the game state to the data-driven <see cref="StateLightingController"/> (art stories 009 and 009a).
    /// A lost wave or Siege run, or a won run (<see cref="SiegeDirector.EndState"/>), selects the <c>lose</c> or <c>win</c> state; otherwise
    /// the state id is the lower-case phase name, so the phase names and the ids in <c>LightingProfiles.json</c> must match.
    /// Replaces the hardcoded <c>PhaseAtmosphere</c>.
    /// </summary>
    public sealed class SiegePhaseLighting : MonoBehaviour
    {
        /// <summary>Lighting state id for a lost wave.</summary>
        public const string LoseId = "lose";

        /// <summary>Lighting state id for a won run.</summary>
        public const string WinId = "win";

        [SerializeField] private SiegeDirector _director;
        [SerializeField] private StateLightingController _lighting;

        /// <summary>Bind scene references when authoring a preview through Unity Editor APIs.</summary>
        public void Configure(SiegeDirector director, StateLightingController lighting)
        {
            _director = director;
            _lighting = lighting;
        }

        /// <summary>The lighting state id for a phase and end state. An end state wins over the phase.</summary>
        public static string StateId(GamePhase phase, SiegeEndState endState)
        {
            if (endState == SiegeEndState.RunWon) return WinId;
            if (endState == SiegeEndState.WaveLost || endState == SiegeEndState.RunOver) return LoseId; // story 082: run over
            return phase.ToString().ToLowerInvariant();
        }

        private void Start()
        {
            _lighting.SetState(CurrentId(), true);
            _director.Phases.PhaseChanged += OnPhaseChanged;
            _director.EndStateChanged += OnEndStateChanged;
        }

        private void OnDestroy()
        {
            if (_director == null) return;
            _director.Phases.PhaseChanged -= OnPhaseChanged;
            _director.EndStateChanged -= OnEndStateChanged;
        }

        private string CurrentId() => StateId(_director.Phases.Current, _director.EndState);

        // Both signals blend (no snap): Win and Lose ease in from the Test look, which is still showing when the wave ends.
        private void OnPhaseChanged(GamePhase previous, GamePhase next) => _lighting.SetState(CurrentId());

        private void OnEndStateChanged(SiegeEndState endState) => _lighting.SetState(CurrentId());
    }
}
