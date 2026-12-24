using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using CastleArchitect.View;
using UnityEngine;

namespace CastleArchitect.UI
{
    /// <summary>One player setting; <see cref="SettingsStore.SettingsChanged"/> names the one that changed.</summary>
    public enum SettingKey
    {
        /// <summary><see cref="SettingsStore.UiScale"/>.</summary>
        UiScale,
        /// <summary><see cref="SettingsStore.AmbientOcclusion"/>.</summary>
        AmbientOcclusion,
        /// <summary><see cref="SettingsStore.OrbitSpeed"/>.</summary>
        OrbitSpeed,
        /// <summary><see cref="SettingsStore.ZoomSpeed"/>.</summary>
        ZoomSpeed,
        /// <summary><see cref="SettingsStore.ReduceMotion"/>.</summary>
        ReduceMotion,
        /// <summary><see cref="SettingsStore.Hints"/>.</summary>
        Hints,
        /// <summary>The seen-hint flags (<see cref="SettingsStore.IsHintSeen"/>).</summary>
        SeenHints
    }

    /// <summary>
    /// The player's settings (story 059; UX spec "Data Requirements"): UI scale, ambient occlusion, orbit and zoom speed,
    /// reduce motion, first-run hints and the seen-hint flags. Reads the settings file once when built and writes it on
    /// every change. A missing file gives the defaults; a file that cannot be read or parsed gives the defaults and reports
    /// why; a missing key or a value the defaults do not allow takes the default and is reported; an unknown key is ignored
    /// and reported. A plain class, not a singleton: <see cref="SettingsBoot"/> builds the game's one store, tests build
    /// their own with their own storage.
    /// </summary>
    public sealed class SettingsStore
    {
        /// <summary>The settings file's format number, written as <c>format</c>.</summary>
        public const int Format = 1;

        /// <summary>Prefix of a unit type's first-appearance hint id: <c>unit-&lt;id&gt;</c>.</summary>
        public const string UnitHintPrefix = "unit-";

        // Wire keys: the snake_case JSON keys of the settings file.
        private const string FormatKey = "format";
        private const string UiScaleKey = "ui_scale";
        private const string AmbientOcclusionKey = "ambient_occlusion";
        private const string OrbitSpeedKey = "orbit_speed";
        private const string ZoomSpeedKey = "zoom_speed";
        private const string ReduceMotionKey = "reduce_motion";
        private const string HintsKey = "hints";
        private const string SeenHintsKey = "seen_hints";

        private static readonly string[] KnownKeys =
        {
            FormatKey, UiScaleKey, AmbientOcclusionKey, OrbitSpeedKey, ZoomSpeedKey, ReduceMotionKey, HintsKey, SeenHintsKey
        };

        // Every "key": in the file. The only nested values are hint ids in an array, which are never followed by a colon.
        private static readonly Regex KeyPattern = new Regex("\"((?:[^\"\\\\]|\\\\.)*)\"\\s*:", RegexOptions.CultureInvariant);

        // Wire format: field names are the snake_case JSON keys, bound by exact name (JsonUtility).
        [Serializable]
        private sealed class FileDto
        {
            public int format;
            public int ui_scale;
            public string ambient_occlusion;
            public int orbit_speed, zoom_speed;
            public bool reduce_motion, hints;
            public string[] seen_hints;
        }

        private readonly ISettingsStorage _storage;
        private readonly Action<string> _warn;
        private readonly HashSet<string> _seenHints = new HashSet<string>(StringComparer.Ordinal);
        private int _uiScale;
        private AmbientOcclusionStrength _ambientOcclusion;
        private int _orbitSpeed;
        private int _zoomSpeed;
        private bool _reduceMotion;
        private bool _hints;

        /// <summary>Raised once after a setting changes, with its key, after the file is written. Not raised when a set changes nothing.</summary>
        public event Action<SettingKey> SettingsChanged;

        /// <summary>The defaults and allowed values this store falls back to.</summary>
        public SettingsDefaults Defaults { get; }

        /// <summary>Whether the values came from an existing settings file (even one with fallbacks) rather than no file.</summary>
        public bool LoadedFromFile { get; }

        /// <summary>Where the settings file lives, for log lines.</summary>
        public string Location => _storage.Location;

        /// <summary>
        /// Build the store and read the settings file.
        /// </summary>
        /// <param name="defaults">The defaults and allowed values.</param>
        /// <param name="storage">Where the settings file is read and written.</param>
        /// <param name="warn">Receives one line for each fallback and each failed write; may be null.</param>
        public SettingsStore(SettingsDefaults defaults, ISettingsStorage storage, Action<string> warn)
        {
            Defaults = defaults ?? throw new ArgumentNullException(nameof(defaults));
            _storage = storage ?? throw new ArgumentNullException(nameof(storage));
            _warn = warn;
            TakeDefaults();
            LoadedFromFile = Load();
        }

        /// <summary>UI scale in percent, one of <see cref="SettingsDefaults.UiScaleChoices"/>. Throws when set to another value.</summary>
        public int UiScale
        {
            get => _uiScale;
            set
            {
                if (!Defaults.IsUiScale(value))
                    throw new ArgumentOutOfRangeException(nameof(value), value, "UI scale must be one of " + Choices() + ".");
                Change(ref _uiScale, value, SettingKey.UiScale);
            }
        }

