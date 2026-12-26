using System.Collections.Generic;
using CastleArchitect.Building;
using CastleArchitect.Mode;
using CastleArchitect.UI;
using CastleArchitect.View;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CastleArchitect.Tests.UI
{
    /// <summary>
    /// Story 061: the Title's variants and primary (AC-2), its keys (AC-6), the new-board confirm rules (AC-3), the seed
    /// field and the run a mode button asks for (AC-4, AC-5), which launches open on Title (AC-1, AC-8), the loading
    /// threshold (AC-10), the lighting hold that Title uses, the camera ease, the castle board read and the tuning file.
    /// </summary>
    public class TitleScreenTests
    {
        private static readonly TitleEntry[] All = (TitleEntry[])System.Enum.GetValues(typeof(TitleEntry));
        private readonly List<GameObject> _objects = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in _objects) Object.DestroyImmediate(go);
            _objects.Clear();
        }

        // ---- Variants and primary (AC-2) --------------------------------------------------------------------------

        [Test]
        public void Entries_FirstLaunch_NoResumeNoContinue_NewSiegePrimary()
        {
            List<TitleEntry> entries = TitleRules.Entries(false, RunSave.None, false, false, false);

            CollectionAssert.AreEqual(
                new[] { TitleEntry.NewSiege, TitleEntry.Sandbox, TitleEntry.LoadCastle, TitleEntry.Quit }, entries);
            Assert.AreEqual(TitleEntry.NewSiege, TitleRules.Primary(false, RunSave.None));
        }

        [Test]
        public void Entries_Autosave_ContinueFirstAndPrimary()
        {
            List<TitleEntry> entries = TitleRules.Entries(false, RunSave.Readable(7), false, false, false);

            Assert.AreEqual(TitleEntry.Continue, entries[0]);
            Assert.AreEqual(TitleEntry.Continue, TitleRules.Primary(false, RunSave.Readable(7)));
            Assert.AreEqual("Continue run · wave 7", TitleScreen.Label(TitleEntry.Continue, RunSave.Readable(7)));
        }

        [Test]
        public void Entries_FromPlay_ResumeFirstAndPrimary_AboveContinue()
        {
            List<TitleEntry> entries = TitleRules.Entries(true, RunSave.Readable(3), false, false, false);

            CollectionAssert.AreEqual(new[] { TitleEntry.Resume, TitleEntry.Continue, TitleEntry.NewSiege, TitleEntry.Sandbox,
                TitleEntry.LoadCastle, TitleEntry.Quit }, entries);
            Assert.AreEqual(TitleEntry.Resume, TitleRules.Primary(true, RunSave.Readable(3)));
        }

        [Test]
        public void Entries_UnreadableSave_NoContinue_NewSiegePrimary()
        {
            List<TitleEntry> entries = TitleRules.Entries(false, RunSave.Unreadable, false, false, false);

            CollectionAssert.DoesNotContain(entries, TitleEntry.Continue);
            Assert.AreEqual(TitleEntry.NewSiege, TitleRules.Primary(false, RunSave.Unreadable));
        }

        [Test]
        public void Entries_LaterScreensRegistered_ShowBeforeQuit()
        {
            List<TitleEntry> entries = TitleRules.Entries(false, RunSave.None, true, true, true);

            CollectionAssert.AreEqual(new[] { TitleEntry.NewSiege, TitleEntry.Sandbox, TitleEntry.LoadCastle,
                TitleEntry.Settings, TitleEntry.Controls, TitleEntry.Units, TitleEntry.Quit }, entries);
        }

        // ---- Keys (AC-6) -------------------------------------------------------------------------------------------

        [Test]
        public void EntryForKey_EachKeyChoosesItsButton()
        {
            List<TitleEntry> shown = TitleRules.Entries(true, RunSave.None, true, true, true);

            Assert.AreEqual(TitleEntry.NewSiege, TitleRules.EntryForKey(Key.N, false, shown));
            Assert.AreEqual(TitleEntry.Sandbox, TitleRules.EntryForKey(Key.B, false, shown));
            Assert.AreEqual(TitleEntry.LoadCastle, TitleRules.EntryForKey(Key.O, true, shown));
            Assert.AreEqual(TitleEntry.Settings, TitleRules.EntryForKey(Key.S, false, shown));
            Assert.AreEqual(TitleEntry.Controls, TitleRules.EntryForKey(Key.H, false, shown));
            Assert.AreEqual(TitleEntry.Units, TitleRules.EntryForKey(Key.U, false, shown));
            Assert.AreEqual(TitleEntry.Quit, TitleRules.EntryForKey(Key.Q, false, shown));
        }

        [Test]
        public void EntryForKey_ScreenNotRegistered_KeyDoesNothing()
        {
            List<TitleEntry> shown = TitleRules.Entries(false, RunSave.None, false, false, false);

            Assert.IsNull(TitleRules.EntryForKey(Key.S, false, shown));
            Assert.IsNull(TitleRules.EntryForKey(Key.H, false, shown));
            Assert.IsNull(TitleRules.EntryForKey(Key.U, false, shown));
        }

        [Test]
        public void EntryForKey_ControlHeld_OnlyOCounts_AndPlainONothing()
        {
            List<TitleEntry> shown = TitleRules.Entries(false, RunSave.None, true, true, true);

            Assert.IsNull(TitleRules.EntryForKey(Key.S, true, shown), "Ctrl+S saves; it is never Settings");
            Assert.IsNull(TitleRules.EntryForKey(Key.N, true, shown));
            Assert.IsNull(TitleRules.EntryForKey(Key.O, false, shown));
        }

        [Test]
        public void Keycaps_MatchTheSpec()
        {
            var expected = new Dictionary<TitleEntry, string>
            {
                { TitleEntry.Resume, "Esc" }, { TitleEntry.Continue, "Enter" }, { TitleEntry.NewSiege, "N" },
                { TitleEntry.Sandbox, "B" }, { TitleEntry.LoadCastle, "Ctrl+O" }, { TitleEntry.Settings, "S" },
                { TitleEntry.Controls, "H" }, { TitleEntry.Units, "U" }, { TitleEntry.Quit, "Q" }
            };
            foreach (TitleEntry entry in All) Assert.AreEqual(expected[entry], TitleScreen.Key(entry), entry.ToString());
        }

        // ---- New-board confirm (AC-3) --------------------------------------------------------------------------------

        [Test]
        public void Confirm_FirstLaunchNoSave_NothingAsks()
        {
            var context = new TitleContext { Save = RunSave.None };

            foreach (TitleEntry entry in All) Assert.IsFalse(TitleRules.ConfirmFor(entry, context).Asks, entry.ToString());
        }

        [Test]
        public void Confirm_NewSiegeOverAutosave_RunLostAtSavedWave()
        {
            var context = new TitleContext { Save = RunSave.Readable(7) };

            BoardConfirmNeed need = TitleRules.ConfirmFor(TitleEntry.NewSiege, context);

            Assert.AreEqual(BoardConfirmKind.RunLost, need.Kind);
            Assert.AreEqual("Start a new run? Your run at wave 7 will be lost.", need.Line);
            Assert.IsFalse(TitleRules.ConfirmFor(TitleEntry.Sandbox, context).Asks, "Sandbox keeps the Siege autosave");
            Assert.IsFalse(TitleRules.ConfirmFor(TitleEntry.Continue, context).Asks);
        }

        [Test]
        public void Confirm_UnreadableSave_NoConfirm()
        {
            var context = new TitleContext { Save = RunSave.Unreadable };

            Assert.IsFalse(TitleRules.ConfirmFor(TitleEntry.NewSiege, context).Asks);
        }

        [Test]
        public void Confirm_FromPlay_SandboxUnsaved_EveryBoardButtonAsksCastleUnsaved()
        {
            var context = new TitleContext { FromPlay = true, PlayMode = GameMode.Sandbox, CastleUnsaved = true };

            foreach (TitleEntry entry in new[] { TitleEntry.NewSiege, TitleEntry.Sandbox, TitleEntry.LoadCastle })
            {
                BoardConfirmNeed need = TitleRules.ConfirmFor(entry, context);
                Assert.AreEqual(BoardConfirmKind.CastleUnsaved, need.Kind, entry.ToString());
                Assert.AreEqual("Start an empty board? This castle is not saved. Ctrl+S saves it first.", need.Line);
            }
            Assert.IsFalse(TitleRules.ConfirmFor(TitleEntry.Resume, context).Asks, "Resume loses nothing");
            Assert.IsFalse(TitleRules.ConfirmFor(TitleEntry.Quit, context).Asks, "Quit has its own confirm");
        }

        [Test]
        public void Confirm_FromPlay_SandboxSaved_NoConfirm()
        {
            var context = new TitleContext { FromPlay = true, PlayMode = GameMode.Sandbox, CastleUnsaved = false };

            Assert.IsFalse(TitleRules.ConfirmFor(TitleEntry.Sandbox, context).Asks);
            Assert.IsFalse(TitleRules.ConfirmFor(TitleEntry.LoadCastle, context).Asks);
        }

        [Test]
        public void Confirm_FromPlay_SiegeNotAutosaved_RunLostAtCurrentWave()
        {
            var context = new TitleContext { FromPlay = true, PlayMode = GameMode.Siege, PlayWave = 4, RunAutosaved = false };

            foreach (TitleEntry entry in new[] { TitleEntry.NewSiege, TitleEntry.Sandbox, TitleEntry.LoadCastle })
            {
                BoardConfirmNeed need = TitleRules.ConfirmFor(entry, context);
                Assert.AreEqual(BoardConfirmKind.RunLost, need.Kind, entry.ToString());
                Assert.AreEqual(4, need.Wave);
            }
        }

        [Test]
        public void Confirm_FromPlay_SiegeAutosaved_OnlyNewSiegeOverTheSaveAsks()
        {
            var context = new TitleContext
            {
                FromPlay = true, PlayMode = GameMode.Siege, PlayWave = 4, RunAutosaved = true, Save = RunSave.Readable(4)
            };

            Assert.AreEqual(BoardConfirmKind.RunLost, TitleRules.ConfirmFor(TitleEntry.NewSiege, context).Kind);
            Assert.IsFalse(TitleRules.ConfirmFor(TitleEntry.Sandbox, context).Asks, "the run is kept by its autosave");
            Assert.IsFalse(TitleRules.ConfirmFor(TitleEntry.Continue, context).Asks);
        }

        [Test]
        public void ConfirmCancel_ClosesWithoutStarting_StartRunsTheAction()
        {
            var confirm = new NewBoardConfirm();
            int started = 0;
            confirm.Open(TitleEntry.Sandbox, new BoardConfirmNeed(BoardConfirmKind.CastleUnsaved), () => started++);

            confirm.Close();
            Assert.IsFalse(confirm.IsOpen);
            Assert.AreEqual(0, started, "Cancel changes nothing");

            confirm.Open(TitleEntry.Sandbox, new BoardConfirmNeed(BoardConfirmKind.CastleUnsaved), () => started++);
            confirm.Confirm();
            Assert.IsFalse(confirm.IsOpen);
            Assert.AreEqual(1, started);
        }

        // ---- Seed field and the run asked for (AC-4, AC-5) ---------------------------------------------------------

        [Test]
        public void TypedSeed_DigitsParse_EmptyAndOtherTextAreRandom()
        {
            Assert.AreEqual(48213, TitleRules.TypedSeed("48213"));
            Assert.AreEqual(7, TitleRules.TypedSeed("007"));
            Assert.AreEqual(999999999, TitleRules.TypedSeed("999999999"));
            Assert.IsNull(TitleRules.TypedSeed(""));
            Assert.IsNull(TitleRules.TypedSeed(null));
            Assert.IsNull(TitleRules.TypedSeed("12a"));
            Assert.IsNull(TitleRules.TypedSeed("-5"));
            Assert.IsNull(TitleRules.TypedSeed("1234567890"), "more than nine digits never reaches the field");
        }

        [Test]
        public void SeedField_DigitsFilter_IsTheOneTheFieldUses()
        {
            Assert.AreEqual("4821", ClayUi.FilterText("4a8-2 1", ClayTextFilter.Digits, TitleRules.SeedMaxDigits));
            Assert.AreEqual(TitleRules.SeedMaxDigits,
                ClayUi.FilterText("12345678901234", ClayTextFilter.Digits, TitleRules.SeedMaxDigits).Length);
        }

        [Test]
        public void RunFor_TypedSeed_SameBoardInEitherMode()
        {
            RunSettings siege = TitleRules.RunFor(GameMode.Siege, "48213", () => 1);
            RunSettings sandbox = TitleRules.RunFor(GameMode.Sandbox, "48213", () => 2);

            Assert.AreEqual(48213, siege.Seed);
            Assert.AreEqual(48213, sandbox.Seed);
            Assert.AreEqual(SeedSource.Typed, siege.Source);
            Assert.AreEqual(GameMode.Siege, siege.Mode);
            Assert.AreEqual(GameMode.Sandbox, sandbox.Mode);
        }

        [Test]
        public void RunFor_Random_TakesANewSeedEachTime()
        {
            int next = 100;
            RunSettings first = TitleRules.RunFor(GameMode.Siege, "", () => next++);
            RunSettings second = TitleRules.RunFor(GameMode.Siege, "", () => next++);

            Assert.AreEqual(SeedSource.Random, first.Source);
            Assert.AreNotEqual(first.Seed, second.Seed);
        }

        [Test]
        public void TitleScreen_ClearSeedAndSetSeed_BackToRandom()
        {
            var title = new TitleScreen(TitleTuning.Load());
            title.SetSeedText("31337");
            Assert.AreEqual("31337", title.SeedText);

            title.ClearSeed();
            Assert.AreEqual("", title.SeedText, "dice and Ctrl+Backspace return to Random");

            title.SetSeedText("12x");
            Assert.AreEqual("", title.SeedText);
        }

        [Test]
        public void TitleScreen_LoadingThenReset_LocksAndUnlocks()
        {
            var title = new TitleScreen(TitleTuning.Load());
            Assert.IsFalse(title.Busy);

            title.BeginLoading(TitleEntry.Sandbox);
            Assert.IsTrue(title.Busy);
            Assert.AreEqual(TitleEntry.Sandbox, title.Pressed);

            title.Reset();
            Assert.IsFalse(title.Busy);
        }

        // ---- Loading threshold (AC-10) -----------------------------------------------------------------------------

        [Test]
        public void ShowsLoading_OnlyPastTheThreshold_OrWhenTheLastBuildWasSlow()
        {
            Assert.IsFalse(TitleRules.ShowsLoading(0.1f, 0.3f, 0.2f));
            Assert.IsFalse(TitleRules.ShowsLoading(0.3f, 0.3f, -1f));
            Assert.IsTrue(TitleRules.ShowsLoading(0.31f, 0.3f, -1f));
            Assert.IsTrue(TitleRules.ShowsLoading(0f, 0.3f, 0.9f), "a slow build blocks the frames: the line goes up first");
        }

        // ---- Launch (AC-1, AC-8) -----------------------------------------------------------------------------------

        [Test]
        public void OpensOnTitle_PlainLaunchAndCaptureArguments_Yes()
        {
            Assert.IsTrue(TitleLaunch.OpensOnTitle(new[] { "game.exe" }));
            Assert.IsTrue(TitleLaunch.OpensOnTitle(new[] { "game.exe", "-screen-width", "1920", "--screenshot", "C:/a.png",
                "--after", "90", "--ui-scale", "150", "--reduce-motion", "--board-delay", "2" }));
        }

        [Test]
        public void OpensOnTitle_SkipTitleOrAStagedLaunch_No()
        {
            Assert.IsFalse(TitleLaunch.OpensOnTitle(new[] { "game.exe", "--skip-title" }));
            Assert.IsFalse(TitleLaunch.OpensOnTitle(new[] { "game.exe", "--siege-demo", "--screenshot", "C:/a.png" }));
            Assert.IsFalse(TitleLaunch.OpensOnTitle(new[] { "game.exe", "--mode", "sandbox" }));
            Assert.IsFalse(TitleLaunch.OpensOnTitle(new[] { "game.exe", "--seed", "42" }));
            Assert.IsFalse(TitleLaunch.OpensOnTitle(new[] { "game.exe", "--front-end", "paused" }));
            Assert.IsFalse(TitleLaunch.OpensOnTitle(new[] { "game.exe", "--front-end-check", "esc" }));
        }

        [Test]
        public void OpensOnTitle_FrontEndTitle_ForcesItOverStaging()
        {
            Assert.IsTrue(TitleLaunch.OpensOnTitle(new[] { "game.exe", "--lighting-state", "test", "--front-end", "title" }));
        }

        [Test]
        public void BoardDelay_ReadsSeconds_DefaultZero()
        {
            Assert.AreEqual(2.5f, TitleLaunch.BoardDelay(new[] { "game.exe", "--board-delay", "2.5" }), 1e-6f);
            Assert.AreEqual(0f, TitleLaunch.BoardDelay(new[] { "game.exe" }));
            Assert.AreEqual(0f, TitleLaunch.BoardDelay(new[] { "game.exe", "--board-delay", "-3" }));
        }

        [Test]
        public void Arrival_IsReadOnce()
        {
            TitleLaunch.SetArrival(new TitleArrival { Pressed = TitleEntry.NewSiege });

            Assert.AreEqual(TitleEntry.NewSiege, TitleLaunch.TakeArrival().Pressed);
            Assert.IsNull(TitleLaunch.TakeArrival());
        }

        // ---- Lighting hold (Menu on Title, launch lock wins) -------------------------------------------------------

        [Test]
        public void LightingHold_ShowsMenu_RemembersPhase_ReleaseGoesBack()
        {
            StateLightingController lighting = Lighting();

            Assert.IsTrue(lighting.Hold("menu"));
            Assert.AreEqual("menu", lighting.CurrentStateId);
            Assert.IsTrue(lighting.SetState("review"), "a phase change under the hold is remembered");
            Assert.AreEqual("menu", lighting.CurrentStateId);

            lighting.Release();
            Assert.AreEqual("review", lighting.CurrentStateId);
            Assert.IsNull(lighting.HeldStateId);
        }

        [Test]
        public void LightingHold_LaunchLockWins()
        {
            StateLightingController lighting = Lighting();
            lighting.ForceState("test");

            Assert.IsFalse(lighting.Hold("menu"));
            Assert.AreEqual("test", lighting.CurrentStateId);
            lighting.Release();
            Assert.AreEqual("test", lighting.CurrentStateId);
        }

        [Test]
        public void LightingHold_MenuProfileHasNoGridLines()
        {
            StateLightingController lighting = Lighting();

            Assert.IsTrue(lighting.Profiles.TryGet("menu", out LightingProfile menu));
            Assert.IsFalse(menu.GridLines, "no grid lines on Title (spec AC 1)");
        }

        // ---- Camera ease and turntable ----------------------------------------------------------------------------

        [Test]
        public void EaseCurve_FlatEnds_HalfwayAtHalf()
        {
            Assert.AreEqual(0f, OrbitCamera.EaseCurve(0f));
            Assert.AreEqual(1f, OrbitCamera.EaseCurve(1f));
            Assert.AreEqual(0.5f, OrbitCamera.EaseCurve(0.5f), 1e-6f);
            Assert.AreEqual(1f, OrbitCamera.EaseCurve(3f));
        }

        [Test]
        public void EaseTo_ZeroSeconds_CutsAtOnce_ShorterWayRound_StopsTurntable()
        {
            var go = new GameObject("orbit (test)", typeof(Camera));
            _objects.Add(go);
            var orbit = go.AddComponent<OrbitCamera>();
            orbit.SetView(350f, 55f, 15f);
            orbit.StartTurntable(4f);

            orbit.EaseTo(10f, 40f, 12f, 0f);

            Assert.IsFalse(orbit.Easing);
            Assert.IsFalse(orbit.TurntableOn);
            Assert.AreEqual(370f, orbit.View.x, 1e-4f, "350 to 10 goes forward 20 degrees, not back 340");
            Assert.AreEqual(40f, orbit.View.y, 1e-4f);
            Assert.AreEqual(12f, orbit.View.z, 1e-4f);
        }

        [Test]
        public void InputLock_Toggles()
        {
            var go = new GameObject("orbit (test)", typeof(Camera));
            _objects.Add(go);
            var orbit = go.AddComponent<OrbitCamera>();

            orbit.SetInputLocked(true);
            Assert.IsTrue(orbit.InputLocked);
            orbit.SetInputLocked(false);
            Assert.IsFalse(orbit.InputLocked);
        }

        // ---- Load castle: the board a castle was built on ---------------------------------------------------------

        [Test]
        public void ReadCastleSeed_ReadableCastle_GivesItsSeed()
        {
            string refusal = CastleSaveFile.ReadCastleSeedJson(Castle(4242, "castle", 2), out int seed);

            Assert.IsNull(refusal);
            Assert.AreEqual(4242, seed);
        }

        [Test]
        public void ReadCastleSeed_BrokenOrWrongFiles_Refused()
        {
            Assert.AreEqual("The castle file is damaged and cannot be read.",
                CastleSaveFile.ReadCastleSeedJson("{ not json", out _));
            Assert.AreEqual("The castle file is empty.", CastleSaveFile.ReadCastleSeedJson("  ", out _));
            Assert.AreEqual("This is a blueprint, not a castle.",
                CastleSaveFile.ReadCastleSeedJson(Castle(1, "blueprint", 2), out _));
            Assert.IsNotNull(CastleSaveFile.ReadCastleSeedJson(Castle(1, "castle", 1), out _), "format 1 is refused");
            Assert.AreEqual("The castle file has no record of its board.",
                CastleSaveFile.ReadCastleSeedJson("{\"format_major\":2,\"format_minor\":1,\"kind\":\"castle\"}", out _));
        }

        // ---- Tuning ------------------------------------------------------------------------------------------------

        [Test]
        public void Tuning_DataFile_ParsesWithTheSpecValues()
        {
            TitleTuning tuning = TitleTuning.Load();

            Assert.AreEqual(0.8f, tuning.TransitionSeconds, 1e-6f, "spec: ~0.8 s");
            Assert.AreEqual(0.3f, tuning.LoadingThresholdSeconds, 1e-6f, "spec rev 4: 0.3 s");
            Assert.Greater(tuning.TurntableDegreesPerSecond, 0f);
        }

        [Test]
        public void Tuning_BadValues_ThrowNamingTheKey()
        {
            var e = Assert.Throws<System.FormatException>(() => TitleTuning.Parse(
                "{\"turntable_degrees_per_second\":4,\"transition_seconds\":0,\"loading_threshold_seconds\":0.3,\"column_width\":400}"));
            StringAssert.Contains("transition_seconds", e.Message);
        }

        // ---- Fixtures ----------------------------------------------------------------------------------------------

        private StateLightingController Lighting()
        {
            var data = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Data/Lighting/LightingProfiles.json");
            Assert.IsNotNull(data, "lighting data");
            var go = new GameObject("lighting (test)");
            _objects.Add(go);
            var lighting = go.AddComponent<StateLightingController>();
            lighting.Configure(data, null, null, null, null, "build");
            Assert.IsTrue(lighting.SetState("build", true));
            return lighting;
        }

        private static string Castle(int seed, string kind, int major) =>
            "{\"format_major\":" + major + ",\"format_minor\":1,\"kind\":\"" + kind + "\",\"name\":\"Test\"," +
            "\"grid\":{\"has_settings\":true,\"seed\":" + seed + ",\"quad_count\":10,\"checksum\":\"00ff\"}," +
            "\"keep_vertex\":0,\"keep_level\":0,\"blocks\":[]}";
    }
}
