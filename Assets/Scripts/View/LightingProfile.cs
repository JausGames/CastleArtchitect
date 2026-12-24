using System;
using System.Collections.Generic;
using UnityEngine;

namespace CastleArchitect.View
{
    /// <summary>Which lighting quality stack to use (art bible 8.3).</summary>
    public enum LightingQuality
    {
        /// <summary>Each state uses its own <c>constrained_fallback</c> flag.</summary>
        PerState,
        /// <summary>Every state uses the full stack, whatever its flag says.</summary>
        Full,
        /// <summary>Every state uses the constrained stack, whatever its flag says.</summary>
        Constrained
    }

    /// <summary>How a state darkens the creases of the built world.</summary>
    public enum AmbientOcclusionMode
    {
        /// <summary>URP screen-space ambient occlusion renderer feature (full stack).</summary>
        Ssao,
        /// <summary>No screen-space pass; baked or vertex AO would carry it (no such AO exists in the built world yet).</summary>
        Baked,
        /// <summary>No ambient occlusion at all.</summary>
        None
    }

    /// <summary>The player's ambient occlusion setting (story 059), applied on top of each state's <see cref="AmbientOcclusionMode"/>.</summary>
    public enum AmbientOcclusionStrength
    {
        /// <summary>SSAO as the renderer feature is configured (<c>ssao_intensity</c>): today's look.</summary>
        Full,
        /// <summary>SSAO at <c>ssao_soft_intensity</c>.</summary>
        Soft,
        /// <summary>No SSAO in any state.</summary>
        Off
    }

    /// <summary>The numeric part of a state's look: everything the controller blends between states.</summary>
    public sealed class LightingLook
    {
        public float KeyKelvin, KeyIntensity, SunElevation, SunAzimuth, ShadowStrength, ShadowSoftness;
        public float FillKelvin, FillIntensity, FillElevation, FillAzimuth;
        public float RimKelvin, RimIntensity, RimElevation, RimAzimuth;
        /// <summary>0 = light azimuths are world yaw; 1 = they are offsets from the camera yaw.</summary>
        public float FollowCamera;
        public Color AmbientSky, AmbientEquator, AmbientGround, Background;
        /// <summary>Saturation change in percent (-15 = 15% less), as the URP colour adjustments field.</summary>
        public float Saturation;
        public float Contrast, PostExposure;
        public float VignetteIntensity, VignetteSmoothness;
        public Color VignetteColor;
        public float BloomIntensity, BloomThreshold;
        /// <summary>1 when screen-space AO is wanted, 0 when not.</summary>
        public float AoWeight;

        /// <summary>A copy of this look.</summary>
        public LightingLook Clone() => (LightingLook)MemberwiseClone();

        /// <summary>
        /// Move this look towards <paramref name="to"/> by fraction <paramref name="t"/> (0..1). Angles take the short way round.
        /// </summary>
        public void BlendTowards(LightingLook to, float t)
        {
            KeyKelvin = Mathf.Lerp(KeyKelvin, to.KeyKelvin, t);
            KeyIntensity = Mathf.Lerp(KeyIntensity, to.KeyIntensity, t);
            SunElevation = Mathf.LerpAngle(SunElevation, to.SunElevation, t);
            SunAzimuth = Mathf.LerpAngle(SunAzimuth, to.SunAzimuth, t);
            ShadowStrength = Mathf.Lerp(ShadowStrength, to.ShadowStrength, t);
            ShadowSoftness = Mathf.Lerp(ShadowSoftness, to.ShadowSoftness, t);
            FillKelvin = Mathf.Lerp(FillKelvin, to.FillKelvin, t);
            FillIntensity = Mathf.Lerp(FillIntensity, to.FillIntensity, t);
            FillElevation = Mathf.LerpAngle(FillElevation, to.FillElevation, t);
            FillAzimuth = Mathf.LerpAngle(FillAzimuth, to.FillAzimuth, t);
            RimKelvin = Mathf.Lerp(RimKelvin, to.RimKelvin, t);
            RimIntensity = Mathf.Lerp(RimIntensity, to.RimIntensity, t);
            RimElevation = Mathf.LerpAngle(RimElevation, to.RimElevation, t);
            RimAzimuth = Mathf.LerpAngle(RimAzimuth, to.RimAzimuth, t);
            FollowCamera = Mathf.Lerp(FollowCamera, to.FollowCamera, t);
            AmbientSky = Color.Lerp(AmbientSky, to.AmbientSky, t);
            AmbientEquator = Color.Lerp(AmbientEquator, to.AmbientEquator, t);
            AmbientGround = Color.Lerp(AmbientGround, to.AmbientGround, t);
            Background = Color.Lerp(Background, to.Background, t);
            Saturation = Mathf.Lerp(Saturation, to.Saturation, t);
            Contrast = Mathf.Lerp(Contrast, to.Contrast, t);
            PostExposure = Mathf.Lerp(PostExposure, to.PostExposure, t);
            VignetteIntensity = Mathf.Lerp(VignetteIntensity, to.VignetteIntensity, t);
            VignetteSmoothness = Mathf.Lerp(VignetteSmoothness, to.VignetteSmoothness, t);
            VignetteColor = Color.Lerp(VignetteColor, to.VignetteColor, t);
            BloomIntensity = Mathf.Lerp(BloomIntensity, to.BloomIntensity, t);
            BloomThreshold = Mathf.Lerp(BloomThreshold, to.BloomThreshold, t);
            AoWeight = Mathf.Lerp(AoWeight, to.AoWeight, t);
        }
    }

