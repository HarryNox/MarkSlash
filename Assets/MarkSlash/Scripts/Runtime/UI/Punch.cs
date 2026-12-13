using UnityEngine;

namespace MarkSlash.UI
{
    // A quick springy scale-up that settles back, for numbers that change (score, combo).
    // Runs on real time, so it also plays during hit stop and slow motion.
    public class Punch : MonoBehaviour
    {
        [SerializeField] float duration = 0.35f;

        float _start = -1f;
        float _amount;

        public void Play(float amount = 0.3f)
        {
            _amount = amount;
            _start = EffectClock.Now;
        }

        void OnDisable()
        {
            _start = -1f;
            transform.localScale = Vector3.one;
        }

        void LateUpdate()
        {
            if (_start < 0f)
                return;
            float t = (EffectClock.Now - _start) / duration;
            if (t >= 1f)
            {
                _start = -1f;
                transform.localScale = Vector3.one;
                return;
            }
            float s = 1f + _amount * Mathf.Exp(-5f * t) * Mathf.Cos(t * 14f);
            transform.localScale = new Vector3(s, s, 1f);
        }
    }
}
