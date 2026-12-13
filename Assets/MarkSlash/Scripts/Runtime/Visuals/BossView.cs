using UnityEngine;

namespace MarkSlash.Visuals
{
    // The boss: a big star that turns, two rings turning the other way, a halo that breathes, and
    // a white flash each time a symbol is cleared. It grows in when it appears.
    public class BossView : MonoBehaviour
    {
        [SerializeField] SpriteRenderer body;
        [SerializeField] SpriteRenderer glow;
        [SerializeField] Transform[] rings;
        [SerializeField] float appearTime = 0.6f;

        float _bornAt;
        float _flashUntil;
        Vector3 _scale;
        bool _themed;

        public void Setup(bool themedBody)
        {
            _themed = themedBody;
            _bornAt = Time.time;
            if (body != null && _scale == Vector3.zero)
                _scale = body.transform.localScale;
            var queue = GetComponentInChildren<Gameplay.SymbolQueueView>(true);
            if (queue != null)
                queue.SetTint(NeonPalette.Boss);
        }

        public void Flash() => _flashUntil = Time.time + 0.12f;

        void LateUpdate()
        {
            if (body == null)
                return;
            float now = Time.time;
            float age = Mathf.Clamp01((now - _bornAt) / appearTime);
            float grow = 1f - Mathf.Pow(1f - age, 3f);
            float breathe = 1f + Mathf.Sin(now * 2f) * 0.03f;
            body.transform.localScale = _scale * grow * breathe;
            body.transform.localRotation = Quaternion.Euler(0f, 0f, now * 12f);
            if (rings != null)
            {
                for (int i = 0; i < rings.Length; i++)
                {
                    if (rings[i] == null)
                        continue;
                    rings[i].localRotation = Quaternion.Euler(0f, 0f, now * (i % 2 == 0 ? -30f : 45f));
                    rings[i].localScale = Vector3.one * grow;
                }
            }
            bool flash = now < _flashUntil;
            var c = _themed ? Color.white : NeonPalette.Boss;
            body.color = flash ? Color.white : c;
            if (glow != null)
                glow.color = NeonPalette.WithAlpha(flash ? Color.white : NeonPalette.Boss, (0.75f + Mathf.Sin(now * 3f) * 0.2f) * grow);
        }
    }
}
