using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MightyMinds.Kit.Tests
{
    /// <summary>KitUI.MirrorForRightToLeft: how a built screen is mirrored for Arabic and Hebrew.</summary>
    public class RightToLeftLayoutTests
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

        RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            if (parent != null) go.transform.SetParent(parent, false);
            else root = go;
            return (RectTransform)go.transform;
        }

        [Test]
        public void LeftToRight_ChangesNothing()
        {
            scope.Config.IsRightToLeft = false;
            var rt = NewRect("Root", null);
            var h = rt.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.childAlignment = TextAnchor.MiddleLeft;

            KitUI.MirrorForRightToLeft(rt);

            Assert.IsFalse(h.reverseArrangement);
            Assert.AreEqual(TextAnchor.MiddleLeft, h.childAlignment);
        }

        [Test]
        public void RightToLeft_MirrorsRowsAlignmentPaddingAndText()
        {
            scope.Config.IsRightToLeft = true;
            var rt = NewRect("Root", null);
            var h = rt.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.childAlignment = TextAnchor.MiddleLeft;
            h.padding = new RectOffset(10, 30, 1, 2);
            var label = NewRect("Label", rt).gameObject.AddComponent<TextMeshProUGUI>();
            label.alignment = TextAlignmentOptions.TopLeft;

            KitUI.MirrorForRightToLeft(rt);

            Assert.IsTrue(h.reverseArrangement, "row runs right to left");
            Assert.AreEqual(TextAnchor.MiddleRight, h.childAlignment);
            Assert.AreEqual(30, h.padding.left);
            Assert.AreEqual(10, h.padding.right);
            Assert.AreEqual(TextAlignmentOptions.TopRight, label.alignment);
        }

        [Test]
        public void RightToLeft_MovesAFreePlacedRectToTheOtherSide()
        {
            scope.Config.IsRightToLeft = true;
            var parent = NewRect("Root", null);
            parent.sizeDelta = new Vector2(400f, 100f);
            var bar = NewRect("Sidebar", parent);
            bar.anchorMin = new Vector2(0f, 0f);
            bar.anchorMax = new Vector2(0f, 1f);
            bar.pivot = new Vector2(0f, 0.5f);
            bar.sizeDelta = new Vector2(100f, 0f);
            bar.anchoredPosition = new Vector2(20f, 0f);   // spans x 20..120 from the left edge

            KitUI.MirrorForRightToLeft(parent);

            var corners = new Vector3[4];
            bar.GetLocalCorners(corners);
            float left = bar.localPosition.x + corners[0].x, right = bar.localPosition.x + corners[2].x;
            Assert.AreEqual(200f - 120f, left, 0.01f, "now spans 120..20 from the right edge");
            Assert.AreEqual(200f - 20f, right, 0.01f);
        }

        [Test]
        public void KeepDirection_IsLeftAlone()
        {
            scope.Config.IsRightToLeft = true;
            var rt = NewRect("Root", null);
            var pad = NewRect("Numpad", rt);
            pad.gameObject.AddComponent<KitKeepDirection>();
            var h = NewRect("Row", pad).gameObject.AddComponent<HorizontalLayoutGroup>();

            KitUI.MirrorForRightToLeft(rt);

            Assert.IsFalse(h.reverseArrangement);
        }

        [Test]
        public void RightToLeftText_TurnsKerningOffAndBackOn()
        {
            var label = NewRect("Label", null).gameObject.AddComponent<TextMeshProUGUI>();
            Assert.Contains(UnityEngine.TextCore.OTL_FeatureTag.kern, label.fontFeatures, "TextMeshPro kerns by default");

            RightToLeftText.Apply(label, true);
            Assert.IsFalse(label.fontFeatures.Contains(UnityEngine.TextCore.OTL_FeatureTag.kern), "no kerning right to left");
            Assert.IsTrue(label.isRightToLeftText);

            RightToLeftText.Apply(label, false);
            Assert.Contains(UnityEngine.TextCore.OTL_FeatureTag.kern, label.fontFeatures, "kerning back left to right");
            Assert.IsFalse(label.isRightToLeftText);
        }

        [Test]
        public void LeftToRightText_KeepsAKerningChoiceItDidNotMake()
        {
            var label = NewRect("Label", null).gameObject.AddComponent<TextMeshProUGUI>();
            label.fontFeatures = new System.Collections.Generic.List<UnityEngine.TextCore.OTL_FeatureTag>();   // the app turned kerning off

            RightToLeftText.Apply(label, false);
            Assert.IsEmpty(label.fontFeatures);
        }
    }
}
