#!/usr/bin/env python3
"""
Rebuilds the kit's trimmed Noto Sans fonts, for the scripts Nunito has no letters for.

Nunito covers Latin, Cyrillic and Vietnamese. For the other kit languages KitUI falls back to Noto Sans, trimmed to
the characters the kit's translations use (Runtime/KitStrings.cs) plus printable ASCII. The full fonts are up to
18 MB each; trimmed they are a few dozen KB (Chinese, Japanese and Hindi up to ~170 KB).

    language     family
    ja           NotoSansJP
    ko           NotoSansKR
    zh-Hans      NotoSansSC
    zh-Hant      NotoSansTC
    el           NotoSans (Greek)
    ar           NotoSansArabic
    he           NotoSansHebrew
    th           NotoSansThai
    hi           NotoSansDevanagari

All in Regular (400, normal text) and Bold (700, bold text), the weights Toddler Puzzles shows them in. Its
Assets/Fonts/Noto folder has every source: the full Regular fonts of ja / ko / zh-Hans / zh-Hant are in its Source~
subfolder (the ones beside it are already trimmed), so list Source~ first. Each family is read from the first folder
that has it: a variable font "<family>[wght].ttf" is cut at the weight, otherwise "<family>-<Weight>.ttf" is used.
Arabic also keeps the Presentation Forms (U+FB50-FBFF, U+FE70-FEFF): RightToLeftText draws joined letters with them.

Hindi is shaped here, because TextMeshPro cannot: it neither joins consonants (क्या) nor moves the i-sign before its
letter (लिए). HarfBuzz (pip install uharfbuzz) shapes every Hindi word of the kit in both weights; each shaped glyph
that is not simply a letter in its usual place gets a Private Use Area code (U+E000 up), with its position baked into
the glyph, and the font loses its layout tables so TextMeshPro adds nothing of its own. The words and their shaped
codes are written to Runtime/DevanagariWords.cs, which DevanagariText uses to swap them in on the kit's labels.

Run it again whenever a string in KitStrings.cs changes in one of these languages, or characters show as boxes.

    python3 -m venv /tmp/fontenv && /tmp/fontenv/bin/pip install fonttools uharfbuzz
    # all fonts are OFL (https://github.com/google/fonts/tree/main/ofl)
    /tmp/fontenv/bin/python "Tools~/subset_kit_fonts.py" <folder> [<folder> ...] [--lang el ar ...]

    # e.g. every language, from Toddler Puzzles:
    /tmp/fontenv/bin/python "Tools~/subset_kit_fonts.py" ../MMToddlerPuzzler/Assets/Fonts/Noto/Source~ \\
        ../MMToddlerPuzzler/Assets/Fonts/Noto
"""
import io
import os
import re
import sys
from copy import deepcopy

from fontTools import subset
from fontTools.ttLib import TTFont
from fontTools.varLib import instancer

HERE = os.path.dirname(os.path.abspath(__file__))
RUNTIME = os.path.join(HERE, "..", "Runtime")
OUT = os.path.join(RUNTIME, "Resources", "MMKit", "Fonts")

WEIGHTS = {"Regular": 400, "Bold": 700}

FONTS = {  # kit language -> Noto family; KitUI.ScriptFont must name the same files
    "ja": "NotoSansJP",
    "ko": "NotoSansKR",
    "zh-Hans": "NotoSansSC",
    "zh-Hant": "NotoSansTC",
    "el": "NotoSans",
    "ar": "NotoSansArabic",
    "he": "NotoSansHebrew",
    "th": "NotoSansThai",
    "hi": "NotoSansDevanagari",
}

WORDS_CS = os.path.join(RUNTIME, "DevanagariWords.cs")
PUA_START = 0xE000
# One Hindi "word" to shape: a run of Devanagari letters and signs (with the danda), and zero-width (non-)joiners.
# DevanagariText.cs splits text the same way.
DEVANAGARI_RUN = re.compile("[\u0900-\u097F\u200C\u200D\uA8E0-\uA8FF]+")

EXTRA = {  # characters kept beyond the language's own text
    "ar": "".join(chr(c) for c in list(range(0xFB50, 0xFC00)) + list(range(0xFE70, 0xFF00))),
}


