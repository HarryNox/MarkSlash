using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace MarkSlash.Flow
{
    // The cut between scenes: the screen goes dark while a line of light opens across the middle,
    // the next scene loads behind it, then the line closes and the screen clears. While it covers
    // the screen it also takes the clicks, so nothing can be pressed twice.
    public class ScreenFader : MonoBehaviour
    {
        public const float OutTime = 0.2f;
        public const float InTime = 0.32f;

        static ScreenFader s_instance;

        CanvasGroup _group;
        RectTransform _line;
        Image _lineImage;

        public static ScreenFader Instance
        {
            get
            {
                if (s_instance == null)
                    s_instance = Create();
                return s_instance;
            }
        }

        internal static bool HasInstance => s_instance != null;

        public bool Covering => _group != null && _group.alpha > 0f;

        static ScreenFader Create()
        {
            var go = new GameObject("Screen Fader", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup), typeof(GraphicRaycaster));
            DontDestroyOnLoad(go);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 1000;
            var fader = go.AddComponent<ScreenFader>();
            fader._group = go.GetComponent<CanvasGroup>();
            fader._group.alpha = 0f;
            fader._group.blocksRaycasts = false;

            var cover = new GameObject("Cover", typeof(RectTransform), typeof(Image));
            cover.transform.SetParent(go.transform, false);
            Stretch((RectTransform)cover.transform);
            cover.GetComponent<Image>().color = new Color(0.02f, 0.016f, 0.07f, 1f);

            var line = new GameObject("Line", typeof(RectTransform), typeof(Image));
            line.transform.SetParent(go.transform, false);
            fader._line = (RectTransform)line.transform;
            fader._line.anchorMin = new Vector2(0.5f, 0.5f);
            fader._line.anchorMax = new Vector2(0.5f, 0.5f);
            fader._line.sizeDelta = new Vector2(0f, 3f);
            fader._lineImage = line.GetComponent<Image>();
            fader._lineImage.color = new Color(0.55f, 0.98f, 1f, 1f);
            fader._lineImage.raycastTarget = false;
            return fader;
        }

        static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        public void FadeOutThen(Action load)
        {
            StopAllCoroutines();
            StartCoroutine(Run(load));
        }

        // Drops a cut in progress and clears the screen (its scene is not loaded).
        internal void Cancel()
        {
            StopAllCoroutines();
            _group.blocksRaycasts = false;
            Apply(0f, 0f);
        }

        IEnumerator Run(Action load)
        {
            _group.blocksRaycasts = true;
            float start = _group.alpha;
            for (float t = 0f; t < OutTime; t += EffectClock.Delta)
            {
                Apply(Mathf.Lerp(start, 1f, t / OutTime), t / OutTime);
                yield return null;
            }
            Apply(1f, 1f);
            load();
            // The new scene takes input while the cover lifts.
            _group.blocksRaycasts = false;
            yield return null;
            for (float t = 0f; t < InTime; t += EffectClock.Delta)
            {
                float k = t / InTime;
                Apply(1f - k * k, 1f - k);
                yield return null;
            }
            Apply(0f, 0f);
        }

        void Apply(float cover, float line)
        {
            _group.alpha = cover;
            float width = Screen.width * Mathf.SmoothStep(0f, 1f, line);
            _line.sizeDelta = new Vector2(width, Mathf.Max(2f, Screen.height * 0.003f));
            var c = _lineImage.color;
            c.a = Mathf.Clamp01(line * 1.5f);
            _lineImage.color = c;
        }
    }
}
