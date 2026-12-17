using System.Text;
using TMPro;

namespace MightyMinds.Kit
{
    /// <summary>
    /// Makes the kit's Hindi draw correctly in TextMeshPro, which does no Devanagari shaping: it would show क्या with a
    /// visible virama and draw the i-sign after its letter (लिए) instead of before it.
    /// Tools~/subset_kit_fonts.py shapes every Hindi word of KitStrings with HarfBuzz ahead of time and adds the shaped
    /// glyphs to the kit's NotoSansDevanagari fonts (Private Use Area codes); this swaps each known word for its shaped
    /// form as the label is drawn. An app adds its own words with <see cref="MMKitConfig.HindiWords"/> (they win);
    /// other words are left as they are. Only for labels in fonts that hold the shaped glyphs: the kit's own, or the
    /// app's fonts that were built with its words.
    /// </summary>
    public sealed partial class DevanagariText : ITextPreprocessor
    {
        public static readonly DevanagariText Preprocessor = new DevanagariText();

        DevanagariText() { }

        public string PreprocessText(string text) => Shape(text);

        /// <summary>Shapes the label's text when <paramref name="on"/>, and undoes it otherwise. Leaves any other
        /// preprocessor the label already has alone.</summary>
        public static void Apply(TMP_Text text, bool on)
        {
            if (text == null) return;
            bool ours = ReferenceEquals(text.textPreprocessor, Preprocessor);
            if (on && text.textPreprocessor == null) text.textPreprocessor = Preprocessor;
            else if (!on && ours) text.textPreprocessor = null;
        }

        /// <summary>The text with every Hindi word the app (<see cref="MMKitConfig.HindiWords"/>) or the kit knows
        /// replaced by its shaped glyphs.</summary>
        public static string Shape(string text)
        {
            if (string.IsNullOrEmpty(text)) return text;
            StringBuilder sb = null;
            int i = 0, copied = 0;
            while (i < text.Length)
            {
                if (!IsDevanagari(text[i])) { i++; continue; }
                int start = i;
                while (i < text.Length && IsDevanagari(text[i])) i++;
                string word = text.Substring(start, i - start);
                var app = MMKit.Config != null ? MMKit.Config.HindiWords : null;
                if ((app == null || !app.TryGetValue(word, out var shaped)) && !Words.TryGetValue(word, out shaped)) continue;
                sb ??= new StringBuilder(text.Length);
                sb.Append(text, copied, start - copied).Append(shaped);
                copied = i;
            }
            if (sb == null) return text;
            return sb.Append(text, copied, text.Length - copied).ToString();
        }

        /// <summary>A character of a Hindi word, split as the font script splits them (its DEVANAGARI_RUN).</summary>
        static bool IsDevanagari(char c) =>
            (c >= 'ऀ' && c <= 'ॿ') || c == '‌' || c == '‍' || (c >= '꣠' && c <= 'ꣿ');

        /// <summary>Whether the kit itself knows <paramref name="word"/> (tests).</summary>
        internal static bool Knows(string word) => Words.ContainsKey(word);
    }
}
