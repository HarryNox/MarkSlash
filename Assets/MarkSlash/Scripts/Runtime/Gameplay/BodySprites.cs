using UnityEngine;

namespace MarkSlash.Gameplay
{
    static class BodySprites
    {
        public static void Apply(SpriteRenderer body, Sprite sprite, ref Sprite fallback, ref bool captured)
        {
            if (body == null)
                return;
            if (!captured)
            {
                fallback = body.sprite;
                captured = true;
            }
            body.sprite = sprite != null ? sprite : fallback;
        }
    }
}