    /// <summary>One named lighting and grading state (Build, Test, Review, Menu, and later Win and Lose).</summary>
    public sealed class LightingProfile
    {
        /// <summary>Lower-case state id, for example <c>build</c>.</summary>
        public string Id { get; }

        /// <summary>True when this state drops to the constrained stack under <see cref="LightingQuality.PerState"/>.</summary>
        public bool ConstrainedFallback { get; }

        /// <summary>Whether emissive effects (tower shots, crack rims) are shown in this state.</summary>
        public bool EmissivesOn { get; }

        /// <summary>The ambient occlusion mode of the full stack.</summary>
        public AmbientOcclusionMode AoMode { get; }

        /// <summary>Whether the ground grid grooves are shown in this state.</summary>
        public bool GridLines { get; }

        /// <summary>
        /// True when objects on <see cref="GradeExempt.Layer"/> (walkers, damage and Kiln Core marks) are redrawn after
        /// the post-process grade, so the whole-frame saturation and contrast do not touch them (art bible 2.5, 4.4).
        /// </summary>
        public bool GradeExemptObjects { get; }

        private readonly LightingLook _fullLook;

        internal LightingProfile(string id, bool constrainedFallback, bool emissivesOn, AmbientOcclusionMode aoMode,
            bool gridLines, bool gradeExemptObjects, LightingLook fullLook)
        {
            Id = id;
            ConstrainedFallback = constrainedFallback;
            EmissivesOn = emissivesOn;
            AoMode = aoMode;
            GridLines = gridLines;
            GradeExemptObjects = gradeExemptObjects;
            _fullLook = fullLook;
        }

        /// <summary>
        /// The look to blend to. The constrained stack (art bible 8.3) keeps sun, temperature, grade and bloom, and
        /// drops screen-space AO and the vignette.
        /// </summary>
        public LightingLook LookFor(bool constrained)
        {
            LightingLook look = _fullLook.Clone();
            look.AoWeight = !constrained && AoMode == AmbientOcclusionMode.Ssao ? 1f : 0f;
            if (constrained) look.VignetteIntensity = 0f;
            return look;
        }

        /// <summary>Whether this state uses the constrained stack under the given global setting.</summary>
        public bool IsConstrained(LightingQuality quality) =>
            quality == LightingQuality.Constrained || (quality == LightingQuality.PerState && ConstrainedFallback);
    }

