using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MarkSlash.UI
{
    // "+120" over the place a hit landed, rising and fading. Bigger and gold when the combo is high.
    public class ScorePopups : MonoBehaviour
    {
        [SerializeField] Text template;
        [SerializeField] Camera worldCamera;
        [SerializeField] int poolSize = 24;
        [SerializeField] float lifetime = 0.8f;
        [SerializeField] float rise = 90f;

        struct Popup
        {
            public Text text;
            public float age;
            public Vector2 start;
            public float scale;
        }

        readonly List<Popup> _pool = new List<Popup>();
        RectTransform _rect;
        Canvas _canvas;
        int _next;

        public int Active
        {
            get
            {
                int n = 0;
                foreach (var p in _pool)
                {
                    if (p.age >= 0f)
                        n++;
                }
                return n;
            }
        }
        public string LastText { get; private set; }

        void Awake()
        {
            _rect = (RectTransform)transform;
            _canvas = GetComponentInParent<Canvas>();
            if (template == null)
                return;
            template.gameObject.SetActive(false);
            for (int i = 0; i < poolSize; i++)
            {
                var copy = Instantiate(template, transform);
                copy.name = $"Popup {i + 1}";
                _pool.Add(new Popup { text = copy, age = -1f });
            }
        }

        public void Show(Vector3 world, int points, int combo)
        {
            if (_pool.Count == 0 || worldCamera == null)
                return;
            int i = _next;
            _next = (_next + 1) % _pool.Count;
            var popup = _pool[i];
            var screen = RectTransformUtility.WorldToScreenPoint(worldCamera, world);
            var uiCamera = _canvas != null && _canvas.renderMode != RenderMode.ScreenSpaceOverlay ? _canvas.worldCamera : null;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_rect, screen, uiCamera, out var local);
            // Kept whole on screen even when the enemy fell at the edge.
            var bounds = _rect.rect;
            const float marginX = 70f, marginY = 50f;
            popup.start = new Vector2(
                Mathf.Clamp(local.x, bounds.xMin + marginX, bounds.xMax - marginX),
                Mathf.Clamp(local.y + 40f, bounds.yMin + marginY, bounds.yMax - marginY - rise));
            popup.age = 0f;
            popup.scale = combo >= 5 ? 1.35f : combo >= 2 ? 1.15f : 1f;
            popup.text.text = $"+{points}";
            popup.text.color = combo >= 5 ? Visuals.NeonPalette.Gold : combo >= 2 ? Visuals.NeonPalette.Hero : Visuals.NeonPalette.Text;
            popup.text.gameObject.SetActive(true);
            popup.text.rectTransform.anchoredPosition = popup.start;
            LastText = popup.text.text;
            _pool[i] = popup;
        }

        // True while the popup is fully shown and has a while left before it fades.
        public bool Steady(Text text)
        {
            foreach (var p in _pool)
            {
                if (p.text == text)
                    return p.age >= 0f && p.age < lifetime * 0.45f;
            }
            return false;
        }

        void LateUpdate()
        {
            float dt = Mathf.Min(EffectClock.Delta, 0.1f);
            for (int i = 0; i < _pool.Count; i++)
            {
                var p = _pool[i];
                if (p.age < 0f)
                    continue;
                p.age += dt;
                float k = p.age / lifetime;
                if (k >= 1f)
                {
                    p.age = -1f;
                    p.text.gameObject.SetActive(false);
                    _pool[i] = p;
                    continue;
                }
                float ease = 1f - (1f - k) * (1f - k);
                p.text.rectTransform.anchoredPosition = p.start + new Vector2(0f, rise * ease);
                float pop = k < 0.15f ? Mathf.Lerp(1.6f, 1f, k / 0.15f) : 1f;
                p.text.rectTransform.localScale = Vector3.one * pop * p.scale;
                var c = p.text.color;
                c.a = k < 0.6f ? 1f : 1f - (k - 0.6f) / 0.4f;
                p.text.color = c;
                _pool[i] = p;
            }
        }
    }
}
