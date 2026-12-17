using System;
using TMPro;
using UnityEngine;

namespace MightyMinds.Kit
{
    /// <summary>One card on the About page ("Built for little hands" ...).</summary>
    public sealed class AboutFeature
    {
        public string Title;
        public string Description;
        /// <summary>Resources path of a small white icon drawn on a coloured tile, e.g. "MMKit/Settings/hand".</summary>
        public string IconResource;
        /// <summary>Colour of the icon tile. Left unset, the cards cycle teal, yellow and pink.</summary>
        public Color TileColor;
    }

    /// <summary>One question and answer on the FAQ page.</summary>
    public sealed class FaqItem
    {
        public string Question;
        public string Answer;
        /// <summary>Only shown when the app sells something (<see cref="MMKitConfig.RestorePurchases"/> is set).</summary>
        public bool AboutPurchases;
    }

    /// <summary>
    /// One-time setup for the kit. Fill in what the game needs and pass it to
    /// <see cref="MMKit.Initialize"/> at startup.
    /// </summary>
    public sealed class MMKitConfig
    {
        // ── About / links ─────────────────────────────────────────────────────
        public string AppName        = null;                 // defaults to Application.productName
        public string Tagline        = null;
        public string CompanyName    = "Mighty Minds";
        /// <summary>Shown in the About page footer as "© LegalName". Null falls back to CompanyName.</summary>
        public string LegalName      = "Mighty Minds Games Ltd";
        public string AppleAppId     = null;                 // numeric App Store id, e.g. "1234567890"
        public string WebsiteUrl     = null;
        public string PrivacyPolicyUrl = null;
        public string TermsUrl       = null;
        public string SupportEmail   = null;
        /// <summary>Art shown on the About page's light-blue hero tile. Null uses the kit's rainbow monster.</summary>
        public Sprite Logo           = null;
        /// <summary>Settings screen copy; null uses the Mighty Minds defaults.</summary>
        public string AboutIntro     = null;
        public string AboutDescription = null;
        public AboutFeature[] AboutFeatures = null;
        /// <summary>
        /// FAQ page entries; null uses generic defaults. To change only some answers (e.g. how the app is paid for),
        /// start from <see cref="MMKit.DefaultFaqItems"/> and edit those entries. A row's translations are keyed by its
        /// position (kit.faq.q1, kit.faq.a1 ...): the kit's own only apply while the English is unchanged, so give
        /// edited text its translations through <see cref="Localize"/>.
        /// </summary>
        public FaqItem[] FaqItems = null;
        /// <summary>"More Q&As" link on the FAQ page; null falls back to WebsiteUrl (button hidden if both are empty).</summary>
        public string FaqUrl = null;

        // ── Behaviour ─────────────────────────────────────────────────────────
        /// <summary>Require the parental gate before the settings panel opens.</summary>
        public bool GateSettings     = true;
        /// <summary>Show the "Redeem code" button (Apple offer codes / Google Play promo codes).</summary>
        public bool ShowRedeemCode   = true;
        /// <summary>When set, a "Restore purchases" button is shown and calls this.</summary>
        public Action RestorePurchases = null;
        /// <summary>Called with (key, englishFallback); return the localised string or null to use the fallback.</summary>
        public Func<string, string, string> Localize = null;
        /// <summary>
        /// Language for the kit's built-in translations: any of the 33 Mighty Minds languages as Apple names them
        /// ("fr", "fr-CA", "zh-Hant" ...). Others fall back to their base language ("pt-PT" → "pt"), then English.
        /// Null = the device language. <see cref="Localize"/> still wins when it returns a string.
        /// </summary>
        public string Language = null;

