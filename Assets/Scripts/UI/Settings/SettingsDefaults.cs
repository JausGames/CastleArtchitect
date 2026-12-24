using System;
using System.Collections.Generic;
using CastleArchitect.View;
using UnityEngine;

namespace CastleArchitect.UI
{
    /// <summary>
    /// The player's settings before any change, and the values each one allows (story 059), read from
    /// <c>Assets/Data/UI/Resources/SettingsDefaults.json</c> (schema in <c>Assets/Data/UI/SettingsDefaults.md</c>). Immutable.
    /// </summary>
    public sealed class SettingsDefaults
    {
        // Wire format: field names are the snake_case JSON keys, bound by exact name (JsonUtility).
        [Serializable]
        private sealed class FileDto
        {
            public int ui_scale;
            public int[] ui_scale_choices;
            public string ambient_occlusion;
            public int orbit_speed, zoom_speed, camera_speed_min, camera_speed_max;
            public bool reduce_motion, hints;
        }

        private readonly int[] _uiScaleChoices;

        /// <summary>UI scale in percent (<c>ClayUi.UserScale</c> × 100).</summary>
        public int UiScale { get; }

        /// <summary>The UI scales the player may pick, in percent, in file order.</summary>
        public IReadOnlyList<int> UiScaleChoices => _uiScaleChoices;

        /// <summary>Ambient occlusion strength.</summary>
        public AmbientOcclusionStrength AmbientOcclusion { get; }

        /// <summary>Orbit speed in percent of the camera's serialized base.</summary>
        public int OrbitSpeed { get; }

        /// <summary>Zoom speed in percent of the camera's serialized base.</summary>
        public int ZoomSpeed { get; }

        /// <summary>Lowest orbit or zoom speed, in percent.</summary>
        public int CameraSpeedMin { get; }

        /// <summary>Highest orbit or zoom speed, in percent.</summary>
        public int CameraSpeedMax { get; }

        /// <summary>Whether every UI tween snaps.</summary>
        public bool ReduceMotion { get; }

        /// <summary>Whether first-run hints show.</summary>
        public bool Hints { get; }

        private SettingsDefaults(FileDto file)
        {
            if (file == null) throw new FormatException("Settings defaults: the file is empty.");
            if (file.ui_scale_choices == null || file.ui_scale_choices.Length == 0)
                throw new FormatException("Settings defaults: ui_scale_choices needs at least one value.");
            _uiScaleChoices = (int[])file.ui_scale_choices.Clone();
            foreach (int choice in _uiScaleChoices)
                if (choice <= 0) throw new FormatException("Settings defaults: ui_scale_choices must be above 0.");
            if (Array.IndexOf(_uiScaleChoices, file.ui_scale) < 0)
                throw new FormatException("Settings defaults: ui_scale must be one of ui_scale_choices.");
            UiScale = file.ui_scale;
            if (!TryParseAmbientOcclusion(file.ambient_occlusion, out AmbientOcclusionStrength ao))
                throw new FormatException("Settings defaults: ambient_occlusion must be full, soft or off.");
            AmbientOcclusion = ao;
            if (file.camera_speed_min <= 0 || file.camera_speed_max < file.camera_speed_min)
                throw new FormatException("Settings defaults: camera_speed_min must be above 0 and not above camera_speed_max.");
            CameraSpeedMin = file.camera_speed_min;
            CameraSpeedMax = file.camera_speed_max;
            if (!IsCameraSpeed(file.orbit_speed)) throw new FormatException("Settings defaults: orbit_speed is out of range.");
            if (!IsCameraSpeed(file.zoom_speed)) throw new FormatException("Settings defaults: zoom_speed is out of range.");
            OrbitSpeed = file.orbit_speed;
            ZoomSpeed = file.zoom_speed;
            ReduceMotion = file.reduce_motion;
            Hints = file.hints;
        }

        /// <summary>Parse the defaults file. Throws <see cref="FormatException"/> on bad data, naming the key.</summary>
        public static SettingsDefaults Parse(string json)
        {
            FileDto file;
            try { file = string.IsNullOrWhiteSpace(json) ? null : JsonUtility.FromJson<FileDto>(json); }
            catch (ArgumentException e) { throw new FormatException("Settings defaults: not valid JSON (" + e.Message + ")."); }
            return new SettingsDefaults(file);
        }

        /// <summary>Whether a UI scale in percent is one the player may pick.</summary>
        public bool IsUiScale(int percent) => Array.IndexOf(_uiScaleChoices, percent) >= 0;

        /// <summary>Whether an orbit or zoom speed in percent lies inside <see cref="CameraSpeedMin"/>..<see cref="CameraSpeedMax"/>.</summary>
        public bool IsCameraSpeed(int percent) => percent >= CameraSpeedMin && percent <= CameraSpeedMax;

        /// <summary>Read <c>full</c>, <c>soft</c> or <c>off</c> (any case).</summary>
        public static bool TryParseAmbientOcclusion(string text, out AmbientOcclusionStrength strength)
        {
            switch ((text ?? string.Empty).Trim().ToLowerInvariant())
            {
                case "full": strength = AmbientOcclusionStrength.Full; return true;
                case "soft": strength = AmbientOcclusionStrength.Soft; return true;
                case "off": strength = AmbientOcclusionStrength.Off; return true;
                default: strength = AmbientOcclusionStrength.Full; return false;
            }
        }

        /// <summary>The file word for an ambient occlusion strength: <c>full</c>, <c>soft</c> or <c>off</c>.</summary>
        public static string AmbientOcclusionWord(AmbientOcclusionStrength strength) =>
            strength == AmbientOcclusionStrength.Soft ? "soft" : strength == AmbientOcclusionStrength.Off ? "off" : "full";
    }
}
