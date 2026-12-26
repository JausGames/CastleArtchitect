using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using CastleArchitect.Mode;
using CastleArchitect.UI;
using NUnit.Framework;
using UnityEngine;

namespace CastleArchitect.Tests.UI
{
    /// <summary>
    /// Story 063: the Controls table against the input code (AC-1, spec AC 14), the per-mode group order and hidden pending
    /// rows (AC-2), the help line (AC-4) and the fit at 100 % and 150 % on 1920×1080 (AC-5). The completeness check reads the
    /// game's source files: that file access is the point of the check (it compares the table with the code).
    /// </summary>
    public class ControlsTableTests
    {
        private const float ScreenHeight1080 = 1080f;

        // ---- AC-1: every binding the game reads has a row -----------------------------------------------------------

        [Test]
        public void CodeReads_EveryReadInTheGame_HasARowOrANotBindingEntry()
        {
            HashSet<string> code = Scanner.ScanScripts();
            HashSet<string> table = Covered(ControlsTable.Load());

            List<string> missing = code.Where(read => !table.Contains(read)).OrderBy(read => read).ToList();

            Assert.That(code, Is.Not.Empty, "the scan found no input reads at all");
            Assert.That(missing, Is.Empty, "input reads with no row in Assets/Data/UI/Resources/Controls.json (a new binding " +
                "needs a row; see Assets/Data/UI/Controls.md): " + string.Join(", ", missing));
        }

        [Test]
        public void TableReads_EveryReadNamed_IsStillInTheCode()
        {
            HashSet<string> code = Scanner.ScanScripts();
            HashSet<string> table = Covered(ControlsTable.Load());

            List<string> stale = table.Where(read => !code.Contains(read)).OrderBy(read => read).ToList();

            Assert.That(stale, Is.Empty, "Controls.json names reads the code no longer makes: " + string.Join(", ", stale));
        }

        [Test]
        public void Check_ANewBindingWithNoRow_IsReportedMissing()
        {
            const string source = "if (keyboard.jKey.wasPressedThisFrame) Jump();";
            ControlsTable table = ControlsTable.Parse(
                "{\"groups\":[{\"id\":\"game\",\"title\":\"Game\",\"mode\":\"\"}],\"rows\":[]}");

            HashSet<string> code = Scanner.Scan("Jumper", source);

            CollectionAssert.AreEquivalent(new[] { "Jumper:j" }, code);
            Assert.That(Covered(table).Contains("Jumper:j"), Is.False);
        }

        [Test]
        public void Scan_EachReadForm_GivesItsToken()
        {
            const string source =
                "bool c = keyboard.leftCtrlKey.isPressed || keyboard.rightCtrlKey.isPressed;\n" +
                "if (keyboard.digit3Key.wasPressedThisFrame || keyboard.numpadEnterKey.wasReleasedThisFrame) {}\n" +
                "if (mouse.middleButton.isPressed) zoom -= mouse.scroll.ReadValue().y;\n" +
                "if (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.UpArrow) {}\n" +
                "if (keyboard[PathPreviewView.ToggleKey].wasPressedThisFrame) {}\n" +
                "// keyboard.wKey.wasPressedThisFrame in a comment is not a read\n" +
                "if (_quoteKey.isPressed) {}";

            HashSet<string> code = Scanner.Scan("Sample", source);

            CollectionAssert.AreEquivalent(new[]
            {
                "Sample:ctrl", "Sample:3", "Sample:enter", "Sample:mousemiddle", "Sample:scroll", "Sample:up", "Sample:p"
            }, code);
        }

        [Test]
        public void Rows_PendingRowsNameNoReads_ShownRowsNameSome()
        {
            foreach (ControlsTable.Row row in ControlsTable.Load().Rows)
            {
                if (row.IsPending) Assert.That(row.reads, Is.Empty, "pending row '" + row.text + "' names reads: un-pend it");
                else Assert.That(row.reads, Is.Not.Empty, "row '" + row.text + "' names no reads");
                Assert.That(row.keys, Is.Not.Empty, "row '" + row.text + "' has no keycaps");
            }
        }

