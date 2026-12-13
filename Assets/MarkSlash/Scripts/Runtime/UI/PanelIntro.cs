using UnityEngine;

namespace MarkSlash.UI
{
    // Fades a panel in and lifts its card into place each time it opens.
    [RequireComponent(typeof(CanvasGroup))]
    public class PanelIntro : MonoBehaviour
    {
        public const float Duration = 0.28f;

        [SerializeField] RectTransform card;

        CanvasGroup _group;
        float _start;
        float _delay;
        Vector2 _cardHome;
        bool _homeKnown;

        public bool Done => _group == null || (_group.alpha >= 1f && EffectClock.Now >= _start + _delay + Duration);

        public bool AcceptsInput => _group == null || _group.interactable;

        void Awake() => _group = GetComponent<CanvasGroup>();

        // Holds the panel hidden for a moment first (after a boss falls, the explosion shows).
        public void Delay(float seconds) => _delay = seconds;

        void OnEnable()
        {
            if (_group == null)
                _group = GetComponent<CanvasGroup>();
            if (card != null && !_homeKnown)
            {
                _cardHome = card.anchoredPosition;
                _homeKnown = true;
            }
            _start = EffectClock.Now;
            Apply(0f);
        }

        void OnDisable()
        {
            _delay = 0f;
            if (card != null && _homeKnown)
                card.anchoredPosition = _cardHome;
        }

        void LateUpdate()
        {
            Apply((EffectClock.Now - _start - _delay) / Duration);
        }

        // Taps count as soon as the panel starts to show; while it waits hidden (after a boss
        // falls) they do not, so a stroke still in progress cannot press a button by accident.
        void Apply(float k)
        {
            _group.interactable = _group.blocksRaycasts = k > 0f || _delay <= 0f;
            k = Mathf.Clamp01(k);
            float ease = 1f - Mathf.Pow(1f - k, 3f);
            _group.alpha = ease;
            if (card != null && _homeKnown)
            {
                card.anchoredPosition = _cardHome + new Vector2(0f, -40f * (1f - ease));
                float s = Mathf.Lerp(0.94f, 1f, ease);
                card.localScale = new Vector3(s, s, 1f);
            }
        }
    }
}
