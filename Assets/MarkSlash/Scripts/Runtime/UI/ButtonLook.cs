using MarkSlash.Visuals;
using UnityEngine;
using UnityEngine.UI;

namespace MarkSlash.UI
{
    // The two button tints: the lit (pink) one for the suggested choice, the plain (cyan) one.
    public static class ButtonLook
    {
        public static Color PrimaryTint => Color.Lerp(Color.white, NeonPalette.AccentHot, 0.8f);
        public static Color PlainTint => Color.Lerp(Color.white, NeonPalette.Hero, 0.7f);

        public static void SetPrimary(Button button, bool primary)
        {
            if (button == null)
                return;
            if (button.targetGraphic != null)
                button.targetGraphic.color = primary ? PrimaryTint : PlainTint;
            var label = button.GetComponentInChildren<Text>(true);
            if (label != null)
                label.color = primary ? Color.white : NeonPalette.Text;
        }

        public static bool IsPrimary(Button button) =>
            button != null && button.targetGraphic != null && button.targetGraphic.color == PrimaryTint;
    }
}
