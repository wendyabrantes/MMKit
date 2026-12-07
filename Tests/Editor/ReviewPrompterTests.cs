using NUnit.Framework;
using UnityEngine;

namespace MightyMinds.Kit.Tests
{
    /// <summary>When the rating card may appear (MMKitConfig's review policy) and what rating / dismissing records.</summary>
    public class ReviewPrompterTests
    {
        KitTestScope scope;

        [SetUp] public void SetUp() => scope = new KitTestScope();
        [TearDown] public void TearDown() => scope.Dispose();

        static void Complete(int times)
        {
            for (int i = 0; i < times; i++) ReviewPrompter.RegisterCompletion();
        }

        /// <summary>The player rates, then the app is opened again (a new session).</summary>
        void RateAndRelaunch()
        {
            ReviewPrompter.MarkShown();
            ReviewPrompter.RecordRated();
            ReviewPrompter.ResetSession();
        }

        [Test]
        public void NoActivityAndNoPurchase_DoesNotAsk()
        {
            Assert.IsFalse(ReviewPrompter.ShouldPrompt());
        }

        [Test]
        public void FewerCompletionsThanTheMinimum_DoesNotAsk()
        {
            Complete(scope.Config.MinCompletedActivities - 1);
            Assert.IsFalse(ReviewPrompter.ShouldPrompt());
        }

        [Test]
        public void EnoughCompletions_Asks()
        {
            Complete(scope.Config.MinCompletedActivities);
            Assert.IsTrue(ReviewPrompter.ShouldPrompt());
        }

        [Test]
        public void APurchase_AsksBeforeEnoughCompletions()
        {
            scope.Config.HasPurchased = () => true;
            Assert.IsTrue(ReviewPrompter.ShouldPrompt());
        }

        [Test]
        public void NoPurchase_FromHasPurchased_StillNeedsCompletions()
        {
            scope.Config.HasPurchased = () => false;
            Assert.IsFalse(ReviewPrompter.ShouldPrompt());
        }

        [Test]
        public void OnlyOnceASession()
        {
            Complete(3);
            ReviewPrompter.MarkShown();
            Assert.IsFalse(ReviewPrompter.ShouldPrompt(), "a second ask in the same session");

            ReviewPrompter.ResetSession();
            Assert.IsTrue(ReviewPrompter.ShouldPrompt(), "a new session, nothing recorded");
        }

        [Test]
        public void AfterRating_WaitsMinDaysBetweenPrompts()
        {
            Complete(3);
            RateAndRelaunch();

            scope.AdvanceDays(scope.Config.MinDaysBetweenPrompts - 1);
            Assert.IsFalse(ReviewPrompter.ShouldPrompt(), "one day before the spacing ends");

            scope.AdvanceDays(1);
            Assert.IsTrue(ReviewPrompter.ShouldPrompt(), "the spacing has passed");
        }

        [Test]
        public void TheDefaultSpacingIs125Days()
        {
            Assert.AreEqual(125, new MMKitConfig().MinDaysBetweenPrompts);
        }

        [Test]
        public void StopsAfterMaxPrompts()
        {
            Complete(3);
            for (int i = 0; i < scope.Config.MaxPrompts; i++)
            {
                Assert.IsTrue(ReviewPrompter.ShouldPrompt(), $"ask {i + 1}");
                RateAndRelaunch();
                scope.AdvanceDays(scope.Config.MinDaysBetweenPrompts);
            }

            Assert.IsFalse(ReviewPrompter.ShouldPrompt(), "past MaxPrompts");
            scope.AdvanceDays(1000);
            Assert.IsFalse(ReviewPrompter.ShouldPrompt(), "never again");
        }

        [Test]
        public void Rating_CountsOneAsk()
        {
            ReviewPrompter.RecordRated();
            Assert.AreEqual(1, PlayerPrefs.GetInt(ReviewPrompter.PromptCountKey, 0));
        }

        [Test]
        public void Dismissing_UsesNoAsk_AndWaitsMinDaysAfterDismiss()
        {
            Complete(3);
            ReviewPrompter.MarkShown();
            ReviewPrompter.RecordDismissed();
            ReviewPrompter.ResetSession();

            Assert.AreEqual(0, PlayerPrefs.GetInt(ReviewPrompter.PromptCountKey, 0), "a dismiss is not one of the asks");
            Assert.IsFalse(ReviewPrompter.ShouldPrompt(), "same day as the dismiss");

            scope.AdvanceDays(scope.Config.MinDaysAfterDismiss);
            Assert.IsTrue(ReviewPrompter.ShouldPrompt(), "the dismiss wait has passed");
        }

        [Test]
        public void Rating_ClearsAnEarlierDismiss()
        {
            ReviewPrompter.RecordDismissed();
            ReviewPrompter.RecordRated();
            Assert.IsFalse(PlayerPrefs.HasKey(ReviewPrompter.LastDismissKey));
        }

        [Test]
        public void WaitsMinDaysSinceInstall()
        {
            scope.Config.MinDaysSinceInstall = 2;
            ReviewPrompter.MarkFirstLaunch();
            Complete(3);

            scope.AdvanceDays(1);
            Assert.IsFalse(ReviewPrompter.ShouldPrompt(), "day 1");

            scope.AdvanceDays(1);
            Assert.IsTrue(ReviewPrompter.ShouldPrompt(), "day 2");
        }

        [Test]
        public void FirstLaunch_IsOnlyRecordedOnce()
        {
            scope.Config.MinDaysSinceInstall = 2;
            ReviewPrompter.MarkFirstLaunch();
            scope.AdvanceDays(2);
            ReviewPrompter.MarkFirstLaunch();   // a later launch must not move the install date
            Complete(3);

            Assert.IsTrue(ReviewPrompter.ShouldPrompt());
        }

        [TestCase(null, false, ExpectedResult = "pause")]
        [TestCase("", false, ExpectedResult = "pause")]
        [TestCase(null, true, ExpectedResult = "grown_ups_area")]
        [TestCase("settings", false, ExpectedResult = "settings")]
        [TestCase("pause", true, ExpectedResult = "pause")]
        public string Trigger(string trigger, bool gateAlreadyPassed)
            => ReviewPrompter.ResolveTrigger(trigger, gateAlreadyPassed);
    }
}
