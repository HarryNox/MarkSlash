using UnityEngine;
using UnityEngine.UI;

namespace MarkSlash.UI
{
    // The title logo powers on like a neon sign (a few flickers), then breathes gently.
    public class LogoGlow : MonoBehaviour
    {
        [SerializeField] Graphic logo;
        [SerializeField] Graphic halo;

        float _start;

        void OnEnable() => _start = EffectClock.Now;

        void LateUpdate()
        {
            float t = EffectClock.Now - _start;
            float on;
            if (t < 0.7f)
            {
                // Flickers at fixed moments, so it looks the same every time.
                on = (t > 0.08f && t < 0.14f) || (t > 0.24f && t < 0.27f) || t > 0.38f ? 1f : 0.15f;
                if (t > 0.38f)
                    on = Mathf.Clamp01((t - 0.38f) / 0.3f) * 0.3f + 0.7f;
            }
            else
            {
                on = 0.92f + Mathf.Sin(t * 1.7f) * 0.08f;
            }
            if (logo != null)
            {
                var c = logo.color;
                c.a = on;
                logo.color = c;
                float s = 1f + (t < 0.7f ? 0f : Mathf.Sin(t * 1.7f) * 0.012f);
                logo.rectTransform.localScale = new Vector3(s, s, 1f);
            }
            if (halo != null)
            {
                var c = halo.color;
                c.a = on * (0.35f + Mathf.Sin(t * 1.7f) * 0.1f);
                halo.color = c;
            }
        }
    }
}
