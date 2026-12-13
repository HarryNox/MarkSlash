using UnityEngine;

namespace MarkSlash.Theming
{
    [DefaultExecutionOrder(-100)]
    public class ThemeApplier : MonoBehaviour
    {
        [SerializeField] Theme theme;

        public Theme Theme => theme;

        void Awake() => Apply();

        public void SetTheme(Theme value)
        {
            theme = value;
            Apply();
        }

        public void Apply()
        {
            var scene = gameObject.scene;
            foreach (var image in FindObjectsByType<ThemedImage>(FindObjectsInactive.Include))
            {
                if (image.gameObject.scene == scene)
                    image.Apply(theme);
            }
            foreach (var text in FindObjectsByType<ThemedText>(FindObjectsInactive.Include))
            {
                if (text.gameObject.scene == scene)
                    text.Apply(theme);
            }
            foreach (var sprite in FindObjectsByType<ThemedSprite>(FindObjectsInactive.Include))
            {
                if (sprite.gameObject.scene == scene)
                    sprite.Apply(theme);
            }
        }
    }
}