        // ---- AC-2: the current mode's group first; unbuilt features hidden ------------------------------------------

        [Test]
        public void Shown_Siege_SiegeGroupFirstAndNoSandboxGroup()
        {
            List<string> ids = ControlsTable.Load().Shown(GameMode.Siege).Select(g => g.Group.id).ToList();

            CollectionAssert.AreEqual(new[] { "siege", "build", "view", "files", "game" }, ids);
        }

        [Test]
        public void Shown_Sandbox_SandboxGroupFirstAndNoSiegeGroup()
        {
            List<string> ids = ControlsTable.Load().Shown(GameMode.Sandbox).Select(g => g.Group.id).ToList();

            CollectionAssert.AreEqual(new[] { "sandbox", "build", "view", "files", "game" }, ids);
        }

        [Test]
        public void Shown_EitherMode_PendingRowsHidden()
        {
            ControlsTable table = ControlsTable.Load();

            // A fixture with one pending row: story 078 built the last feature the game's own table marked pending.
            ControlsTable fixture = ControlsTable.Parse("{\"groups\":[" +
                "{\"id\":\"build\",\"title\":\"Build\",\"mode\":\"\"}]," +
                "\"rows\":[{\"group\":\"build\",\"keys\":[\"L\"],\"text\":\"Line\",\"reads\":[\"A:l\"],\"pending\":\"\"}," +
                "{\"group\":\"build\",\"keys\":[\"S\"],\"text\":\"Stop\",\"reads\":[],\"pending\":\"078\"}]}");

            Assert.That(fixture.Rows.Count(row => row.IsPending), Is.EqualTo(1), "the fixture marks one unbuilt feature");
            foreach (GameMode mode in new[] { GameMode.Siege, GameMode.Sandbox })
            {
                foreach (ControlsTable.ShownGroup group in table.Shown(mode))
                    Assert.That(group.Rows.Any(row => row.IsPending), Is.False, mode + " shows a pending row in " + group.Group.id);
                foreach (ControlsTable.ShownGroup group in fixture.Shown(mode))
                    Assert.That(group.Rows.Any(row => row.IsPending), Is.False, mode + " shows the fixture's pending row");
            }
        }

        [Test]
        public void Shown_ModeGroupListedAfterOthersInTheFile_StillFirst()
        {
            ControlsTable table = ControlsTable.Parse("{\"groups\":[" +
                "{\"id\":\"build\",\"title\":\"Build\",\"mode\":\"\"}," +
                "{\"id\":\"sandbox\",\"title\":\"Sandbox\",\"mode\":\"sandbox\"}]," +
                "\"rows\":[{\"group\":\"build\",\"keys\":[\"L\"],\"text\":\"Line\",\"reads\":[\"A:l\"],\"pending\":\"\"}," +
                "{\"group\":\"sandbox\",\"keys\":[\"S\"],\"text\":\"Stop\",\"reads\":[\"A:s\"],\"pending\":\"\"}]}");

            CollectionAssert.AreEqual(new[] { "sandbox", "build" },
                table.Shown(GameMode.Sandbox).Select(g => g.Group.id).ToList());
            CollectionAssert.AreEqual(new[] { "build" }, table.Shown(GameMode.Siege).Select(g => g.Group.id).ToList());
        }

        [Test]
        public void Shown_GroupWithOnlyPendingRows_Dropped()
        {
            ControlsTable table = ControlsTable.Parse("{\"groups\":[{\"id\":\"game\",\"title\":\"Game\",\"mode\":\"\"}]," +
                "\"rows\":[{\"group\":\"game\",\"keys\":[\"U\"],\"text\":\"Units\",\"reads\":[],\"pending\":\"066\"}]}");

            Assert.That(table.Shown(GameMode.Siege), Is.Empty);
        }