def strings_by_language():
    src = open(os.path.join(RUNTIME, "KitStrings.cs"), encoding="utf-8").read()
    pair = re.compile(r'\{ "([^"]+)", "((?:[^"\\]|\\.)*)" \}')
    unescape = lambda s: re.sub(r"\\u([0-9a-fA-F]{4})", lambda m: chr(int(m.group(1), 16)), s)
    tables = {}
    for m in re.finditer(r'\["([a-zA-Z-]+)"\] = new Dictionary<string, string>\s*\{(.*?)\n            \},', src, re.S):
        tables[m.group(1)] = [unescape(v) for _, v in pair.findall(m.group(2))]
    return tables


def load(folders, family, style, weight):
    """The family at this weight: a cut of its variable font, or its static file."""
    for folder in folders:
        names = os.listdir(folder)
        variable = [n for n in names if n.startswith(family + "[") and n.endswith(".ttf")]
        if variable:
            font = TTFont(os.path.join(folder, variable[0]))
            limits = {"wght": weight}
            if "wdth" in [a.axisTag for a in font["fvar"].axes]:
                limits["wdth"] = 100
            return instancer.instantiateVariableFont(font, limits, updateFontNames=True), variable[0]
        static = f"{family}-{style}.ttf"
        if static in names:
            return TTFont(os.path.join(folder, static)), static
    return None, None


def shape_devanagari(fonts, own):
    """
    Shapes every Hindi word in <own> with HarfBuzz in each weight's font (style -> TTFont, before trimming).
    Returns (style -> {code: (glyph name, advance, x offset, y offset)}, word -> shaped text). A glyph keeps its
    ordinary letter when it is that letter's own glyph at its own width; any other gets a Private Use Area code,
    the same code in every weight.
    """
    import uharfbuzz as hb

    shapers, plain = {}, {}
    for style, font in fonts.items():
        data = io.BytesIO()
        font.save(data)
        hb_font = hb.Font(hb.Face(hb.Blob(data.getvalue())))
        order = font.getGlyphOrder()
        shapers[style] = (hb_font, order)
        plain[style] = ({name: chr(u) for u, name in sorted(font.getBestCmap().items(), reverse=True)},
                        font["hmtx"])

    def shape(style, word):
        hb_font, order = shapers[style]
        buf = hb.Buffer()
        buf.add_str(word)
        buf.guess_segment_properties()
        hb.shape(hb_font, buf, {})
        return [(order[i.codepoint], p.x_advance, p.x_offset, p.y_offset)
                for i, p in zip(buf.glyph_infos, buf.glyph_positions)]

    styles = list(fonts)
    codes, words = {}, {}
    for word in sorted({w for w in DEVANAGARI_RUN.findall(own)}):
        runs = {style: shape(style, word) for style in styles}
        names = [[g[0] for g in runs[style]] for style in styles]
        if any(n != names[0] for n in names):
            sys.exit(f"hi: '{word}' shapes into different glyphs in {', '.join(styles)}")
        out = []
        for i in range(len(names[0])):
            glyphs = tuple(runs[style][i] for style in styles)
            letter = plain[styles[0]][0].get(glyphs[0][0])
            ordinary = letter is not None and all(
                g[2] == 0 and g[3] == 0 and g[1] == plain[style][1][g[0]][0] for style, g in zip(styles, glyphs))
            if ordinary:
                out.append(letter)
                continue
            if glyphs not in codes:
                codes[glyphs] = PUA_START + len(codes)
                if codes[glyphs] > 0xF8FF:
                    sys.exit("hi: more shaped glyphs than the Private Use Area holds")
            out.append(chr(codes[glyphs]))
        words[word] = "".join(out)

    per_style = {style: {code: glyphs[i] for glyphs, code in codes.items()} for i, style in enumerate(styles)}
    return per_style, words


def add_shaped_glyphs(font, glyphs):
    """Adds one glyph per code: a copy of the shaped glyph, moved by its offset, as wide as HarfBuzz placed it."""
    glyf, hmtx = font["glyf"], font["hmtx"]
    for code, (name, advance, dx, dy) in sorted(glyphs.items()):
        new = f"uni{code:04X}"
        g = deepcopy(glyf[name])
        if g.isComposite():
            for component in g.components:
                component.x += dx
                component.y += dy
        elif g.numberOfContours > 0:
            g.coordinates.translate((dx, dy))
        if hasattr(g, "program"):
            del g.program
        glyf[new] = g
        g.recalcBounds(glyf)
        hmtx[new] = (advance, getattr(g, "xMin", 0))
        for table in font["cmap"].tables:
            if table.isUnicode():
                table.cmap[code] = new
    font.setGlyphOrder(glyf.glyphOrder)


