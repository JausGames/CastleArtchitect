using System;
using System.Collections.Generic;

namespace CastleArchitect.Siege
{
    /// <summary>
    /// One unit's distraction (story 074; settings in <see cref="DistractionSettings"/>, the field that drives it in
    /// <see cref="DistractionField"/>). The rule:
    /// <list type="bullet">
    /// <item><b>Score.</b> The unit holds a score toward each building grid point near it. It grows each second the unit is within
    /// <c>near_radius</c> of a building it may strike, by the building kind's <c>near_weight</c>, and by <c>hit_weight</c> each time a
    /// tower's shot hits it (toward that tower).</item>
    /// <item><b>Fade.</b> Every score fades exponentially, score x exp(-<c>fade_per_second</c> x seconds); a score below 0.001 is
    /// dropped, so a building passed long ago is forgotten.</item>
    /// <item><b>Threshold.</b> Drawn once per unit: type threshold x (1 + variation x (2u - 1)), u from the wave's random stream
    /// (<see cref="DrawThreshold"/>). A threshold of 0 never diverts and never scores (the ram).</item>
    /// <item><b>Divert.</b> When a score reaches the threshold, the building that tipped it (<see cref="Tip"/>: the highest score, ties
    /// to the lowest grid point) is where the unit turns.</item>
    /// <item><b>Raid and cooldown.</b> During a raid, and for <c>cooldown_seconds</c> after it ends or is given up
    /// (<see cref="Reset"/>, which clears every score), nothing is added and nothing tips, so a unit never bounces between targets.</item>
    /// </list>
    /// Scores live in a short list kept sorted by grid point, so every walk over them goes in the same order (determinism).
    /// Plain C#: no scene needed.
    /// </summary>
    public sealed class DistractionScore
    {
        // A numerical floor, not a gameplay value: a score this small can never tip a unit, so it is dropped to keep the list short.
        private const float DropBelow = 1e-3f;

        private readonly List<int> _vertices = new List<int>();
        private readonly List<float> _scores = new List<float>();

        /// <summary>This unit's threshold, drawn once (<see cref="DrawThreshold"/>); 0 or less never scores and never diverts.</summary>
        public float Threshold { get; }

        /// <summary>The grid point this unit raids; -1 while it walks its route.</summary>
        public int RaidTarget { get; private set; } = -1;

        /// <summary>The step of the call chain this unit's raid started at: 0 for a unit its own score tipped, 1 for one it called, and so on.</summary>
        public int ChainDepth { get; private set; }

        /// <summary>Seconds of cooldown left; above 0 the unit gains no score and diverts to nothing.</summary>
        public float CooldownLeft { get; private set; }

        /// <summary>Whether the unit is raiding a building.</summary>
        public bool IsRaiding => RaidTarget >= 0;

        /// <summary>Whether the unit is cooling down after a raid.</summary>
        public bool InCooldown => CooldownLeft > 0f;

        /// <summary>Whether the unit gains score and may divert now: a threshold above 0, on its route, not cooling down.</summary>
        public bool CanScore => Threshold > 0f && !IsRaiding && !InCooldown;

        /// <summary>How many buildings the unit holds a score toward.</summary>
        public int Count => _vertices.Count;

        /// <summary>Create a unit's score with its drawn <paramref name="threshold"/>.</summary>
        public DistractionScore(float threshold)
        {
            Threshold = threshold;
        }

        /// <summary>
        /// The threshold of one unit: <paramref name="typeThreshold"/> x (1 + <paramref name="variation"/> x (2u - 1)), u in [0, 1) the
        /// next number of <paramref name="random"/>. A number is taken for every unit, a ram's included, so the n-th unit of a wave always
        /// takes the n-th number of the stream. A type threshold of 0 or less gives 0 (never diverts).
        /// </summary>
        public static float DrawThreshold(float typeThreshold, float variation, Random random)
        {
            double u = random.NextDouble();
            if (typeThreshold <= 0f) return 0f;
            return typeThreshold * (1f + variation * (2f * (float)u - 1f));
        }