        [Test]
        public void Parse_RowNamingAMissingGroup_Throws()
        {
            Assert.Throws<FormatException>(() => ControlsTable.Parse(
                "{\"groups\":[],\"rows\":[{\"group\":\"nope\",\"keys\":[\"X\"],\"text\":\"X\",\"reads\":[],\"pending\":\"\"}]}"));
        }

        // ---- AC-4: the help panel line -----------------------------------------------------------------------------

        [Test]
        public void HelpLine_IsTheSpecText()
        {
            Assert.That(ControlsStrings.HelpLine, Is.EqualTo("H: all controls"));
        }

        // ---- AC-5: the modal fits at 100 % and 150 % on 1920×1080 --------------------------------------------------

        [Test]
        public void LayOut_GroupsInOrder_SplitIntoTwoBalancedColumns()
        {
            float content = ControlsTable.LayOut(new[] { 100f, 300f, 200f, 150f, 200f }, 10f, out int[] columns, out float[] tops);

            CollectionAssert.AreEqual(new[] { 0, 0, 1, 1, 1 }, columns);
            CollectionAssert.AreEqual(new[] { 0f, 110f, 0f, 210f, 370f }, tops);
            Assert.That(content, Is.EqualTo(570f));
        }

        [Test]
        public void LayOut_NoGroups_NoContent()
        {
            Assert.That(ControlsTable.LayOut(Array.Empty<float>(), 10f, out int[] columns, out _), Is.EqualTo(0f));
            Assert.That(columns, Is.Empty);
        }

        [Test]
        public void Overlay_At100PercentOn1080_FitsInTwoColumnsWithoutScrolling()
        {
            foreach (GameMode mode in new[] { GameMode.Siege, GameMode.Sandbox })
            {
                ControlsOverlay.Layout layout = ControlsOverlay.LayOut(RowCounts(mode), 1f, ScreenHeight1080);

                Assert.That(layout.Columns, Is.EqualTo(2), mode.ToString());
                Assert.That(layout.ScrollRange, Is.EqualTo(0f), mode + " scrolls at 100 %");
                Assert.That(layout.PanelHeight, Is.LessThanOrEqualTo(ScreenHeight1080 - 2f * ClayUi.Tuning.Margin), mode.ToString());
            }
        }

        [Test]
        public void Overlay_At150PercentOn1080_StaysOnScreenAndScrollsTheRest()
        {
            foreach (GameMode mode in new[] { GameMode.Siege, GameMode.Sandbox })
            {
                ControlsOverlay.Layout layout = ControlsOverlay.LayOut(RowCounts(mode), 1.5f, ScreenHeight1080);

                Assert.That(layout.Columns, Is.EqualTo(2), mode.ToString());
                Assert.That(layout.PanelHeight, Is.LessThanOrEqualTo(ScreenHeight1080 - 2f * ClayUi.Tuning.Margin * 1.5f + 0.01f),
                    mode + ": the modal runs off the screen");
                Assert.That(layout.ViewportHeight + layout.ScrollRange, Is.EqualTo(layout.ContentHeight).Within(0.01f),
                    mode + ": scrolling does not reach every row");
            }
        }

        [Test]
        public void Text_SmallestSize_IsAtLeast16Px()
        {
            Assert.That(ClayUi.Tuning.SmallPx, Is.GreaterThanOrEqualTo(16));
        }

        // ---- helpers ----------------------------------------------------------------------------------------------

        private static int[] RowCounts(GameMode mode) =>
            ControlsTable.Load().Shown(mode).Select(group => group.Rows.Count).ToArray();

        private static HashSet<string> Covered(ControlsTable table)
        {
            var covered = new HashSet<string>();
            foreach (ControlsTable.Row row in table.Rows) covered.UnionWith(row.reads);
            foreach (ControlsTable.NotBinding entry in table.NotBindings) covered.UnionWith(entry.reads ?? Array.Empty<string>());
            return covered;
        }

