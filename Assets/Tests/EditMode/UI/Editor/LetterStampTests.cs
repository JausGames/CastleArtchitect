using CastleArchitect.UI;
using NUnit.Framework;
using UnityEngine;

namespace CastleArchitect.Tests.UI
{
    /// <summary>Story 058 AC-8: the letter stamp's ink reaches AA contrast on the unit tints (<see cref="ClayUi.LetterInk"/>).</summary>
    public class LetterStampTests
    {
        // WCAG 2 AA: 4.5:1 for normal text, 3:1 for large text (24 px, or 18.66 px bold and up).
        private const float AaNormal = 4.5f;
        private const float AaLarge = 3f;

        [Test]
        public void LetterInk_EachPlaceholderUnitTint_ReachesAaNormal()
        {
            Color[] tints = ClayUi.Tuning.PlaceholderUnitTints;
            Assert.AreEqual(7, tints.Length, "seven unit types");
            foreach (Color tint in tints)
            {
                Color ink = ClayUi.LetterInk(tint);
                Assert.GreaterOrEqual(ClayUi.ContrastRatio(ink, tint), AaNormal, "#" + ColorUtility.ToHtmlStringRGB(tint));
            }
        }

        [Test]
        public void LetterInk_AnyTint_ReachesAaLarge()
        {
            for (int r = 0; r <= 255; r += 15)
                for (int g = 0; g <= 255; g += 15)
                    for (int b = 0; b <= 255; b += 15)
                    {
                        var tint = new Color(r / 255f, g / 255f, b / 255f);
                        Assert.GreaterOrEqual(ClayUi.ContrastRatio(ClayUi.LetterInk(tint), tint), AaLarge,
                            "#" + ColorUtility.ToHtmlStringRGB(tint));
                    }
        }

        [Test]
        public void LetterInk_LightTint_IsKilnInk()
        {
            Assert.AreEqual(ClayUi.Tuning.KilnInk, ClayUi.LetterInk(ClayUi.Tuning.GlazeCream));
        }

        [Test]
        public void LetterInk_DarkTint_IsChalk()
        {
            Assert.AreEqual(ClayUi.Tuning.Chalk, ClayUi.LetterInk(ClayUi.Tuning.SiegeIndigo));
        }

        [Test]
        public void ContrastRatio_BlackOnWhite_Is21()
        {
            Assert.AreEqual(21f, ClayUi.ContrastRatio(Color.black, Color.white), 1e-3f);
            Assert.AreEqual(1f, ClayUi.ContrastRatio(Color.white, Color.white), 1e-3f);
        }
    }
}
