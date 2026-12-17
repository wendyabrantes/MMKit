using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MightyMinds.Kit
{
    /// <summary>Code-built uGUI helpers so the kit needs no prefabs or scenes.</summary>
    internal static class KitUI
    {
        static Sprite roundSprite;

        /// <summary>Corner radius, in texture pixels, of the <see cref="Round"/> sprite.</summary>
        public const float RoundRadius = 48f;

        public static Sprite Round
        {
            get
            {
                if (roundSprite != null) return roundSprite;
                const int size = 128, radius = (int)RoundRadius;
                var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
                {
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear,
                    hideFlags = HideFlags.HideAndDontSave
                };
                var px = new Color32[size * size];
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float cx = Mathf.Clamp(x + 0.5f, radius, size - radius);
                    float cy = Mathf.Clamp(y + 0.5f, radius, size - radius);
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy));
                    float a = Mathf.Clamp01(radius - d + 0.5f);
                    px[y * size + x] = new Color(1f, 1f, 1f, a);
                }
                tex.SetPixels32(px);
                tex.Apply();
                roundSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
                    SpriteMeshType.FullRect, new Vector4(radius, radius, radius, radius));
                roundSprite.hideFlags = HideFlags.HideAndDontSave;
                return roundSprite;
            }
        }

        public static void EnsureEventSystem()
        {
            if (EventSystem.current != null) return;
            var go = new GameObject("MMKit_EventSystem", typeof(EventSystem));
            UnityEngine.Object.DontDestroyOnLoad(go);
            // Prefer the Input System UI module when that package is present, else the legacy one.
            var type = Type.GetType("UnityEngine.InputSystem.UI.InputSystemUIInputModule, Unity.InputSystem");
            if (type != null) go.AddComponent(type);
            else go.AddComponent<StandaloneInputModule>();
        }

        public static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        public static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        /// <summary>A flat or rounded box. <paramref name="radius"/> is the corner radius in canvas units.</summary>
        public static Image Box(string name, Transform parent, Color color, bool rounded = true, float radius = 24f)
        {
            var rt = Rect(name, parent);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            if (rounded)
            {
                img.sprite = Round;
                img.type = Image.Type.Sliced;
                img.pixelsPerUnitMultiplier = RoundRadius / Mathf.Max(0.5f, radius);
            }
            return img;
        }

        static readonly System.Collections.Generic.Dictionary<Vector2Int, Sprite> shadowCache =
            new System.Collections.Generic.Dictionary<Vector2Int, Sprite>();

        /// <summary>
        /// A soft drop shadow filling <paramref name="parent"/>'s rectangle, like CSS
        /// <c>box-shadow: 0 offsetY blur color</c> on a box with the given corner radius (all in canvas units).
        /// It ignores layout groups; add it before the parent's visible children so it draws underneath them.
        /// </summary>
        public static Image Shadow(Transform parent, float radius, float blur, Color color, float offsetY)
        {
            float sigma = Mathf.Max(0.5f, blur * 0.5f);
            var key = new Vector2Int(Mathf.RoundToInt(radius * 2f), Mathf.RoundToInt(sigma * 2f));
            if (!shadowCache.TryGetValue(key, out var sprite) || sprite == null)
                shadowCache[key] = sprite = MakeShadowSprite(key.x * 0.5f, key.y * 0.5f);

            var rt = Rect("Shadow", parent);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.type = Image.Type.Sliced;
            img.color = color;
            img.raycastTarget = false;
            rt.gameObject.AddComponent<UnityEngine.UI.LayoutElement>().ignoreLayout = true;
            float pad = Mathf.Ceil(3f * sigma);
            Stretch(rt);
            rt.offsetMin = new Vector2(-pad, -pad - offsetY);
            rt.offsetMax = new Vector2(pad, pad - offsetY);
            return img;
        }

        /// <summary>
        /// A drop shadow for a card whose own Image is its fill: children draw over their parent, so a plain
        /// <see cref="Shadow"/> would tint the card. The card's Image becomes a clear hit area, and its fill is drawn
        /// again over the shadow, under the card's content. Call it before adding the content.
        /// </summary>
        public static Image ShadowUnderCard(Image card, float radius, float blur, Color color, float offsetY)
        {
            Shadow(card.transform, radius, blur, color, offsetY);
            var fill = Box("Fill", card.transform, card.color, false);
            fill.sprite = card.sprite;
            fill.type = card.type;
            fill.pixelsPerUnitMultiplier = card.pixelsPerUnitMultiplier;
            fill.raycastTarget = false;
            Stretch(fill.rectTransform);
            fill.gameObject.AddComponent<UnityEngine.UI.LayoutElement>().ignoreLayout = true;
            card.color = new Color(card.color.r, card.color.g, card.color.b, 0f);
            return fill;
        }

        static Sprite MakeShadowSprite(float radius, float sigma)
        {
            int pad = Mathf.CeilToInt(3f * sigma);
            int border = pad + Mathf.CeilToInt(radius);
            int size = border * 2 + 2;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave
            };
            var px = new Color32[size * size];
            float lo = pad + radius, hi = size - pad - radius;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                // Signed distance to the rounded rectangle (negative inside), then a Gaussian edge.
                float qx = Mathf.Max(lo - (x + 0.5f), (x + 0.5f) - hi, 0f);
                float qy = Mathf.Max(lo - (y + 0.5f), (y + 0.5f) - hi, 0f);
                float d = Mathf.Sqrt(qx * qx + qy * qy) - radius;
                float a = 0.5f * Erfc(d / (sigma * 1.41421356f));
                px[y * size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(a));
            }
            tex.SetPixels32(px);
            tex.Apply();
            var sprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect, new Vector4(border, border, border, border));
            sprite.hideFlags = HideFlags.HideAndDontSave;
            return sprite;
        }

        static float Erfc(float x)
        {
            // Abramowitz & Stegun 7.1.26
            float z = Mathf.Abs(x);
            float t = 1f / (1f + 0.3275911f * z);
            float y = t * (0.254829592f + t * (-0.284496736f + t * (1.421413741f + t * (-1.453152027f + t * 1.061405429f))))
                      * Mathf.Exp(-z * z);
            return x >= 0f ? y : 2f - y;
        }

        static readonly System.Collections.Generic.Dictionary<string, Sprite> spriteCache =
            new System.Collections.Generic.Dictionary<string, Sprite>();

        /// <summary>Loads a Resources texture (or sprite) as a sprite; null when it does not exist.</summary>
        public static Sprite LoadSprite(string resourcePath)
        {
            if (string.IsNullOrEmpty(resourcePath)) return null;
            if (spriteCache.TryGetValue(resourcePath, out var cached) && cached != null) return cached;

            var sprite = Resources.Load<Sprite>(resourcePath);
            if (sprite == null)
            {
                var tex = Resources.Load<Texture2D>(resourcePath);
                if (tex != null)
                    sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
            }
            spriteCache[resourcePath] = sprite;
            return sprite;
        }

        static TMP_FontAsset nunito;
        static bool nunitoTried;
        static string nunitoLanguage;
        static MMKitConfig nunitoConfig;

        /// <summary>
        /// Bundled Noto Sans for the scripts Nunito lacks, trimmed to the kit's translations by
        /// Tools~/subset_kit_fonts.py: the Resources files for normal and bold text, or null when Nunito covers the
        /// language (Latin, Cyrillic, Vietnamese). Regular and Bold, the weights Toddler Puzzles shows them in.
        /// </summary>
        internal static (string regular, string bold)? ScriptFont(string lang)
        {
            switch (lang)
            {
                case "ja":      return ("NotoSansJP-Regular", "NotoSansJP-Bold");
                case "ko":      return ("NotoSansKR-Regular", "NotoSansKR-Bold");
                case "zh-Hans": return ("NotoSansSC-Regular", "NotoSansSC-Bold");
                case "zh-Hant": return ("NotoSansTC-Regular", "NotoSansTC-Bold");
                case "el":      return ("NotoSans-Regular", "NotoSans-Bold");                       // Greek
                case "ar":      return ("NotoSansArabic-Regular", "NotoSansArabic-Bold");
                case "he":      return ("NotoSansHebrew-Regular", "NotoSansHebrew-Bold");
                case "th":      return ("NotoSansThai-Regular", "NotoSansThai-Bold");
                case "hi":      return ("NotoSansDevanagari-Regular", "NotoSansDevanagari-Bold");
                default:        return null;
            }
        }

        static TMP_FontAsset Dynamic(string resource, string name) => Dynamic(Resources.Load<Font>(resource), name);

        static TMP_FontAsset Dynamic(Font font, string name)
        {
            if (font == null) return null;
            var asset = TMP_FontAsset.CreateFontAsset(font);
            if (asset == null) return null;
            asset.name = name;
            asset.isMultiAtlasTexturesEnabled = true;
            return asset;
        }

        /// <summary>
        /// The kit's typeface: <see cref="MMKitConfig.Font"/> when set, otherwise the bundled Nunito (SemiBold, with
        /// ExtraBold for bold text) built as dynamic font assets at runtime. Null falls back to TMP's default.
        /// </summary>
        public static TMP_FontAsset Font
        {
            get
            {
                if (MMKit.Config.Font != null) return MMKit.Config.Font;
                string lang = KitStrings.Current;
                if (nunitoTried && nunitoLanguage == lang && nunitoConfig == MMKit.Config) return nunito;
                nunitoTried = true;
                nunitoLanguage = lang;
                nunitoConfig = MMKit.Config;

                nunito = Dynamic("MMKit/Fonts/Nunito-SemiBold", "Nunito SemiBold (MMKit)");
                if (nunito == null) return null;
                var boldAsset = Dynamic("MMKit/Fonts/Nunito-ExtraBold", "Nunito ExtraBold (MMKit)");
                if (boldAsset != null) nunito.fontWeightTable[7].regularTypeface = boldAsset;   // FontStyles.Bold picks weight 700

                // Characters Nunito lacks: the language's Noto Sans first, then the project's default font
                var regularFallbacks = new System.Collections.Generic.List<TMP_FontAsset>();
                var boldFallbacks = new System.Collections.Generic.List<TMP_FontAsset>();
                var script = ScriptFont(lang);
                if (script != null)
                {
                    var (regularFile, boldFile) = script.Value;
                    var scriptRegular = Dynamic("MMKit/Fonts/" + regularFile, regularFile + " (MMKit)");
                    var scriptBold = Dynamic("MMKit/Fonts/" + boldFile, boldFile + " (MMKit)");
                    if (scriptRegular != null && scriptBold != null) scriptRegular.fontWeightTable[7].regularTypeface = scriptBold;
                    if (scriptRegular != null) regularFallbacks.Add(scriptRegular);
                    if (scriptBold != null) boldFallbacks.Add(scriptBold);
                    else if (scriptRegular != null) boldFallbacks.Add(scriptRegular);
                }
                if (lang == "hi" && MMKit.Config.HindiFont != null)
                {
                    // The app's shaped Hindi (MMKitConfig.HindiWords): glyphs the kit's font doesn't have
                    var appRegular = Dynamic(MMKit.Config.HindiFont, MMKit.Config.HindiFont.name + " (app)");
                    var appBold = MMKit.Config.HindiBoldFont != null
                        ? Dynamic(MMKit.Config.HindiBoldFont, MMKit.Config.HindiBoldFont.name + " (app)") : appRegular;
                    if (appRegular != null && appBold != null && appBold != appRegular) appRegular.fontWeightTable[7].regularTypeface = appBold;
                    if (appRegular != null) regularFallbacks.Add(appRegular);
                    if (appBold != null) boldFallbacks.Add(appBold);
                }
                var fallback = TMP_Settings.defaultFontAsset;
                if (fallback != null) { regularFallbacks.Add(fallback); boldFallbacks.Add(fallback); }

                nunito.fallbackFontAssetTable = regularFallbacks;
                if (boldAsset != null) boldAsset.fallbackFontAssetTable = boldFallbacks;
                return nunito;
            }
        }

        /// <summary>True when <paramref name="font"/> is the kit's bundled Nunito chain (not an app's <see cref="MMKitConfig.Font"/>).</summary>
        internal static bool IsBundledFont(TMP_FontAsset font) => font != null && MMKit.Config.Font == null && font == Font;

        /// <summary>Chunky display font for card headlines and primary buttons; falls back to <see cref="Font"/>.</summary>
        public static TMP_FontAsset DisplayFont => MMKit.Config.DisplayFont != null ? MMKit.Config.DisplayFont : Font;

        /// <summary>Scales a canvas so 1 unit equals 1 Figma pixel on the 440 x 956 reference screen (portrait or landscape).</summary>
        public static float SetupDesignCanvas(UnityEngine.UI.CanvasScaler scaler)
        {
            const float DesignShort = 440f, DesignLong = 956f;
            float shortPx = Mathf.Max(1f, Mathf.Min(Screen.width, Screen.height));
            float longPx  = Mathf.Max(1f, Mathf.Max(Screen.width, Screen.height));
            float k = Mathf.Min(shortPx / DesignShort, longPx / DesignLong);
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ConstantPixelSize;
            scaler.scaleFactor = k;
            scaler.referencePixelsPerUnit = 100f;
            return k;
        }

        static readonly System.Collections.Generic.Dictionary<string, Sprite> gradientCache =
            new System.Collections.Generic.Dictionary<string, Sprite>();

        /// <summary>A 9-sliced rounded box filled with a top-to-bottom linear gradient.</summary>
        public static UnityEngine.UI.Image VerticalGradientBox(string name, Transform parent, Color topColor, Color bottomColor, float radius = 40f)
        {
            string key = $"{ColorUtility.ToHtmlStringRGBA(topColor)}_{ColorUtility.ToHtmlStringRGBA(bottomColor)}";
            if (!gradientCache.TryGetValue(key, out var sprite) || sprite == null)
            {
                const int size = 128, r = (int)RoundRadius;
                var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
                {
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear,
                    hideFlags = HideFlags.HideAndDontSave
                };
                var px = new Color32[size * size];
                for (int y = 0; y < size; y++)
                {
                    float t = y / (float)(size - 1);
                    Color rowColor = Color.Lerp(bottomColor, topColor, t);
                    for (int x = 0; x < size; x++)
                    {
                        float cx = Mathf.Clamp(x + 0.5f, r, size - r);
                        float cy = Mathf.Clamp(y + 0.5f, r, size - r);
                        float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy));
                        float a = Mathf.Clamp01(r - d + 0.5f);
                        px[y * size + x] = new Color(rowColor.r, rowColor.g, rowColor.b, rowColor.a * a);
                    }
                }
                tex.SetPixels32(px);
                tex.Apply();
                sprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
                    SpriteMeshType.FullRect, new Vector4(r, r, r, r));
                sprite.hideFlags = HideFlags.HideAndDontSave;
                gradientCache[key] = sprite;
            }

            var rt = Rect(name, parent);
            var img = rt.gameObject.AddComponent<UnityEngine.UI.Image>();
            img.sprite = sprite;
            img.type = UnityEngine.UI.Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = RoundRadius / Mathf.Max(0.5f, radius);
            return img;
        }

        // ── Right-to-left layout ──────────────────────────────────────────────

        /// <summary>
        /// True when kit screens should be laid out right to left: the kit's language is Arabic or Hebrew, or the app
        /// set <see cref="MMKitConfig.IsRightToLeft"/>.
        /// </summary>
        public static bool RightToLeftLayout => MMKit.Config != null
            && (MMKit.Config.IsRightToLeft || KitStrings.IsRightToLeftLanguage(KitStrings.Current));

        /// <summary>
        /// Mirrors a built screen for right-to-left languages: rows run right to left, left alignment becomes right
        /// alignment (layout groups and text), padding and free-placed rects swap sides. Images are not flipped:
        /// directional icons do that themselves with <see cref="FlipIfRightToLeft"/>. Objects with
        /// <see cref="KitKeepDirection"/> are left alone with everything under them. Does nothing in left-to-right
        /// languages. Call it once on what was just built: a second call mirrors back.
        /// </summary>
        public static void MirrorForRightToLeft(Transform root, Transform skipChildrenOf = null)
        {
            if (!RightToLeftLayout || root == null) return;
            Mirror(root, skipChildrenOf);
        }

        static void Mirror(Transform t, Transform skipChildrenOf)
        {
            if (t.GetComponent<KitKeepDirection>() != null) return;

            if (t is RectTransform rt) MirrorRect(rt);

            foreach (var group in t.GetComponents<HorizontalOrVerticalLayoutGroup>())
            {
                if (group is HorizontalLayoutGroup) group.reverseArrangement = !group.reverseArrangement;
                group.childAlignment = MirrorAnchor(group.childAlignment);
                group.padding = SwapSides(group.padding);
            }
            var grid = t.GetComponent<GridLayoutGroup>();
            if (grid != null)
            {
                grid.childAlignment = MirrorAnchor(grid.childAlignment);
                grid.padding = SwapSides(grid.padding);
                grid.startCorner = grid.startCorner == GridLayoutGroup.Corner.UpperLeft ? GridLayoutGroup.Corner.UpperRight
                                 : grid.startCorner == GridLayoutGroup.Corner.UpperRight ? GridLayoutGroup.Corner.UpperLeft
                                 : grid.startCorner == GridLayoutGroup.Corner.LowerLeft ? GridLayoutGroup.Corner.LowerRight
                                 : GridLayoutGroup.Corner.LowerLeft;
            }
            var text = t.GetComponent<TMP_Text>();
            if (text != null)
            {
                if (text.horizontalAlignment == HorizontalAlignmentOptions.Left) text.horizontalAlignment = HorizontalAlignmentOptions.Right;
                else if (text.horizontalAlignment == HorizontalAlignmentOptions.Right) text.horizontalAlignment = HorizontalAlignmentOptions.Left;
            }

            if (t == skipChildrenOf) return;
            for (int i = 0; i < t.childCount; i++) Mirror(t.GetChild(i), skipChildrenOf);
        }

        /// <summary>Reflects the rect about its parent's vertical centre line. Rects a layout group places are
        /// placed again by it, so this only matters for free-placed ones.</summary>
        static void MirrorRect(RectTransform rt)
        {
            Vector2 aMin = rt.anchorMin, aMax = rt.anchorMax, oMin = rt.offsetMin, oMax = rt.offsetMax;
            rt.pivot = new Vector2(1f - rt.pivot.x, rt.pivot.y);
            rt.anchorMin = new Vector2(1f - aMax.x, aMin.y);
            rt.anchorMax = new Vector2(1f - aMin.x, aMax.y);
            rt.offsetMin = new Vector2(-oMax.x, oMin.y);
            rt.offsetMax = new Vector2(-oMin.x, oMax.y);
        }

        static RectOffset SwapSides(RectOffset p) => new RectOffset(p.right, p.left, p.top, p.bottom);

        static TextAnchor MirrorAnchor(TextAnchor a)
        {
            switch (a)
            {
                case TextAnchor.UpperLeft:  return TextAnchor.UpperRight;
                case TextAnchor.UpperRight: return TextAnchor.UpperLeft;
                case TextAnchor.MiddleLeft: return TextAnchor.MiddleRight;
                case TextAnchor.MiddleRight: return TextAnchor.MiddleLeft;
                case TextAnchor.LowerLeft:  return TextAnchor.LowerRight;
                case TextAnchor.LowerRight: return TextAnchor.LowerLeft;
                default: return a;
            }
        }

        /// <summary>Flips an arrow or chevron that points along the reading direction (back, forward).</summary>
        public static void FlipIfRightToLeft(Graphic g)
        {
            if (g == null || !RightToLeftLayout) return;
            var s = g.rectTransform.localScale;
            g.rectTransform.localScale = new Vector3(-Mathf.Abs(s.x), s.y, s.z);
        }

        /// <summary>True when the text contains Hebrew or Arabic letters (including presentation forms).</summary>
        public static bool HasRightToLeftText(string text)
        {
            if (string.IsNullOrEmpty(text)) return false;
            foreach (char c in text)
                if ((c >= '\u0590' && c <= '\u08FF') || (c >= '\uFB1D' && c <= '\uFDFF') || (c >= '\uFE70' && c <= '\uFEFF'))
                    return true;
            return false;
        }

        static readonly System.Collections.Generic.Dictionary<TMP_FontAsset, Material> plainMaterials =
            new System.Collections.Generic.Dictionary<TMP_FontAsset, Material>();

        /// <summary>
        /// A copy of the font's material without outline, underlay, glow or dilation. A game's font asset may carry
        /// its own look (e.g. Luckiest Guy with a light blue outline for its buttons); kit screens draw plain text.
        /// Null when the font's own material is already plain.
        /// </summary>
        public static Material PlainMaterial(TMP_FontAsset font)
        {
            if (font == null || font.material == null) return null;
            if (plainMaterials.TryGetValue(font, out var cached) && cached != null) return cached;

            var source = font.material;
            bool styled = (source.HasProperty("_OutlineWidth") && source.GetFloat("_OutlineWidth") > 0f)
                          || (source.HasProperty("_FaceDilate") && source.GetFloat("_FaceDilate") != 0f)
                          || source.IsKeywordEnabled("UNDERLAY_ON") || source.IsKeywordEnabled("UNDERLAY_INNER")
                          || source.IsKeywordEnabled("OUTLINE_ON") || source.IsKeywordEnabled("GLOW_ON");
            if (!styled) { plainMaterials[font] = null; return null; }

            var m = new Material(source) { name = source.name + " (MMKit plain)", hideFlags = HideFlags.HideAndDontSave };
            if (m.HasProperty("_OutlineWidth")) m.SetFloat("_OutlineWidth", 0f);
            if (m.HasProperty("_FaceDilate")) m.SetFloat("_FaceDilate", 0f);
            if (m.HasProperty("_UnderlayColor")) m.SetColor("_UnderlayColor", new Color(0f, 0f, 0f, 0f));
            m.DisableKeyword("OUTLINE_ON");
            m.DisableKeyword("UNDERLAY_ON");
            m.DisableKeyword("UNDERLAY_INNER");
            m.DisableKeyword("GLOW_ON");
            plainMaterials[font] = m;
            return m;
        }

        public static TextMeshProUGUI Label(Transform parent, string text, float size, Color color,
            FontStyles style = FontStyles.Normal, TextAlignmentOptions align = TextAlignmentOptions.Center,
            float preferredHeight = -1f, TMP_FontAsset fontOverride = null, bool forceLtr = false)
        {
            var rt = Rect("Label", parent);
            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.fontStyle = style;
            t.alignment = align;
            t.raycastTarget = false;
            t.textWrappingMode = TextWrappingModes.Normal;
            // Only text written in a right-to-left script: an English fallback in an Arabic UI must not be reversed.
            RightToLeftText.Apply(t, !forceLtr && RightToLeftLayout && HasRightToLeftText(text));
            var resolvedFont = fontOverride != null ? fontOverride : KitUI.Font;
            // Hindi: the kit's own fonts carry pre-shaped glyphs (an app's font does not)
            DevanagariText.Apply(t, KitStrings.Current == "hi" && IsBundledFont(resolvedFont));
            if (resolvedFont != null)
            {
                t.font = resolvedFont;
                var plain = PlainMaterial(resolvedFont);
                if (plain != null) t.fontSharedMaterial = plain;
            }
            if (preferredHeight > 0f)
            {
                var le = rt.gameObject.AddComponent<UnityEngine.UI.LayoutElement>();
                le.preferredHeight = preferredHeight;
            }
            return t;
        }

        /// <summary>
        /// Tactile 3D rounded button matching the Figma Rate/Redeem design (#25C0DF face, dark bottom lip,
        /// subtle top highlight, drop shadow, and centered white label).
        /// </summary>
        public static UnityEngine.UI.Button Make3DButton(Transform parent, string text, float width, float height,
            float radius, float lipHeight, float fontSize, TMP_FontAsset font, Action onClick,
            FontStyles fontStyle = FontStyles.Normal, bool forceLtr = false)
        {
            var root = Rect(text + "_3DButton", parent);
            root.sizeDelta = new Vector2(width, height);
            var le = root.gameObject.AddComponent<UnityEngine.UI.LayoutElement>();
            le.preferredWidth = width;
            le.preferredHeight = height;
            le.minWidth = width;
            le.minHeight = height;

            // Soft drop shadow beneath the 3D lip
            Shadow(root, radius, 6f, new Color(0f, 0f, 0f, 0.24f), lipHeight * 0.85f);

            // Darker teal 3D base lip (#167082 = #25C0DF with 42% black inner shadow)
            var baseImg = Box("Lip", root, new Color32(0x16, 0x70, 0x82, 255), true, radius);
            Stretch(baseImg.rectTransform);
            baseImg.raycastTarget = true;

            // Bright top highlight ring (#51CEE7 = #25C0DF with 19% white highlight)
            var highlight = Box("Highlight", root, new Color32(0x51, 0xCE, 0xE7, 255), true, radius);
            var hrt = highlight.rectTransform;
            hrt.anchorMin = Vector2.zero;
            hrt.anchorMax = Vector2.one;
            hrt.offsetMin = new Vector2(0f, lipHeight);
            hrt.offsetMax = Vector2.zero;
            highlight.raycastTarget = false;

            // Main teal face (#25C0DF) inset slightly below the top highlight
            float topHighlight = Mathf.Max(2f, lipHeight * 0.65f);
            var face = Box("Face", root, new Color32(0x25, 0xC0, 0xDF, 255), true, Mathf.Max(4f, radius - 1f));
            var frt = face.rectTransform;
            frt.anchorMin = Vector2.zero;
            frt.anchorMax = Vector2.one;
            frt.offsetMin = new Vector2(0f, lipHeight);
            frt.offsetMax = new Vector2(0f, -topHighlight);
            face.raycastTarget = false;

            var btn = root.gameObject.AddComponent<UnityEngine.UI.Button>();
            btn.targetGraphic = face;
            var colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.04f, 1.04f, 1.04f, 1f);
            colors.pressedColor = new Color(0.86f, 0.86f, 0.86f, 1f);
            colors.selectedColor = Color.white;
            btn.colors = colors;

            var label = Label(face.transform, text, fontSize, Color.white, fontStyle,
                TextAlignmentOptions.Center, -1f, font, forceLtr);
            Stretch(label.rectTransform);
            label.margin = new Vector4(14f, 0f, 14f, 0f);
            label.characterSpacing = 2f;
            label.enableAutoSizing = true;
            label.fontSizeMax = fontSize;
            label.fontSizeMin = Mathf.Max(13f, fontSize * 0.55f);

            if (onClick != null) btn.onClick.AddListener(() => onClick());
            return btn;
        }

        /// <summary>Uppercase secondary dismiss link ("NOT NOW") with a comfortable touch hitbox.</summary>
        public static UnityEngine.UI.Button MakeTextLink(Transform parent, string text, Color color, float fontSize, Action onClick)
        {
            var hit = Box(text + "_Link", parent, new Color(1f, 1f, 1f, 0f), false);
            hit.rectTransform.sizeDelta = new Vector2(220f, 32f);
            var le = hit.gameObject.AddComponent<UnityEngine.UI.LayoutElement>();
            le.preferredWidth = 220f;
            le.preferredHeight = 28f;
            le.minHeight = 28f;

            var btn = hit.gameObject.AddComponent<UnityEngine.UI.Button>();
            btn.targetGraphic = hit;

            var label = Label(hit.transform, text, fontSize, color, FontStyles.Bold);
            Stretch(label.rectTransform);
            label.characterSpacing = 6f;
            label.enableAutoSizing = true;
            label.fontSizeMax = fontSize;
            label.fontSizeMin = 11f;

            if (onClick != null) btn.onClick.AddListener(() => onClick());
            return btn;
        }

        public static Button MakeButton(Transform parent, string text, Color color, Action onClick,
            float fontSize = 40f, float height = -1f, float radius = 24f)
        {
            var img = Box(text + "_Button", parent, color, true, radius);
            var btn = img.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            var colors = btn.colors;
            colors.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
            colors.highlightedColor = Color.white;
            colors.selectedColor = Color.white;
            btn.colors = colors;
            if (height > 0f)
            {
                var le = img.gameObject.AddComponent<LayoutElement>();
                le.preferredHeight = height;
            }

            var label = Label(btn.transform, text, fontSize, Color.white, FontStyles.Bold);
            Stretch(label.rectTransform);
            label.margin = new Vector4(12, 0, 12, 0);
            label.enableAutoSizing = true;
            label.fontSizeMax = fontSize;
            label.fontSizeMin = fontSize * 0.5f;

            if (onClick != null) btn.onClick.AddListener(() => onClick());
            return btn;
        }

        public static GridLayoutGroup Grid(Transform parent, int columns, Vector2 cell, float spacing)
        {
            var rt = Rect("Grid", parent);
            var g = rt.gameObject.AddComponent<GridLayoutGroup>();
            g.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            g.constraintCount = columns;
            g.cellSize = cell;
            g.spacing = new Vector2(spacing, spacing);
            g.childAlignment = TextAnchor.UpperCenter;
            return g;
        }

        public static IEnumerator Fade(CanvasGroup g, float from, float to, float duration)
        {
            float t = 0f;
            g.alpha = from;
            while (t < duration)
            {
                t += Time.unscaledDeltaTime;
                g.alpha = Mathf.Lerp(from, to, Mathf.Clamp01(t / duration));
                yield return null;
            }
            g.alpha = to;
        }
    }
}