def write_words_cs(words):
    def escape(text):
        return "".join(f"\\u{ord(c):04X}" for c in text)
    rows = "\n".join(f'            {{ "{w}", "{escape(s)}" }},' for w, s in sorted(words.items()))
    open(WORDS_CS, "w", encoding="utf-8").write(f"""// <auto-generated>
// Written by Tools~/subset_kit_fonts.py from the Hindi in KitStrings.cs: run it again rather than editing this file.
// </auto-generated>
using System.Collections.Generic;

namespace MightyMinds.Kit
{{
    internal sealed partial class DevanagariText
    {{
        /// <summary>Each Hindi word of the kit, and the same word as shaped glyphs of NotoSansDevanagari-*.ttf.</summary>
        static readonly Dictionary<string, string> Words = new Dictionary<string, string>
        {{
{rows}
        }};
    }}
}}
""")


def main():
    args = sys.argv[1:]
    langs = list(FONTS)
    if "--lang" in args:
        i = args.index("--lang")
        langs, args = args[i + 1:], args[:i]
    if not args:
        sys.exit(__doc__)
    unknown = [l for l in langs if l not in FONTS]
    if unknown:
        sys.exit(f"No font for: {', '.join(unknown)} (known: {', '.join(FONTS)})")

    tables = strings_by_language()
    # Nunito comes first in KitUI's fallback chain: only what it lacks has to be in the Noto font
    nunito = set(TTFont(os.path.join(OUT, "Nunito-SemiBold.ttf")).getBestCmap())
    ascii_chars = "".join(chr(c) for c in range(0x20, 0x7F))
    failed = False
    for lang in langs:
        family = FONTS[lang]
        if lang not in tables:
            sys.exit(f"KitStrings.cs has no '{lang}' table")
        own = "".join(tables[lang])
        text = own + ascii_chars + "… " + EXTRA.get(lang, "")
        fonts, sources = {}, {}
        for style, weight in WEIGHTS.items():
            fonts[style], sources[style] = load(args, family, style, weight)
            if fonts[style] is None:
                sys.exit(f"{family} {style}: no {family}[wght].ttf or {family}-{style}.ttf in {', '.join(args)}")
        shaped = None
        if lang == "hi":
            glyphs, words = shape_devanagari(fonts, "\n".join(tables[lang]))   # one line per string: words don't merge
            shaped = "".join(words.values())
            write_words_cs(words)
            print(f"hi: {len(words)} words shaped into {len(glyphs['Regular'])} glyphs -> {os.path.basename(WORDS_CS)}")
        for style, font in fonts.items():
            options = subset.Options()
            options.layout_features = ["*"]
            options.name_IDs = ["*"]
            options.notdef_outline = True
            if shaped is not None:
                add_shaped_glyphs(font, glyphs[style])
                # Positions are baked into the glyphs: no layout tables left for TextMeshPro to apply again, and no
                # hinting (it was written for the glyphs where they were)
                options.layout_features = []
                options.drop_tables += ["GSUB", "GPOS", "GDEF"]
                options.hinting = False
            sub = subset.Subsetter(options)
            sub.populate(text=text + (shaped or ""))
            sub.subset(font)
            path = os.path.join(OUT, f"{family}-{style}.ttf")
            font.save(path)
            cmap = font.getBestCmap()
            needed = own + (shaped or "")
            missing = sorted({c for c in needed if ord(c) not in cmap and ord(c) not in nunito and c not in "  \n"})
            failed |= bool(missing)
            print(f"{lang}: {os.path.basename(path)} from {sources[style]}: {len(cmap)} chars, "
                  f"{os.path.getsize(path) // 1024} KB" + (f", MISSING {''.join(missing)}" if missing else ""))
    if failed:
        sys.exit("Some characters are missing: they will show as boxes.")


if __name__ == "__main__":
    main()