    /// <summary>
    /// The per-state lighting data, parsed from <c>Assets/Data/Lighting/LightingProfiles.json</c> (schema in
    /// <c>LightingProfiles.md</c>). Art bible 2 and 8.3. A new state is a new entry in the file; no code changes.
    /// </summary>
    public sealed class LightingProfileSet
    {
        // Wire format: field names are the snake_case JSON keys, bound by exact name.
        [Serializable]
        private sealed class StateDto
        {
            public string id; public bool constrained_fallback;
            public float key_kelvin, key_intensity, sun_elevation, sun_azimuth, shadow_strength, shadow_softness;
            public float fill_kelvin, fill_intensity, fill_elevation, fill_azimuth;
            public float rim_kelvin, rim_intensity, rim_elevation, rim_azimuth;
            public bool lights_follow_camera;
            public string ambient_sky, ambient_equator, ambient_ground, background;
            public float saturation, contrast, post_exposure;
            public float vignette_intensity, vignette_smoothness; public string vignette_color;
            public float bloom_intensity, bloom_threshold;
            public bool emissives_on; public string ao_mode; public bool grid_lines;
            public bool grade_exempt;
        }

        [Serializable]
        private sealed class FileDto
        {
            public string quality; public float blend_rate;
            public float ssao_intensity, ssao_soft_intensity, ssao_radius, ssao_direct_lighting_strength;
            public StateDto[] states;
        }

        private readonly Dictionary<string, LightingProfile> _byId = new Dictionary<string, LightingProfile>();
        private readonly List<LightingProfile> _ordered = new List<LightingProfile>();

        /// <summary>The global quality setting from the data file (a launch argument can override it at run time).</summary>
        public LightingQuality Quality { get; }

        /// <summary>Exponential blend rate between states, per second.</summary>
        public float BlendRate { get; }

        /// <summary>SSAO strength applied to the URP renderer feature by the editor build helper.</summary>
        public float SsaoIntensity { get; }

        /// <summary>SSAO strength for the player's Soft ambient occlusion, set at run time by <see cref="StateLightingController"/>.</summary>
        public float SsaoSoftIntensity { get; }

        /// <summary>SSAO radius applied to the URP renderer feature by the editor build helper.</summary>
        public float SsaoRadius { get; }

        /// <summary>SSAO direct lighting strength applied to the URP renderer feature by the editor build helper.</summary>
        public float SsaoDirectLightingStrength { get; }

        /// <summary>Every state in file order.</summary>
        public IReadOnlyList<LightingProfile> States => _ordered;

        /// <summary>Find a state by id (case-insensitive).</summary>
        public bool TryGet(string id, out LightingProfile profile) =>
            _byId.TryGetValue((id ?? string.Empty).ToLowerInvariant(), out profile);

        private LightingProfileSet(FileDto file)
        {
            if (file == null || file.states == null || file.states.Length == 0)
                throw new FormatException("Lighting data has no states.");
            Quality = ParseQuality(file.quality);
            BlendRate = file.blend_rate;
            if (BlendRate <= 0f) throw new FormatException("blend_rate must be above 0.");
            SsaoIntensity = file.ssao_intensity;
            SsaoSoftIntensity = file.ssao_soft_intensity;
            if (SsaoSoftIntensity <= 0f) throw new FormatException("ssao_soft_intensity must be above 0.");
            SsaoRadius = file.ssao_radius;
            SsaoDirectLightingStrength = file.ssao_direct_lighting_strength;
            foreach (StateDto dto in file.states)
            {
                LightingProfile profile = Build(dto);
                if (_byId.ContainsKey(profile.Id)) throw new FormatException("Duplicate lighting state id: " + profile.Id);
                _byId.Add(profile.Id, profile);
                _ordered.Add(profile);
            }
        }

        /// <summary>Parse the JSON text of a lighting data file. Throws <see cref="FormatException"/> on bad data.</summary>
        public static LightingProfileSet Parse(string json) => new LightingProfileSet(JsonUtility.FromJson<FileDto>(json));

        /// <summary>Parse a quality word: <c>per_state</c>, <c>full</c> or <c>constrained</c>.</summary>
        public static LightingQuality ParseQuality(string text)
        {
            switch ((text ?? string.Empty).ToLowerInvariant())
            {
                case "per_state": return LightingQuality.PerState;
                case "full": return LightingQuality.Full;
                case "constrained": return LightingQuality.Constrained;
                default: throw new FormatException("quality must be per_state, full or constrained, got '" + text + "'.");
            }
        }

