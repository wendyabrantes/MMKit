using System.Text.RegularExpressions;
using NUnit.Framework;
using TMPro;
using UnityEngine;

namespace MightyMinds.Kit.Tests
{
    /// <summary>DevanagariText: the kit's Hindi drawn from glyphs shaped ahead of time by Tools~/subset_kit_fonts.py.</summary>
    public class DevanagariTextTests
    {
        KitTestScope scope;
        GameObject root;

        [SetUp] public void SetUp() => scope = new KitTestScope();

        [TearDown]
        public void TearDown()
        {
            if (root != null) Object.DestroyImmediate(root);
            scope.Dispose();
        }

        [Test]
        public void EveryHindiWordOfTheKit_IsShaped()
        {
            foreach (var s in KitStrings.All("hi"))
            foreach (Match m in Regex.Matches(s, "[ऀ-ॿ‌‍꣠-ꣿ]+"))
                Assert.IsTrue(DevanagariText.Knows(m.Value), $"'{m.Value}' is not shaped: run Tools~/subset_kit_fonts.py --lang hi");
        }

        [Test]
        public void AConjunct_BecomesOneShapedGlyph()
        {
            // क्या: ka + virama + ya. TextMeshPro would show the virama; shaped, the half ka is a Private Use Area glyph
            string shaped = DevanagariText.Shape("क्या");
            StringAssert.DoesNotContain("्", shaped);
            Assert.IsTrue(HasPrivateUse(shaped), shaped);
        }

        [Test]
        public void TheISign_IsDrawnBeforeItsLetter()
        {
            // लिए: la + i-sign + e. Shaped, the first glyph is the i-sign (as a placed glyph), then la
            string shaped = DevanagariText.Shape("लिए");
            Assert.IsTrue(shaped[0] >= '' && shaped[0] <= '', "i-sign first");
            Assert.AreEqual('ल', shaped[1]);
        }

        [Test]
        public void OtherText_IsLeftAlone()
        {
            Assert.AreEqual("Play now", DevanagariText.Shape("Play now"));
            Assert.AreEqual("App Store 125", DevanagariText.Shape("App Store 125"));
            Assert.AreEqual("कखगघ", DevanagariText.Shape("कखगघ"), "a word the kit doesn't have");
            Assert.IsNull(DevanagariText.Shape(null));
        }

        [Test]
        public void ASentence_KeepsSpacesPunctuationAndPlaceholders()
        {
            string s = "क्या {0}? लिए!";
            string shaped = DevanagariText.Shape(s);
            StringAssert.Contains(" {0}? ", shaped);
            Assert.IsTrue(shaped.EndsWith("!"));
        }

        [Test]
        public void KitLabels_AreShapedOnlyInHindiWithTheKitsFont()
        {
            root = new GameObject("Root", typeof(RectTransform));
            scope.Config.Language = "hi";
            Assert.AreSame(DevanagariText.Preprocessor, KitUI.Label(root.transform, "x", 20f, Color.black).textPreprocessor);

            scope.Config.Language = "en";
            Assert.IsNull(KitUI.Label(root.transform, "x", 20f, Color.black).textPreprocessor);
        }

        [Test]
        public void Apply_LeavesAnotherPreprocessorAlone()
        {
            root = new GameObject("Root", typeof(RectTransform));
            var label = root.AddComponent<TextMeshProUGUI>();
            label.textPreprocessor = RightToLeftText.Preprocessor;
            DevanagariText.Apply(label, true);
            Assert.AreSame(RightToLeftText.Preprocessor, label.textPreprocessor);
            DevanagariText.Apply(label, false);
            Assert.AreSame(RightToLeftText.Preprocessor, label.textPreprocessor);
        }

        [Test]
        public void AnAppsWords_AreShapedToo_AndWinOverTheKits()
        {
            string kitOnly = DevanagariText.Shape("\u0932\u093F\u090F");   // लिए, before the app adds words
            scope.Config.HindiWords = new System.Collections.Generic.Dictionary<string, string>
            {
                { "\u0915\u094D\u092F\u093E", "\uF000\u092F\u093E" },   // क्या, also a kit word
                { "\u0918\u0930", "\u0918\u0930" },                      // घर
            };
            Assert.AreEqual("\uF000\u092F\u093E \u0918\u0930", DevanagariText.Shape("\u0915\u094D\u092F\u093E \u0918\u0930"));
            Assert.AreEqual(kitOnly, DevanagariText.Shape("\u0932\u093F\u090F"), "a word only the kit has keeps the kit's shape");
        }

        [Test]
        public void AnAppsHindiFont_ComesAfterTheKitsInHindi()
        {
            var font = Resources.Load<Font>("MMKit/Fonts/NotoSansDevanagari-Regular");   // stands in for an app's font
            Assert.IsNotNull(font);
            scope.Config.Language = "hi";
            scope.Config.HindiFont = font;
            var chain = KitUI.Font.fallbackFontAssetTable;
            int kit = chain.FindIndex(f => f.name == "NotoSansDevanagari-Regular (MMKit)");
            int app = chain.FindIndex(f => f.name.EndsWith("(app)"));
            Assert.That(kit, Is.GreaterThanOrEqualTo(0), "kit font");
            Assert.That(app, Is.GreaterThan(kit), "app font after the kit's");

            scope.Config.Language = "fr";
            Assert.IsFalse(KitUI.Font.fallbackFontAssetTable.Exists(f => f.name.EndsWith("(app)")), "only in Hindi");
        }

        static bool HasPrivateUse(string s)
        {
            foreach (char c in s) if (c >= '' && c <= '') return true;
            return false;
        }
    }
}
