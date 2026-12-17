using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TextCore;
using UnityEngine.TextCore.LowLevel;

namespace MightyMinds.Kit.Tests
{
    /// <summary>
    /// Every character of every kit language can be drawn by the kit's own fonts: Nunito, then the language's trimmed
    /// Noto Sans (KitUI.ScriptFont). A failure means a translation changed: run Tools~/subset_kit_fonts.py again.
    /// </summary>
    public class KitFontTests
    {
        /// <summary>The characters <paramref name="file"/> has a glyph for, asked of Unity's font engine (what TextMeshPro
        /// uses to add characters to the kit's dynamic font assets).</summary>
        static HashSet<char> Glyphs(string file, IEnumerable<char> wanted)
        {
            var font = Resources.Load<Font>("MMKit/Fonts/" + file);
            Assert.IsNotNull(font, $"Resources/MMKit/Fonts/{file}.ttf is missing");
            Assert.AreEqual(FontEngineError.Success, FontEngine.LoadFontFace(font), file);
            var has = new HashSet<char>();
            foreach (char c in wanted)
                if (FontEngine.TryGetGlyphWithUnicodeValue(c, GlyphLoadFlags.LOAD_NO_BITMAP, out Glyph glyph) && glyph.index != 0)
                    has.Add(c);
            return has;
        }

        static IEnumerable<string> Languages()
        {
            foreach (var lang in KitStrings.Languages) yield return lang;
        }

        [TestCaseSource(nameof(Languages))]
        public void EveryCharacter_HasAGlyph(string lang)
        {
            var regular = new List<string> { "Nunito-SemiBold" };
            var bold = new List<string> { "Nunito-ExtraBold" };
            var script = KitUI.ScriptFont(lang);
            if (script != null)
            {
                regular.Add(script.Value.regular);
                bold.Add(script.Value.bold);
            }

            var text = new StringBuilder();
            foreach (var s in KitStrings.All(lang))
            {
                string visible = Regex.Replace(s, "<[^>]+>", "");
                // Text is drawn after shaping: Arabic letters become their joined Presentation Forms, Hindi words the
                // shaped glyphs the font script added (DevanagariText)
                if (KitStrings.IsRightToLeftLanguage(lang)) visible = RightToLeftText.Prepare(visible);
                if (lang == "hi") visible = DevanagariText.Shape(visible);
                text.Append(visible);
            }

            var wanted = new HashSet<char>();
            foreach (char c in text.ToString())
                if (!char.IsWhiteSpace(c) && !char.IsControl(c) && !(c >= '\u200B' && c <= '\u200F')) wanted.Add(c);

            var missing = new SortedSet<string>();
            foreach (var chain in new[] { regular, bold })
            {
                var left = new HashSet<char>(wanted);
                foreach (var file in chain) left.ExceptWith(Glyphs(file, left));
                foreach (char c in left) missing.Add($"{c} U+{(int)c:X4} ({chain[chain.Count - 1]})");
            }
            Assert.IsEmpty(missing, $"{lang}: no glyph for {string.Join(", ", missing)}");
        }

        [Test]
        public void TheGlyphCheck_SeesWhatAFontLacks()
        {
            CollectionAssert.IsEmpty(Glyphs("Nunito-SemiBold", "\u0E01"));                  // ก: Nunito has no Thai
            CollectionAssert.Contains(Glyphs("NotoSansThai-Regular", "\u0E01"), '\u0E01');
            CollectionAssert.Contains(Glyphs("NotoSansArabic-Bold", "\uFEFB"), '\uFEFB');  // the lam-alef ligature
        }

        [TestCaseSource(nameof(Languages))]
        public void ScriptFonts_ExistForTheLanguagesThatNeedThem(string lang)
        {
            var script = KitUI.ScriptFont(lang);
            if (script == null) return;   // Nunito covers it (EveryCharacter_HasAGlyph checks)
            Assert.IsNotNull(Resources.Load<Font>("MMKit/Fonts/" + script.Value.regular), script.Value.regular);
            Assert.IsNotNull(Resources.Load<Font>("MMKit/Fonts/" + script.Value.bold), script.Value.bold);
        }
    }
}
