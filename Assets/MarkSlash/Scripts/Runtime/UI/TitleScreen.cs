using MarkSlash.Audio;
using MarkSlash.Flow;
using MarkSlash.Input;
using MarkSlash.Progress;
using MarkSlash.Stages;
using MarkSlash.Theming;
using UnityEngine;
using UnityEngine.UI;

namespace MarkSlash.UI
{
    public class TitleScreen : MonoBehaviour
    {
        [SerializeField] StageDatabase stageDatabase;
        [SerializeField] ThemeApplier themeApplier;
        [SerializeField] SoundPlayer sound;

        [Header("Main menu")]
        [SerializeField] GameObject mainPanel;
        [SerializeField] Button playButton;
        [SerializeField] Button stageSelectButton;
        [SerializeField] Button settingsButton;
        [SerializeField] Button quitButton;

        [Header("Asked on Play: play the tutorial first?")]
        [SerializeField] GameObject tutorialPrompt;
        [SerializeField] Button tutorialYesButton;
        [SerializeField] Button tutorialNoButton;

        [Header("Stage select")]
        [SerializeField] GameObject stageSelectPanel;
        [SerializeField] StageSelectView stageSelect;
        [SerializeField] Button stageSelectBackButton;

        [Header("Settings")]
        [SerializeField] GameObject settingsPanel;
        [SerializeField] SettingsView settings;
        [SerializeField] Button settingsBackButton;
        [SerializeField] Button settingsTutorialButton;

        Vector2[] _menuSlots;

        public TitlePage Page { get; private set; }
        public StageSelectView StageSelect => stageSelect;
        public SettingsView Settings => settings;
        public SoundPlayer Sound => sound;
        public bool TutorialPromptShown => tutorialPrompt != null && tutorialPrompt.activeSelf;
        public int PlayStage => Mathf.Min(PlayerProgress.Current.UnlockedThrough, StageSelectView.LastStage(stageDatabase));

        void Awake()
        {
            playButton.onClick.AddListener(AskTutorial);
            if (tutorialYesButton != null)
                tutorialYesButton.onClick.AddListener(() => PlayTutorial(PlayStage));
            if (tutorialNoButton != null)
                tutorialNoButton.onClick.AddListener(() => StartStage(PlayStage));
            if (settingsTutorialButton != null)
                settingsTutorialButton.onClick.AddListener(() => PlayTutorial(null));
            stageSelectButton.onClick.AddListener(() => Show(TitlePage.StageSelect));
            settingsButton.onClick.AddListener(() => Show(TitlePage.Settings));
            stageSelectBackButton.onClick.AddListener(Back);
            settingsBackButton.onClick.AddListener(Back);
            stageSelect.StageChosen += StartStage;
            settings.Changed += () => sound.ApplyVolumes();

            if (quitButton != null)
                quitButton.onClick.AddListener(Quit);
            ArrangeMenu(ShowsQuit(Application.platform));
        }

        // Apple advises against apps closing themselves, so iOS has no Quit; the other buttons
        // then close up around the same middle.
        public static bool ShowsQuit(RuntimePlatform platform) => platform != RuntimePlatform.IPhonePlayer;

        public bool QuitShown => quitButton != null && quitButton.gameObject.activeSelf;

        public void ArrangeMenu(bool showQuit)
        {
            var buttons = new[] { playButton, stageSelectButton, settingsButton, quitButton };
            if (System.Array.IndexOf(buttons, null) >= 0)
                return;
            if (_menuSlots == null)
            {
                _menuSlots = new Vector2[buttons.Length];
                for (int i = 0; i < buttons.Length; i++)
                    _menuSlots[i] = ((RectTransform)buttons[i].transform).anchoredPosition;
            }
            quitButton.gameObject.SetActive(showQuit);
            int shown = showQuit ? buttons.Length : buttons.Length - 1;
            int last = buttons.Length - 1;
            var middle = (_menuSlots[0] + _menuSlots[last]) * 0.5f;
            var step = (_menuSlots[last] - _menuSlots[0]) / last;
            for (int i = 0; i < shown; i++)
                ((RectTransform)buttons[i].transform).anchoredPosition = middle + step * (i - (shown - 1) * 0.5f);
        }

        void Start()
        {
            Show(SceneFlow.TakePendingPage());
            sound.PlayMusic(MusicCue.Title);
        }

        void Update()
        {
            if (BackInput.WasPressed())
                BackKey();
        }

        // Asked every time. Until the tutorial has been played through, Yes is the lit button.
        void AskTutorial()
        {
            if (SceneFlow.IsLoading || tutorialPrompt == null)
            {
                StartStage(PlayStage);
                return;
            }
            bool seen = PlayerProgress.Current.HasSeenIntro(PlayerProgress.TutorialIntro);
            ButtonLook.SetPrimary(tutorialYesButton, !seen);
            ButtonLook.SetPrimary(tutorialNoButton, seen);
            tutorialPrompt.SetActive(true);
        }

        public void CloseTutorialPrompt()
        {
            if (tutorialPrompt != null)
                tutorialPrompt.SetActive(false);
        }

        void PlayTutorial(int? thenStage)
        {
            if (thenStage.HasValue && !PlayerProgress.Current.IsUnlocked(thenStage.Value))
                return;
            if (Page == TitlePage.Settings)
                SaveSettings();
            SceneFlow.LoadTutorial(thenStage);
        }

        public void Show(TitlePage page)
        {
            CloseTutorialPrompt();
            if (Page == TitlePage.Settings && page != TitlePage.Settings)
                SaveSettings();
            Page = page;
            mainPanel.SetActive(page == TitlePage.Main);
            stageSelectPanel.SetActive(page == TitlePage.StageSelect);
            settingsPanel.SetActive(page == TitlePage.Settings);
            if (page == TitlePage.StageSelect)
                stageSelect.Open(stageDatabase, PlayerProgress.Current, themeApplier != null ? themeApplier.Theme : null);
            else if (page == TitlePage.Settings)
                settings.Open(PlayerProgress.Current);
        }

        // Back first closes the tutorial question. The main menu is the root; back does nothing
        // there so mashing it cannot quit the app.
        public void Back()
        {
            if (SceneFlow.IsLoading)
                return;
            if (TutorialPromptShown)
            {
                CloseTutorialPrompt();
                return;
            }
            if (Page == TitlePage.Main)
                return;
            Show(TitlePage.Main);
        }

        void BackKey()
        {
            if (SceneFlow.IsLoading || (Page == TitlePage.Main && !TutorialPromptShown))
                return;
            sound.Play(SoundCue.UiBack);
            Back();
        }

        void StartStage(int stage)
        {
            if (!PlayerProgress.Current.IsUnlocked(stage))
                return;
            SceneFlow.LoadGame(stage);
        }

        void SaveSettings()
        {
            if (!settings.Dirty)
                return;
            settings.Dirty = false;
            PlayerProgress.Current.Save();
        }

        void OnApplicationPause(bool paused)
        {
            if (paused)
                SaveSettings();
        }

        void OnDestroy() => SaveSettings();

        void Quit()
        {
            SaveSettings();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
