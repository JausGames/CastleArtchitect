using System.Collections.Generic;
using CastleArchitect.Siege;
using CastleArchitect.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CastleArchitect.Tests.UI
{
    /// <summary>Story 066: the unit legend's pip rounding (AC-3), missing-row fallback (AC-4) and its data (AC-1).</summary>
    public class UnitLegendTests
    {
        private const string WaveDataPath = "Assets/Data/Waves/WaveData.json";
        private const string LookDataPath = "Assets/Data/Siege/SiegeLookData.json";
        private const float AaNormal = 4.5f;
        // Spec "Localization Considerations": unit legend name / description / attacks.
        private const int NameMax = 14, DescriptionMax = 110, AttacksMax = 32;

        private static readonly Color AnyTint = new Color(0.2f, 0.3f, 0.6f);

        // ---- AC-3: pips are a pure function of the roster's range ------------------------------------------------

        [Test]
        public void Pips_LowestOfRange_IsOne()
        {
            Assert.AreEqual(1, UnitLegendData.Pips(0.7f, 0.7f, 2.4f));
        }

        [Test]
        public void Pips_HighestOfRange_IsThree()
        {
            Assert.AreEqual(3, UnitLegendData.Pips(2.4f, 0.7f, 2.4f));
        }

        [Test]
        public void Pips_MiddleOfRange_IsTwo()
        {
            Assert.AreEqual(2, UnitLegendData.Pips(50f, 20f, 80f));
        }

        [Test]
        public void Pips_SingleUnitRoster_IsTwo()
        {
            Assert.AreEqual(2, UnitLegendData.Pips(1.2f, 1.2f, 1.2f));
        }

        [Test]
        public void Pips_QuarterOfRange_RoundsHalfUpToTwo()
        {
            // t = 0.25 sits exactly between low and middle: halves round up, never to the even pip.
            Assert.AreEqual(2, UnitLegendData.Pips(25f, 0f, 100f));
            Assert.AreEqual(3, UnitLegendData.Pips(75f, 0f, 100f));
        }

        [Test]
        public void Pips_JustBelowQuarter_IsOne()
        {
            Assert.AreEqual(1, UnitLegendData.Pips(24f, 0f, 100f));
        }

        [Test]
        public void Pips_OutsideRange_StaysWithinOneToThree()
        {
            Assert.AreEqual(1, UnitLegendData.Pips(-10f, 0f, 100f));
            Assert.AreEqual(3, UnitLegendData.Pips(500f, 0f, 100f));
        }

        [Test]
        public void BuildRows_SingleUnitRoster_ShowsTwoPipsForBoth()
        {
            List<UnitLegendRow> rows = UnitLegendData.BuildRows(Entries("walker"), new[] { new UnitFacts("walker", 1.2f, 30f) },
                _ => AnyTint, null);
            Assert.AreEqual(1, rows.Count);
            Assert.AreEqual(2, rows[0].SpeedPips);
            Assert.AreEqual(2, rows[0].HealthPips);
        }

        [Test]
        public void BuildRows_PipsUseWholeRosterRange()
        {
            var roster = new[] { new UnitFacts("slow", 1f, 100f), new UnitFacts("mid", 2f, 50f), new UnitFacts("fast", 3f, 10f) };
            List<UnitLegendRow> rows = UnitLegendData.BuildRows(Entries("slow", "mid", "fast"), roster, _ => AnyTint, null);
            CollectionAssert.AreEqual(new[] { 1, 2, 3 }, new[] { rows[0].SpeedPips, rows[1].SpeedPips, rows[2].SpeedPips });
            CollectionAssert.AreEqual(new[] { 3, 2, 1 }, new[] { rows[0].HealthPips, rows[1].HealthPips, rows[2].HealthPips });
        }

        // ---- AC-4: a roster id with no row shows its id and a letter stamp, with a warning --------------------------

        [Test]
        public void BuildRows_RosterIdWithoutEntry_ShowsIdAndLetterAndWarns()
        {
            var warnings = new List<string>();
            var roster = new[] { new UnitFacts("walker", 1.2f, 30f), new UnitFacts("golem", 0.5f, 200f) };
            List<UnitLegendRow> rows = UnitLegendData.BuildRows(Entries("walker"), roster, _ => AnyTint, warnings.Add);

            Assert.AreEqual(2, rows.Count);
            UnitLegendRow golem = rows[1];
            Assert.AreEqual("golem", golem.Name);
            Assert.AreEqual('G', golem.Letter);
            Assert.IsFalse(golem.HasEntry);
            Assert.AreEqual(string.Empty, golem.Description);
            Assert.AreEqual(1, warnings.Count);
            StringAssert.Contains("golem", warnings[0]);
        }

        [Test]
        public void Parse_BrokenJson_WarnsAndReturnsNoEntries()
        {
            var warnings = new List<string>();
            List<UnitLegendEntry> entries = UnitLegendData.Parse("{ \"units\": [ { \"id\": ", warnings.Add);
            Assert.AreEqual(0, entries.Count);
            Assert.AreEqual(1, warnings.Count);
        }

        [Test]
        public void Parse_MissingFile_WarnsAndEveryRowFallsBack()
        {
            var warnings = new List<string>();
            List<UnitLegendEntry> entries = UnitLegendData.Parse(null, warnings.Add);
            List<UnitLegendRow> rows = UnitLegendData.BuildRows(entries, new[] { new UnitFacts("ram", 0.8f, 70f) }, _ => AnyTint,
                warnings.Add);
            Assert.AreEqual("ram", rows[0].Name);
            Assert.AreEqual('R', rows[0].Letter);
            Assert.AreEqual(2, warnings.Count, string.Join(" | ", warnings));
        }

        [Test]
        public void Parse_EntryWithoutIdOrRepeated_IsSkippedWithWarning()
        {
            var warnings = new List<string>();
            List<UnitLegendEntry> entries = UnitLegendData.Parse(
                "{ \"units\": [ { \"name\": \"Nobody\" }, { \"id\": \"walker\", \"name\": \"Walker\" }, { \"id\": \"walker\", \"name\": \"Again\" } ] }",
                warnings.Add);
            Assert.AreEqual(1, entries.Count);
            Assert.AreEqual("Walker", entries[0].Name);
            Assert.AreEqual(2, warnings.Count);
        }

        [Test]
        public void BuildRows_FollowsFileOrder_SkipsIdsNotInRoster_AppendsTheRest()
        {
            var roster = new[] { new UnitFacts("walker", 1f, 1f), new UnitFacts("runner", 2f, 1f), new UnitFacts("brute", 1f, 2f) };
            List<UnitLegendRow> rows = UnitLegendData.BuildRows(Entries("runner", "dragon", "walker"), roster, _ => AnyTint, null);
            CollectionAssert.AreEqual(new[] { "runner", "walker", "brute" }, rows.ConvertAll(r => r.Id));
        }

        [Test]
        public void IndexOf_FindsRowOrMinusOne()
        {
            List<UnitLegendRow> rows = UnitLegendData.BuildRows(Entries("walker", "runner"),
                new[] { new UnitFacts("walker", 1f, 1f), new UnitFacts("runner", 2f, 1f) }, _ => AnyTint, null);
            Assert.AreEqual(1, UnitLegendData.IndexOf(rows, "runner"));
            Assert.AreEqual(-1, UnitLegendData.IndexOf(rows, "archer"));
            Assert.AreEqual(-1, UnitLegendData.IndexOf(rows, null));
        }

        // ---- AC-1: the shipped data lists all seven types, within the spec's lengths ------------------------------

        [Test]
        public void ShippedData_EveryRosterType_HasAFullRowWithinLengths()
        {
            var warnings = new List<string>();
            List<UnitLegendRow> rows = UnitLegendData.BuildRows(ShippedEntries(warnings), RosterFacts(), _ => AnyTint, warnings.Add);

            Assert.AreEqual(UnitRoster.TypeNames.Length, rows.Count);
            Assert.AreEqual(0, warnings.Count, string.Join(" | ", warnings));
            var letters = new HashSet<char>();
            foreach (UnitLegendRow row in rows)
            {
                Assert.IsTrue(row.HasEntry, row.Id);
                Assert.That(row.Name.Length, Is.InRange(1, NameMax), row.Id + " name");
                Assert.That(row.Description.Length, Is.InRange(1, DescriptionMax), row.Id + " description");
                Assert.That(row.Attacks.Length, Is.InRange(1, AttacksMax), row.Id + " attacks");
                Assert.That(row.SpeedPips, Is.InRange(1, 3), row.Id + " speed");
                Assert.That(row.HealthPips, Is.InRange(1, 3), row.Id + " health");
                Assert.IsTrue(letters.Add(row.Letter), row.Id + ": stamp letter " + row.Letter + " is used twice");
            }
        }

        [Test]
        public void ShippedTints_EachStampLetter_ReachesAaNormal()
        {
            // The legend fills each stamp with the unit's board tint (SiegeLookData.json unit_looks; walker: the placeholder,
            // Siege Indigo). Story 058 asked 066 to recheck contrast once the real tints exist.
            SiegeLookSettings look = SiegeLookSettings.Parse(AssetDatabase.LoadAssetAtPath<TextAsset>(LookDataPath).text);
            for (int i = 0; i < UnitRoster.TypeNames.Length; i++)
            {
                string id = UnitRoster.TypeNames[i];
                Color tint = look.TryGetTint(id, out Color board) ? board : ClayUi.Tuning.PlaceholderUnitTints[i];
                Color ink = ClayUi.LetterInk(tint);
                Assert.GreaterOrEqual(ClayUi.ContrastRatio(ink, tint), AaNormal, id + " #" + ColorUtility.ToHtmlStringRGB(tint));
            }
        }

        private static List<UnitLegendEntry> Entries(params string[] ids)
        {
            var entries = new List<UnitLegendEntry>();
            foreach (string id in ids) entries.Add(new UnitLegendEntry(id, char.ToUpperInvariant(id[0]) + id.Substring(1), "", "d", "a", ""));
            return entries;
        }

        private static List<UnitLegendEntry> ShippedEntries(List<string> warnings)
        {
            var text = Resources.Load<TextAsset>(UnitLegendData.ResourcePath);
            Assert.IsNotNull(text, "Assets/Data/UI/Resources/UnitLegend.json");
            return UnitLegendData.Parse(text.text, warnings.Add);
        }

        private static List<UnitFacts> RosterFacts()
        {
            UnitRoster roster = WaveSet.Parse(AssetDatabase.LoadAssetAtPath<TextAsset>(WaveDataPath).text).Units;
            var facts = new List<UnitFacts>();
            foreach (string id in UnitRoster.TypeNames) facts.Add(new UnitFacts(id, roster[id].Speed, roster[id].Health));
            return facts;
        }
    }
}