        /// <summary>Finds the input reads in C# source, as <c>File:token</c> (tokens: <c>Assets/Data/UI/Controls.md</c>).</summary>
        private static class Scanner
        {
            private const string Read = @"\.(?:wasPressedThisFrame|wasReleasedThisFrame|isPressed)\b";
            private static readonly Regex KeyProperty = new Regex(@"\b([A-Za-z0-9]+)Key" + Read);
            private static readonly Regex MouseButton = new Regex(@"\b(left|right|middle)Button" + Read);
            private static readonly Regex Scroll = new Regex(@"\bscroll\.ReadValue\s*\(");
            private static readonly Regex ImguiKey = new Regex(@"\bKeyCode\.([A-Za-z0-9]+)");
            private static readonly Regex Indexer = new Regex(@"\[\s*([A-Za-z_]\w*)\.([A-Za-z_]\w*)\s*\]" + Read);
            private static readonly Regex LineComment = new Regex(@"//.*$", RegexOptions.Multiline);
            private static readonly Regex BlockComment = new Regex(@"/\*.*?\*/", RegexOptions.Singleline);

            private static readonly Dictionary<string, string> Aliases = new Dictionary<string, string>
            {
                { "leftctrl", "ctrl" }, { "rightctrl", "ctrl" }, { "leftshift", "shift" }, { "rightshift", "shift" },
                { "leftalt", "alt" }, { "rightalt", "alt" }, { "numpadenter", "enter" }, { "return", "enter" },
                { "keypadenter", "enter" }, { "uparrow", "up" }, { "downarrow", "down" }, { "leftarrow", "left" },
                { "rightarrow", "right" }
            };

            public static HashSet<string> ScanScripts()
            {
                var reads = new HashSet<string>();
                string root = Path.Combine(Application.dataPath, "Scripts");
                foreach (string path in Directory.GetFiles(root, "*.cs", SearchOption.AllDirectories))
                {
                    string normalized = path.Replace('\\', '/');
                    if (normalized.Contains("/Editor/")) continue;
                    reads.UnionWith(Scan(Path.GetFileNameWithoutExtension(path), File.ReadAllText(path)));
                }
                return reads;
            }

            public static HashSet<string> Scan(string file, string source)
            {
                source = LineComment.Replace(BlockComment.Replace(source, ""), "");
                var reads = new HashSet<string>();
                foreach (Match match in KeyProperty.Matches(source)) reads.Add(file + ":" + Token(match.Groups[1].Value));
                foreach (Match match in MouseButton.Matches(source)) reads.Add(file + ":mouse" + match.Groups[1].Value);
                if (Scroll.IsMatch(source)) reads.Add(file + ":scroll");
                foreach (Match match in ImguiKey.Matches(source))
                    if (match.Groups[1].Value != "None") reads.Add(file + ":" + Token(match.Groups[1].Value));
                foreach (Match match in Indexer.Matches(source))
                    reads.Add(file + ":" + Token(ResolveKey(match.Groups[1].Value, match.Groups[2].Value)));
                return reads;
            }

            private static string Token(string name)
            {
                string lower = name.ToLowerInvariant();
                if (Aliases.TryGetValue(lower, out string alias)) return alias;
                if (lower.StartsWith("digit", StringComparison.Ordinal) || lower.StartsWith("alpha", StringComparison.Ordinal))
                    return lower.Substring(5);
                return lower;
            }

            // keyboard[Key.P] or keyboard[SomeType.SomeConst]: the Input System key it names.
            private static string ResolveKey(string owner, string member)
            {
                if (owner == "Key") return member;
                Type type = typeof(ControlsTable).Assembly.GetTypes().FirstOrDefault(t => t.Name == owner);
                FieldInfo field = type?.GetField(member, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
                object value = field?.GetValue(null);
                return value != null ? value.ToString() : owner + "." + member;
            }
        }
    }
}
