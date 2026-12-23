using System.Collections.Generic;
using CastleArchitect.Mode;
using NUnit.Framework;

// Lives in an Editor folder: the project has no assembly definitions, so this compiles into
// Assembly-CSharp-Editor (which references NUnit) and can see the game code in Assembly-CSharp.
namespace CastleArchitect.Tests.GameModes
{
    /// <summary>Story 070: the run settings read from launch arguments (<see cref="RunSettings.Parse"/>).</summary>
    public class RunSettingsTests
    {
        // The program path Environment.GetCommandLineArgs puts first, and a Unity argument with one dash.
        private const string Program = "CastleArchitect.exe";
        private const int SceneSeed = 173;
        private const int RandomSeed = 987654;

        private List<string> _warnings;
        private int _randomCalls;

        [SetUp]
        public void SetUp()
        {
            _warnings = new List<string>();
            _randomCalls = 0;
        }

        private RunSettings Parse(params string[] args)
        {
            var line = new List<string> { Program };
            line.AddRange(args);
            return RunSettings.Parse(line, SceneSeed, () => { _randomCalls++; return RandomSeed; }, _warnings.Add);
        }

        [Test]
        public void Parse_NoArguments_SiegeOnARandomSeed()
        {
            RunSettings run = Parse();

            Assert.AreEqual(GameMode.Siege, run.Mode);
            Assert.AreEqual(RandomSeed, run.Seed);
            Assert.AreEqual(SeedSource.Random, run.Source);
            Assert.IsFalse(run.SeedTyped);
            Assert.AreEqual(1, _randomCalls);
            CollectionAssert.IsEmpty(_warnings);
        }

        [Test]
        public void Parse_UnityArgumentsOnly_StillRandom()
        {
            RunSettings run = Parse("-screen-width", "1280", "-logFile", "-");

            Assert.AreEqual(SeedSource.Random, run.Source);
            CollectionAssert.IsEmpty(_warnings);
        }

        [TestCase("sandbox", GameMode.Sandbox)]
        [TestCase("siege", GameMode.Siege)]
        [TestCase("SANDBOX", GameMode.Sandbox)]
        public void Parse_Mode_SetsTheMode(string value, GameMode expected)
        {
            RunSettings run = Parse("--mode", value);

            Assert.AreEqual(expected, run.Mode);
            CollectionAssert.IsEmpty(_warnings);
        }

        [Test]
        public void Parse_UnknownMode_FallsBackToSiegeAndSaysWhy()
        {
            RunSettings run = Parse("--mode", "creative");

            Assert.AreEqual(GameMode.Siege, run.Mode);
            Assert.AreEqual(1, _warnings.Count);
            StringAssert.Contains("'creative'", _warnings[0]);
            StringAssert.Contains("Siege", _warnings[0]);
        }

        [Test]
        public void Parse_ModeWithoutValue_FallsBackToSiegeAndSaysWhy()
        {
            RunSettings run = Parse("--mode");

            Assert.AreEqual(GameMode.Siege, run.Mode);
            Assert.AreEqual(1, _warnings.Count);
        }

        [Test]
        public void Parse_Seed_IsTypedAndUsedAsIs()
        {
            RunSettings run = Parse("--seed", "1234");

            Assert.AreEqual(1234, run.Seed);
            Assert.AreEqual(SeedSource.Typed, run.Source);
            Assert.IsTrue(run.SeedTyped);
            Assert.AreEqual(0, _randomCalls);
        }

        [Test]
        public void Parse_SameSeedTwice_GivesTheSameSeed()
        {
            Assert.AreEqual(Parse("--seed", "1234").Seed, Parse("--seed", "1234").Seed);
        }

        [Test]
        public void Parse_NegativeSeed_IsAValueNotAnArgument()
        {
            RunSettings run = Parse("--seed", "-5");

            Assert.AreEqual(-5, run.Seed);
            Assert.IsTrue(run.SeedTyped);
        }

        [Test]
        public void Parse_SeedNotANumber_UsesARandomSeedAndSaysWhy()
        {
            RunSettings run = Parse("--seed", "castle");

            Assert.AreEqual(RandomSeed, run.Seed);
            Assert.AreEqual(SeedSource.Random, run.Source);
            Assert.AreEqual(1, _warnings.Count);
            StringAssert.Contains("'castle'", _warnings[0]);
        }

        [Test]
        public void Parse_ModeAndSeedTogether_ReadsBoth()
        {
            RunSettings run = Parse("--seed", "42", "--mode", "sandbox");

            Assert.AreEqual(GameMode.Sandbox, run.Mode);
            Assert.AreEqual(42, run.Seed);
        }

        [Test]
        public void Parse_ModeFollowedByAnotherArgument_DoesNotSwallowIt()
        {
            RunSettings run = Parse("--mode", "--seed", "7");

            Assert.AreEqual(GameMode.Siege, run.Mode);
            Assert.AreEqual(7, run.Seed);
            Assert.AreEqual(1, _warnings.Count);
        }

        [Test]
        public void Parse_StagingArgument_KeepsTheSceneSeed()
        {
            RunSettings run = Parse("--siege-demo", "breach");

            Assert.AreEqual(SceneSeed, run.Seed);
            Assert.AreEqual(SeedSource.Scene, run.Source);
            Assert.AreEqual(0, _randomCalls);
        }

        [Test]
        public void Parse_CaptureArgumentsOnly_StillRandom()
        {
            RunSettings run = Parse("--screenshot", "C:/shot.png", "--after", "60", "--hide-hud");

            Assert.AreEqual(SeedSource.Random, run.Source);
            Assert.AreEqual(RandomSeed, run.Seed);
        }

        [Test]
        public void Parse_CaptureArgumentsWithStaging_KeepsTheSceneSeed()
        {
            Assert.AreEqual(SeedSource.Scene, Parse("--screenshot", "C:/shot.png", "--siege-demo", "breach").Source);
        }

        [Test]
        public void Parse_StagingArgumentWithSeed_UsesTheTypedSeed()
        {
            RunSettings run = Parse("--lighting-castle", "--seed", "1234");

            Assert.AreEqual(1234, run.Seed);
            Assert.AreEqual(SeedSource.Typed, run.Source);
        }

        [Test]
        public void Parse_ModeAloneIsNotStaging_StillRandom()
        {
            Assert.AreEqual(SeedSource.Random, Parse("--mode", "sandbox").Source);
        }

        [Test]
        public void Describe_NamesModeSeedAndSource()
        {
            Assert.AreEqual("Run: Sandbox, seed 1234 (typed)", new RunSettings(GameMode.Sandbox, 1234, SeedSource.Typed).Describe());
            Assert.AreEqual("Run: Siege, seed 9 (random)", new RunSettings(GameMode.Siege, 9, SeedSource.Random).Describe());
        }

        [Test]
        public void NewRandomSeed_IsNonNegativeAndVaries()
        {
            var seeds = new HashSet<int>();
            for (int i = 0; i < 8; i++)
            {
                int seed = RunSettings.NewRandomSeed();
                Assert.GreaterOrEqual(seed, 0);
                seeds.Add(seed);
            }
            Assert.Greater(seeds.Count, 1);
        }
    }
}
