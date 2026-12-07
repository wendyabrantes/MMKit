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
            scope.Config.Language = "ar";
            Assert.AreEqual("Grown-ups only", MMKit.T("kit.gate.title", "Grown-ups only"));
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
    }
}
