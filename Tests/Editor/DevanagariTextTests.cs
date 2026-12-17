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

        static bool HasPrivateUse(string s)
        {
            foreach (char c in s) if (c >= '' && c <= '') return true;
            return false;
        }
    }
}
