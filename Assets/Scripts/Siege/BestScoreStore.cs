using System;
using System.IO;
using UnityEngine;

namespace CastleArchitect.Siege
{
    /// <summary>Where the best Siege score is kept between runs (story 082 AC-4).</summary>
    public interface IBestScoreStore
    {
        /// <summary>The best score saved so far; 0 when there is none.</summary>
        int Load();

        /// <summary>Save <paramref name="best"/> as the best score.</summary>
        void Save(int best);
    }

    /// <summary>A best score kept in memory only (tests).</summary>
    public sealed class MemoryBestScoreStore : IBestScoreStore
    {
        private int _best;

        /// <summary>Start with <paramref name="best"/> already saved.</summary>
        public MemoryBestScoreStore(int best = 0) => _best = best;

        /// <inheritdoc/>
        public int Load() => _best;

        /// <inheritdoc/>
        public void Save(int best) => _best = best;
    }

    /// <summary>
    /// The best score in a small JSON file, by default <c>siege-best.json</c> under <c>Application.persistentDataPath</c>,
    /// next to the castle saves (<c>CastleArchitect.Building.CastleSaveFile</c>). A missing or unreadable file reads as 0.
    /// </summary>
    public sealed class FileBestScoreStore : IBestScoreStore
    {
        /// <summary>The file name under <c>Application.persistentDataPath</c>.</summary>
        public const string FileName = "siege-best.json";

        // Wire format: the field name is the snake_case JSON key.
        [Serializable] private sealed class FileDto { public int best_waves; }

        private readonly string _path;

        /// <summary>Keep the best score at <paramref name="path"/>.</summary>
        public FileBestScoreStore(string path) =>
            _path = string.IsNullOrEmpty(path) ? throw new ArgumentException("No path.", nameof(path)) : path;

        /// <summary>The store at <c>Application.persistentDataPath</c>/<see cref="FileName"/>.</summary>
        public static FileBestScoreStore Default() => new FileBestScoreStore(Path.Combine(Application.persistentDataPath, FileName));

        /// <summary>The file this store reads and writes.</summary>
        public string FilePath => _path;

        /// <inheritdoc/>
        public int Load()
        {
            try
            {
                if (!File.Exists(_path)) return 0;
                FileDto file = JsonUtility.FromJson<FileDto>(File.ReadAllText(_path));
                return file == null ? 0 : Math.Max(0, file.best_waves);
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException ||
                                              exception is ArgumentException)
            {
                Debug.LogWarning("Siege best score unreadable at " + _path + ": " + exception.Message);
                return 0;
            }
        }

        /// <inheritdoc/>
        public void Save(int best)
        {
            try
            {
                string folder = Path.GetDirectoryName(_path);
                if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);
                File.WriteAllText(_path, JsonUtility.ToJson(new FileDto { best_waves = best }));
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                Debug.LogWarning("Siege best score not saved at " + _path + ": " + exception.Message);
            }
        }
    }
}
