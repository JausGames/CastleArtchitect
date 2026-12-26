using System;
using System.Collections.Generic;
using System.Linq;
using CastleArchitect.Mode;
using CastleArchitect.Siege;
using CastleArchitect.UI;
using NUnit.Framework;
using UnityEngine;

namespace CastleArchitect.Tests.UI
{
    /// <summary>
    /// Story 064: the hint queue (AC-1, AC-3, AC-5), the real table (the ten mode hints and seven unit hints in order), the
    /// conditions, the launch rule and the tile's placement (AC-4). The only file read is the Resources table.
    /// </summary>
    public class HintQueueTests
    {
        private static readonly string[] TableOrder =
        {
            "paint", "erase-view", "credits", "test", "watch", "reward", "mend", "boss", "setup", "after",
            "unit-walker", "unit-runner", "unit-brute", "unit-ram", "unit-climber", "unit-sapper", "unit-archer"
        };

        private const float Width1080 = 1920f;
        private const float Height1080 = 1080f;
        private const float MaxWidth = 520f;
        private const float BottomOffset = 96f;
        private const float TileHeight = 120f; // a two-line tile at 1080p, scaled in the tests

        private HintTable _table;
        private MemorySettingsStorage _storage;
        private SettingsStore _store;
        private HashSet<string> _true;
        private List<string> _events;

        [SetUp]
        public void SetUp()
        {
            _table = HintTable.Parse(Resources.Load<TextAsset>(HintTable.ResourceName).text);
            _storage = new MemorySettingsStorage();
            _store = new SettingsStore(SettingsFixtures.Defaults(), _storage, null);
            _true = new HashSet<string>(TableOrder);
            _events = new List<string>();
        }

        private HintQueue Queue(string forced = null)
        {
            var queue = new HintQueue(_table.Hints, _store, forced == null ? null : _table.Find(forced));
            queue.HintShown += id => _events.Add("shown " + id);
            queue.HintDismissed += id => _events.Add("dismissed " + id);
            queue.HintLeft += id => _events.Add("left " + id);
            return queue;
        }

        private void Step(HintQueue queue, GameMode mode = GameMode.Siege, bool blocked = false, bool pickerUp = false) =>
            queue.Update(mode, hint => _true.Contains(hint.Id), blocked, pickerUp);

        // Draws and dismisses until nothing is left; returns the ids in the order they came.
        private List<string> Drain(HintQueue queue, GameMode mode)
        {
            var ids = new List<string>();
            for (Step(queue, mode); queue.Current != null; Step(queue, mode))
            {
                ids.Add(queue.Current.Id);
                queue.MarkDrawn();
                queue.Dismiss();
            }
            return ids;
        }

        // ---- The table ----------------------------------------------------------------------------------------------

        [Test]
        public void Table_RealFile_ParsesAllSeventeenIdsInOrder()
        {
            CollectionAssert.AreEqual(TableOrder, _table.Hints.Select(hint => hint.Id).ToList());
            Assert.That(_table.MaxWidth, Is.EqualTo(MaxWidth));
            Assert.That(_table.BottomOffset, Is.EqualTo(BottomOffset));
        }

        [Test]
        public void Table_RealFile_ModeHintsHaveTextAndUnitHintsAUnitId()
        {
            foreach (HintDef hint in _table.Hints)
            {
                if (hint.Id.StartsWith(SettingsStore.UnitHintPrefix, StringComparison.Ordinal))
                {
                    Assert.That(hint.Id, Is.EqualTo(SettingsStore.UnitHintId(hint.UnitId)));
                    Assert.That(hint.Text, Is.Empty, hint.Id + " duplicates the legend's text");
                }
                else Assert.That(hint.Text, Is.Not.Empty, hint.Id);
            }
            Assert.That(_table.Hints.Where(hint => hint.EnterAlsoTests).Select(hint => hint.Id), Is.EqualTo(new[] { "test" }));
        }

        [Test]
        public void Table_UnknownTrigger_Throws()
        {
            Assert.Throws<FormatException>(() => HintTable.Parse("{\"tile\":{\"max_width\":1,\"bottom_offset\":1}," +
                "\"hints\":[{\"id\":\"a\",\"mode\":\"both\",\"trigger\":\"nope\",\"target\":\"\",\"text\":\"x\"}]}"));
        }

        // ---- Order, one at a time, mode filter ----------------------------------------------------------------------

