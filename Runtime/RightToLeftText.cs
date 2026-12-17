using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine.TextCore;

namespace MightyMinds.Kit
{
    /// <summary>
    /// Makes Arabic and Hebrew draw correctly in TextMeshPro, which only lays characters out right to left
    /// (<see cref="TMP_Text.isRightToLeftText"/>) and does no shaping of its own:
    /// <list type="bullet">
    /// <item>Arabic letters become their joined forms (initial, medial, final, isolated, and the lam-alef ligatures),
    /// using the Presentation Forms the Noto Arabic fonts carry.</item>
    /// <item>Runs of Latin letters and digits ("App Store", "125") are reversed, so the right-to-left layout puts them
    /// back in reading order.</item>
    /// <item>Brackets are mirrored.</item>
    /// </list>
    /// Text with no Arabic or Hebrew letter is returned unchanged. Rich-text tags are copied as they are.
    /// Use it with <c>isRightToLeftText = true</c>: <see cref="Apply"/> sets both.
    /// </summary>
    public sealed class RightToLeftText : ITextPreprocessor
    {
        public static readonly RightToLeftText Preprocessor = new RightToLeftText();

        RightToLeftText() { }

        public string PreprocessText(string text) => Prepare(text);

        /// <summary>Draws <paramref name="text"/> right to left with Arabic shaping when <paramref name="rtl"/>, and
        /// undoes it otherwise. Leaves any other preprocessor the text already has alone.</summary>
        /// <remarks>
        /// Right to left, kerning is switched off: TextMeshPro applies the font's kerning pairs as if the text ran left to
        /// right, which pushed letters onto their neighbours (a Hebrew yod onto a final mem, Arabic letters in اشتراك).
        /// Turning right to left off puts kerning back, but only on a label this method took it from.
        /// </remarks>
        public static void Apply(TMP_Text text, bool rtl)
        {
            if (text == null) return;
            bool wasOurs = ReferenceEquals(text.textPreprocessor, Preprocessor);
            text.isRightToLeftText = rtl;
            if (rtl) text.textPreprocessor = Preprocessor;
            else if (wasOurs) text.textPreprocessor = null;

            var features = text.fontFeatures;
            if (rtl && features.Contains(OTL_FeatureTag.kern))
                text.fontFeatures = Without(features, OTL_FeatureTag.kern);
            else if (!rtl && wasOurs && !features.Contains(OTL_FeatureTag.kern))
                text.fontFeatures = new List<OTL_FeatureTag>(features) { OTL_FeatureTag.kern };
        }

        static List<OTL_FeatureTag> Without(List<OTL_FeatureTag> features, OTL_FeatureTag tag)
        {
            var copy = new List<OTL_FeatureTag>(features);
            copy.Remove(tag);
            return copy;
        }

        /// <summary>The text as TextMeshPro should receive it when drawing right to left.</summary>
        public static string Prepare(string text)
        {
            if (string.IsNullOrEmpty(text) || !KitUI.HasRightToLeftText(text)) return text;
            return ReverseLeftToRightRuns(Shape(text));
        }

        // ── Arabic shaping ────────────────────────────────────────────────────

        enum Joining { None, Right, Dual }

        /// <summary>Isolated, final, initial, medial. Right-joining letters have only the first two.</summary>
        static bool TryForms(char c, out char iso, out char fin, out char ini, out char med, out Joining joining)
        {
            iso = fin = ini = med = '\0';
            joining = Joining.None;
            if (c >= '\u0621' && c <= '\u064A')
            {
                ushort b = FormsB[c - 0x0621];
                if (b == 0) return false;
                joining = RightJoiningB.IndexOf(c) >= 0 ? Joining.Right : c == '\u0621' ? Joining.None : Joining.Dual;
                iso = (char)b;
                fin = (char)(b + 1);
                if (joining == Joining.Dual) { ini = (char)(b + 2); med = (char)(b + 3); }
                return true;
            }
            switch (c)
            {
                case '\u0671': iso = '\uFB50'; joining = Joining.Right; break;
                case '\u0698': iso = '\uFB8A'; joining = Joining.Right; break;
                case '\u067E': iso = '\uFB56'; joining = Joining.Dual; break;
                case '\u0686': iso = '\uFB7A'; joining = Joining.Dual; break;
                case '\u06A9': iso = '\uFB8E'; joining = Joining.Dual; break;
                case '\u06AF': iso = '\uFB92'; joining = Joining.Dual; break;
                case '\u06CC': iso = '\uFBFC'; joining = Joining.Dual; break;
                default: return false;
            }
            fin = (char)(iso + 1);
            if (joining == Joining.Dual) { ini = (char)(iso + 2); med = (char)(iso + 3); }
            return true;
        }

