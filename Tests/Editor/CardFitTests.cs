using NUnit.Framework;

namespace MightyMinds.Kit.Tests
{
    /// <summary>KitView.CardScale: the gate and rate cards shrink to fit a short (landscape) screen.</summary>
    public class CardFitTests
    {
        [Test]
        public void ACardThatFits_KeepsItsSize() =>
            Assert.AreEqual(1f, KitView.CardScale(455f, 956f, 60f));

        [Test]
        public void ATallCardInLandscape_ShrinksToLeaveTheMargin()
        {
            float s = KitView.CardScale(455f, 440f, 0f);
            Assert.Less(s, 1f);
            Assert.AreEqual(440f - 2f * KitView.CardMargin, 455f * s, 0.01f);
        }

        [Test]
        public void ASafeAreaInsetLargerThanTheMargin_IsKeptClear() =>
            Assert.AreEqual(440f - 2f * 23f, 455f * KitView.CardScale(455f, 440f, 23f), 0.01f);

        [Test]
        public void BeforeTheFirstLayout_KeepsItsSize() =>
            Assert.AreEqual(1f, KitView.CardScale(0f, 440f, 0f));
    }
}
