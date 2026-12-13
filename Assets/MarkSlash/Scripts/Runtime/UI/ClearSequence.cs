using MarkSlash.Audio;
using UnityEngine;
using UnityEngine.UI;

namespace MarkSlash.UI
{
    // The stars on the clear screen land one after another, each with its own sound and a ring of
    // light. Missing stars stay as outlines. Real time, so a boss's slow motion does not hold it.
    public class ClearSequence : MonoBehaviour
    {
        [SerializeField] Image[] stars;
        [SerializeField] Image[] bursts;
        [SerializeField] SoundPlayer sound;
        [SerializeField] float firstDelay = 0.45f;
        [SerializeField] float interval = 0.38f;

        float _start = -1f;
        int _count;
        int _played;

        public int Landed => _played;
        public bool Finished => _start < 0f || _played >= _count;

        public void Play(int count, float delay = 0f)
        {
            _count = Mathf.Clamp(count, 0, stars != null ? stars.Length : 0);
            _played = 0;
            _start = EffectClock.Now + delay;
            Apply();
        }

        void OnDisable() => _start = -1f;

        void LateUpdate()
        {
            if (_start >= 0f)
                Apply();
        }

        void Apply()
        {
            if (stars == null)
                return;
            float t = EffectClock.Now - _start - firstDelay;
            for (int i = 0; i < stars.Length; i++)
            {
                if (stars[i] == null)
                    continue;
                var rect = stars[i].rectTransform;
                if (i >= _count)
                {
                    rect.localScale = Vector3.one;
                    SetBurst(i, 0f, 0f);
                    continue;
                }
                float local = t - i * interval;
                if (local < 0f)
                {
                    rect.localScale = Vector3.zero;
                    SetBurst(i, 0f, 0f);
                    continue;
                }
                if (_played <= i)
                {
                    _played = i + 1;
                    if (sound != null)
                        sound.Play(SoundCue.Star, i);
                }
                float k = Mathf.Clamp01(local / 0.3f);
                float s = k < 1f ? Mathf.Lerp(2.4f, 1f, 1f - Mathf.Pow(1f - k, 3f)) : 1f;
                rect.localScale = new Vector3(s, s, 1f);
                float b = Mathf.Clamp01(local / 0.5f);
                SetBurst(i, Mathf.Lerp(0.6f, 2.2f, b), 1f - b);
            }
        }

        void SetBurst(int i, float scale, float alpha)
        {
            if (bursts == null || i >= bursts.Length || bursts[i] == null)
                return;
            bursts[i].enabled = alpha > 0.01f;
            bursts[i].rectTransform.localScale = new Vector3(scale, scale, 1f);
            var c = bursts[i].color;
            c.a = alpha;
            bursts[i].color = c;
        }
    }
}
