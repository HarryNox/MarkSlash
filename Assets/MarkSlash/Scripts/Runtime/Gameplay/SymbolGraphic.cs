using MarkSlash.Recognition;
using UnityEngine;

namespace MarkSlash.Gameplay
{
    public class SymbolGraphic : MonoBehaviour
    {
        [SerializeField] LineRenderer line;
        [SerializeField] SpriteRenderer spriteRenderer;
        [SerializeField] float size = 1f;

        public void Show(SymbolId symbol, SymbolArt art)
        {
            var sprite = art != null ? art.GetSprite(symbol) : null;
            if (sprite != null && spriteRenderer != null)
            {
                spriteRenderer.sprite = sprite;
                spriteRenderer.enabled = true;
                if (line != null)
                    line.enabled = false;
                return;
            }

            if (spriteRenderer != null)
                spriteRenderer.enabled = false;
            if (line == null)
                return;

            var shape = SymbolShapes.Get(symbol);
            line.useWorldSpace = false;
            line.positionCount = shape.Count;
            for (int i = 0; i < shape.Count; i++)
                line.SetPosition(i, shape[i] * size);
            line.enabled = true;
        }
    }
}
