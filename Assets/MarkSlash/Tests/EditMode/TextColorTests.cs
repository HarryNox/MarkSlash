using MarkSlash.Theming;
using MarkSlash.Visuals;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace MarkSlash.Tests
{
    public class TextColorTests
    {
        static readonly Color UnityTextGray = new Color32(50, 50, 50, 255);

        static Color DefaultCameraBackground()
        {
            var go = new GameObject("Camera");
            try
            {
                return go.AddComponent<Camera>().backgroundColor;
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void ContrastRatioMatchesTheWcagFormula()
        {
            Assert.AreEqual(21f, Contrast.Ratio(Color.white, Color.black), 0.01f);
            Assert.AreEqual(1f, Contrast.Ratio(Color.gray, Color.gray), 0.001f);
            Assert.AreEqual(4.54f, Contrast.Ratio(Color.white, new Color32(0x76, 0x76, 0x76, 255)), 0.01f);
            Assert.AreEqual(Contrast.Ratio(Color.red, Color.blue), Contrast.Ratio(Color.blue, Color.red), 1e-6f);
        }

        [Test]
        public void UnityDefaultTextGrayIsUnreadableOnTheDefaultCameraColor()
        {
            var background = DefaultCameraBackground();
            Assert.AreEqual(49, Mathf.RoundToInt(background.r * 255f));
            Assert.AreEqual(77, Mathf.RoundToInt(background.g * 255f));
            Assert.AreEqual(121, Mathf.RoundToInt(background.b * 255f));
            Assert.Less(Contrast.Ratio(UnityTextGray, background), 2f);
        }

        [Test]
        public void ThemeTextOnBackgroundIsWhiteAndReadableOnTheNeonBackground()
        {
            var background = NeonPalette.Background;
            var fresh = ScriptableObject.CreateInstance<Theme>();
            try
            {
                Assert.AreEqual(Color.white, fresh.TextOnBackground);
                Assert.AreEqual(0f, fresh.TextOutline.r);
                Assert.AreEqual(0f, fresh.TextOutline.g);
                Assert.AreEqual(0f, fresh.TextOutline.b);
                Assert.Greater(fresh.TextOutline.a, 0f, "a thin outline by default");
                Assert.Less(fresh.TextOutline.a, 1f);
            }
            finally
            {
                Object.DestroyImmediate(fresh);
            }

            var project = AssetDatabase.LoadAssetAtPath<Theme>("Assets/MarkSlash/Data/Theme.asset");
            Assert.AreEqual(Color.white, project.TextOnBackground);
            float ratio = Contrast.Ratio(project.TextOnBackground, background);
            Assert.GreaterOrEqual(ratio, Contrast.ReadableText, $"contrast {ratio:0.00}:1");
        }

        // Every color the interface draws text in (and every enemy color, which tints symbols and
        // popups) stands out from the dark background by at least 4.5:1.
        [Test]
        public void EveryTextAndAccentColorIsReadableOnTheNeonBackground()
        {
            var colors = new (string name, Color color)[]
            {
                ("Text", NeonPalette.Text), ("TextDim", NeonPalette.TextDim), ("Hero", NeonPalette.Hero),
                ("Gold", NeonPalette.Gold), ("Danger", NeonPalette.Danger), ("Normal", NeonPalette.Normal),
                ("Multi", NeonPalette.Multi), ("Rush", NeonPalette.Rush), ("Swoop", NeonPalette.Swoop),
                ("Armored", NeonPalette.Armored), ("Boss", NeonPalette.Boss),
            };
            foreach (var (name, color) in colors)
            {
                float ratio = Contrast.Ratio(color, NeonPalette.Background);
                TestContext.WriteLine($"{name}: {ratio:0.00}:1");
                Assert.GreaterOrEqual(ratio, Contrast.ReadableText, $"{name} {color}: {ratio:0.00}:1");
            }
        }

        [Test]
        public void ThemedTextTakesTheThemeColorsAndFallsBackToTheDefaults()
        {
            var go = new GameObject("Label", typeof(RectTransform));
            var theme = ScriptableObject.CreateInstance<Theme>();
            try
            {
                var text = go.AddComponent<Text>();
                var outline = go.AddComponent<Outline>();
                var themed = go.AddComponent<ThemedText>();

                theme.TextOnBackground = new Color(1f, 0.9f, 0.2f);
                theme.TextOutline = new Color(0.3f, 0f, 0f, 0.8f);
                themed.Apply(theme);
                Assert.AreEqual(theme.TextOnBackground, text.color);
                Assert.AreEqual(theme.TextOutline, outline.effectColor);
                Assert.IsTrue(outline.enabled);

                theme.TextOutline = new Color(0f, 0f, 0f, 0f);
                themed.Apply(theme);
                Assert.IsFalse(outline.enabled, "alpha 0 turns the outline off");

                themed.Apply(null);
                Assert.AreEqual(Theme.DefaultTextOnBackground, text.color);
                Assert.AreEqual(Theme.DefaultTextOutline, outline.effectColor);
                Assert.IsTrue(outline.enabled);
            }
            finally
            {
                Object.DestroyImmediate(go);
                Object.DestroyImmediate(theme);
            }
        }
    }
}
