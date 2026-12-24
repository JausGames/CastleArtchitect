using CastleArchitect.UI;
using NUnit.Framework;

namespace CastleArchitect.Tests.UI
{
    /// <summary>Story 058 AC-7: the player's UI scale and the 16 px font floor (<see cref="ClayUi.FontPxFor"/>).</summary>
    public class UiScaleTests
    {
        private static readonly float[] ScreenHeights = { 480f, 600f, 720f, 768f, 900f, 1080f, 1440f, 2160f };
        private static readonly float[] UserScales = { 1f, 1.25f, 1.5f };
        private static readonly int[] TextSizes =
        {
            ClayUi.Tuning.SmallPx, ClayUi.Tuning.BodyPx, ClayUi.Tuning.TitlePx, ClayUi.Tuning.HeadingPx, ClayUi.Tuning.DisplayPx
        };

        private float _savedScale;

        [SetUp]
        public void SetUp()
        {
            _savedScale = ClayUi.UserScale;
        }

        [TearDown]
        public void TearDown()
        {
            ClayUi.UserScale = _savedScale;
        }

        [Test]
        public void FontPxFor_EverySizeResolutionAndScale_NeverUnder16()
        {
            foreach (float height in ScreenHeights)
                foreach (float scale in UserScales)
                    foreach (int size in TextSizes)
                        Assert.GreaterOrEqual(ClayUi.FontPxFor(size, height, scale), 16,
                            size + " px at " + height + " high, scale " + scale);
        }

        [Test]
        public void FontPxFor_At1080_ScalesWithUserScale()
        {
            Assert.AreEqual(18, ClayUi.FontPxFor(18, 1080f, 1f));
            Assert.AreEqual(27, ClayUi.FontPxFor(18, 1080f, 1.5f));
            Assert.AreEqual(24, ClayUi.FontPxFor(16, 1080f, 1.5f));
        }

        [Test]
        public void FontPxFor_At720_SmallTextKeepsTheFloor()
        {
            Assert.AreEqual(16, ClayUi.FontPxFor(16, 720f, 1f));
            Assert.AreEqual(16, ClayUi.FontPxFor(18, 720f, 1f));
        }

        [Test]
        public void ScaleFor_UserScale_MultipliesTheScreenScale()
        {
            Assert.AreEqual(1.5f, ClayUi.ScaleFor(1080f, 1.5f), 1e-5f);
            Assert.AreEqual(3f, ClayUi.ScaleFor(2160f, 1.5f), 1e-5f);
            Assert.AreEqual(1.25f, ClayUi.ScaleFor(720f, 1.25f), 1e-5f);
        }

        [Test]
        public void ScaleFor_DefaultScale_MatchesTheOldScale()
        {
            foreach (float height in ScreenHeights)
                Assert.AreEqual(UnityEngine.Mathf.Max(1f, height / 1080f), ClayUi.ScaleFor(height, 1f), 1e-5f);
        }

        [Test]
        public void UserScale_OutsideRange_IsHeldIn1To15()
        {
            ClayUi.UserScale = 2f;
            Assert.AreEqual(1.5f, ClayUi.UserScale, 1e-5f);
            ClayUi.UserScale = 0.5f;
            Assert.AreEqual(1f, ClayUi.UserScale, 1e-5f);
            ClayUi.UserScale = 1.25f;
            Assert.AreEqual(1.25f, ClayUi.UserScale, 1e-5f);
        }

        [Test]
        public void CountValue_EndsOfTheCount_AreExact()
        {
            Assert.AreEqual(0, ClayUi.CountValue(0, 4800, 0f));
            Assert.AreEqual(4800, ClayUi.CountValue(0, 4800, 1f));
            Assert.AreEqual(4800, ClayUi.CountValue(0, 4800, 2f));
        }
    }
}