        // ── Analytics (optional) ──────────────────────────────────────────────
        /// <summary>PostHog project API key (starts with "phc_"). Null or empty = analytics off.</summary>
        public string AnalyticsKey  = null;
        /// <summary>PostHog ingestion host: https://eu.i.posthog.com (EU) or https://us.i.posthog.com (US).</summary>
        public string AnalyticsHost = "https://eu.i.posthog.com";
        /// <summary>When true, PostHog may work out the player's country from the IP address (the IP is not stored if
        /// "Discard client IP data" is on in the project). Mention it in the privacy policy. Default: off.</summary>
        public bool AnalyticsCountry = false;
        /// <summary>Send unhandled exceptions and Debug.LogError to PostHog error tracking (once each, capped per session).</summary>
        public bool AnalyticsErrors = true;
        /// <summary>Overrides the automatic "environment" tag (editor / development / testflight / production).</summary>
        public string AnalyticsEnvironment = null;
        /// <summary>How long one random install id is kept before a new one replaces it, so events from the same install can
        /// be counted together (players per game, return visits) without building a long-term profile. The id is made by
        /// the app, stored only on the device and removed on uninstall; it is never a device or advertising id.
        /// 0 = a new id every app launch (nothing links one launch to the next).
        /// <see cref="AnalyticsIdForever"/> = one id for the life of the install, never replaced.</summary>
        public int AnalyticsIdDays = 0;
        /// <summary>Use as <see cref="AnalyticsIdDays"/> to keep one install id until the app is uninstalled.</summary>
        public const int AnalyticsIdForever = int.MaxValue;
        /// <summary>Tells analytics whether a game id is in the free set, so events carry a "free" flag.</summary>
        public Func<string, bool> IsGameFree = null;

        // ── Review prompt policy ──────────────────────────────────────────────
        public int MinCompletedActivities = 3;
        public int MinDaysSinceInstall    = 0;
        public int MinDaysBetweenPrompts  = 125;
        public int MinDaysAfterDismiss    = 1;
        public int MaxPrompts             = 3;
        /// <summary>True when the player has bought something, making them eligible for a rating ask even before <see cref="MinCompletedActivities"/>.</summary>
        public Func<bool> HasPurchased    = null;

        // ── Voice ─────────────────────────────────────────────────────────────
        /// <summary>
        /// A small child can't read the gate, so it says "Ask a grown-up to help!" when it opens, again after a wrong
        /// answer, and after ~8 s without a tap (4 times at most). It has its own audio source, so it plays with the
        /// game's music off; the iPhone's silent switch mutes it.
        /// The kit ships the line in 33 languages (Resources/MMKit/Voice/gate_grownup_&lt;locale&gt;.mp3, made with
        /// Tools~/voice) and picks the clip for <see cref="VoiceLanguage"/>, then its base language, then English.
        /// </summary>
        public bool GateVoiceEnabled = true;
        /// <summary>
        /// The app's full locale code for the voice line ("hr", "es-MX", "zh-Hant", …). <see cref="Language"/> only
        /// covers the kit's text translations, so it can't name these. Null = <see cref="Language"/>, else the device language.
        /// </summary>
        public string VoiceLanguage = null;
        /// <summary>Optional: the app's own clip instead of the kit's. Returning null means no voice.</summary>
        public Func<AudioClip> GateVoice = null;

