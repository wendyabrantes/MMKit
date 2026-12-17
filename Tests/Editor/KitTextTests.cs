using NUnit.Framework;

namespace MightyMinds.Kit.Tests
{
    /// <summary>
    /// Where kit text comes from (the game's Localize, then KitStrings, then the English in code) and when it is
    /// drawn right to left.
    /// </summary>
    public class KitTextTests
    {
        KitTestScope scope;

        [SetUp] public void SetUp() => scope = new KitTestScope();
        [TearDown] public void TearDown() => scope.Dispose();

        [Test]
        public void TheGamesLocalize_Wins()
        {
            scope.Config.Language = "fr";
            scope.Config.Localize = (key, english) => key == "kit.gate.title" ? "From the game" : null;
            Assert.AreEqual("From the game", MMKit.T("kit.gate.title", "Grown-ups only"));
        }

        [Test]
        public void LocalizeReturningNull_FallsBackToKitStrings()
        {
            scope.Config.Language = "fr";
            scope.Config.Localize = (key, english) => null;
            Assert.AreEqual("Pour les grands", MMKit.T("kit.gate.title", "Grown-ups only"));
        }

        [Test]
        public void LocalizeReturningEmpty_FallsBackToKitStrings()
        {
            scope.Config.Language = "fr";
            scope.Config.Localize = (key, english) => "";
            Assert.AreEqual("Pour les grands", MMKit.T("kit.gate.title", "Grown-ups only"));
        }

        [Test]
        public void ALanguageWithoutKitStrings_ShowsEnglish()
        {
            scope.Config.Language = "sw";   // Swahili: not one of the 33
            Assert.AreEqual("Grown-ups only", MMKit.T("kit.gate.title", "Grown-ups only"));
        }

        [Test]
        public void TheKit_HasThe33GameLanguages()
        {
            Assert.AreEqual(33, KitStrings.Languages.Length);
            CollectionAssert.AllItemsAreUnique(KitStrings.Languages);
        }

        [Test]
        public void ALanguageFromToddlerPuzzles_IsTranslated()
        {
            scope.Config.Language = "zh-Hant";
            Assert.AreEqual("僅限家長", MMKit.T("kit.gate.title", "Grown-ups only"));
            scope.Config.Language = "ar";
            Assert.AreEqual("للكبار فقط", MMKit.T("kit.gate.title", "Grown-ups only"));
        }

        [Test]
        public void ARegionTheKitDoesNotHave_UsesItsBaseLanguage()
        {
            scope.Config.Language = "fr-BE";
            Assert.AreEqual("Pour les grands", MMKit.T("kit.gate.title", "Grown-ups only"));
        }

        [TestCase("fr", ExpectedResult = "fr")]
        [TestCase("fr-CA", ExpectedResult = "fr-CA")]
        [TestCase("fr_CA", ExpectedResult = "fr-CA")]
        [TestCase("FR-ca", ExpectedResult = "fr-CA")]
        [TestCase("fr-BE", ExpectedResult = "fr")]
        [TestCase("pt-BR", ExpectedResult = "pt")]
        [TestCase("es-MX", ExpectedResult = "es-MX")]
        [TestCase("es-419", ExpectedResult = "es")]
        [TestCase("zh-Hans", ExpectedResult = "zh-Hans")]
        [TestCase("zh-Hant", ExpectedResult = "zh-Hant")]
        [TestCase("zh-Hant-HK", ExpectedResult = "zh-Hant")]
        [TestCase("zh-TW", ExpectedResult = "zh-Hant")]
        [TestCase("zh-CN", ExpectedResult = "zh-Hans")]
        [TestCase("zh", ExpectedResult = "zh-Hans")]
        [TestCase("nb", ExpectedResult = "no")]
        [TestCase("nb-NO", ExpectedResult = "no")]
        [TestCase("iw", ExpectedResult = "he")]
        [TestCase("in", ExpectedResult = "id")]
        [TestCase("ms-MY", ExpectedResult = "ms")]
        [TestCase("sw", ExpectedResult = "en")]
        [TestCase("", ExpectedResult = "en")]
        [TestCase(null, ExpectedResult = "en")]
        public string Resolve_PicksAKitLanguage(string tag) => KitStrings.Resolve(tag);

        [TestCase("ar", ExpectedResult = true)]
        [TestCase("he", ExpectedResult = true)]
        [TestCase("fr", ExpectedResult = false)]
        [TestCase("en", ExpectedResult = false)]
        public bool RightToLeftLayout_FollowsTheKitLanguage(string lang)
        {
            scope.Config.Language = lang;
            scope.Config.IsRightToLeft = false;
            return KitUI.RightToLeftLayout;
        }

        [Test]
        public void RightToLeftLayout_CanStillBeSetByTheApp()
        {
            scope.Config.Language = "en";
            scope.Config.IsRightToLeft = true;
            Assert.IsTrue(KitUI.RightToLeftLayout);
        }