        /// <summary>The isolated form of U+0621..U+064A in Presentation Forms-B, 0 where there is none.</summary>
        static readonly ushort[] FormsB =
        {
            0xFE80, 0xFE81, 0xFE83, 0xFE85, 0xFE87, 0xFE89, 0xFE8D, 0xFE8F, // ء آ أ ؤ إ ئ ا ب
            0xFE93, 0xFE95, 0xFE99, 0xFE9D, 0xFEA1, 0xFEA5, 0xFEA9, 0xFEAB, // ة ت ث ج ح خ د ذ
            0xFEAD, 0xFEAF, 0xFEB1, 0xFEB5, 0xFEB9, 0xFEBD, 0xFEC1, 0xFEC5, // ر ز س ش ص ض ط ظ
            0xFEC9, 0xFECD, 0, 0, 0, 0, 0,                                  // ع غ (U+063B..063F unused)
            0,                                                              // ـ tatweel: joins, no forms
            0xFED1, 0xFED5, 0xFED9, 0xFEDD, 0xFEE1, 0xFEE5, 0xFEE9, 0xFEED, // ف ق ك ل م ن ه و
            0xFEEF, 0xFEF1,                                                 // ى ي
        };

        const string RightJoiningB = "\u0622\u0623\u0624\u0625\u0627\u0629\u062F\u0630\u0631\u0632\u0648\u0649";
        const char Tatweel = '\u0640';
        const char Lam = '\u0644';

        /// <summary>Harakat and other marks: they sit on a letter and do not break its joining.</summary>
        static bool IsMark(char c) =>
            (c >= '\u064B' && c <= '\u065F') || c == '\u0670' || (c >= '\u06D6' && c <= '\u06ED');

        static Joining JoiningOf(char c)
        {
            if (c == Tatweel) return Joining.Dual;
            return TryForms(c, out _, out _, out _, out _, out var j) ? j : Joining.None;
        }

        /// <summary>The lam-alef ligature (isolated) for the alef after a lam, or 0.</summary>
        static char LamAlef(char alef)
        {
            switch (alef)
            {
                case '\u0622': return '\uFEF5';
                case '\u0623': return '\uFEF7';
                case '\u0625': return '\uFEF9';
                case '\u0627': return '\uFEFB';
                default: return '\0';
            }
        }

        static int SkipTag(string s, int i)
        {
            if (s[i] != '<') return -1;
            int close = s.IndexOf('>', i + 1);
            return close < 0 ? -1 : close;
        }

        /// <summary>Index of the previous / next letter, skipping marks and rich-text tags; -1 when none.</summary>
        static int Neighbour(string s, int i, int step)
        {
            for (int k = i + step; k >= 0 && k < s.Length; k += step)
            {
                char c = s[k];
                if (IsMark(c)) continue;
                if (step > 0 && c == '<') { int close = SkipTag(s, k); if (close > 0) { k = close; continue; } }
                if (step < 0 && c == '>') { int open = s.LastIndexOf('<', k); if (open >= 0) { k = open; continue; } }
                return k;
            }
            return -1;
        }

