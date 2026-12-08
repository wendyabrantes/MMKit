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
        internal const string FirstLaunchKey = "mmkit.rev.first";
        internal const string CompletedKey   = "mmkit.rev.done";
        internal const string LastPromptKey  = "mmkit.rev.last";
        internal const string LastDismissKey = "mmkit.rev.dismiss";
        internal const string PromptCountKey = "mmkit.rev.count";

        static bool shownThisSession;

        /// <summary>The current UTC time. Tests replace it to move days forward.</summary>
        internal static Func<DateTime> Clock = () => DateTime.UtcNow;

        /// <summary>Forgets that a prompt was shown in this session (a new launch, or a test).</summary>
        internal static void ResetSession() => shownThisSession = false;

        /// <summary>One ask per session: set when the card is shown.</summary>
        internal static void MarkShown() => shownThisSession = true;

        internal static void MarkFirstLaunch()
        {
            shownThisSession = false;
            if (!PlayerPrefs.HasKey(FirstLaunchKey))
                PlayerPrefs.SetString(FirstLaunchKey, Clock().Ticks.ToString());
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

            MarkShown();
            bool gateAlreadyPassed = MMKit.InGatedSession;
            string trig = ResolveTrigger(trigger, gateAlreadyPassed);

            void CompleteReviewRequest()
            {
                RecordRated();
                KitAnalytics.Track("review_requested", ("trigger", trig));
                RequestReview();
                onDone?.Invoke();
            }

            void RecordDismiss()
            {
                RecordDismissed();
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

        /// <summary>
        /// Debug: shows the card now, ignoring every limit, and records nothing (no limits, no analytics).
        /// Rate us goes through the gate to the review request, as for real.
        /// </summary>
        public static void DebugShowPrompt()
        {
            if (MMKit.IsOverlayOpen) return;
            RatePromptView.Show(
                onRate: () => MMKit.RequireGate(RequestReview, null,
                    MMKit.T("kit.review.gate_subtitle", "Solve the sum to open the rating.")),
                onDismiss: null);
        }

        /// <summary>Debug: forgets every ask, rating and dismissal, as on a fresh install (the first launch is now).</summary>
        public static void DebugResetLimits()
        {
            foreach (var key in new[] { FirstLaunchKey, CompletedKey, LastPromptKey, LastDismissKey, PromptCountKey })
                PlayerPrefs.DeleteKey(key);
            PlayerPrefs.Save();
            ResetSession();
            MarkFirstLaunch();
        }

        /// <summary>The analytics trigger: the caller's, else "grown_ups_area" past the gate, else "pause".</summary>
        internal static string ResolveTrigger(string trigger, bool gateAlreadyPassed)
            => !string.IsNullOrEmpty(trigger) ? trigger : (gateAlreadyPassed ? "grown_ups_area" : "pause");

        /// <summary>A grown-up chose to rate: counts as one of <see cref="MMKitConfig.MaxPrompts"/> and starts the spacing.</summary>
        internal static void RecordRated()
        {
            PlayerPrefs.SetString(LastPromptKey, Clock().Ticks.ToString());
            PlayerPrefs.SetInt(PromptCountKey, PlayerPrefs.GetInt(PromptCountKey, 0) + 1);
            PlayerPrefs.DeleteKey(LastDismissKey);
            PlayerPrefs.Save();
        }

        /// <summary>"Not now" or a cancelled gate (often a child): waits <see cref="MMKitConfig.MinDaysAfterDismiss"/>, uses no ask.</summary>
        internal static void RecordDismissed()
        {
            PlayerPrefs.SetString(LastDismissKey, Clock().Ticks.ToString());
            PlayerPrefs.Save();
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
            return (Clock() - new DateTime(ticks, DateTimeKind.Utc)).TotalDays;
        }
    }
}
