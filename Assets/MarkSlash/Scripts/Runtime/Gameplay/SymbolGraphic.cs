using MarkSlash.Recognition;
using UnityEngine;

namespace MarkSlash.Gameplay
{
    // A symbol drawn as a line of light (a white core over a colored glow), or as a sprite when
    // the theme has one for it.
    public class SymbolGraphic : MonoBehaviour
    {
        [SerializeField] LineRenderer line;
        [Tooltip("Optional. A wider line under the core that carries the color.")]
        [SerializeField] LineRenderer glow;
        [SerializeField] SpriteRenderer spriteRenderer;
        [SerializeField] float size = 1f;

        public LineRenderer Line => line;
        public LineRenderer Glow => glow;

        public void SetTint(Color color)
        {
            if (glow != null)
            {
                glow.startColor = color;
                glow.endColor = color;
            }
        }

        public void Show(SymbolId symbol, SymbolArt art)
        {
            var sprite = art != null ? art.GetSprite(symbol) : null;
            if (sprite != null && spriteRenderer != null)
            {
                spriteRenderer.sprite = sprite;
                spriteRenderer.enabled = true;
                if (line != null)
                    line.enabled = false;
                if (glow != null)
                    glow.enabled = false;
                return;
            }

            if (spriteRenderer != null)
                spriteRenderer.enabled = false;
            var shape = SymbolShapes.Get(symbol);
            Draw(line, shape);
            Draw(glow, shape);
        }

        void Draw(LineRenderer target, System.Collections.Generic.IReadOnlyList<Vector2> shape)
        {
            if (target == null)
                return;
            target.useWorldSpace = false;
            target.positionCount = shape.Count;
            for (int i = 0; i < shape.Count; i++)
                target.SetPosition(i, shape[i] * size);
            target.enabled = true;
        }
    }
}