        [Test]
        public void EnglishThatChanged_IsNotTranslatedWithAStaleString()
        {
            scope.Config.Language = "fr";
            Assert.AreEqual("New wording", MMKit.T("kit.gate.title", "New wording"));
        }

        [Test]
        public void AnUnknownKey_ShowsItsEnglish()
        {
            scope.Config.Language = "fr";
            Assert.AreEqual("Hello", MMKit.T("kit.does_not_exist", "Hello"));
        }

        [Test]
        public void EveryKitLanguage_TranslatesEveryKey()
        {
            foreach (var lang in KitStrings.Languages)
            {
                if (lang == "en") continue;
                scope.Config.Language = lang;
                foreach (var kv in KitStrings.English)
                    Assert.IsFalse(string.IsNullOrEmpty(KitStrings.Get(kv.Key, kv.Value)), $"{lang} is missing {kv.Key}");
            }
        }

        [Test]
        public void Translations_KeepTheirPlaceholders()
        {
            foreach (var lang in KitStrings.Languages)
            {
                if (lang == "en") continue;
                scope.Config.Language = lang;
                foreach (var kv in KitStrings.English)
                {
                    if (!kv.Value.Contains("{0}")) continue;
                    StringAssert.Contains("{0}", KitStrings.Get(kv.Key, kv.Value), $"{lang} {kv.Key}");
                }
            }
        }

        [TestCase("Grown-ups only", ExpectedResult = false)]
        [TestCase("23 + 7 =", ExpectedResult = false)]
        [TestCase("保護者の方へ", ExpectedResult = false)]
        [TestCase("للكبار فقط", ExpectedResult = true)]
        [TestCase("למבוגרים בלבד", ExpectedResult = true)]
        [TestCase("Rate us · قيّمنا", ExpectedResult = true)]
        [TestCase("", ExpectedResult = false)]
        [TestCase(null, ExpectedResult = false)]
        public bool RightToLeft_OnlyForArabicOrHebrewText(string text) => MMKit.IsRightToLeftText(text);

        // TextMeshPro does no Arabic shaping: RightToLeftText swaps letters for their joined forms, keeps Latin runs
        // readable under the right-to-left layout, and mirrors brackets.
        [TestCase("Back", ExpectedResult = "Back")]                                                   // not right to left: untouched
        [TestCase("\u0631\u062C\u0648\u0639", ExpectedResult = "\uFEAD\uFE9F\uFEEE\uFEC9")]           // رجوع: ر isolated, ج initial, و final, ع isolated
        [TestCase("\u0644\u0627", ExpectedResult = "\uFEFB")]                                         // لا ligature
        [TestCase("\u0633\u0644\u0627\u0645", ExpectedResult = "\uFEB3\uFEFC\uFEE1")]                 // سلام: final lam-alef
        [TestCase("\u0642\u064A\u0651\u0645\u0646\u0627", ExpectedResult = "\uFED7\uFEF4\u0651\uFEE4\uFEE8\uFE8E")] // قيّمنا: the shadda does not break joining
        [TestCase("\u0627\u0641\u062A\u062D App Store", ExpectedResult = "\uFE8D\uFED3\uFE98\uFEA2 erotS ppA")]      // Latin run reversed back
        [TestCase("<b>\u0644\u0627</b>", ExpectedResult = "<b>\uFEFB</b>")]                         // tags kept
        [TestCase("(\u0646\u0639\u0645)", ExpectedResult = ")\uFEE7\uFECC\uFEE2(")]                   // brackets mirrored
        [TestCase("\u05D2\u05D9\u05DC 2-4", ExpectedResult = "\u05D2\u05D9\u05DC 4-2")]               // Hebrew: no shaping, numbers kept readable
        [TestCase("\u05D7\u05E1\u05DB\u05D5 40%", ExpectedResult = "\u05D7\u05E1\u05DB\u05D5 %04")]     // the percent sign stays with its number: 40%
        [TestCase("\u05E8\u05E7 \u20AC2,99", ExpectedResult = "\u05E8\u05E7 99,2\u20AC")]              // a currency sign before it: €2,99
        [TestCase("\u05E8\u05E7 2,99\u20AC!", ExpectedResult = "\u05E8\u05E7 \u20AC99,2!")]            // and after it: 2,99€
        [TestCase("\u05E8\u05E7 5 % \u20AC", ExpectedResult = "\u05E8\u05E7 5 % \u20AC")]              // a sign apart from the number stays apart
        [TestCase("\u05E8\u05E7 US$2.99", ExpectedResult = "\u05E8\u05E7 99.2$SU")]                   // a store price with letters: one piece
        [TestCase("\u05E8\u05E7 \u0669\u066B\u0669\u0669", ExpectedResult = "\u05E8\u05E7 \u0669\u0669\u066B\u0669")] // Arabic-Indic ٩٫٩٩: one number
        public string RightToLeftText_ShapesForTextMeshPro(string text) => RightToLeftText.Prepare(text);
    }
}