        /// <summary>The player's ambient occlusion choice. <see cref="AmbientOcclusionFor"/> gives what applies under a quality.</summary>
        public AmbientOcclusionStrength AmbientOcclusion
        {
            get => _ambientOcclusion;
            set
            {
                if (_ambientOcclusion == value) return;
                _ambientOcclusion = value;
                Changed(SettingKey.AmbientOcclusion);
            }
        }

        /// <summary>Orbit speed in percent, inside the defaults' camera speed range. Throws when set outside it.</summary>
        public int OrbitSpeed
        {
            get => _orbitSpeed;
            set => Change(ref _orbitSpeed, CheckSpeed(value), SettingKey.OrbitSpeed);
        }

        /// <summary>Zoom speed in percent, inside the defaults' camera speed range. Throws when set outside it.</summary>
        public int ZoomSpeed
        {
            get => _zoomSpeed;
            set => Change(ref _zoomSpeed, CheckSpeed(value), SettingKey.ZoomSpeed);
        }

        /// <summary>Whether every UI tween snaps.</summary>
        public bool ReduceMotion
        {
            get => _reduceMotion;
            set
            {
                if (_reduceMotion == value) return;
                _reduceMotion = value;
                Changed(SettingKey.ReduceMotion);
            }
        }

        /// <summary>Whether first-run hints show.</summary>
        public bool Hints
        {
            get => _hints;
            set
            {
                if (_hints == value) return;
                _hints = value;
                Changed(SettingKey.Hints);
            }
        }

        /// <summary>The ids of every hint the player has seen.</summary>
        public IReadOnlyCollection<string> SeenHints => _seenHints;

        /// <summary>The hint id of a unit type's first appearance: <c>unit-&lt;id&gt;</c>.</summary>
        public static string UnitHintId(string unitId) => UnitHintPrefix + unitId;

        /// <summary>Whether the hint with this id has been seen.</summary>
        public bool IsHintSeen(string id) => !string.IsNullOrEmpty(id) && _seenHints.Contains(id);

        /// <summary>Mark a hint seen (on <c>HintShown</c> or <c>HintDismissed</c>). Raises <see cref="SettingKey.SeenHints"/> when new.</summary>
        public void MarkHintSeen(string id)
        {
            if (string.IsNullOrEmpty(id)) throw new ArgumentException("A hint id is required.", nameof(id));
            if (_seenHints.Add(id)) Changed(SettingKey.SeenHints);
        }

        /// <summary>"Show again": clear every seen-hint flag, unit hints included.</summary>
        public void ShowHintsAgain()
        {
            if (_seenHints.Count == 0) return;
            _seenHints.Clear();
            Changed(SettingKey.SeenHints);
        }

        /// <summary>
        /// Return every value to the defaults file, write the file once, then raise <see cref="SettingsChanged"/> once for
        /// each value that changed. The seen-hint flags stay (<see cref="ShowHintsAgain"/> clears them).
        /// </summary>
        public void RestoreDefaults()
        {
            var changed = new List<SettingKey>();
            if (_uiScale != Defaults.UiScale) changed.Add(SettingKey.UiScale);
            if (_ambientOcclusion != Defaults.AmbientOcclusion) changed.Add(SettingKey.AmbientOcclusion);
            if (_orbitSpeed != Defaults.OrbitSpeed) changed.Add(SettingKey.OrbitSpeed);
            if (_zoomSpeed != Defaults.ZoomSpeed) changed.Add(SettingKey.ZoomSpeed);
            if (_reduceMotion != Defaults.ReduceMotion) changed.Add(SettingKey.ReduceMotion);
            if (_hints != Defaults.Hints) changed.Add(SettingKey.Hints);
            if (changed.Count == 0) return;
            TakeDefaults();
            Save();
            foreach (SettingKey key in changed) SettingsChanged?.Invoke(key);
        }

        /// <summary>
        /// The ambient occlusion that applies under a lighting quality: under <see cref="LightingQuality.Constrained"/> it is
        /// Off and <paramref name="locked"/> is true (Settings shows "Off (set by quality)"); otherwise the player's choice.
        /// </summary>
        public AmbientOcclusionStrength AmbientOcclusionFor(LightingQuality quality, out bool locked) =>
            AmbientOcclusionFor(_ambientOcclusion, quality, out locked);

        /// <summary>The ambient occlusion that applies for a choice under a lighting quality (see the instance method).</summary>
        public static AmbientOcclusionStrength AmbientOcclusionFor(AmbientOcclusionStrength choice, LightingQuality quality,
            out bool locked)
        {
            locked = quality == LightingQuality.Constrained;
            return locked ? AmbientOcclusionStrength.Off : choice;
        }

