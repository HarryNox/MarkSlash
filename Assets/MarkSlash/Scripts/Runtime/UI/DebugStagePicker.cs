using MarkSlash.Audio;
using MarkSlash.Flow;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MarkSlash.UI
{
    // Temporary, for tuning (DebugStages): a small button on the stage select screen that opens a
    // panel for picking any stage up to DebugStages.MaxStage, locked or not. Built at run time
    // from the screen's own buttons, and only while DebugStages.Enabled.
    public class DebugStagePicker : MonoBehaviour
    {
        static readonly int[] Steps = { -100, -10, -1, 1, 10, 100 };
        static readonly int[] Presets = { 100, 150, 200, 300, 400, 500 };

        Button _template;
        Font _font;
        Font _digits;
        GameObject _panel;
        Text _value;

        public Button OpenButton { get; private set; }
        public Button PlayButton { get; private set; }
        public Button CloseButton { get; private set; }
        public GameObject Panel => _panel;
        public int Stage { get; private set; } = DebugStages.DefaultStage;
        public bool IsOpen => _panel != null && _panel.activeSelf;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Init()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (!DebugStages.Enabled || scene.name != SceneFlow.TitleScene)
                return;
            var title = FindAnyObjectByType<TitleScreen>();
            if (title != null)
                Attach(title.StageSelect);
        }

        public static DebugStagePicker Attach(StageSelectView view)
        {
            if (!DebugStages.Enabled || view == null)
                return null;
            var existing = view.GetComponentInChildren<DebugStagePicker>(true);
            if (existing != null)
                return existing;
            var template = FindTemplate(view);
            if (template == null)
                return null;

            var go = new GameObject("Debug Stage Picker", typeof(RectTransform));
            go.transform.SetParent(view.transform, false);
            Stretch((RectTransform)go.transform);
            var picker = go.AddComponent<DebugStagePicker>();
            picker.Build(template);
            return picker;
        }

        // A plain button of the screen (a page button) to copy the look from.
        static Button FindTemplate(StageSelectView view)
        {
            foreach (var b in view.GetComponentsInChildren<Button>(true))
            {
                if (b.GetComponent<StageButton>() == null && b.GetComponent<ButtonSound>() == null && b.GetComponentInChildren<Text>(true) != null)
                    return b;
            }
            return null;
        }

        void Build(Button template)
        {
            _template = template;
            // The words in the screen's Japanese font (M PLUS 1p, from its buttons) and the
            // stage number in its digits font (from the page label), as on the rest of the screen.
            _font = template.GetComponentInChildren<Text>(true).font;
            var view = GetComponentInParent<StageSelectView>(true);
            _digits = view != null && view.PageLabel != null ? view.PageLabel.font : _font;

            OpenButton = MakeButton(transform, "Debug Stage Button", Texts.Debug, 22, new Vector2(1f, 1f), new Vector2(-16f, -140f), new Vector2(132f, 56f));
            OpenButton.onClick.AddListener(Open);

            _panel = new GameObject("Debug Stage Panel", typeof(RectTransform), typeof(Image));
            _panel.transform.SetParent(transform, false);
            Stretch((RectTransform)_panel.transform);
            var shade = _panel.GetComponent<Image>();
            shade.color = new Color(0.02f, 0.01f, 0.06f, 0.94f);
            shade.raycastTarget = true;

            var center = new Vector2(0.5f, 0.5f);
            MakeText(_panel.transform, "Title", Texts.DebugTitle, 34, new Vector2(0f, 330f), _font);
            MakeText(_panel.transform, "Note", Texts.DebugNote, 22, new Vector2(0f, 280f), _font);
            _value = MakeText(_panel.transform, "Stage", "", 96, new Vector2(0f, 170f), _digits);

            for (int i = 0; i < Steps.Length; i++)
            {
                int step = Steps[i];
                var b = MakeButton(_panel.transform, $"Step {step:+0;-0}", Texts.DebugStep(step), 24, center, new Vector2((i - 2.5f) * 108f, 40f), new Vector2(100f, 72f));
                b.onClick.AddListener(() => SetStage(Stage + step));
            }
            for (int i = 0; i < Presets.Length; i++)
            {
                int stage = Presets[i];
                var b = MakeButton(_panel.transform, $"Preset {stage}", stage.ToString(), 24, center, new Vector2((i - 2.5f) * 108f, -60f), new Vector2(100f, 72f));
                b.onClick.AddListener(() => SetStage(stage));
            }

            PlayButton = MakeButton(_panel.transform, "Play Button", Texts.Play, 30, center, new Vector2(0f, -200f), new Vector2(280f, 84f));
            PlayButton.onClick.AddListener(() => Play());
            CloseButton = MakeButton(_panel.transform, "Close Button", Texts.DebugClose, 26, center, new Vector2(0f, -310f), new Vector2(220f, 72f));
            CloseButton.onClick.AddListener(Close);

            SetStage(Stage);
            _panel.SetActive(false);
        }

        public void Open()
        {
            if (_panel != null)
                _panel.SetActive(true);
        }

        public void Close()
        {
            if (_panel != null)
                _panel.SetActive(false);
        }

        public void SetStage(int stage)
        {
            Stage = Mathf.Clamp(stage, 1, DebugStages.MaxStage);
            if (_value != null)
                _value.text = Stage.ToString();
        }

        public bool Play() => DebugStages.Begin(Stage);

        void OnDisable() => Close();

        Button MakeButton(Transform parent, string name, string label, int fontSize, Vector2 anchor, Vector2 position, Vector2 size)
        {
            var button = Instantiate(_template, parent);
            button.name = name;
            button.onClick.RemoveAllListeners();
            var rect = (RectTransform)button.transform;
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = anchor;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            var text = button.GetComponentInChildren<Text>(true);
            text.text = label;
            text.font = _font;
            text.fontSize = fontSize;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            button.gameObject.SetActive(true);
            Interactable.Set(button, true);
            return button;
        }

        Text MakeText(Transform parent, string name, string value, int fontSize, Vector2 position, Font font)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = new Vector2(680f, fontSize * 1.4f);
            var text = go.GetComponent<Text>();
            text.font = font;
            text.fontSize = fontSize;
            text.alignment = TextAnchor.MiddleCenter;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.color = Color.white;
            text.raycastTarget = false;
            text.text = value;
            return text;
        }

        static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }
    }
}