        [Test]
        public void Queue_EverythingTrueInSiege_ShowsSiegeAndSharedHintsInTableOrderUnitsLast()
        {
            List<string> ids = Drain(Queue(), GameMode.Siege);

            CollectionAssert.AreEqual(TableOrder.Where(id => id != "setup" && id != "after").ToList(), ids);
        }

        [Test]
        public void Queue_EverythingTrueInSandbox_ShowsNoSiegeHint()
        {
            List<string> ids = Drain(Queue(), GameMode.Sandbox);

            CollectionAssert.AreEqual(TableOrder.Except(new[] { "credits", "test", "reward", "mend", "boss" }).ToList(), ids);
        }

        [Test]
        public void Queue_EarlierHintComesTrue_DoesNotPushOutTheCurrentOne()
        {
            _true = new HashSet<string> { "watch" };
            HintQueue queue = Queue();
            Step(queue);
            queue.MarkDrawn();

            _true.Add("paint");
            Step(queue);

            Assert.That(queue.Current.Id, Is.EqualTo("watch"));
        }

        [Test]
        public void Queue_SetupBeforeEraseViewSeen_Waits()
        {
            _true = new HashSet<string> { "setup" };
            HintQueue queue = Queue();

            Step(queue, GameMode.Sandbox);
            Assert.That(queue.Current, Is.Null);

            _store.MarkHintSeen("erase-view");
            Step(queue, GameMode.Sandbox);
            Assert.That(queue.Current.Id, Is.EqualTo("setup"));
        }

        // ---- Seen flags, events -------------------------------------------------------------------------------------

        [Test]
        public void Queue_PickedButNotDrawn_IsNotSeen()
        {
            HintQueue queue = Queue();

            Step(queue);

            Assert.That(queue.Current.Id, Is.EqualTo("paint"));
            Assert.That(_store.IsHintSeen("paint"), Is.False);
            Assert.That(_events, Is.Empty);
        }

        [Test]
        public void Queue_Drawn_MarksSeenAndRaisesShownOnce()
        {
            HintQueue queue = Queue();
            Step(queue);

            queue.MarkDrawn();
            queue.MarkDrawn();

            Assert.That(_store.IsHintSeen("paint"), Is.True);
            CollectionAssert.AreEqual(new[] { "shown paint" }, _events);
        }

        [Test]
        public void Queue_SeenHint_IsSkippedByTheNextQueueUntilShowAgain()
        {
            _store.MarkHintSeen("paint");
            HintQueue queue = Queue();
            Step(queue);
            Assert.That(queue.Current.Id, Is.EqualTo("erase-view"));

            _store.ShowHintsAgain();
            HintQueue again = Queue();
            Step(again);
            Assert.That(again.Current.Id, Is.EqualTo("paint"));
        }

        [Test]
        public void Queue_GotIt_RaisesDismissedAndMovesOn()
        {
            HintQueue queue = Queue();
            Step(queue);
            queue.MarkDrawn();

            queue.Dismiss();
            Step(queue);

            Assert.That(queue.Current.Id, Is.EqualTo("erase-view"));
            CollectionAssert.AreEqual(new[] { "shown paint", "dismissed paint" }, _events);
        }

        // ---- Trigger no longer true ---------------------------------------------------------------------------------

        [Test]
        public void Queue_TriggerStopsBeingTrue_HintLeavesAndTheNextComes()
        {
            HintQueue queue = Queue();
            Step(queue);
            queue.MarkDrawn();

            _true = new HashSet<string> { "watch" };
            Step(queue);

            Assert.That(queue.Current.Id, Is.EqualTo("watch"));
            CollectionAssert.AreEqual(new[] { "shown paint", "left paint" }, _events);
        }

        // ---- Blocked, picker, hints off -----------------------------------------------------------------------------

        [Test]
        public void Queue_Blocked_PicksAndMarksNothing()
        {
            HintQueue queue = Queue();

            Step(queue, blocked: true);

            Assert.That(queue.Current, Is.Null);
            Assert.That(queue.Showing, Is.False);
            Assert.That(_storage.Writes, Is.Zero);
        }

        [Test]
        public void Queue_BlockedWhileUp_StaysCurrentAndHidden()
        {
            HintQueue queue = Queue();
            Step(queue);
            queue.MarkDrawn();

            Step(queue, blocked: true);
            Assert.That(queue.Current.Id, Is.EqualTo("paint"));
            Assert.That(queue.Showing, Is.False);

            Step(queue);
            Assert.That(queue.Showing, Is.True);
        }

