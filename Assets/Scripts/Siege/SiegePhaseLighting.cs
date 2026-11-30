using CastleArchitect.View;
using UnityEngine;

namespace CastleArchitect.Siege
{
    /// <summary>
    /// Feeds the Build/Test/Review phase to the data-driven <see cref="StateLightingController"/> (art story 009).
    /// The state id is the lower-case phase name, so the phase names and the ids in <c>LightingProfiles.json</c> must match.
    /// Replaces the hardcoded <c>PhaseAtmosphere</c>.
    /// </summary>
    public sealed class SiegePhaseLighting : MonoBehaviour
    {
        [SerializeField] private SiegeDirector _director;
        [SerializeField] private StateLightingController _lighting;

        /// <summary>Bind scene references when authoring a preview through Unity Editor APIs.</summary>
        public void Configure(SiegeDirector director, StateLightingController lighting)
        {
            _director = director;
            _lighting = lighting;
        }

        private void Start()
        {
            _lighting.SetState(StateId(_director.Phases.Current), true);
            _director.Phases.PhaseChanged += OnPhaseChanged;
        }

        private void OnDestroy()
        {
            if (_director != null) _director.Phases.PhaseChanged -= OnPhaseChanged;
        }

        private void OnPhaseChanged(GamePhase previous, GamePhase next) => _lighting.SetState(StateId(next));

        private static string StateId(GamePhase phase) => phase.ToString().ToLowerInvariant();
    }
}