        /// <summary>The grid point of the <paramref name="index"/>-th score, in grid point order.</summary>
        public int VertexAt(int index) => _vertices[index];

        /// <summary>The <paramref name="index"/>-th score, in grid point order.</summary>
        public float ScoreAt(int index) => _scores[index];

        /// <summary>The score toward grid point <paramref name="vertex"/>; 0 when it has none.</summary>
        public float ScoreOf(int vertex)
        {
            int at = _vertices.BinarySearch(vertex);
            return at >= 0 ? _scores[at] : 0f;
        }

        /// <summary>The highest score (ties to the lowest grid point), with its grid point; 0 and -1 when the unit holds none.</summary>
        public float TopScore(out int vertex)
        {
            vertex = -1;
            float best = 0f;
            for (int i = 0; i < _scores.Count; i++)
            {
                if (_scores[i] <= best) continue; // strictly higher: an equal score at a higher grid point never wins
                best = _scores[i];
                vertex = _vertices[i];
            }
            return best;
        }

        /// <summary>Add <paramref name="points"/> toward grid point <paramref name="vertex"/>. Ignored unless <see cref="CanScore"/> and the points are above 0.</summary>
        public void Add(int vertex, float points)
        {
            if (!CanScore || !(points > 0f)) return;
            int at = _vertices.BinarySearch(vertex);
            if (at >= 0)
            {
                _scores[at] += points;
                return;
            }
            _vertices.Insert(~at, vertex);
            _scores.Insert(~at, points);
        }

        /// <summary>
        /// Advance <paramref name="deltaTime"/> seconds: every score is multiplied by exp(-<paramref name="fadePerSecond"/> x seconds) and
        /// dropped below 0.001; the cooldown runs down.
        /// </summary>
        public void Tick(float deltaTime, float fadePerSecond)
        {
            if (deltaTime <= 0f) return;
            float factor = (float)Math.Exp(-fadePerSecond * deltaTime);
            for (int i = _scores.Count - 1; i >= 0; i--)
            {
                float score = _scores[i] * factor;
                if (score < DropBelow)
                {
                    _scores.RemoveAt(i);
                    _vertices.RemoveAt(i);
                }
                else _scores[i] = score;
            }
            if (CooldownLeft > 0f) CooldownLeft = Math.Max(0f, CooldownLeft - deltaTime);
        }

        /// <summary>
        /// The grid point that tips this unit: the highest score that has reached <see cref="Threshold"/> (ties to the lowest grid point),
        /// or -1 when none has, or while it raids, cools down or never diverts.
        /// </summary>
        public int Tip()
        {
            if (!CanScore) return -1;
            float best = TopScore(out int vertex);
            return vertex >= 0 && best >= Threshold ? vertex : -1;
        }

        /// <summary>Whether the score toward <paramref name="vertex"/> alone has reached the threshold (a called unit joins only the raid that called it).</summary>
        public bool Passes(int vertex) => CanScore && ScoreOf(vertex) >= Threshold;

        /// <summary>Forget the score toward one grid point (a raid refused because its group is full), without a cooldown.</summary>
        public void Clear(int vertex)
        {
            int at = _vertices.BinarySearch(vertex);
            if (at < 0) return;
            _vertices.RemoveAt(at);
            _scores.RemoveAt(at);
        }

        /// <summary>Start a raid on grid point <paramref name="target"/>, at call-chain step <paramref name="depth"/>. Scores stay but no longer grow.</summary>
        public void BeginRaid(int target, int depth)
        {
            RaidTarget = target;
            ChainDepth = depth;
        }

        /// <summary>The raid ended or was given up (or the unit gave up before it began): every score is cleared and a cooldown of <paramref name="cooldown"/> seconds starts.</summary>
        public void Reset(float cooldown)
        {
            _vertices.Clear();
            _scores.Clear();
            RaidTarget = -1;
            ChainDepth = 0;
            CooldownLeft = Math.Max(0f, cooldown);
        }
    }
}
