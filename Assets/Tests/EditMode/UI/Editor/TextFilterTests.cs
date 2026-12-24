using CastleArchitect.UI;
using NUnit.Framework;

namespace CastleArchitect.Tests.UI
{
    /// <summary>Story 058 AC-5: the text field's character filter (<see cref="ClayUi.FilterText"/>), digits for the seed.</summary>
    public class TextFilterTests
    {
        private const int SeedLength = 9;

        [TestCase('a')]
        [TestCase('Z')]
        [TestCase(' ')]
        [TestCase('-')]
        [TestCase('+')]
        [TestCase('.')]
        [TestCase('\u0663')] // Arabic-Indic three: a digit, but not one the seed reads
        public void FilterAllows_Digits_RefusesNonDigit(char c)
        {
            Assert.IsFalse(ClayUi.FilterAllows(c, ClayTextFilter.Digits));
        }

        [Test]
        public void FilterAllows_Digits_TakesEachDigit()
        {
            for (char c = '0'; c <= '9'; c++) Assert.IsTrue(ClayUi.FilterAllows(c, ClayTextFilter.Digits), c.ToString());
        }

        [Test]
        public void FilterText_LettersSpacesSigns_NeverEnter()
        {
            Assert.AreEqual(string.Empty, ClayUi.FilterText("abc -+ x", ClayTextFilter.Digits, SeedLength));
        }

        [Test]
        public void FilterText_PastedTextWithLetters_KeepsOnlyDigits()
        {
            Assert.AreEqual("12345", ClayUi.FilterText("12ab 3-4+5", ClayTextFilter.Digits, SeedLength));
        }

        [Test]
        public void FilterText_LongerThanMax_IsCutAtMax()
        {
            Assert.AreEqual("123456789", ClayUi.FilterText("1234567890123", ClayTextFilter.Digits, SeedLength));
        }

        [Test]
        public void FilterText_MaxCountsKeptCharactersOnly()
        {
            Assert.AreEqual("123456789", ClayUi.FilterText("1a2b3c4d5e6f7g8h9i0", ClayTextFilter.Digits, SeedLength));
        }

        [Test]
        public void FilterText_NullOrEmpty_GivesEmpty()
        {
            Assert.AreEqual(string.Empty, ClayUi.FilterText(null, ClayTextFilter.Digits, SeedLength));
            Assert.AreEqual(string.Empty, ClayUi.FilterText(string.Empty, ClayTextFilter.Digits, SeedLength));
        }

        [Test]
        public void FilterText_Any_KeepsTextButDropsControlCharacters()
        {
            Assert.AreEqual("Keep 1", ClayUi.FilterText("Keep\n 1\t", ClayTextFilter.Any, 0));
        }
    }
}
