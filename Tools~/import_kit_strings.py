#!/usr/bin/env python3
"""
Copies kit translations from Toddler Puzzles' translation files into Runtime/KitStrings.cs.

Toddler Puzzles keeps every kit line (kit.*) in 33 languages in
Assets/Localization/PuzzleAnimals_Translation_<locale>.json. This writes one table per language into KitStrings.cs,
taking only the kit.* keys whose English in the JSON equals KitStrings.English (a translation of other English
would be stale). A language whose table already exists is replaced; the others are added after the last table.

By default only the languages the kit got from Toddler Puzzles in December 2026 are imported, so the kit's own
hand-made tables (es, fr, de, it, pt, ru, ja, ko, zh-Hans) stay as they are. Name languages to import others.

    python3 "Tools~/import_kit_strings.py" ../MMToddlerPuzzler/Assets/Localization            # the 23 below
    python3 "Tools~/import_kit_strings.py" ../MMToddlerPuzzler/Assets/Localization nl sv     # just these

After running it, run the kit's edit-mode tests (every language must translate every key) and, for new
characters in a script the kit has a trimmed font for, the font trim script.
"""
import json
import os
import re
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
KIT_STRINGS = os.path.join(HERE, "..", "Runtime", "KitStrings.cs")

# locale -> name in the table's comment
IMPORTED = {
    "es-MX": "Spanish (Mexico)",
    "fr-CA": "French (Canada)",
    "zh-Hant": "Chinese (Traditional)",
    "ar": "Arabic",
    "cs": "Czech",
    "da": "Danish",
    "el": "Greek",
    "fi": "Finnish",
    "he": "Hebrew",
    "hi": "Hindi",
    "hr": "Croatian",
    "hu": "Hungarian",
    "id": "Indonesian",
    "ms": "Malay",
    "nl": "Dutch",
    "no": "Norwegian",
    "pl": "Polish",
    "ro": "Romanian",
    "sk": "Slovak",
    "sv": "Swedish",
    "th": "Thai",
    "tr": "Turkish",
    "vi": "Vietnamese",
}

PAIR = re.compile(r'\{\s*"([^"]+)",\s*"((?:[^"\\]|\\.)*)"\s*\}')


def cs_string(s):
    return (s.replace("\\", "\\\\").replace('"', '\\"').replace("\n", "\\n").replace("\r", "").replace("\t", "\\t"))


def cs_unescape(s):
    return re.sub(r'\\(u[0-9a-fA-F]{4}|.)',
                  lambda m: chr(int(m.group(1)[1:], 16)) if m.group(1).startswith("u") and len(m.group(1)) == 5
                  else {"n": "\n", "t": "\t"}.get(m.group(1), m.group(1)), s)


def read_json(folder, locale):
    path = os.path.join(folder, f"PuzzleAnimals_Translation_{locale}.json")
    data = json.load(open(path, encoding="utf-8"))
    entries = {}
    for language in data["languages"]:
        for e in language["entries"]:
            entries[e["key"]] = e["value"]
    return entries


def table_block(locale, name, english, translated):
    title = f"// ── {name} (from Toddler Puzzles) "
    lines = [f"            {title}{'─' * max(4, 66 - len(title))}",
             f'            ["{locale}"] = new Dictionary<string, string>',
             "            {"]
    for key in english:
        if key in translated:
            lines.append(f'                {{ "{key}", "{cs_string(translated[key])}" }},')
    lines.append("            },")
    return "\n".join(lines)


def main():
    if len(sys.argv) < 2:
        sys.exit(__doc__)
    folder = sys.argv[1]
    locales = sys.argv[2:] or list(IMPORTED)

    src = open(KIT_STRINGS, encoding="utf-8").read()
    english_block = src.split("English = new Dictionary<string, string>", 1)[1].split("};", 1)[0]
    english = {k: cs_unescape(v) for k, v in PAIR.findall(english_block)}

    source_english = read_json(folder, "en")
    stale = [k for k in english if source_english.get(k) != english[k]]
    if stale:
        print(f"Skipped (Toddler Puzzles' English differs from the kit's, or is missing): {', '.join(stale)}")

    for locale in locales:
        translated = read_json(folder, locale)
        usable = {k: translated[k] for k in english if k not in stale and translated.get(k)}
        missing = [k for k in english if k not in usable]
        block = table_block(locale, IMPORTED.get(locale, locale), english, usable)

        existing = re.compile(r'\n[ \t]*// ── [^\n]*\n[ \t]*\["' + re.escape(locale) +
                              r'"\] = new Dictionary<string, string>\n[ \t]*\{\n.*?\n            \},', re.S)
        if existing.search(src):
            src = existing.sub(lambda _: "\n" + block, src, count=1)
            action = "replaced"
        else:
            tables_end = src.index("\n        };", src.index("Tables = new Dictionary"))
            src = src[:tables_end] + "\n\n" + block + src[tables_end:]
            action = "added"
        print(f"{locale}: {action}, {len(usable)} of {len(english)} lines" +
              (f" (missing: {', '.join(missing)})" if missing else ""))

    open(KIT_STRINGS, "w", encoding="utf-8").write(src)


if __name__ == "__main__":
    main()
