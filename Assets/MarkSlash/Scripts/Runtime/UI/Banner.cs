using UnityEngine;
using UnityEngine.UI;

namespace MarkSlash.UI
{
    // A strip across the screen: the stage number when play starts, and a warning with moving stripes
    // when a boss comes. Slides in, holds, slides out, on real time.
    public class Banner : MonoBehaviour
    {
        [SerializeField] CanvasGroup group;
        [SerializeField] RectTransform strip;
        [SerializeField] Text title;
        [SerializeField] Text subtitle;
        [Tooltip("Shown for the boss warning only.")]
        [SerializeField] RawImage[] stripes;
        [SerializeField] Image band;

        float _start = -1f;
        float _hold;
        bool _warning;

        public string Title => group != null && group.gameObject.activeSelf ? title.text : null;
        public bool Warning => _warning && Title != null;

        void Awake()
        {
            if (group != null)
                group.gameObject.SetActive(false);
        }

        public void ShowStage(int stage)
        {
            Show(Texts.StageBanner(stage), Texts.StageBannerSub, Visuals.NeonPalette.Hero, false, 1.1f);
        }

        public void ShowWarning()
        {
            Show(Texts.Warning, Texts.WarningSub, Visuals.NeonPalette.Danger, true, 2.1f);
        }

        // Takes it away at once (a result screen is coming up).
        public void Hide()
        {
            _start = -1f;
            if (group != null)
                group.gameObject.SetActive(false);
        }

        void Show(string head, string sub, Color color, bool warning, float hold)
        {
            if (group == null)
                return;
            _warning = warning;
            _hold = hold;
            _start = EffectClock.Now;
            title.text = head;
            subtitle.text = sub;
            title.color = warning ? Color.Lerp(color, Color.white, 0.25f) : Visuals.NeonPalette.Text;
            subtitle.color = Color.Lerp(color, Color.white, 0.35f);
            if (band != null)
                band.color = new Color(color.r * 0.16f, color.g * 0.16f, color.b * 0.16f, 0.92f);
            if (stripes != null)
            {
                foreach (var s in stripes)
                {
                    s.gameObject.SetActive(warning);
                    s.color = new Color(color.r, color.g, color.b, 0.85f);
                }
            }
            group.gameObject.SetActive(true);
            LateUpdate();
        }

        void LateUpdate()
        {
            if (_start < 0f || group == null)
                return;
            float t = EffectClock.Now - _start;
            const float slide = 0.22f;
            if (t > _hold + slide * 2f)
            {
                _start = -1f;
                group.gameObject.SetActive(false);
                return;
            }
            float x;
            if (t < slide)
                x = Mathf.Lerp(-1f, 0f, 1f - Mathf.Pow(1f - t / slide, 3f));
            else if (t < slide + _hold)
                x = 0f;
            else
                x = Mathf.Lerp(0f, 1f, Mathf.Pow((t - slide - _hold) / slide, 2f));
            strip.anchoredPosition = new Vector2(x * 800f, strip.anchoredPosition.y);
            group.alpha = 1f - Mathf.Abs(x);
            if (_warning && stripes != null)
            {
                foreach (var s in stripes)
                {
                    var r = s.uvRect;
                    r.x = -t * 1.5f;
                    s.uvRect = r;
                }
                title.enabled = Mathf.Repeat(t, 0.5f) < 0.38f || t > slide + _hold;
            }
        }
    }
}
