using CastleArchitect.UI;
using NUnit.Framework;

namespace CastleArchitect.Tests.UI
{
    /// <summary>Story 058 AC-6: the cost label's text and marks per variant (<see cref="ClayUi.CostText"/>).</summary>
    public class CostLabelTests
    {
        private static readonly CostWords Words = new CostWords("+{0} refund", "free", "no refund (faced a wave)");

        [Test]
        public void CostText_Price_WritesTheAmount()
        {
            Assert.AreEqual("40", ClayUi.CostText(CostKind.Price, 40, Words));
        }

        [Test]
        public void CostText_Refund_UsesTheCallersFormat()
        {
            Assert.AreEqual("+20 refund", ClayUi.CostText(CostKind.Refund, 20, Words));
        }

        [Test]
        public void CostText_Free_WritesTheCallersWord()
        {
            Assert.AreEqual("free", ClayUi.CostText(CostKind.Free, 0, Words));
        }

        [Test]
        public void CostText_NoRefund_WritesTheCallersWords()
        {
            Assert.AreEqual("no refund (faced a wave)", ClayUi.CostText(CostKind.NoRefund, 15, Words));
        }

        [Test]
        public void CostText_Unaffordable_StillWritesTheAmount()
        {
            Assert.AreEqual("120", ClayUi.CostText(CostKind.Unaffordable, 120, Words));
        }

        [Test]
        public void CostRefused_OnlyUnaffordable_CarriesTheRefusedX()
        {
            Assert.IsTrue(ClayUi.CostRefused(CostKind.Unaffordable));
            Assert.IsFalse(ClayUi.CostRefused(CostKind.Price));
            Assert.IsFalse(ClayUi.CostRefused(CostKind.Refund));
            Assert.IsFalse(ClayUi.CostRefused(CostKind.Free));
            Assert.IsFalse(ClayUi.CostRefused(CostKind.NoRefund));
        }

        [Test]
        public void CostCoinFill_Unaffordable_IsInvalidGrey()
        {
            Assert.AreEqual(ClayUi.Tuning.InvalidGrey, ClayUi.CostCoinFill(CostKind.Unaffordable));
            Assert.AreEqual(ClayUi.Tuning.PanelShade, ClayUi.CostCoinFill(CostKind.Price));
        }

        [Test]
        public void CostText_OtherWords_NoEnglishOfItsOwn()
        {
            var words = new CostWords("{0} zurück", "gratis", "keine Erstattung");

            Assert.AreEqual("20 zurück", ClayUi.CostText(CostKind.Refund, 20, words));
            Assert.AreEqual("gratis", ClayUi.CostText(CostKind.Free, 0, words));
            Assert.AreEqual("keine Erstattung", ClayUi.CostText(CostKind.NoRefund, 0, words));
        }
    }
}
