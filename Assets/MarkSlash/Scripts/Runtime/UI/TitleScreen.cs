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

        [Header("Stage select")]
        [SerializeField] GameObject stageSelectPanel;
        [SerializeField] StageSelectView stageSelect;
        [SerializeField] Button stageSelectBackButton;

        [Header("Settings")]
        [SerializeField] GameObject settingsPanel;
        [SerializeField] SettingsView settings;
        [SerializeField] Button settingsBackButton;

        public TitlePage Page { get; private set; }
        public StageSelectView StageSelect => stageSelect;
        public SettingsView Settings => settings;
        public SoundPlayer Sound => sound;
        public int PlayStage => Mathf.Min(PlayerProgress.Current.UnlockedThrough, StageSelectView.LastStage(stageDatabase));

        void Awake()
        {
            playButton.onClick.AddListener(() => StartStage(PlayStage));
            stageSelectButton.onClick.AddListener(() => Show(TitlePage.StageSelect));
            settingsButton.onClick.AddListener(() => Show(TitlePage.Settings));
            stageSelectBackButton.onClick.AddListener(Back);
            settingsBackButton.onClick.AddListener(Back);
            stageSelect.StageChosen += StartStage;
            settings.Changed += () => sound.ApplyVolumes();

            if (quitButton != null)
            {
#if UNITY_IOS
                quitButton.gameObject.SetActive(false);
#else
                quitButton.onClick.AddListener(Quit);
#endif
            }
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

        public void Show(TitlePage page)
        {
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

        // The main menu is the root; back does nothing there so mashing it cannot quit the app.
        public void Back()
        {
            if (SceneFlow.IsLoading || Page == TitlePage.Main)
                return;
            Show(TitlePage.Main);
        }

        void BackKey()
        {
            if (SceneFlow.IsLoading || Page == TitlePage.Main)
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
