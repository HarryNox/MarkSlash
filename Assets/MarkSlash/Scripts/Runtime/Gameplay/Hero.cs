using MarkSlash.Visuals;
using UnityEngine;

namespace MarkSlash.Gameplay
{
    public class Hero : MonoBehaviour
    {
        [SerializeField] float radius = 0.5f;
        [SerializeField] Renderer[] blinkRenderers;
        [SerializeField] float blinkInterval = 0.1f;
        [Tooltip("Optional. Shows the HP left as orbs around the hero.")]
        [SerializeField] HeroView view;

        public float Radius => radius;
        public HeroView View => view;

        public void SetHp(int hp)
        {
            if (view != null)
                view.SetHp(hp);
        }

        public void SetBlinking(bool blinking, float time)
        {
            bool visible = !blinking || Mathf.FloorToInt(time / blinkInterval) % 2 == 0;
            foreach (var r in blinkRenderers)
            {
                if (r != null)
                    r.enabled = visible;
            }
        }
    }
}
