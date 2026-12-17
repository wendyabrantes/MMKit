# MMKit in 33 languages

December 2026. Goal: the kit's own screens (grown-up gate, settings, about, Help & FAQ, rating card, redeem,
unlock card) are written in the same 33 languages as Toddler Puzzles, built into the kit, so every Mighty Minds
app gets them without carrying its own copy.

## Where things stand

- `KitStrings.cs` has 10 languages: en, es, fr, de, it, pt, ru, ja, ko, zh-Hans. Others show English.
- Toddler Puzzles fills in the rest itself: its `PuzzleAnimals_Translation_<locale>.json` files (33 locales) hold all
  55 `kit.*` lines and reach the kit through `MMKitConfig.Localize`. Their English matches the kit's English exactly
  (checked 17 Dec 2026), so they can be copied as they are.
- Toddler Puzzles also gives the kit its fonts (`MMKitConfig.Font` / `DisplayFont` from its FontConfig, full Noto SDF
  assets) and sets `IsRightToLeft` for Arabic and Hebrew. Little Helpers does neither.
- The kit's Nunito covers Latin, Cyrillic and Vietnamese; ja / ko / zh-Hans use the trimmed Noto Sans in
  `Resources/MMKit/Fonts` (built by `Tools~/subset_cjk_fonts.py`). Greek, Arabic, Hebrew, Thai, Hindi and Traditional
  Chinese have no font in the kit.
- Little Helpers uses the kit from `file:../../MMKit`; Toddler Puzzles from the git tag `v0.15.0`.

The 23 languages to add: ar, cs, da, el, es-MX, fi, fr-CA, he, hi, hr, hu, id, ms, nl, no, pl, ro, sk, sv, th, tr,
vi, zh-Hant.

## Phase 1: translations into MMKit

Done and committed 17 Dec 2026 (branch feature/kit-33-languages, not released). Edit-mode tests: 82 of 82 passed in Unity 6000.6.8f1. Until Phase 2 adds the fonts, don't release it: an app that passes ar, he, th,
hi, el or zh-Hant without its own font would show boxes.

1. Add a script `Tools~/import_kit_strings.py` that reads Toddler Puzzles' JSON files and writes the 23 new tables
   into `KitStrings.cs` (only the `kit.*` keys, only where the JSON's English matches `KitStrings.English`).
   Kept, so future kit lines can be brought over the same way.
2. `KitStrings.Languages` becomes the 33. es-MX, fr-CA and zh-Hant get their own tables (they differ from es, fr,
   zh-Hans).
3. Language choice: a region the kit doesn't have falls back to its base language ("pt-PT" → pt), then English.
   `FromDevice` maps every `SystemLanguage` Unity has (Traditional Chinese → zh-Hant, no longer English). Region
   variants (es-MX, fr-CA) can't be read from `SystemLanguage`, so apps still pass `Config.Language` for those.
4. Right to left: the kit sets `IsRightToLeft` itself when the language is ar or he, unless the app set it.
5. Tests: the existing "every language translates every key" and "placeholders kept" tests then cover all 33.
   Add: fallback from region to base language, zh-Hant from the device.
6. Rule from here on: a new kit line ships in all 33 languages (the test fails otherwise).

## Phase 2: fonts into MMKit

Done and committed 17 Dec 2026 (branch feature/kit-33-languages, not released). Edit-mode tests: 158 of 158 passed. Sample kit lines rendered in
en, ar, he, th, hi, el, zh-Hant, zh-Hans, ja, ko, vi, ru all draw correctly.

1. `Tools~/subset_cjk_fonts.py` → `Tools~/subset_kit_fonts.py`: trims Noto Sans for all nine scripts Nunito lacks
   (ja, ko, zh-Hans, zh-Hant, el, ar, he, th, hi) to the characters in `KitStrings.cs`, Regular and Bold. Sources:
   Toddler Puzzles' `Assets/Fonts/Noto` (full Regular fonts of ja / ko / zh-Hans / zh-Hant in its `Source~`).
   Arabic keeps the Presentation Forms (U+FB50-FBFF, U+FE70-FEFF) the shaping draws with.
2. Found on the way: the old ja / ko / zh-Hans trims were missing 13-31 characters each (rating card, unlock card,
   redeem gate; in zh-Hans even the gate title 仅限家长), so those showed boxes in apps using the kit's fonts
   (Little Helpers). Rebuilt; they are now Regular / Bold instead of SemiBold / ExtraBold (the user chose Toddler
   Puzzles' fonts over downloading Google's variable fonts), so slightly lighter than before.
3. `KitUI.ScriptFont(lang)`: one table "language → Regular / Bold file", replacing the ja / ko / zh-Hans switch.
4. Found on the way: TextMeshPro applied the fonts' kerning wrongly in right-to-left text, pushing letters onto
   their neighbours (Hebrew yod onto final mem, Arabic اشتراك). `RightToLeftText.Apply` now switches kerning off right
   to left. Toddler Puzzles uses the same code, so this fixes its Arabic and Hebrew too once it takes 0.16.0.
5. New tests: every character of every language has a glyph in Nunito or its Noto font (Arabic after shaping),
   the glyph check itself can fail, kerning off/on right to left.
6. Kit fonts: about 1.75 MB in all (was about 1.1 MB).
7. Little Helpers' `ShopUI` fell back to the kit's `{cjk}-ExtraBold`: now `{cjk}-Bold`.
8. Hindi: TextMeshPro does no Devanagari shaping (conjuncts showed their virama, the i-sign was drawn after its
   letter). The user chose shaping ahead of time: `subset_kit_fonts.py` shapes every Hindi word of KitStrings with
   HarfBuzz (`uharfbuzz`), adds the shaped glyphs to NotoSansDevanagari as Private Use Area codes (positions baked in,
   layout tables dropped) and writes `Runtime/DevanagariWords.cs`; `DevanagariText` swaps the words in on kit labels
   (`KitUI.Label`) in Hindi when the kit's own font is used. 199 words, 74 glyphs; the Hindi fonts went from 150 KB to
   18 KB. Matches macOS's own rendering of the same text. Unknown words (an app's own Hindi) stay unshaped.
