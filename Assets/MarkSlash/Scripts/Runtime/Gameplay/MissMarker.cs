using UnityEngine;

namespace MarkSlash.Gameplay
{
    // The red cross where a stroke matched nothing: it pops in and fades.
    public class MissMarker : MonoBehaviour
    {
        [SerializeField] float lifetime = 0.5f;

        float _age;
        LineRenderer[] _lines;
        Color[] _colors;

        void Awake()
        {
            _lines = GetComponentsInChildren<LineRenderer>(true);
            _colors = new Color[_lines.Length];
            for (int i = 0; i < _lines.Length; i++)
                _colors[i] = _lines[i].startColor;
        }

        void OnEnable()
        {
            _age = 0f;
            Apply();
        }

        void Update()
        {
            _age += EffectClock.Delta;
            if (_age >= lifetime)
            {
                gameObject.SetActive(false);
                return;
            }
            Apply();
        }

        void Apply()
        {
            float k = Mathf.Clamp01(_age / lifetime);
            float s = k < 0.15f ? Mathf.Lerp(1.5f, 1f, k / 0.15f) : 1f;
            transform.localScale = new Vector3(s, s, 1f);
            if (_lines == null)
                return;
            float a = k < 0.6f ? 1f : 1f - (k - 0.6f) / 0.4f;
            for (int i = 0; i < _lines.Length; i++)
            {
                var c = _colors[i];
                c.a *= a;
                _lines[i].startColor = c;
                _lines[i].endColor = c;
            }
        }

        public void ShowAt(Vector3 position)
        {
            transform.position = position;
            gameObject.SetActive(false);
            gameObject.SetActive(true);
        }
    }
}
