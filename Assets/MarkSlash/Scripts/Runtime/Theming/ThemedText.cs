using UnityEngine;
using UnityEngine.UI;

namespace MarkSlash.Theming
{
    // Text drawn straight on the background (not on a button or panel). Takes its colors from the theme.
    [RequireComponent(typeof(Text))]
    public class ThemedText : MonoBehaviour
    {
        public void Apply(Theme theme)
        {
            var color = theme != null ? theme.TextOnBackground : Theme.DefaultTextOnBackground;
            var outlineColor = theme != null ? theme.TextOutline : Theme.DefaultTextOutline;
            GetComponent<Text>().color = color;
            var outline = GetComponent<Outline>();
            if (outline != null)
            {
                outline.effectColor = outlineColor;
                outline.enabled = outlineColor.a > 0f;
            }
        }
    }
}
