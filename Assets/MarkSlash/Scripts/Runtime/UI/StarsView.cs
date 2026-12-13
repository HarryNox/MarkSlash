using MarkSlash.Theming;
using UnityEngine;
using UnityEngine.UI;

namespace MarkSlash.UI
{
    // Earned stars are lit, missing ones an outline. The theme's star sprites replace the
    // built-in ones; with only a filled sprite, missing stars are that sprite made faint.
    public class StarsView : MonoBehaviour
    {
        [SerializeField] Image[] stars;
        [SerializeField, Range(0f, 1f)] float emptyAlpha = 0.15f;
        [Header("Built-in look")]
        [SerializeField] Sprite filledSprite;
        [SerializeField] Sprite emptySprite;
        [SerializeField] Color filledColor = new Color(1f, 0.85f, 0.3f);
        [SerializeField] Color emptyColor = new Color(0.66f, 0.7f, 0.86f, 0.5f);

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
                else if (filledSprite != null)
                {
                    image.sprite = on ? filledSprite : (emptySprite != null ? emptySprite : filledSprite);
                    image.color = on ? filledColor : emptyColor;
                }
                else
                {
                    image.color = new Color(0f, 0f, 0f, on ? 1f : emptyAlpha);
                }
            }
        }
    }
}
