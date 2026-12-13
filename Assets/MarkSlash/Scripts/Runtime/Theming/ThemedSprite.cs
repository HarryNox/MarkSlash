using UnityEngine;

namespace MarkSlash.Theming
{
    [RequireComponent(typeof(SpriteRenderer))]
    public class ThemedSprite : MonoBehaviour
    {
        [SerializeField] ThemeSlot slot;
        [Tooltip("Hide the renderer while the theme has no sprite for the slot.")]
        [SerializeField] bool hideWhenEmpty;
        [Tooltip("When set, the sprite is scaled to cover this camera's view (for backgrounds).")]
        [SerializeField] Camera coverCamera;

        SpriteRenderer _renderer;
        Sprite _default;
        bool _captured;

        public ThemeSlot Slot => slot;

        public void Apply(Theme theme)
        {
            if (!_captured)
            {
                _renderer = GetComponent<SpriteRenderer>();
                _default = _renderer.sprite;
                _captured = true;
            }
            var sprite = theme != null ? theme.Get(slot) : null;
            _renderer.sprite = sprite != null ? sprite : _default;
            _renderer.enabled = _renderer.sprite != null && (sprite != null || !hideWhenEmpty);
            Fit();
        }

        void LateUpdate() => Fit();

        void Fit()
        {
            if (coverCamera == null || _renderer == null || _renderer.sprite == null || !_renderer.enabled)
                return;
            var size = _renderer.sprite.bounds.size;
            if (size.x <= 0f || size.y <= 0f)
                return;
            float height = coverCamera.orthographicSize * 2f;
            float width = height * coverCamera.aspect;
            float scale = Mathf.Max(width / size.x, height / size.y);
            transform.localScale = new Vector3(scale, scale, 1f);
        }
    }
}