        /// <summary>A light colour for a colour temperature in Kelvin (Unity's own conversion, gamma-space colour).</summary>
        public static Color KelvinToColor(float kelvin) =>
            Mathf.CorrelatedColorTemperatureToRGB(Mathf.Clamp(kelvin, 1000f, 40000f));

        private static LightingProfile Build(StateDto d)
        {
            if (string.IsNullOrWhiteSpace(d.id)) throw new FormatException("A lighting state has no id.");
            string id = d.id.Trim().ToLowerInvariant();
            RequireRange(id, "key_kelvin", d.key_kelvin, 1000f, 40000f);
            RequireRange(id, "fill_kelvin", d.fill_kelvin, 1000f, 40000f);
            RequireRange(id, "rim_kelvin", d.rim_kelvin, 1000f, 40000f);
            RequireRange(id, "shadow_strength", d.shadow_strength, 0f, 1f);
            RequireRange(id, "shadow_softness", d.shadow_softness, 0f, 1f);
            RequireRange(id, "vignette_intensity", d.vignette_intensity, 0f, 1f);
            RequireRange(id, "vignette_smoothness", d.vignette_smoothness, 0.01f, 1f);
            RequireRange(id, "saturation", d.saturation, -100f, 100f);
            RequireRange(id, "contrast", d.contrast, -100f, 100f);
            if (d.key_intensity < 0f || d.fill_intensity < 0f || d.rim_intensity < 0f || d.bloom_intensity < 0f ||
                d.bloom_threshold < 0f)
                throw new FormatException("State '" + id + "': intensities and the bloom threshold must not be negative.");

            AmbientOcclusionMode ao;
            switch ((d.ao_mode ?? string.Empty).ToLowerInvariant())
            {
                case "ssao": ao = AmbientOcclusionMode.Ssao; break;
                case "baked": ao = AmbientOcclusionMode.Baked; break;
                case "none": ao = AmbientOcclusionMode.None; break;
                default: throw new FormatException("State '" + id + "': ao_mode must be ssao, baked or none.");
            }

            var look = new LightingLook
            {
                KeyKelvin = d.key_kelvin, KeyIntensity = d.key_intensity,
                SunElevation = d.sun_elevation, SunAzimuth = d.sun_azimuth,
                ShadowStrength = d.shadow_strength, ShadowSoftness = d.shadow_softness,
                FillKelvin = d.fill_kelvin, FillIntensity = d.fill_intensity,
                FillElevation = d.fill_elevation, FillAzimuth = d.fill_azimuth,
                RimKelvin = d.rim_kelvin, RimIntensity = d.rim_intensity,
                RimElevation = d.rim_elevation, RimAzimuth = d.rim_azimuth,
                FollowCamera = d.lights_follow_camera ? 1f : 0f,
                AmbientSky = Hex(id, "ambient_sky", d.ambient_sky),
                AmbientEquator = Hex(id, "ambient_equator", d.ambient_equator),
                AmbientGround = Hex(id, "ambient_ground", d.ambient_ground),
                Background = Hex(id, "background", d.background),
                Saturation = d.saturation, Contrast = d.contrast, PostExposure = d.post_exposure,
                VignetteIntensity = d.vignette_intensity, VignetteSmoothness = d.vignette_smoothness,
                VignetteColor = Hex(id, "vignette_color", d.vignette_color),
                BloomIntensity = d.bloom_intensity, BloomThreshold = d.bloom_threshold
            };
            return new LightingProfile(id, d.constrained_fallback, d.emissives_on, ao, d.grid_lines, d.grade_exempt, look);
        }

        private static void RequireRange(string id, string key, float value, float min, float max)
        {
            if (value < min || value > max)
                throw new FormatException("State '" + id + "': " + key + " must be between " + min + " and " + max +
                    ", got " + value + ".");
        }

        private static Color Hex(string id, string key, string text)
        {
            if (string.IsNullOrEmpty(text) || text[0] != '#' || !ColorUtility.TryParseHtmlString(text, out Color color))
                throw new FormatException("State '" + id + "': " + key + " must be a #RRGGBB colour, got '" + text + "'.");
            return color;
        }
    }
}
