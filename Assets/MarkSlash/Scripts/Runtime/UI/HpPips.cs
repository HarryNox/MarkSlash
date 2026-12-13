using UnityEngine;
using UnityEngine.UI;

namespace MarkSlash.UI
{
    // One diamond per HP: lit while it lasts, an outline once lost. The one just lost flashes.
    public class HpPips : MonoBehaviour
    {
        [SerializeField] Image[] pips;
        [SerializeField] Sprite full;
        [SerializeField] Sprite empty;
        [SerializeField] Color fullColor = new Color(0.22f, 0.95f, 1f);
        [SerializeField] Color emptyColor = new Color(0.66f, 0.7f, 0.86f, 0.55f);

        int _shown = -1;
        int _lost = -1;
        float _lostAt;

        public int Lit { get; private set; }

        public void Show(int hp, int max)
        {
            if (pips == null)
                return;
            if (_shown > hp)
            {
                _lost = hp;
                _lostAt = EffectClock.Now;
            }
            _shown = hp;
            Lit = 0;
            for (int i = 0; i < pips.Length; i++)
            {
                var pip = pips[i];
                if (pip == null)
                    continue;
                pip.gameObject.SetActive(i < max);
                bool on = i < hp;
                pip.sprite = on ? full : empty;
                pip.color = on ? fullColor : emptyColor;
                pip.rectTransform.localScale = Vector3.one;
                if (on)
                    Lit++;
            }
        }

        void LateUpdate()
        {
            if (_lost < 0 || pips == null || _lost >= pips.Length)
                return;
            float t = (EffectClock.Now - _lostAt) / 0.6f;
            var pip = pips[_lost];
            if (t >= 1f)
            {
                pip.rectTransform.localScale = Vector3.one;
                pip.color = emptyColor;
                _lost = -1;
                return;
            }
            pip.rectTransform.localScale = Vector3.one * (1f + 0.8f * (1f - t));
            pip.color = Color.Lerp(new Color(1f, 0.25f, 0.3f), emptyColor, t);
        }
    }
}
