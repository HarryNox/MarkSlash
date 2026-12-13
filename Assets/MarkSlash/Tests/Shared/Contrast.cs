using UnityEngine;

namespace MarkSlash.Tests
{
    // WCAG 2 relative luminance and contrast ratio, for sRGB colors as set in the Inspector.
    public static class Contrast
    {
        public const float ReadableText = 4.5f;

        public static float Luminance(Color c)
        {
            return 0.2126f * Channel(c.r) + 0.7152f * Channel(c.g) + 0.0722f * Channel(c.b);
        }

        public static float Ratio(Color a, Color b) => Ratio(Luminance(a), Luminance(b));

        public static float Ratio(float luminanceA, float luminanceB)
        {
            float hi = Mathf.Max(luminanceA, luminanceB);
            float lo = Mathf.Min(luminanceA, luminanceB);
            return (hi + 0.05f) / (lo + 0.05f);
        }

        static float Channel(float v)
        {
            v = Mathf.Clamp01(v);
            return v <= 0.04045f ? v / 12.92f : Mathf.Pow((v + 0.055f) / 1.055f, 2.4f);
        }
    }
}
