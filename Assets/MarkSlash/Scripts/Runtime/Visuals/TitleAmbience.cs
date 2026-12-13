using UnityEngine;

namespace MarkSlash.Visuals
{
    // Enemy outlines drifting slowly behind the title menu, one of each kind, faint.
    public class TitleAmbience : MonoBehaviour
    {
        [SerializeField] SpriteRenderer[] drifters;
        [SerializeField] float speed = 0.35f;
        [SerializeField] float alpha = 0.32f;

        Vector3[] _velocity;
        float[] _spin;

        void Start()
        {
            if (drifters == null)
                return;
            var rng = new System.Random(11);
            _velocity = new Vector3[drifters.Length];
            _spin = new float[drifters.Length];
            var looks = (EnemyLook[])System.Enum.GetValues(typeof(EnemyLook));
            for (int i = 0; i < drifters.Length; i++)
            {
                var d = drifters[i];
                if (d == null)
                    continue;
                float a = (float)rng.NextDouble() * Mathf.PI * 2f;
                _velocity[i] = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * speed * (0.5f + (float)rng.NextDouble());
                _spin[i] = ((float)rng.NextDouble() - 0.5f) * 40f;
                var c = NeonPalette.For(looks[i % looks.Length]);
                foreach (var r in d.GetComponentsInChildren<SpriteRenderer>())
                    r.color = NeonPalette.WithAlpha(c, r == d ? alpha : alpha * 0.8f);
            }
        }

        void Update()
        {
            if (drifters == null || _velocity == null)
                return;
            var cam = Camera.main;
            float h = cam != null ? cam.orthographicSize + 1.5f : 9.5f;
            float w = cam != null ? h * Mathf.Max(cam.aspect, 9f / 16f) + 1.5f : 6f;
            for (int i = 0; i < drifters.Length; i++)
            {
                var d = drifters[i];
                if (d == null)
                    continue;
                var p = d.transform.position + _velocity[i] * Time.deltaTime;
                if (p.x > w) p.x = -w;
                if (p.x < -w) p.x = w;
                if (p.y > h) p.y = -h;
                if (p.y < -h) p.y = h;
                d.transform.position = p;
                d.transform.Rotate(0f, 0f, _spin[i] * Time.deltaTime);
            }
        }
    }
}
