using UnityEngine;
using UnityEngine.UI;

namespace MarkSlash.Theming
{
    [RequireComponent(typeof(Image))]
    public class ThemedImage : MonoBehaviour
    {
        [SerializeField] ThemeSlot slot;
        [Tooltip("Hide the image while the theme has no sprite for the slot (used for the logo).")]
        [SerializeField] bool hideWhenEmpty;

        Image _image;
        Sprite _default;
        bool _captured;

        public ThemeSlot Slot => slot;

        public void Apply(Theme theme)
        {
            if (!_captured)
            {
                _image = GetComponent<Image>();
                _default = _image.sprite;
                _captured = true;
            }
            var sprite = theme != null ? theme.Get(slot) : null;
            _image.sprite = sprite != null ? sprite : _default;
            _image.enabled = sprite != null || !hideWhenEmpty;
        }
    }
}
