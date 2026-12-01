using System;
using CastleArchitect.Grid;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace CastleArchitect.View
{
    /// <summary>
    /// Data-driven per-state lighting and grading (Brief MVP feature 9; art bible 2.1-2.7, 4.4, 8.3). Holds one
    /// <see cref="LightingProfile"/> per state from <c>LightingProfiles.json</c>, blends the sun, a fill and a rim light,
    /// the ambient colours, the camera background and a URP Volume grade towards the current state with an exponential
    /// ease, and switches the SSAO renderer feature. For a state with <c>grade_exempt</c> it also switches on a
    /// RenderObjects renderer feature that redraws <see cref="GradeExempt.Layer"/> after post-processing. It changes
    /// light and grade only, never a material. A new state is a new entry in the data file; whoever owns the signal
    /// calls <see cref="SetState"/> with its id.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public sealed class StateLightingController : MonoBehaviour
    {
        [SerializeField] private TextAsset _profileData;
        [SerializeField] private Light _sun;
        [SerializeField] private UnityEngine.Camera _camera;
        [SerializeField] private GridRenderer _grid;
        [SerializeField] private UniversalRendererData _rendererData;
        [SerializeField] private string _initialState = "build";

        private LightingProfileSet _profiles;
        private LightingProfile _profile;
        private LightingLook _target;
        private LightingLook _shown;
        private LightingQuality _quality;
        private bool _locked;
        private bool _started;
        private Light _fill;
        private Light _rim;
        private Volume _volume;
        private ColorAdjustments _colorAdjustments;
        private Bloom _bloom;
        private Vignette _vignette;
        private ScreenSpaceAmbientOcclusion _ssao;
        private bool _ssaoWasActive;
        private RenderObjects _exemptPass;
        private bool _exemptWasActive;
        private bool _emissivesEnabled = true;

        /// <summary>Id of the state the lighting is moving towards.</summary>
        public string CurrentStateId => _profile?.Id;

        /// <summary>Every state in the data file.</summary>
        public LightingProfileSet Profiles => _profiles ?? (_profiles = LightingProfileSet.Parse(_profileData.text));

        /// <summary>The quality setting in force: the data file's, or a launch-argument override.</summary>
        public LightingQuality Quality => _quality;

        /// <summary>
        /// Whether emissive effects (tower shots, crack rims) should show in the current state. The built world has no
        /// emissive material yet, so nothing consumes this; story 010's effects read it. Never edits a material.
        /// </summary>
        public bool EmissivesEnabled => _emissivesEnabled;

        /// <summary>Raised when <see cref="EmissivesEnabled"/> changes.</summary>
        public event Action<bool> EmissivesChanged;

        /// <summary>Bind scene references when authoring a scene through Unity Editor APIs.</summary>
        public void Configure(TextAsset profileData, Light sun, UnityEngine.Camera viewCamera, GridRenderer grid,
            UniversalRendererData rendererData, string initialState)
        {
            _profileData = profileData;
            _sun = sun;
            _camera = viewCamera;
            _grid = grid;
            _rendererData = rendererData;
            _initialState = initialState;
        }

        /// <summary>Whether a state with this id exists in the data.</summary>
        public bool HasState(string id) => Profiles.TryGet(id, out _);

        /// <summary>
        /// Blend towards a state. Ignored (returns false) while a launch argument has locked the state, or when the id is unknown.
        /// </summary>
        public bool SetState(string id, bool snap = false) => !_locked && Apply(id, snap);

        /// <summary>Move to a state ignoring any lock, and lock it so later <see cref="SetState"/> calls are ignored.</summary>
        public bool ForceState(string id, bool snap = false)
        {
            if (!Apply(id, snap)) return false;
            _locked = true;
            return true;
        }

        /// <summary>Override the quality setting from the data file (for example from a launch argument) and re-aim the blend.</summary>
        public void SetQuality(LightingQuality quality)
        {
            _quality = quality;
            if (_profile != null) _target = _profile.LookFor(_profile.IsConstrained(_quality));
        }

        private bool Apply(string id, bool snap)
        {
            if (!Profiles.TryGet(id, out LightingProfile profile))
            {
                Debug.LogWarning("StateLightingController: unknown lighting state '" + id + "'.");
                return false;
            }
            _profile = profile;
            _target = profile.LookFor(profile.IsConstrained(_quality));
            if (_started)
            {
                if (_grid != null) _grid.SetGridVisible(profile.GridLines);
                SetEmissives(profile.EmissivesOn);
            }
            if (snap || _shown == null) _shown = _target.Clone();
            if (snap && _started) Push(_shown);
            return true;
        }

        private void Awake()
        {
            _quality = Profiles.Quality;
            Apply(_initialState, true);
        }

        private void Start()
        {
            if (_sun == null) throw new InvalidOperationException("StateLightingController needs a sun light.");
            if (_camera == null) _camera = UnityEngine.Camera.main;
            if (_camera == null) throw new InvalidOperationException("StateLightingController needs a camera.");

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.sun = _sun;
            _fill = CreateLight("State Fill Light");
            _rim = CreateLight("State Rim Light");
            CreateVolume();
            FindSsao();

            _started = true;
            if (_grid != null) _grid.SetGridVisible(_profile.GridLines);
            SetEmissives(_profile.EmissivesOn);
            LightingLaunchOptions.Apply(this);
            Push(_shown);
        }

        private void OnDestroy()
        {
            if (_ssao != null) _ssao.SetActive(_ssaoWasActive);
            if (_exemptPass != null) _exemptPass.SetActive(_exemptWasActive);
            if (_volume != null && _volume.profile != null) Destroy(_volume.profile);
        }

        private void LateUpdate()
        {
            float blend = 1f - Mathf.Exp(-Profiles.BlendRate * Time.unscaledDeltaTime);
            _shown.BlendTowards(_target, blend);
            Push(_shown);
        }

        private Light CreateLight(string lightName)
        {
            var go = new GameObject(lightName);
            go.transform.SetParent(transform, false);
            var light = go.AddComponent<Light>();
            light.type = LightType.Directional;
            light.shadows = LightShadows.None;
            return light;
        }

        private void CreateVolume()
        {
            _camera.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            var go = new GameObject("State Grade Volume");
            go.transform.SetParent(transform, false);
            _volume = go.AddComponent<Volume>();
            _volume.isGlobal = true;
            _volume.priority = 100f;
            _volume.weight = 1f;
            VolumeProfile profile = ScriptableObject.CreateInstance<VolumeProfile>();
            _colorAdjustments = profile.Add<ColorAdjustments>(true);
            _bloom = profile.Add<Bloom>(true);
            _vignette = profile.Add<Vignette>(true);
            foreach (VolumeParameter parameter in _colorAdjustments.parameters) parameter.overrideState = true;
            foreach (VolumeParameter parameter in _bloom.parameters) parameter.overrideState = true;
            foreach (VolumeParameter parameter in _vignette.parameters) parameter.overrideState = true;
            _volume.profile = profile;
        }

        private void FindSsao()
        {
            if (_rendererData == null) return;
            foreach (ScriptableRendererFeature feature in _rendererData.rendererFeatures)
            {
                if (feature is ScreenSpaceAmbientOcclusion ssao)
                {
                    _ssao = ssao;
                    _ssaoWasActive = ssao.isActive;
                }
                else if (feature is RenderObjects objects && objects.name == GradeExempt.FeatureName)
                {
                    _exemptPass = objects;
                    _exemptWasActive = objects.isActive;
                }
            }
        }

        private void SetEmissives(bool on)
        {
            if (_emissivesEnabled == on) return;
            _emissivesEnabled = on;
            EmissivesChanged?.Invoke(on);
        }

        // Writes one blended look to the scene: lights, ambient, background, grade, SSAO.
        private void Push(LightingLook look)
        {
            float cameraYaw = _camera.transform.eulerAngles.y * look.FollowCamera;

            _sun.color = LightingProfileSet.KelvinToColor(look.KeyKelvin);
            _sun.intensity = look.KeyIntensity;
            _sun.shadowStrength = look.ShadowStrength;
            _sun.shadows = look.ShadowSoftness >= 0.5f ? LightShadows.Soft : LightShadows.Hard;
            _sun.transform.rotation = Quaternion.Euler(look.SunElevation, look.SunAzimuth + cameraYaw, 0f);

            PushFill(_fill, look.FillKelvin, look.FillIntensity, look.FillElevation, look.FillAzimuth + cameraYaw);
            PushFill(_rim, look.RimKelvin, look.RimIntensity, look.RimElevation, look.RimAzimuth + cameraYaw);

            RenderSettings.ambientSkyColor = look.AmbientSky;
            RenderSettings.ambientEquatorColor = look.AmbientEquator;
            RenderSettings.ambientGroundColor = look.AmbientGround;
            _camera.backgroundColor = look.Background;

            _colorAdjustments.saturation.value = look.Saturation;
            _colorAdjustments.contrast.value = look.Contrast;
            _colorAdjustments.postExposure.value = look.PostExposure;
            _bloom.intensity.value = look.BloomIntensity;
            _bloom.threshold.value = look.BloomThreshold;
            _vignette.intensity.value = look.VignetteIntensity;
            _vignette.smoothness.value = look.VignetteSmoothness;
            _vignette.color.value = look.VignetteColor;

            if (_ssao != null) _ssao.SetActive(look.AoWeight > 0.5f);
            if (_exemptPass != null && _profile != null) _exemptPass.SetActive(_profile.GradeExemptObjects);
        }

        private static void PushFill(Light light, float kelvin, float intensity, float elevation, float azimuth)
        {
            light.enabled = intensity > 0.001f;
            light.color = LightingProfileSet.KelvinToColor(kelvin);
            light.intensity = intensity;
            light.transform.rotation = Quaternion.Euler(elevation, azimuth, 0f);
        }
    }
}
