using MarkSlash.Theming;
using UnityEngine;
using UnityEngine.UI;

namespace MarkSlash.UI
{
    // Without theme sprites, earned stars are solid black and missing ones a faint black.
    public class StarsView : MonoBehaviour
    {
        [SerializeField] Image[] stars;
        [SerializeField, Range(0f, 1f)] float emptyAlpha = 0.15f;

        public int Shown { get; private set; }
        public Image[] Images => stars;

        public void Show(int count, Theme theme)
        {
            Shown = Mathf.Clamp(count, 0, stars != null ? stars.Length : 0);
            if (stars == null)
                return;
            var filled = theme != null ? theme.Get(ThemeSlot.StarFilled) : null;
            var empty = theme != null ? theme.Get(ThemeSlot.StarEmpty) : null;
            for (int i = 0; i < stars.Length; i++)
            {
                var image = stars[i];
                if (image == null)
                    continue;
                bool on = i < Shown;
                var sprite = on ? filled : empty;
                if (sprite != null)
                {
                    image.sprite = sprite;
                    image.color = Color.white;
                }
                else if (filled != null)
                {
                    image.sprite = filled;
                    image.color = new Color(1f, 1f, 1f, emptyAlpha);
                }
                else
                {
                    image.color = new Color(0f, 0f, 0f, on ? 1f : emptyAlpha);
                }
            }
        }
    }
}