        /// <summary>The settings file text for the current values.</summary>
        public string ToJson()
        {
            var seen = new List<string>(_seenHints);
            seen.Sort(StringComparer.Ordinal);
            var file = new FileDto
            {
                format = Format,
                ui_scale = _uiScale,
                ambient_occlusion = SettingsDefaults.AmbientOcclusionWord(_ambientOcclusion),
                orbit_speed = _orbitSpeed,
                zoom_speed = _zoomSpeed,
                reduce_motion = _reduceMotion,
                hints = _hints,
                seen_hints = seen.ToArray()
            };
            return JsonUtility.ToJson(file, true);
        }

        private void TakeDefaults()
        {
            _uiScale = Defaults.UiScale;
            _ambientOcclusion = Defaults.AmbientOcclusion;
            _orbitSpeed = Defaults.OrbitSpeed;
            _zoomSpeed = Defaults.ZoomSpeed;
            _reduceMotion = Defaults.ReduceMotion;
            _hints = Defaults.Hints;
        }

        // Reads the file over the defaults already taken. Returns whether a file existed.
        private bool Load()
        {
            string text;
            try { text = _storage.Read(); }
            catch (Exception e)
            {
                Warn("the settings file " + _storage.Location + " could not be read (" + e.Message + "); using the defaults.");
                return true;
            }
            if (text == null) return false;
            if (string.IsNullOrWhiteSpace(text))
            {
                Warn("the settings file " + _storage.Location + " is empty; using the defaults.");
                return true;
            }

            FileDto file;
            try { file = JsonUtility.FromJson<FileDto>(text); }
            catch (ArgumentException e)
            {
                Warn("the settings file " + _storage.Location + " is not valid JSON (" + e.Message + "); using the defaults.");
                return true;
            }
            if (file == null)
            {
                Warn("the settings file " + _storage.Location + " holds no settings; using the defaults.");
                return true;
            }

            var present = new HashSet<string>(StringComparer.Ordinal);
            foreach (Match match in KeyPattern.Matches(text))
            {
                string key = match.Groups[1].Value;
                if (Array.IndexOf(KnownKeys, key) >= 0) present.Add(key);
                else Warn("unknown key '" + key + "' in the settings file is ignored.");
            }

            if (Has(present, UiScaleKey))
            {
                if (Defaults.IsUiScale(file.ui_scale)) _uiScale = file.ui_scale;
                else OutOfRange(UiScaleKey, file.ui_scale.ToString(), Choices(), Defaults.UiScale.ToString());
            }
            if (Has(present, AmbientOcclusionKey))
            {
                if (SettingsDefaults.TryParseAmbientOcclusion(file.ambient_occlusion, out AmbientOcclusionStrength ao))
                    _ambientOcclusion = ao;
                else
                    OutOfRange(AmbientOcclusionKey, "'" + file.ambient_occlusion + "'", "full, soft or off",
                        SettingsDefaults.AmbientOcclusionWord(Defaults.AmbientOcclusion));
            }
            if (Has(present, OrbitSpeedKey)) _orbitSpeed = LoadSpeed(OrbitSpeedKey, file.orbit_speed, Defaults.OrbitSpeed);
            if (Has(present, ZoomSpeedKey)) _zoomSpeed = LoadSpeed(ZoomSpeedKey, file.zoom_speed, Defaults.ZoomSpeed);
            if (Has(present, ReduceMotionKey)) _reduceMotion = file.reduce_motion;
            if (Has(present, HintsKey)) _hints = file.hints;
            if (Has(present, SeenHintsKey) && file.seen_hints != null)
                foreach (string id in file.seen_hints)
                    if (!string.IsNullOrEmpty(id)) _seenHints.Add(id);
            return true;
        }

        private bool Has(HashSet<string> present, string key)
        {
            if (present.Contains(key)) return true;
            Warn("the settings file has no '" + key + "'; using the default.");
            return false;
        }

        private int LoadSpeed(string key, int value, int fallback)
        {
            if (Defaults.IsCameraSpeed(value)) return value;
            OutOfRange(key, value.ToString(), Defaults.CameraSpeedMin + " to " + Defaults.CameraSpeedMax, fallback.ToString());
            return fallback;
        }

        private void OutOfRange(string key, string value, string allowed, string fallback) =>
            Warn("'" + key + "' " + value + " is not " + allowed + "; using the default " + fallback + ".");

        private int CheckSpeed(int value)
        {
            if (!Defaults.IsCameraSpeed(value))
                throw new ArgumentOutOfRangeException(nameof(value), value,
                    "Camera speed must be " + Defaults.CameraSpeedMin + " to " + Defaults.CameraSpeedMax + ".");
            return value;
        }

        private string Choices() => string.Join(", ", Defaults.UiScaleChoices);

        private void Change(ref int field, int value, SettingKey key)
        {
            if (field == value) return;
            field = value;
            Changed(key);
        }

        private void Changed(SettingKey key)
        {
            Save();
            SettingsChanged?.Invoke(key);
        }

        private void Save()
        {
            try { _storage.Write(ToJson()); }
            catch (Exception e)
            {
                Warn("the settings file " + _storage.Location + " could not be written (" + e.Message +
                    "); the change holds until the game closes.");
            }
        }

        private void Warn(string line) => _warn?.Invoke(line);
    }
}
