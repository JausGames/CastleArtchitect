using System;
using CastleArchitect.View;
using UnityEngine;

namespace CastleArchitect.UI
{
    /// <summary>
    /// Applies the player's settings where they act (story 059; UX spec "Events Fired", <c>SettingsChanged</c>): UI scale
    /// and reduce motion to <see cref="ClayUi"/>, orbit and zoom speed to every <see cref="OrbitCamera"/>, ambient occlusion
    /// to every <see cref="StateLightingController"/>. Listens to <see cref="SettingsStore.SettingsChanged"/> and applies the
    /// changed setting in the same call. Launch overrides win over the store and are never saved. Reports one line per apply.
    /// </summary>
    public sealed class SettingsApplier : IDisposable
    {
        private readonly SettingsStore _store;
        private readonly SettingsLaunchOverrides _overrides;
        private readonly Action<string> _log;

        /// <summary>Start listening to <paramref name="store"/>.</summary>
        /// <param name="store">The settings to apply.</param>
        /// <param name="overrides">Launch overrides; null means none.</param>
        /// <param name="log">Receives one line per apply; may be null.</param>
        public SettingsApplier(SettingsStore store, SettingsLaunchOverrides overrides, Action<string> log)
        {
            _store = store ?? throw new ArgumentNullException(nameof(store));
            _overrides = overrides ?? SettingsLaunchOverrides.None;
            _log = log;
            _store.SettingsChanged += OnSettingsChanged;
        }

        /// <summary>The UI scale in percent in force: the launch override, else the setting.</summary>
        public int UiScale => _overrides.UiScale ?? _store.UiScale;

        /// <summary>Whether reduce motion is in force: forced by a launch argument, or the setting.</summary>
        public bool ReduceMotion => _overrides.ReduceMotion || _store.ReduceMotion;

        /// <summary>The player's ambient occlusion in force before the quality lock: the launch override, else the setting.</summary>
        public AmbientOcclusionStrength AmbientOcclusion => _overrides.AmbientOcclusion ?? _store.AmbientOcclusion;

        /// <summary>Stop listening to the store.</summary>
        public void Dispose() => _store.SettingsChanged -= OnSettingsChanged;

        /// <summary>Apply UI scale and reduce motion to <see cref="ClayUi"/>.</summary>
        public void ApplyUi()
        {
            ApplyUiScale();
            ApplyReduceMotion();
        }

        /// <summary>Apply camera speeds and ambient occlusion to every camera and lighting controller loaded now.</summary>
        public void ApplyScene()
        {
            foreach (OrbitCamera orbit in UnityEngine.Object.FindObjectsByType<OrbitCamera>(FindObjectsSortMode.None))
                ApplyCamera(orbit);
            foreach (StateLightingController lighting in
                     UnityEngine.Object.FindObjectsByType<StateLightingController>(FindObjectsSortMode.None))
                ApplyLighting(lighting);
        }

        /// <summary>Apply orbit and zoom speed to one camera.</summary>
        public void ApplyCamera(OrbitCamera orbit)
        {
            orbit.SetOrbitSpeedPercent(_store.OrbitSpeed);
            orbit.SetZoomSpeedPercent(_store.ZoomSpeed);
            Log("orbit speed " + _store.OrbitSpeed + " %, zoom speed " + _store.ZoomSpeed + " % on " + orbit.name);
        }

        /// <summary>Apply ambient occlusion to one lighting controller; under Constrained quality it is Off and locked.</summary>
        public void ApplyLighting(StateLightingController lighting)
        {
            AmbientOcclusionStrength shown =
                SettingsStore.AmbientOcclusionFor(AmbientOcclusion, lighting.Quality, out bool locked);
            lighting.SetAmbientOcclusion(shown);
            Log("ambient occlusion " + SettingsDefaults.AmbientOcclusionWord(shown) +
                (locked ? " (set by quality)" : _overrides.AmbientOcclusion.HasValue ? " (launch argument)" : string.Empty));
        }

        private void ApplyUiScale()
        {
            ClayUi.UserScale = UiScale / 100f;
            Log("UI scale " + UiScale + " %" + (_overrides.UiScale.HasValue ? " (launch argument)" : string.Empty));
        }

        private void ApplyReduceMotion()
        {
            ClayUi.ReduceMotion = ReduceMotion;
            Log("reduce motion " + (ReduceMotion ? "on" : "off") + (_overrides.ReduceMotion ? " (launch argument)" : string.Empty));
        }

        private void OnSettingsChanged(SettingKey key)
        {
            switch (key)
            {
                case SettingKey.UiScale: ApplyUiScale(); break;
                case SettingKey.ReduceMotion: ApplyReduceMotion(); break;
                case SettingKey.OrbitSpeed:
                case SettingKey.ZoomSpeed:
                    foreach (OrbitCamera orbit in UnityEngine.Object.FindObjectsByType<OrbitCamera>(FindObjectsSortMode.None))
                        ApplyCamera(orbit);
                    break;
                case SettingKey.AmbientOcclusion:
                    foreach (StateLightingController lighting in
                             UnityEngine.Object.FindObjectsByType<StateLightingController>(FindObjectsSortMode.None))
                        ApplyLighting(lighting);
                    break;
            }
        }

        private void Log(string line) => _log?.Invoke("Settings: applied " + line + ".");
    }
}
