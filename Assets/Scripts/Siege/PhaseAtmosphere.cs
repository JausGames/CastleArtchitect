using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace CastleArchitect.Siege
{
    /// <summary>
    /// Simple per-phase lighting so calm Build, tense Test and sober Review read apart (art bible 2.1-2.3).
    /// A stand-in until art story 009; it only moves one light, the ambient colours and the camera background.
    /// </summary>
    public sealed class PhaseAtmosphere : MonoBehaviour
    {
        /// <summary>Lighting values for one phase.</summary>
        [Serializable]
        public sealed class Look
        {
            public Color LightColor = Color.white;
            public float LightIntensity = 1f;
            public Vector3 LightAngles = new Vector3(50f, -30f, 0f);
            public float ShadowStrength = 0.5f;
            public Color AmbientSky = Color.gray;
            public Color AmbientEquator = Color.gray;
            public Color AmbientGround = Color.gray;
            public Color Background = Color.gray;
        }

        [SerializeField] private SiegeDirector _director;
        [SerializeField] private Light _sun;
        [SerializeField] private UnityEngine.Camera _camera;
        [Min(0.1f)] [SerializeField] private float _blendRate = 4f;

        // Build: high warm sun, soft. Test: low raking sun against a cool fill, high contrast. Review: overcast, near top-down.
        [SerializeField] private Look _build = new Look
        {
            LightColor = new Color(1f, 0.91f, 0.82f), LightIntensity = 1.15f, LightAngles = new Vector3(50f, -30f, 0f),
            ShadowStrength = 0.55f, AmbientSky = new Color(0.65f, 0.68f, 0.75f),
            AmbientEquator = new Color(0.48f, 0.48f, 0.53f), AmbientGround = new Color(0.30f, 0.29f, 0.32f),
            Background = new Color(0.61f, 0.69f, 0.72f)
        };
        [SerializeField] private Look _test = new Look
        {
            LightColor = new Color(1f, 0.70f, 0.42f), LightIntensity = 1.35f, LightAngles = new Vector3(20f, -30f, 0f),
            ShadowStrength = 0.95f, AmbientSky = new Color(0.30f, 0.38f, 0.60f),
            AmbientEquator = new Color(0.20f, 0.25f, 0.40f), AmbientGround = new Color(0.08f, 0.09f, 0.16f),
            Background = new Color(0.16f, 0.20f, 0.30f)
        };
        [SerializeField] private Look _review = new Look
        {
            LightColor = new Color(0.90f, 0.93f, 1f), LightIntensity = 0.95f, LightAngles = new Vector3(80f, -30f, 0f),
            ShadowStrength = 0.2f, AmbientSky = new Color(0.72f, 0.75f, 0.80f),
            AmbientEquator = new Color(0.60f, 0.62f, 0.66f), AmbientGround = new Color(0.42f, 0.42f, 0.46f),
            Background = new Color(0.66f, 0.69f, 0.71f)
        };

        private Look _target;
        private Look _shown;

        /// <summary>Bind scene references when authoring a preview through Unity Editor APIs.</summary>
        public void Configure(SiegeDirector director, Light sun, UnityEngine.Camera viewCamera)
        {
            _director = director;
            _sun = sun;
            _camera = viewCamera;
        }

        private void Start()
        {
            RenderSettings.ambientMode = AmbientMode.Trilight;
            _target = LookFor(_director.Phases.Current);
            _shown = Copy(_target);
            Apply(_shown);
            _director.Phases.PhaseChanged += OnPhaseChanged;
        }

        private void OnDestroy()
        {
            if (_director != null) _director.Phases.PhaseChanged -= OnPhaseChanged;
        }

        private void Update()
        {
            float blend = 1f - Mathf.Exp(-_blendRate * Time.deltaTime);
            _shown.LightColor = Color.Lerp(_shown.LightColor, _target.LightColor, blend);
            _shown.LightIntensity = Mathf.Lerp(_shown.LightIntensity, _target.LightIntensity, blend);
            _shown.LightAngles = new Vector3(
                Mathf.LerpAngle(_shown.LightAngles.x, _target.LightAngles.x, blend),
                Mathf.LerpAngle(_shown.LightAngles.y, _target.LightAngles.y, blend),
                Mathf.LerpAngle(_shown.LightAngles.z, _target.LightAngles.z, blend));
            _shown.ShadowStrength = Mathf.Lerp(_shown.ShadowStrength, _target.ShadowStrength, blend);
            _shown.AmbientSky = Color.Lerp(_shown.AmbientSky, _target.AmbientSky, blend);
            _shown.AmbientEquator = Color.Lerp(_shown.AmbientEquator, _target.AmbientEquator, blend);
            _shown.AmbientGround = Color.Lerp(_shown.AmbientGround, _target.AmbientGround, blend);
            _shown.Background = Color.Lerp(_shown.Background, _target.Background, blend);
            Apply(_shown);
        }

        private void OnPhaseChanged(GamePhase previous, GamePhase next) => _target = LookFor(next);

        private Look LookFor(GamePhase phase) =>
            phase == GamePhase.Test ? _test : phase == GamePhase.Review ? _review : _build;

        private static Look Copy(Look source) => JsonUtility.FromJson<Look>(JsonUtility.ToJson(source));

        private void Apply(Look look)
        {
            _sun.color = look.LightColor;
            _sun.intensity = look.LightIntensity;
            _sun.shadowStrength = look.ShadowStrength;
            _sun.transform.rotation = Quaternion.Euler(look.LightAngles);
            RenderSettings.ambientSkyColor = look.AmbientSky;
            RenderSettings.ambientEquatorColor = look.AmbientEquator;
            RenderSettings.ambientGroundColor = look.AmbientGround;
            _camera.backgroundColor = look.Background;
        }
    }
}
