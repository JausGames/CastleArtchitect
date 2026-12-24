using System;
using System.IO;
using System.Text;

namespace CastleArchitect.UI
{
    /// <summary>Where the player's settings file is read from and written to. Tests pass their own.</summary>
    public interface ISettingsStorage
    {
        /// <summary>Where the settings live, for log lines.</summary>
        string Location { get; }

        /// <summary>The file's text, or null when there is no file. May throw when the file exists but cannot be read.</summary>
        string Read();

        /// <summary>Replace the file's text.</summary>
        void Write(string text);
    }

    /// <summary>The settings file on disk: <see cref="FileName"/> in a folder (the game passes <c>Application.persistentDataPath</c>).</summary>
    public sealed class FileSettingsStorage : ISettingsStorage
    {
        /// <summary>The player's settings file name.</summary>
        public const string FileName = "settings.json";

        private static readonly Encoding Utf8 = new UTF8Encoding(false);

        /// <summary>A settings file in <paramref name="folder"/>.</summary>
        public FileSettingsStorage(string folder)
        {
            if (string.IsNullOrEmpty(folder)) throw new ArgumentException("A settings folder is required.", nameof(folder));
            Location = Path.Combine(folder, FileName);
        }

        /// <inheritdoc/>
        public string Location { get; }

        /// <inheritdoc/>
        public string Read() => File.Exists(Location) ? File.ReadAllText(Location, Utf8) : null;

        /// <inheritdoc/>
        public void Write(string text)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Location));
            // Write beside the file first, so a crash mid-write never leaves a half-written file in its place.
            string temporary = Location + ".tmp";
            File.WriteAllText(temporary, text ?? string.Empty, Utf8);
            File.Copy(temporary, Location, true);
            File.Delete(temporary);
        }
    }
}