        // ── Look ──────────────────────────────────────────────────────────────
        public TMP_FontAsset Font = null;                    // null = bundled Nunito
        /// <summary>Chunky display typeface for card headlines and 3D primary buttons (e.g. Luckiest Guy). Null falls back to <see cref="Font"/> / Nunito.</summary>
        public TMP_FontAsset DisplayFont = null;
        /// <summary>
        /// Lays kit screens out right to left and shapes Arabic / Hebrew labels. The kit does this by itself when its
        /// language is ar or he; set it for other cases (e.g. a custom <see cref="Localize"/> in a right-to-left language).
        /// </summary>
        public bool IsRightToLeft = false;
        /// <summary>
        /// Hindi in the app's own words that the kit draws (a FAQ answer from <see cref="Localize"/>, say): TextMeshPro
        /// cannot shape Devanagari, so each word comes shaped ahead of time, as glyphs of <see cref="HindiFont"/> /
        /// <see cref="HindiBoldFont"/>. Build all three with MMKit's Tools~/subset_kit_fonts.py functions, with codes
        /// from U+F000 (the kit's own shaped glyphs use U+E000-EFFF). The app's words win over the kit's;
        /// <see cref="DevanagariText"/> shapes the app's own labels the same way. Null = the kit's Hindi only.
        /// </summary>
        public System.Collections.Generic.IReadOnlyDictionary<string, string> HindiWords = null;
        /// <summary>The font holding <see cref="HindiWords"/>' glyphs, for normal text (behind the kit's Hindi font).</summary>
        public UnityEngine.Font HindiFont = null;
        /// <summary>The same for bold text. Null = <see cref="HindiFont"/>.</summary>
        public UnityEngine.Font HindiBoldFont = null;
        // Gate defaults follow the Mighty Minds puzzle game; the parent area uses Primary / Positive.
        public Color Primary   = new Color32(0x4A, 0x96, 0xFF, 255);   // blue: sidebar, links, toggle
        public Color Accent    = new Color32(0xA4, 0x5E, 0xE5, 255);   // purple
        public Color Secondary = new Color32(0xDF, 0x6B, 0xD5, 255);   // pink
        public Color Positive  = new Color32(0x5F, 0xDD, 0x66, 255);   // green banners, gate success
        public Color Muted     = new Color32(0x63, 0x6E, 0x72, 255);   // grey text
        public Color CardColor = Color.white;
        public Color TextColor = new Color32(0x2D, 0x34, 0x36, 255);
        public Sprite SettingsIcon = null;                   // null = bundled icon
        public Sprite BackButton   = null;                   // null = drawn yellow circle; set to the game's own back button art
        public int   SortingOrder = 32000;
    }

    /// <summary>Entry point for the kit. All members are safe to call from any scene.</summary>
    public static class MMKit
    {
        public static MMKitConfig Config { get; internal set; } = new MMKitConfig();

        /// <summary>True while a gated area (settings / about) is open, so nested actions skip a second gate.</summary>
        internal static bool InGatedSession;

        /// <summary>
        /// A fresh copy of the kit's default FAQ: 1 one-off payment or subscription, 2 restoring purchases,
        /// 3 internet connection, 4 ads. Change an entry and pass the array as <see cref="MMKitConfig.FaqItems"/>.
        /// </summary>
        public static FaqItem[] DefaultFaqItems() => SettingsView.DefaultFaq();

        public static void Initialize(MMKitConfig config)
        {
            KitView.OpenCount = 0;
            Config = config ?? new MMKitConfig();
            if (string.IsNullOrEmpty(Config.AppName)) Config.AppName = Application.productName;
            ReviewPrompter.MarkFirstLaunch();
            KitAnalytics.Initialize();
        }

        /// <summary>True while a kit overlay (gate, settings, rating prompt) is on screen. Games that read the pointer directly
        /// (instead of through uGUI) should ignore input while this is true.</summary>
        public static bool IsOverlayOpen => KitView.OpenCount > 0;

        /// <summary>True when the text contains Hebrew or Arabic letters, so it should be drawn right to left.</summary>
        public static bool IsRightToLeftText(string text) => KitUI.HasRightToLeftText(text);

        /// <summary>A copy of the font's material without outline, underlay or dilation, for plain text in
        /// game-built screens that match the kit's look. Null when the font's material is already plain.</summary>
        public static Material PlainFontMaterial(TMP_FontAsset font) => KitUI.PlainMaterial(font);

        /// <summary>Dismisses any open kit overlays (e.g. when a redeemed pack celebration takes over).</summary>
        public static void CloseOverlays()
        {
            foreach (var v in UnityEngine.Object.FindObjectsByType<KitView>(FindObjectsSortMode.None))
                if (v != null) v.Close();
        }

