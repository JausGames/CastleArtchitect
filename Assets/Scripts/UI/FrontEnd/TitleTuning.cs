using System;
using UnityEngine;

namespace CastleArchitect.UI
{
    /// <summary>
    /// The Title screen's motion and timing (story 061), from <c>Assets/Data/UI/Resources/TitleTuning.json</c>; the schema is
    /// <c>Assets/Data/UI/TitleTuning.md</c>. Immutable.
    /// </summary>
    public sealed class TitleTuning
    {
        /// <summary>The resource name of the data file.</summary>
        public const string Resource = "TitleTuning";

        [Serializable]
        private sealed class FileDto
        {
            public float turntable_degrees_per_second = -1f;
            public float transition_seconds = -1f;
            public float loading_threshold_seconds = -1f;
            public float column_width = -1f;
        }

        private TitleTuning(FileDto file)
        {
            if (file == null) throw new FormatException("Title tuning: the file is empty.");
            if (!(file.turntable_degrees_per_second > 0f))
                throw new FormatException("Title tuning: turntable_degrees_per_second must be above 0.");
            if (!(file.transition_seconds > 0f)) throw new FormatException("Title tuning: transition_seconds must be above 0.");
            if (!(file.loading_threshold_seconds >= 0f))
                throw new FormatException("Title tuning: loading_threshold_seconds must not be below 0.");
            if (!(file.column_width >= 300f && file.column_width <= 600f))
                throw new FormatException("Title tuning: column_width must be 300 to 600.");
            TurntableDegreesPerSecond = file.turntable_degrees_per_second;
            TransitionSeconds = file.transition_seconds;
            LoadingThresholdSeconds = file.loading_threshold_seconds;
            ColumnWidth = file.column_width;
        }

        /// <summary>Degrees per second the turntable turns.</summary>
        public float TurntableDegreesPerSecond { get; }

        /// <summary>Seconds of the Title → play transition (and of the camera's ease back on Resume).</summary>
        public float TransitionSeconds { get; }

        /// <summary>Seconds a board may take to build before "Building the board…" shows.</summary>
        public float LoadingThresholdSeconds { get; }

        /// <summary>Width of the column in 1080p pixels.</summary>
        public float ColumnWidth { get; }

        /// <summary>Parse the data file. Throws <see cref="FormatException"/> on bad data, naming the key.</summary>
        public static TitleTuning Parse(string json)
        {
            FileDto file;
            try { file = string.IsNullOrWhiteSpace(json) ? null : JsonUtility.FromJson<FileDto>(json); }
            catch (ArgumentException e) { throw new FormatException("Title tuning: not valid JSON (" + e.Message + ")."); }
            return new TitleTuning(file);
        }

        /// <summary>Read <c>Resources/TitleTuning</c>; throws when it is missing or bad, naming why.</summary>
        public static TitleTuning Load()
        {
            var asset = Resources.Load<TextAsset>(Resource);
            if (asset == null) throw new InvalidOperationException("Title tuning: Resources/" + Resource + " was not found.");
            return Parse(asset.text);
        }
    }
}
