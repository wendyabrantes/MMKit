using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MightyMinds.Kit
{
    /// <summary>
    /// Friendly parent-facing rating ask card (Figma: MMKit_Rate_&amp;_Redeem / Rate/1 Ask).
    /// Shown at a calm pause before the parental gate and native store review window.
    /// </summary>
    internal sealed class RatePromptView : KitView
    {
        static readonly Color BadgeBg    = new Color(0xEC / 255f, 0xE2 / 255f, 0xAF / 255f, 0.70f);
        static readonly Color BadgeText  = new Color32(0x75, 0x63, 0x53, 255);
        static readonly Color TitleBlue  = new Color32(0x00, 0x74, 0xC3, 255);
        static readonly Color BodyBrown  = new Color(0x44 / 255f, 0x19 / 255f, 0x16 / 255f, 0.85f);
        static readonly Color NotNowWarm = new Color32(0xBB, 0xA8, 0x89, 255);

        Action onRate, onDismiss;
        bool busy;
        int lastW, lastH;

        public static void Show(Action onRate, Action onDismiss)
        {
            var v = Create<RatePromptView>("MMKit_RatePrompt");
            v.onRate = onRate;
            v.onDismiss = onDismiss;
            v.Open();
        }

        protected override void Update()
        {
            if (Screen.width != lastW || Screen.height != lastH)
            {
                lastW = Screen.width;
                lastH = Screen.height;
                var scaler = GetComponent<CanvasScaler>();
                if (scaler != null) KitUI.SetupDesignCanvas(scaler);
            }
        }

        protected override void Build()
        {
            lastW = Screen.width;
            lastH = Screen.height;
            KitUI.SetupDesignCanvas(GetComponent<CanvasScaler>());

            var backdrop = MakeBackdrop(0.55f);
            var backdropBtn = backdrop.gameObject.AddComponent<UnityEngine.UI.Button>();
            backdropBtn.transition = Selectable.Transition.None;
            backdropBtn.onClick.AddListener(Dismiss);

            var cardImg = KitUI.Box("Card", transform, Color.white, true, 40f);
            Card = cardImg.rectTransform;
            Card.anchorMin = Card.anchorMax = Card.pivot = new Vector2(0.5f, 0.5f);
            Card.sizeDelta = new Vector2(384f, 0f);

            KitUI.ShadowUnderCard(cardImg, 40f, 32f, new Color(0f, 0f, 0f, 0.25f), 12f);

            var vStack = cardImg.gameObject.AddComponent<VerticalLayoutGroup>();
            vStack.padding = new RectOffset(28, 28, 48, 48);
            vStack.spacing = 14f;
            vStack.childAlignment = TextAnchor.UpperCenter;
            vStack.childControlWidth = true;
            vStack.childControlHeight = true;
            vStack.childForceExpandWidth = false;
            vStack.childForceExpandHeight = false;

            var fitter = cardImg.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            // 1. "FOR GROWN-UPS" pill badge
            var badge = KitUI.Box("Badge", Card, BadgeBg, true, 15f);
            badge.raycastTarget = false;
            // A sliced Image reports its sprite's corners (96 units) as its preferred height: pin the pill's height.
            var badgeLe = badge.gameObject.AddComponent<LayoutElement>();
            badgeLe.minHeight = badgeLe.preferredHeight = 30f;
            badgeLe.flexibleHeight = 0f;
            var badgeLayout = badge.gameObject.AddComponent<HorizontalLayoutGroup>();
            badgeLayout.padding = new RectOffset(14, 14, 6, 6);
            badgeLayout.childAlignment = TextAnchor.MiddleCenter;
            badgeLayout.childControlWidth = true;
            badgeLayout.childControlHeight = true;
            badgeLayout.childForceExpandWidth = false;
            badgeLayout.childForceExpandHeight = false;

            var badgeLabel = KitUI.Label(badge.transform,
                MMKit.T("kit.review.badge", "FOR GROWN-UPS").ToUpperInvariant(),
                13f, BadgeText, FontStyles.Bold);
            badgeLabel.characterSpacing = 6f;
            badgeLabel.textWrappingMode = TextWrappingModes.NoWrap;

            // 2. Headline ("Made by two friends")
            bool hasDisplay = MMKit.Config.DisplayFont != null;
            var title = KitUI.Label(Card,
                MMKit.T("kit.review.title", "Made by two friends"),
                32f, TitleBlue, hasDisplay ? FontStyles.Normal : FontStyles.Bold,
                TextAlignmentOptions.Center, -1f, KitUI.DisplayFont);
            title.lineSpacing = -4f;
            var titleLe = title.gameObject.AddComponent<LayoutElement>();
            titleLe.preferredWidth = 320f;
            titleLe.minWidth = 320f;

            // 3. Warm body message
            var body = KitUI.Label(Card,
                MMKit.T("kit.review.body", "We make calm, ad-free games for little ones. A quick rating helps other families find us."),
                19f, BodyBrown, FontStyles.Normal, TextAlignmentOptions.Center);
            body.lineSpacing = 8f;
            var bodyLe = body.gameObject.AddComponent<LayoutElement>();
            bodyLe.preferredWidth = 320f;
            bodyLe.minWidth = 320f;

            // 4. 4px extra breathing room before primary CTA (matches Figma spacer frame)
            var spacer = KitUI.Rect("Spacer", Card);
            var spacerLe = spacer.gameObject.AddComponent<LayoutElement>();
            spacerLe.preferredWidth = 10f;
            spacerLe.preferredHeight = 4f;

            // 5. Primary 3D "Rate us" button
            KitUI.Make3DButton(Card,
                MMKit.T("kit.review.cta", "Rate us"),
                300f, 68f, 24f, 6f, 26f, KitUI.DisplayFont, ChooseRate,
                hasDisplay ? FontStyles.Normal : FontStyles.Bold);

            // 6. "NOT NOW" secondary link
            KitUI.MakeTextLink(Card,
                MMKit.T("kit.review.not_now", "Not now").ToUpperInvariant(),
                NotNowWarm, 15f, Dismiss);
        }

        void ChooseRate()
        {
            if (busy) return;
            busy = true;
            Close(onRate);
        }

        void Dismiss()
        {
            if (busy) return;
            busy = true;
            Close(onDismiss);
        }
    }
}