9. Still to do before release: version 0.16.0 in package.json and the tag `v0.16.0`.

## Phase 3: Little Helpers

Done 17 Dec 2026 (Little Helpers branch feature/faq-payment-copy, MMKit branch feature/kit-33-languages; not released).
Kit edit-mode tests: 164 of 164 passed. The cards' words were drawn in all 33 languages with the shop's own fonts and
builders, and every line measured against its box on the real cards (with a long price, €12,99): none is cut off.

1. `GameLanguage` passes its language straight to the kit (all 33).
2. `ShopStrings`: 21 new tables (31 of 33; es-MX and fr-CA use es and fr). Where a house name would change form with
   grammar, the line avoids it ("Odemčeno: {0}!"). Five "Add {0} for {1} more" lines were shortened to fit (el, ms, ro,
   nl, and Indonesian "Pemadam Kebakaran"). Not checked by native speakers yet.
3. Hindi in the shop: each app shapes its own words. New `MMKitConfig.HindiWords` / `HindiFont` / `HindiBoldFont`: an
   app's shaped words (codes from U+F000; the kit's are U+E000-EFFF) win over the kit's, and its fonts go behind the
   kit's Hindi font, so the kit also draws the app's FAQ answer right. `DevanagariText` is public; the shop applies it
   to its labels. `subset_kit_fonts.py` gained `PUA_APP`, `shaped_subset_options` and a word-file template for apps,
   and writes the same file from the same input (no timestamps).
4. Shop fonts: Inter now has Greek, Vietnamese and Romanian ș ț (87 → 103 KB a weight); `Tools/fonts/subset_shop_fonts.py`
   trims Noto Bold for zh-Hant, ar, he, th and Regular + Bold for hi (shaped, `ShopHindiWords.cs`) from Toddler
   Puzzles' fonts. Luckiest Guy is used for a language's titles only if it has all its letters (not ru, el, ro, vi,
   the non-Latin scripts) and not for Turkish (its i has no dot). Capitals follow the language (Turkish İ, Greek
   without accents).
5. Right-to-left: shop labels use the kit's `RightToLeftText`. Found and fixed in the kit: a currency or percent sign
   went to the wrong side of its number ("%40", "2,99€"); it now stays with the number it touches.
6. Still to check by eye on a device: the real cards (the harness drew their words and measured their boxes, not the
   whole card) on iPad and a wide phone, in ar / he (layout stays left to right, only the text flips) and hi.

## Phase 4: clean up Toddler Puzzles

Only after MMKit 0.16.0 is tagged, or Toddler Puzzles falls back to English for kit screens.

1. `Packages/manifest.json`: MMKit `#v0.15.0` → `#v0.16.0`.
2. Remove the 55 `kit.*` entries from the 33 `PuzzleAnimals_Translation_*.json` files and re-import them into the
   Unity Localization "Puzzle" table (`LocalizationJsonImporter`). Keep `Localize` for the game's own keys.
3. `MapKitLanguage`: pass the locale code through (fixes zh-Hant, which today is mapped to zh-Hans for the kit).
4. Fonts: keep Toddler Puzzles' FontConfig fonts for now (its own screens use them anyway); dropping them for the
   kit's is optional, later.
5. Update its translation tests (`Assets/Tests/Editor/TranslationFiles.cs`) if they expect the kit keys.
6. Check in ar, th, hi, zh-Hant that the kit screens look the same as before.

## Open questions

- Phase 3: Claude's translations only, or a native check first (which languages)?
- Hindi: shaped ahead of time and matching macOS's rendering (Phases 2 and 3); still worth a native speaker's look on a device.
