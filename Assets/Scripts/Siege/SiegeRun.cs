using System;

namespace CastleArchitect.Siege
{
    /// <summary>
    /// The score of one endless Siege run (story 082, brief item 38): waves survived, against the best kept between runs.
    /// Plain C#, one per run; the best score is read and written through an <see cref="IBestScoreStore"/>.
    /// </summary>
    public sealed class SiegeRun
    {
        private readonly IBestScoreStore _store;

        /// <summary>Start a run scored against the best in <paramref name="store"/>.</summary>
        public SiegeRun(IBestScoreStore store)
        {
            _store = store ?? throw new ArgumentNullException(nameof(store));
            Best = Math.Max(0, store.Load());
        }

        /// <summary>The score: waves the keep has survived this run.</summary>
        public int WavesSurvived { get; private set; }

        /// <summary>The best score: the stored best, and this run's score once <see cref="End"/> has counted it.</summary>
        public int Best { get; private set; }

        /// <summary>Whether this run beat the best that stood when it ended (false before <see cref="End"/>).</summary>
        public bool NewBest { get; private set; }

        /// <summary>Whether <see cref="End"/> has run.</summary>
        public bool Ended { get; private set; }

        /// <summary>The keep survived a wave: the score goes up by one.</summary>
        public void WaveSurvived()
        {
            if (Ended) throw new InvalidOperationException("The run is over.");
            WavesSurvived++;
        }

        /// <summary>Story 086: a saved run resumes with the waves it had survived.</summary>
        public void RestoreWavesSurvived(int waves)
        {
            if (Ended) throw new InvalidOperationException("The run is over.");
            if (waves < 0) throw new ArgumentOutOfRangeException(nameof(waves));
            WavesSurvived = waves;
        }

        /// <summary>
        /// The keep fell: the run is over. A score above the stored best becomes the best and is saved at once, so it
        /// survives quitting from the end screen. Calling it again does nothing.
        /// </summary>
        public void End()
        {
            if (Ended) return;
            Ended = true;
            int stored = Math.Max(0, _store.Load());
            NewBest = WavesSurvived > stored;
            if (NewBest) _store.Save(WavesSurvived);
            Best = Math.Max(stored, WavesSurvived);
        }

        /// <summary>
        /// Which preset wave plays as wave <paramref name="waveIndex"/> (zero-based) of an endless run: the preset in order,
        /// then its last wave again and again. Story 084's generator replaces the repeat.
        /// </summary>
        public static int PresetIndex(int waveIndex, int presetCount)
        {
            if (presetCount <= 0) throw new ArgumentOutOfRangeException(nameof(presetCount), "The preset has no waves.");
            return Math.Min(Math.Max(0, waveIndex), presetCount - 1);
        }
    }
}
