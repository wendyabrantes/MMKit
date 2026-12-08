using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MightyMinds.Kit
{
    /// <summary>
    /// Parental gate restyled to the Figma Rate/2 design: purple-pink gradient card, "Grown-ups only"
    /// header, context subtitle, two boxed answer slots, 2x5 tactile teal keys, and "NOT NOW" dismiss.
    /// Three wrong answers cancel. Use <see cref="MMKit.RequireGate"/> rather than calling directly.
    /// </summary>
    internal sealed class GateView : KitView
    {
        const int MaxFails = 3;

        static readonly Color GradTop      = new Color32(0xB0, 0x83, 0xFF, 255);
        static readonly Color GradBottom   = new Color32(0xFF, 0xB2, 0xFB, 255);
        static readonly Color InnerLip     = new Color32(0xC2, 0x85, 0xC6, 255);
        static readonly Color ProblemColor = new Color32(0x5F, 0x37, 0x85, 255);
        static readonly Color DismissColor = new Color(0x5F / 255f, 0x37 / 255f, 0x85 / 255f, 0.85f);
        static readonly Color ErrorColor   = new Color(0.85f, 0.2f, 0.2f, 1f);

        string subtitle;
        Action onPass, onCancel;
        RectTransform sumBoxRt;
        TextMeshProUGUI equationLabel;
        TextMeshProUGUI slot1Label, slot2Label;
        UnityEngine.UI.Image slot1Border, slot2Border;
        int a, b, answer, fails;
        string input = "";
        bool busy;
        int lastW, lastH;

        // Spoken "Ask a grown-up to help!" (MMKitConfig.GateVoiceEnabled / VoiceLanguage / GateVoice)
        const string VoicePath = "MMKit/Voice/gate_grownup_";
        const int MaxVoicePlays = 4;
        const float VoiceDelay = 0.35f, IdleReplay = 8f, MinVoiceGap = 3f;
        AudioSource voice;
        int voicePlays;
        bool speaking;
        float lastVoiceAt = float.NegativeInfinity, nextIdleVoiceAt = float.PositiveInfinity;

        public static void Show(string subtitle, Action onPass, Action onCancel)
        {
            var v = Create<GateView>("MMKit_ParentalGate");
            v.subtitle = subtitle;
            v.onPass = onPass;
            v.onCancel = onCancel;
            v.Open();
            v.StartVoice();
        }

        /// <summary>The kit's clip for <paramref name="code"/> ("zh-Hant", then "zh"), else English.</summary>
        internal static AudioClip LoadVoice(string code)
        {
            AudioClip clip = null;
            if (!string.IsNullOrEmpty(code))
            {
                clip = Resources.Load<AudioClip>(VoicePath + code);
                int dash = code.IndexOf('-');
                if (clip == null && dash > 0) clip = Resources.Load<AudioClip>(VoicePath + code.Substring(0, dash));
            }
            return clip != null ? clip : Resources.Load<AudioClip>(VoicePath + "en");
        }

        void StartVoice()
        {
            var config = MMKit.Config;
            if (!config.GateVoiceEnabled) return;

            AudioClip clip = null;
            try
            {
                clip = config.GateVoice != null
                    ? config.GateVoice()
                    : LoadVoice(!string.IsNullOrEmpty(config.VoiceLanguage) ? config.VoiceLanguage : KitStrings.Current);
            }
            catch (Exception e) { Debug.LogWarning($"[MMKit] Gate voice failed: {e.Message}"); }
            if (clip == null) return;

            voice = gameObject.AddComponent<AudioSource>();
            voice.clip = clip;
            voice.playOnAwake = false;
            voice.loop = false;
            voice.spatialBlend = 0f;
            voice.ignoreListenerPause = true;
            nextIdleVoiceAt = Time.unscaledTime + VoiceDelay;   // the first play, once the card has faded in
        }

        void PlayVoice()
        {
            if (voice == null || voicePlays >= MaxVoicePlays || voice.isPlaying) return;
            voicePlays++;
            lastVoiceAt = Time.unscaledTime;
            voice.Play();
            SetSpeaking(true);
            nextIdleVoiceAt = lastVoiceAt + voice.clip.length + IdleReplay;
        }

        void StopVoice()
        {
            if (voice != null) voice.Stop();
            SetSpeaking(false);
            nextIdleVoiceAt = float.PositiveInfinity;
        }

        // Tells the game (MMKit.GateVoiceSpeaking), so it can turn its music down while the line plays
        void SetSpeaking(bool on)
        {
            if (speaking == on) return;
            speaking = on;
            MMKit.RaiseGateVoiceSpeaking(on);
        }

        protected override void OnDestroy()
        {
            SetSpeaking(false);
            base.OnDestroy();
        }

        protected override void Update()
        {
            if (voice != null && !busy && Time.unscaledTime >= nextIdleVoiceAt) PlayVoice();
            if (speaking && (voice == null || !voice.isPlaying)) SetSpeaking(false);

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

            var backdrop = MakeBackdrop(0.60f);
            var backdropBtn = backdrop.gameObject.AddComponent<UnityEngine.UI.Button>();
            backdropBtn.transition = Selectable.Transition.None;
            backdropBtn.onClick.AddListener(Cancel);

            // Outer 5px white border frame (384 wide, radius 48)
            var outerWhite = KitUI.Box("Card", transform, Color.white, true, 48f);
            Card = outerWhite.rectTransform;
            Card.anchorMin = Card.anchorMax = Card.pivot = new Vector2(0.5f, 0.5f);
            Card.sizeDelta = new Vector2(384f, 0f);

            KitUI.ShadowUnderCard(outerWhite, 48f, 32f, new Color(0f, 0f, 0f, 0.25f), 12f);

            // Darker bottom inner lip inside the 5px white border (matches Figma -15px inner shadow)
            var lip = KitUI.Box("GradientLip", Card, InnerLip, true, 43f);
            lip.raycastTarget = false;
            var lipLe = lip.gameObject.AddComponent<LayoutElement>();
            lipLe.ignoreLayout = true;
            KitUI.Stretch(lip.rectTransform);
            lip.rectTransform.offsetMin = new Vector2(5f, 5f);
            lip.rectTransform.offsetMax = new Vector2(-5f, -5f);

            // Linear purple -> pink gradient surface inset above the bottom lip
            var grad = KitUI.VerticalGradientBox("GradientFill", Card, GradTop, GradBottom, 43f);
            grad.raycastTarget = false;
            var gradLe = grad.gameObject.AddComponent<LayoutElement>();
            gradLe.ignoreLayout = true;
            KitUI.Stretch(grad.rectTransform);
            grad.rectTransform.offsetMin = new Vector2(5f, 15f);
            grad.rectTransform.offsetMax = new Vector2(-5f, -5f);

            var vStack = outerWhite.gameObject.AddComponent<VerticalLayoutGroup>();
            vStack.padding = new RectOffset(28, 28, 36, 30);
            vStack.spacing = 16f;
            vStack.childAlignment = TextAnchor.UpperCenter;
            vStack.childControlWidth = true;
            vStack.childControlHeight = true;
            vStack.childForceExpandWidth = false;
            vStack.childForceExpandHeight = false;

            var fitter = outerWhite.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            bool hasDisplay = MMKit.Config.DisplayFont != null;

            // 1. "Grown-ups only" display title
            var heading = KitUI.Label(Card,
                MMKit.T("kit.gate.title", "Grown-ups only"),
                32f, Color.white, hasDisplay ? FontStyles.Normal : FontStyles.Bold,
                TextAlignmentOptions.Center, -1f, KitUI.DisplayFont);
            var headingLe = heading.gameObject.AddComponent<LayoutElement>();
            headingLe.preferredWidth = 320f;
            headingLe.minWidth = 320f;

            // 2. Context subtitle ("Solve the sum to open the rating." / default hint)
            string subText = !string.IsNullOrEmpty(subtitle)
                ? subtitle
                : MMKit.T("kit.gate.hint", "Solve the problem to continue\u2026");
            var sub = KitUI.Label(Card, subText, 17f, new Color(1f, 1f, 1f, 0.92f),
                FontStyles.Normal, TextAlignmentOptions.Center);
            sub.lineSpacing = 6f;
            var subLe = sub.gameObject.AddComponent<LayoutElement>();
            subLe.preferredWidth = 320f;
            subLe.minWidth = 320f;

            // 3. White rounded sum box (328 x 96, radius 24) with equation + 2 digit slots
            var sumOuter = KitUI.Box("Sum", Card, Color.white, true, 24f);
            sumOuter.raycastTarget = false;
            sumBoxRt = sumOuter.rectTransform;
            var sumLe = sumOuter.gameObject.AddComponent<LayoutElement>();
            sumLe.preferredWidth = 328f;
            sumLe.preferredHeight = 96f;
            sumLe.minWidth = 328f;
            sumLe.minHeight = 96f;

            var sumInner = KitUI.Box("SumInner", sumOuter.transform, Color.white, true, 23f);
            sumInner.raycastTarget = false;
            KitUI.Stretch(sumInner.rectTransform);   // plain white box, no inner shadow

            var sumRow = sumInner.gameObject.AddComponent<HorizontalLayoutGroup>();
            sumRow.padding = new RectOffset(14, 14, 0, 0);
            sumRow.spacing = 8f;
            sumRow.childAlignment = TextAnchor.MiddleCenter;
            sumRow.childControlWidth = true;
            sumRow.childControlHeight = true;
            sumRow.childForceExpandWidth = false;
            sumRow.childForceExpandHeight = false;

            // Same font as the keypad digits (not the display font), so the sum reads like the keys.
            equationLabel = KitUI.Label(sumInner.transform, "", 42f, ProblemColor, FontStyles.Bold,
                TextAlignmentOptions.MidlineRight, -1f, KitUI.Font, forceLtr: true);
            equationLabel.textWrappingMode = TextWrappingModes.NoWrap;

            BuildDigitSlot(sumInner.transform, hasDisplay, out slot1Border, out slot1Label);
            BuildDigitSlot(sumInner.transform, hasDisplay, out slot2Border, out slot2Label);

            // 4. Keypad: 2 rows x 5 columns (1-5, 6-0), 58x58 keys, 10px gap
            var keypad = KitUI.Rect("Keypad", Card);
            var keypadStack = keypad.gameObject.AddComponent<VerticalLayoutGroup>();
            keypadStack.spacing = 10f;
            keypadStack.childAlignment = TextAnchor.MiddleCenter;
            keypadStack.childControlWidth = true;
            keypadStack.childControlHeight = true;
            keypadStack.childForceExpandWidth = false;
            keypadStack.childForceExpandHeight = false;

            BuildKeypadRow(keypad, 1, 5);
            BuildKeypadRow(keypad, 6, 10);

            // 5. "NOT NOW" dismiss button at bottom
            KitUI.MakeTextLink(Card,
                MMKit.T("kit.review.not_now", "Not now").ToUpperInvariant(),
                DismissColor, 15f, Cancel);

            NewProblem();
        }

        static void BuildDigitSlot(Transform parent, bool hasDisplay, out UnityEngine.UI.Image border, out TextMeshProUGUI digitLabel)
        {
            border = KitUI.Box("DigitSlot", parent, ProblemColor, true, 12f);
            border.raycastTarget = false;
            var le = border.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = 44f;
            le.preferredHeight = 58f;
            le.minWidth = 44f;
            le.minHeight = 58f;

            var inner = KitUI.Box("Inner", border.transform, Color.white, true, 10f);
            inner.raycastTarget = false;
            KitUI.Stretch(inner.rectTransform);
            inner.rectTransform.offsetMin = new Vector2(2f, 2f);
            inner.rectTransform.offsetMax = new Vector2(-2f, -2f);

            digitLabel = KitUI.Label(inner.transform, "", 38f, ProblemColor, FontStyles.Bold,
                TextAlignmentOptions.Center, -1f, KitUI.Font, forceLtr: true);
            KitUI.Stretch(digitLabel.rectTransform);
        }

        void BuildKeypadRow(Transform parent, int fromInclusive, int toInclusive)
        {
            var row = KitUI.Rect("Row", parent);
            var h = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 10f;
            h.childAlignment = TextAnchor.MiddleCenter;
            h.childControlWidth = true;
            h.childControlHeight = true;
            h.childForceExpandWidth = false;
            h.childForceExpandHeight = false;

            for (int d = fromInclusive; d <= toInclusive; d++)
            {
                int digit = d % 10;
                KitUI.Make3DButton(row, digit.ToString(), 58f, 62f, 16f, 4f, 28f, KitUI.Font,
                    () => OnDigit(digit), FontStyles.Bold, forceLtr: true);
            }
        }

        void NewProblem()
        {
            a = UnityEngine.Random.Range(11, 40);
            b = UnityEngine.Random.Range(3, 10);
            answer = a + b;
            input = "";
            Refresh();
        }

        void Refresh(Color? tint = null)
        {
            Color c = tint ?? ProblemColor;
            equationLabel.text = $"{a} + {b} =";
            equationLabel.color = c;

            slot1Label.text = input.Length > 0 ? input.Substring(0, 1) : "";
            slot2Label.text = input.Length > 1 ? input.Substring(1, 1) : "";
            slot1Label.color = c;
            slot2Label.color = c;

            Color borderCol = tint ?? new Color(ProblemColor.r, ProblemColor.g, ProblemColor.b, 0.45f);
            slot1Border.color = input.Length > 0 || tint.HasValue ? c : borderCol;
            slot2Border.color = input.Length > 1 || tint.HasValue ? c : borderCol;
        }

        void OnDigit(int d)
        {
            if (busy || input.Length >= 2) return;
            if (voice != null && !voice.isPlaying) nextIdleVoiceAt = Time.unscaledTime + IdleReplay;   // a tap: wait again
            input += d;
            Refresh();
            if (input.Length == 2) StartCoroutine(Validate());
        }

        void Cancel()
        {
            if (busy) return;
            busy = true;
            StopVoice();
            Close(onCancel);
        }

        IEnumerator Validate()
        {
            busy = true;
            bool ok = int.TryParse(input, out int n) && n == answer;
            Refresh(ok ? MMKit.Config.Positive : ErrorColor);
            yield return new WaitForSecondsRealtime(0.4f);

            if (ok) { StopVoice(); Close(onPass); yield break; }

            fails++;
            yield return Shake();
            if (fails >= MaxFails) { StopVoice(); Close(onCancel); yield break; }

            NewProblem();
            busy = false;
            // A wrong answer is most likely the child: say it again, unless it has only just played.
            if (Time.unscaledTime - lastVoiceAt >= MinVoiceGap) PlayVoice();
        }

        IEnumerator Shake()
        {
            if (sumBoxRt == null) yield break;
            Vector2 origin = sumBoxRt.anchoredPosition;
            for (float t = 0f; t < 0.35f; t += Time.unscaledDeltaTime)
            {
                sumBoxRt.anchoredPosition = origin + new Vector2(Mathf.Sin(t * 60f) * 14f * (1f - t / 0.35f), 0f);
                yield return null;
            }
            sumBoxRt.anchoredPosition = origin;
        }
    }
}
