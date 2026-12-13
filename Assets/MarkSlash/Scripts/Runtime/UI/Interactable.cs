using UnityEngine.UI;

namespace MarkSlash.UI
{
    public static class Interactable
    {
        // Sets the state and shows the matching tint right away instead of fading into it.
        public static void Set(Selectable selectable, bool value)
        {
            if (selectable == null)
                return;
            selectable.interactable = value;
            var graphic = selectable.targetGraphic;
            if (graphic == null || selectable.transition != Selectable.Transition.ColorTint)
                return;
            var colors = selectable.colors;
            var tint = (value ? colors.normalColor : colors.disabledColor) * colors.colorMultiplier;
            graphic.CrossFadeColor(tint, 0f, true, true);
        }
    }
}