        [Test]
        public void Queue_PickerUp_OnlyTheRewardHintComes()
        {
            HintQueue queue = Queue();

            Step(queue, pickerUp: true);

            Assert.That(queue.Current.Id, Is.EqualTo("reward"));
            Assert.That(queue.Showing, Is.True);
        }

        [Test]
        public void Queue_PickerComesUpOverAnotherHint_HidesIt()
        {
            HintQueue queue = Queue();
            Step(queue);

            Step(queue, pickerUp: true);

            Assert.That(queue.Current.Id, Is.EqualTo("paint"));
            Assert.That(queue.Showing, Is.False);
        }

        [Test]
        public void Queue_HintsOff_PicksAndMarksNothing()
        {
            _store.Hints = false;
            int writes = _storage.Writes;
            HintQueue queue = Queue();

            Step(queue);

            Assert.That(queue.Current, Is.Null);
            Assert.That(queue.Showing, Is.False);
            Assert.That(_storage.Writes, Is.EqualTo(writes));
        }

        [Test]
        public void Queue_HideAll_TurnsTheSettingOffAndShowsNoMore()
        {
            HintQueue queue = Queue();
            Step(queue);
            queue.MarkDrawn();

            queue.HideAll();
            Step(queue);

            Assert.That(_store.Hints, Is.False);
            Assert.That(queue.Current, Is.Null);
        }

        // ---- --hint -------------------------------------------------------------------------------------------------

        [Test]
        public void Queue_Forced_ShowsThatHintWhateverSeenSettingAndTriggerAndWritesNothing()
        {
            _store.Hints = false;
            _store.MarkHintSeen("unit-ram");
            int writes = _storage.Writes;
            _true.Clear();
            HintQueue queue = Queue("unit-ram");

            Step(queue);
            Assert.That(queue.Current.Id, Is.EqualTo("unit-ram"));
            Assert.That(queue.Showing, Is.True);
            queue.MarkDrawn();
            queue.HideAll();
            Step(queue);

            Assert.That(queue.Current, Is.Null);
            Assert.That(_storage.Writes, Is.EqualTo(writes));
        }

        [Test]
        public void Queue_Forced_StillHiddenWhenBlocked()
        {
            HintQueue queue = Queue("mend");

            Step(queue, blocked: true);

            Assert.That(queue.Showing, Is.False);
        }

        // ---- Conditions ---------------------------------------------------------------------------------------------

        private bool IsTrue(string id, HintFacts facts) => HintTriggers.IsTrue(_table.Find(id), facts);

        [Test]
        public void Trigger_EraseView_FiveBlocksInBuild()
        {
            Assert.That(IsTrue("erase-view", new HintFacts { Phase = GamePhase.Build, BlocksBuilt = 4 }), Is.False);
            Assert.That(IsTrue("erase-view", new HintFacts { Phase = GamePhase.Build, BlocksBuilt = 5 }), Is.True);
            Assert.That(IsTrue("erase-view", new HintFacts { Phase = GamePhase.Review, BlocksBuilt = 5 }), Is.False);
        }

        [Test]
        public void Trigger_Test_TwelveBlocksOrSixtySeconds()
        {
            Assert.That(IsTrue("test", new HintFacts { Phase = GamePhase.Build, BlocksBuilt = 11, BuildSeconds = 59.9f }), Is.False);
            Assert.That(IsTrue("test", new HintFacts { Phase = GamePhase.Build, BlocksBuilt = 12 }), Is.True);
            Assert.That(IsTrue("test", new HintFacts { Phase = GamePhase.Build, BuildSeconds = 60f }), Is.True);
            Assert.That(IsTrue("test", new HintFacts { Phase = GamePhase.Test, BuildSeconds = 60f }), Is.False);
        }

        [Test]
        public void Trigger_UnitHint_OnlyItsTypeInBuild()
        {
            var facts = new HintFacts { Phase = GamePhase.Build, UnitTypes = new HashSet<string> { "ram" } };

            Assert.That(IsTrue("unit-ram", facts), Is.True);
            Assert.That(IsTrue("unit-walker", facts), Is.False);
            facts.Phase = GamePhase.Test;
            Assert.That(IsTrue("unit-ram", facts), Is.False);
        }

