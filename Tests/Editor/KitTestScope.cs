using System;
using System.Collections.Generic;
using UnityEngine;

namespace MightyMinds.Kit.Tests
{
    /// <summary>
    /// Saves the kit's static state and the review PlayerPrefs before a test and puts them back after it, so tests
    /// never touch the editor's own play data or analytics (the test config has no AnalyticsKey: events are only logged).
    /// </summary>
    internal sealed class KitTestScope : IDisposable
    {
        static readonly string[] StringKeys = { ReviewPrompter.FirstLaunchKey, ReviewPrompter.LastPromptKey, ReviewPrompter.LastDismissKey };
        static readonly string[] IntKeys = { ReviewPrompter.CompletedKey, ReviewPrompter.PromptCountKey };

        readonly MMKitConfig config;
        readonly bool inGatedSession;
        readonly Func<DateTime> clock;
        readonly Dictionary<string, string> strings = new Dictionary<string, string>();
        readonly Dictionary<string, int> ints = new Dictionary<string, int>();

        public DateTime Now;

        public KitTestScope()
        {
            config = MMKit.Config;
            inGatedSession = MMKit.InGatedSession;
            clock = ReviewPrompter.Clock;
            foreach (var k in StringKeys) if (PlayerPrefs.HasKey(k)) strings[k] = PlayerPrefs.GetString(k);
            foreach (var k in IntKeys) if (PlayerPrefs.HasKey(k)) ints[k] = PlayerPrefs.GetInt(k);

            ClearReviewPrefs();
            MMKit.Config = new MMKitConfig { AppName = "MMKit Tests" };
            MMKit.InGatedSession = false;
            Now = new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);
            ReviewPrompter.Clock = () => Now;
            ReviewPrompter.ResetSession();
        }

        public MMKitConfig Config => MMKit.Config;

        public void AdvanceDays(double days) => Now = Now.AddDays(days);

        public void Dispose()
        {
            ClearReviewPrefs();
            foreach (var kv in strings) PlayerPrefs.SetString(kv.Key, kv.Value);
            foreach (var kv in ints) PlayerPrefs.SetInt(kv.Key, kv.Value);
            PlayerPrefs.Save();
            MMKit.Config = config;
            MMKit.InGatedSession = inGatedSession;
            ReviewPrompter.Clock = clock;
            ReviewPrompter.ResetSession();
        }

        static void ClearReviewPrefs()
        {
            foreach (var k in StringKeys) PlayerPrefs.DeleteKey(k);
            foreach (var k in IntKeys) PlayerPrefs.DeleteKey(k);
        }
    }
}
