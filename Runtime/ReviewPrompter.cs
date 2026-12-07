using System;
using UnityEngine;

namespace MightyMinds.Kit
{
    /// <summary>
    /// Asks for a store rating at a good moment, no more often than the policy in <see cref="MMKitConfig"/>.
    /// Flow: <see cref="RatePromptView"/> (Rate/1 card) -&gt; <see cref="GateView"/> (Rate/2 grown-ups check,
    /// skipped if already in a gated session) -&gt; Apple SKStoreReviewController / Google Play In-App Review.
    /// </summary>
    public static class ReviewPrompter
    {
        const string FirstLaunchKey = "mmkit.rev.first";
        const string CompletedKey   = "mmkit.rev.done";
        const string LastPromptKey  = "mmkit.rev.last";
        const string LastDismissKey = "mmkit.rev.dismiss";
        const string PromptCountKey = "mmkit.rev.count";

        static bool shownThisSession;

        internal static void MarkFirstLaunch()
        {
            shownThisSession = false;
            if (!PlayerPrefs.HasKey(FirstLaunchKey))
                PlayerPrefs.SetString(FirstLaunchKey, DateTime.UtcNow.Ticks.ToString());
        }

        public static void RegisterCompletion()
        {
            PlayerPrefs.SetInt(CompletedKey, PlayerPrefs.GetInt(CompletedKey, 0) + 1);
        }

        public static bool ShouldPrompt()
        {
            if (shownThisSession) return false;
            var c = MMKit.Config;
            if (PlayerPrefs.GetInt(PromptCountKey, 0) >= c.MaxPrompts) return false;
            bool hasActivityOrPurchase = PlayerPrefs.GetInt(CompletedKey, 0) >= c.MinCompletedActivities
                                         || (c.HasPurchased != null && c.HasPurchased());
            if (!hasActivityOrPurchase) return false;
            if (DaysSince(FirstLaunchKey) < c.MinDaysSinceInstall) return false;
            if (PlayerPrefs.HasKey(LastPromptKey) && DaysSince(LastPromptKey) < c.MinDaysBetweenPrompts) return false;
            if (PlayerPrefs.HasKey(LastDismissKey) && DaysSince(LastDismissKey) < c.MinDaysAfterDismiss) return false;
            return true;
        }

        /// <summary>Shows the Rate/1 ask card (and gate) if the policy allows it. Returns true if shown.</summary>
        public static bool MaybePrompt(Action onDone = null) => MaybePrompt(null, onDone);

        /// <summary>Shows the Rate/1 ask card (and gate) with an explicit analytics trigger ("pause", "grown_ups_area").</summary>
        public static bool MaybePrompt(string trigger, Action onDone = null)
        {
            if ((!MMKit.InGatedSession && MMKit.IsOverlayOpen) || !ShouldPrompt()) return false;

            shownThisSession = true;
            bool gateAlreadyPassed = MMKit.InGatedSession;
            string trig = !string.IsNullOrEmpty(trigger) ? trigger : (gateAlreadyPassed ? "grown_ups_area" : "pause");

            void CompleteReviewRequest()
            {
                PlayerPrefs.SetString(LastPromptKey, DateTime.UtcNow.Ticks.ToString());
                PlayerPrefs.SetInt(PromptCountKey, PlayerPrefs.GetInt(PromptCountKey, 0) + 1);
                PlayerPrefs.DeleteKey(LastDismissKey);
                PlayerPrefs.Save();

                KitAnalytics.Track("review_requested", ("trigger", trig));
                RequestReview();
                onDone?.Invoke();
            }

            void RecordDismiss()
            {
                PlayerPrefs.SetString(LastDismissKey, DateTime.UtcNow.Ticks.ToString());
                PlayerPrefs.Save();
                KitAnalytics.Track("review_prompt_dismissed", ("trigger", trig));
                onDone?.Invoke();
            }

            KitAnalytics.Track("review_prompt_shown", ("trigger", trig));
            RatePromptView.Show(
                onRate: () =>
                {
                    if (gateAlreadyPassed || MMKit.InGatedSession)
                    {
                        CompleteReviewRequest();
                    }
                    else
                    {
                        MMKit.RequireGate(
                            CompleteReviewRequest,
                            RecordDismiss,
                            MMKit.T("kit.review.gate_subtitle", "Solve the sum to open the rating."));
                    }
                },
                onDismiss: RecordDismiss);

            return true;
        }

        /// <summary>Native in-app rating dialog on iOS and Android; store review page in Editor / other platforms.</summary>
        internal static void RequestReview()
        {
#if UNITY_IOS && !UNITY_EDITOR
            UnityEngine.iOS.Device.RequestStoreReview();
#elif UNITY_ANDROID && !UNITY_EDITOR
            AndroidInAppReview.Request(OpenStoreReviewPage);
#else
            Debug.Log("[MMKit] Review: requests native in-app rating dialog on device.");
#endif
        }

        internal static void OpenStoreReviewPage()
        {
#if UNITY_IOS && !UNITY_EDITOR
            string id = MMKit.Config.AppleAppId;
            if (string.IsNullOrEmpty(id)) { Debug.LogWarning("[MMKit] AppleAppId not set; cannot open review page."); return; }
            Application.OpenURL($"itms-apps://itunes.apple.com/app/id{id}?action=write-review");
#elif UNITY_ANDROID && !UNITY_EDITOR
            Application.OpenURL($"market://details?id={Application.identifier}");
#else
            Debug.Log("[MMKit] Review: opens the store review page on device.");
#endif
        }

        static double DaysSince(string key)
        {
            if (!long.TryParse(PlayerPrefs.GetString(key, "0"), out long ticks) || ticks <= 0) return 0;
            return (DateTime.UtcNow - new DateTime(ticks, DateTimeKind.Utc)).TotalDays;
        }
    }
}