        [Test]
        public void Trigger_NothingReported_OnlyTheFirstBuildHintHoldsInBuild()
        {
            var facts = new HintFacts { Phase = GamePhase.Build };

            CollectionAssert.AreEqual(new[] { "paint" },
                _table.Hints.Where(hint => HintTriggers.IsTrue(hint, facts)).Select(hint => hint.Id).ToList());
        }

        // ---- Launch arguments ---------------------------------------------------------------------------------------

        [TestCase(true, "game.exe")]
        [TestCase(true, "game.exe", "-logFile", "a.log", "--mode", "sandbox", "--seed", "4")]
        [TestCase(false, "game.exe", "--screenshot", "a.png")]
        [TestCase(false, "game.exe", "--siege-phase", "test")]
        [TestCase(true, "game.exe", "--siege-phase", "test", "--hints")]
        public void Launch_StagedLaunch_TurnsHintsOffUnlessAsked(bool natural, params string[] args)
        {
            Assert.That(HintLaunch.Parse(args).Natural, Is.EqualTo(natural));
        }

        [Test]
        public void Launch_Hint_GivesItsId()
        {
            HintLaunch launch = HintLaunch.Parse(new[] { "game.exe", "--hint", "unit-ram" });

            Assert.That(launch.ForcedId, Is.EqualTo("unit-ram"));
        }

        // ---- Placement ----------------------------------------------------------------------------------------------

        // The panels at their spec places: help top-left, column top-right down to the stats panel, stats bottom-right,
        // the bottom-left list.
        private static List<Rect> Panels(float scale) => new List<Rect>
        {
            new Rect(16f * scale, 16f * scale, 340f * scale, 338f * scale),
            new Rect(Width1080 - 396f * scale, 16f * scale, 380f * scale, Height1080 - 200f * scale),
            new Rect(Width1080 - 336f * scale, Height1080 - 266f * scale, 320f * scale, 250f * scale),
            new Rect(16f * scale, Height1080 - 148f * scale, 320f * scale, 132f * scale)
        };

        private static bool Place(float scale, IReadOnlyList<Rect> panels, Rect? under, out Rect tile) =>
            HintTile.TryPlace(new Vector2(Width1080, Height1080), scale, MaxWidth, BottomOffset, panels, under,
                width => TileHeight * scale, out tile);

        [Test]
        public void Place_NothingAround_BottomCentreAtSpecSize()
        {
            Assert.That(Place(1f, new Rect[0], null, out Rect tile), Is.True);

            Assert.That(tile, Is.EqualTo(new Rect(700f, Height1080 - BottomOffset - TileHeight, MaxWidth, TileHeight)));
        }

        [TestCase(1f)]
        [TestCase(1.5f)]
        public void Place_PanelsAround_OnScreenAndOffEveryPanel(float scale)
        {
            List<Rect> panels = Panels(scale);

            Assert.That(Place(scale, panels, null, out Rect tile), Is.True);

            foreach (Rect panel in panels) Assert.That(tile.Overlaps(panel), Is.False, tile + " overlaps " + panel);
            Assert.That(tile.xMin, Is.GreaterThanOrEqualTo(0f));
            Assert.That(tile.xMax, Is.LessThanOrEqualTo(Width1080));
            Assert.That(tile.yMax, Is.LessThanOrEqualTo(Height1080));
        }

        [Test]
        public void Place_UnderThePickerWithRoom_KeepsTheSpecHeight()
        {
            var picker = new Rect(500f, 300f, 920f, 460f);

            Assert.That(Place(1f, new Rect[0], picker, out Rect tile), Is.True);

            Assert.That(tile.yMax, Is.EqualTo(Height1080 - BottomOffset));
        }

        [Test]
        public void Place_PickerLow_SitsLowerAndStaysBelowIt()
        {
            var picker = new Rect(600f, 200f, 720f, 640f);

            Assert.That(Place(1.5f, new Rect[0], picker, out Rect tile), Is.True);

            Assert.That(tile.yMin, Is.GreaterThanOrEqualTo(picker.yMax + HintTile.WedgeReach(1.5f)));
            Assert.That(tile.yMax, Is.LessThanOrEqualTo(Height1080 - ClayUi.Tuning.Margin * 1.5f));
        }

        [Test]
        public void Place_NoRoomUnderThePicker_Refuses()
        {
            var picker = new Rect(600f, 100f, 720f, 900f);

            Assert.That(Place(1.5f, new Rect[0], picker, out _), Is.False);
        }
    }
}
