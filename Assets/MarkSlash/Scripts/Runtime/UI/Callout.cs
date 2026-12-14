using UnityEngine;
using UnityEngine.UI;

namespace MarkSlash.UI
{
    // A big word in the middle of the screen (three at once, the boss down) that slams in and fades.
    public class Callout : MonoBehaviour
    {
        [SerializeField] Text label;
        [SerializeField] Outline glow;
        [SerializeField] float hold = 0.7f;
        [SerializeField] float fade = 0.25f;

        float _start = -1f;
        Color _color;

        public string Shown => label != null && label.gameObject.activeSelf ? label.text : null;

        void Awake()
        {
            if (label != null)
                label.gameObject.SetActive(false);
        }

        public void Show(string text, Color color)
        {
            if (label == null)
                return;
            label.text = text;
            _color = color;
            _start = EffectClock.Now;
            label.gameObject.SetActive(true);
            Apply(0f);
        }

        void LateUpdate()
        {
            if (_start < 0f || label == null)
                return;
            float t = EffectClock.Now - _start;
            if (t > hold + fade)
            {
                _start = -1f;
                label.gameObject.SetActive(false);
                return;
            }
            Apply(t);
        }

        void Apply(float t)
        {
            float slam = t < 0.12f ? Mathf.Lerp(1.45f, 0.95f, t / 0.12f) : Mathf.Lerp(0.95f, 1.03f, Mathf.Clamp01((t - 0.12f) / hold));
            label.rectTransform.localScale = new Vector3(slam, slam, 1f);
            float a = t < hold ? 1f : 1f - (t - hold) / fade;
            var c = Color.Lerp(Color.white, _color, Mathf.Clamp01(t / 0.15f));
            c.a = a;
            label.color = c;
            if (glow != null)
            {
                var g = _color;
                g.a = 0.55f * a;
                glow.effectColor = g;
            }
        }
    }
}