        /// <summary>True when a screen position is over kit UI (an open overlay or the settings button).</summary>
        public static bool IsOverKitUi(Vector2 screenPosition)
        {
            if (IsOverlayOpen) return true;
            var es = UnityEngine.EventSystems.EventSystem.current;
            if (es == null) return false;

            var data = new UnityEngine.EventSystems.PointerEventData(es) { position = screenPosition };
            var hits = new System.Collections.Generic.List<UnityEngine.EventSystems.RaycastResult>();
            es.RaycastAll(data, hits);
            foreach (var hit in hits)
                if (hit.gameObject != null && hit.gameObject.transform.root.name.StartsWith("MMKit_"))
                    return true;
            return false;
        }

        /// <summary>Run <paramref name="onPass"/> once a grown-up solves the gate.</summary>
        public static void RequireGate(Action onPass, Action onCancel = null, string title = null)
        {
            if (KitView.OpenCount > 0) return;   // one overlay at a time (ignores repeated taps)
            GateView.Show(title, onPass, onCancel);
        }

        /// <summary>Open the settings panel (behind the parental gate unless disabled in the config).</summary>
        public static void ShowSettings()
        {
            if (Config.GateSettings) RequireGate(SettingsView.Show);
            else SettingsView.Show();
        }

        /// <summary>Open the settings / about screen (behind the parental gate).</summary>
        public static void ShowAbout() => Gated(SettingsView.Show);

        /// <summary>Send the player to the store's "write a review" page (gated).</summary>
        public static void RateApp() => RateApp("settings");

        /// <summary>Send the player to the store's "write a review" page with an analytics trigger tag (gated).</summary>
        public static void RateApp(string trigger) => Gated(
            () => { KitAnalytics.Track("rate_us_tapped", ("trigger", string.IsNullOrEmpty(trigger) ? "settings" : trigger)); ReviewPrompter.OpenStoreReviewPage(); },
            T("kit.review.gate_subtitle", "Solve the sum to open the rating."));

        /// <summary>Raised whenever the store code-redemption flow is opened so IAP managers can re-fetch purchases on return.</summary>
        public static event Action CodeRedemptionOpened;

        /// <summary>
        /// True when the gate starts saying "Ask a grown-up to help!", false when it stops (clip ended, gate closed).
        /// The kit doesn't own the game's music, so turn it down here to make the line easier to hear.
        /// </summary>
        public static event Action<bool> GateVoiceSpeaking;

        internal static void RaiseGateVoiceSpeaking(bool speaking)
        {
            try { GateVoiceSpeaking?.Invoke(speaking); }
            catch (Exception e) { Debug.LogWarning($"[MMKit] GateVoiceSpeaking handler failed: {e.Message}"); }
        }

        /// <summary>Open the Apple offer-code sheet / Google Play promo redemption page (gated).</summary>
        public static void RedeemCode() => Gated(
            RedeemCodeUngated,
            T("kit.redeem.gate_subtitle", "Solve the sum to redeem your code."));

        /// <summary>Open the store code-redemption flow directly when the caller has already passed a parental gate.</summary>
        public static void RedeemCodeUngated()
        {
            KitAnalytics.Track("redeem_code_tapped");
            CodeRedemptionOpened?.Invoke();
            CodeRedemption.Open();
        }

        /// <summary>Localize a kit string key using the configured Localize callback or built-in KitStrings.</summary>
        public static string Translate(string key, string fallback) => T(key, fallback);

        /// <summary>Open an external link (gated).</summary>
        public static void OpenUrl(string url)
        {
            if (string.IsNullOrEmpty(url)) return;
            Gated(() => Application.OpenURL(url));
        }

        internal static void Gated(Action action, string gateSubtitle = null)
        {
            if (InGatedSession) action(); else RequireGate(action, null, gateSubtitle);
        }

        internal static string T(string key, string fallback)
        {
            string s = Config.Localize?.Invoke(key, fallback);
            if (string.IsNullOrEmpty(s)) s = KitStrings.Get(key, fallback);
            return string.IsNullOrEmpty(s) ? fallback : s;
        }
    }
}