        public static string Shape(string s)
        {
            var sb = new StringBuilder(s.Length);
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                int tagEnd = SkipTag(s, i);
                if (tagEnd > 0) { sb.Append(s, i, tagEnd - i + 1); i = tagEnd; continue; }

                if (!TryForms(c, out char iso, out char fin, out char ini, out char med, out var joining))
                {
                    sb.Append(c);
                    continue;
                }

                int prev = Neighbour(s, i, -1);
                bool joinsBefore = prev >= 0 && JoiningOf(s[prev]) == Joining.Dual;
                int next = Neighbour(s, i, +1);

                if (c == Lam && next >= 0)
                {
                    char lig = LamAlef(s[next]);
                    if (lig != '\0')
                    {
                        sb.Append(joinsBefore ? (char)(lig + 1) : lig);
                        for (int k = i + 1; k < next; k++) sb.Append(s[k]);   // marks between lam and alef
                        i = next;
                        continue;
                    }
                }

                bool joinsAfter = joining == Joining.Dual && next >= 0 && JoiningOf(s[next]) != Joining.None;
                if (joining == Joining.None) joinsBefore = false;
                sb.Append(joinsBefore ? (joinsAfter ? med : fin) : (joinsAfter ? ini : iso));
            }
            return sb.ToString();
        }

        // ── Mixed direction ───────────────────────────────────────────────────

        static bool IsLeftToRight(char c) =>
            (c >= '0' && c <= '9') || (c >= '\u0660' && c <= '\u0669') || (c >= '\u06F0' && c <= '\u06F9') || (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || (c >= '\u00C0' && c <= '\u024F');

        static bool IsDigit(char c) => (c >= '0' && c <= '9') || (c >= '\u0660' && c <= '\u0669') || (c >= '\u06F0' && c <= '\u06F9');

        /// <summary>Currency and percent signs: they belong to the number they touch, before or after it ("40%", "€2,99",
        /// "5,99 €" stays apart), as the Unicode bidi rules keep them.</summary>
        static bool IsNumberSign(char c) =>
            c == '%' || c == '\u2030' || c == '\u066A' || c == '\u00B0' || c == '$' || c == '\u00A2' || c == '\u00A3' || c == '\u00A5'
            || (c >= '\u20A0' && c <= '\u20CF');

        /// <summary>Characters that stay inside a Latin run when another Latin letter or digit follows ("App Store", "1.5", "4-6").</summary>
        static bool IsRunJoiner(char c) => c == ' ' || c == '.' || c == ',' || c == '-' || c == ':' || c == '/' || c == '\'' || c == '\u2019' || c == '%'
            || c == '\u066B' || c == '\u066C'   // Arabic decimal and thousands separators: ٩٫٩٩
            || IsNumberSign(c);                    // a sign between letters and a number: US$2.99

        static char Mirror(char c)
        {
            switch (c)
            {
                case '(': return ')';
                case ')': return '(';
                case '[': return ']';
                case ']': return '[';
                case '{': return '}';
                case '}': return '{';
                case '\u00AB': return '\u00BB';
                case '\u00BB': return '\u00AB';
                default: return c;
            }
        }

        public static string ReverseLeftToRightRuns(string s)
        {
            var sb = new StringBuilder(s.Length);
            int i = 0;
            while (i < s.Length)
            {
                int tagEnd = SkipTag(s, i);
                if (tagEnd > 0) { sb.Append(s, i, tagEnd - i + 1); i = tagEnd + 1; continue; }

                bool signFirst = IsNumberSign(s[i]) && i + 1 < s.Length && IsDigit(s[i + 1]);   // "€2,99"
                if (!IsLeftToRight(s[i]) && !signFirst) { sb.Append(Mirror(s[i])); i++; continue; }

                int end = i;          // last strong left-to-right character of the run
                int k = i + 1;
                while (k < s.Length)
                {
                    if (IsLeftToRight(s[k])) { end = k; k++; }
                    else if (IsNumberSign(s[k]) && IsDigit(s[k - 1])) { end = k; k++; }   // "40%", "5,99€"
                    else if (IsRunJoiner(s[k])) k++;
                    else break;
                }
                for (int r = end; r >= i; r--) sb.Append(s[r]);
                i = end + 1;
            }
            return sb.ToString();
        }
    }
}
