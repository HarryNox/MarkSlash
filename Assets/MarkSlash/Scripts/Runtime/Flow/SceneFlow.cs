using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MarkSlash.Flow
{
    public enum TitlePage
    {
        Main,
        StageSelect,
        Settings,
    }

    public struct TutorialRequest
    {
        public int? thenStage;
    }

    public static class SceneFlow
    {
        public const string TitleScene = "Title";
        public const string GameScene = "Main";

        static int? _pendingStage;
        static TitlePage _pendingPage;
        static TutorialRequest? _pendingTutorial;

        public static bool IsLoading { get; private set; }

        // Just before the screen starts to fade out to another scene.
        public static event Action Leaving;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Init()
        {
            _pendingStage = null;
            _pendingPage = TitlePage.Main;
            _pendingTutorial = null;
            IsLoading = false;
            Leaving = null;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => IsLoading = false;

        public static bool LoadGame(int stageNumber)
        {
            if (IsLoading)
                return false;
            _pendingStage = stageNumber;
            _pendingTutorial = null;
            return Load(GameScene);
        }

        // The tutorial runs in the game scene. Afterwards it starts thenStage, or with none goes
        // back to the settings it was opened from.
        public static bool LoadTutorial(int? thenStage)
        {
            if (IsLoading)
                return false;
            _pendingTutorial = new TutorialRequest { thenStage = thenStage };
            _pendingStage = null;
            return Load(GameScene);
        }

        // Where the tutorial goes when it ends or is left: the stage it was asked before, or the settings.
        public static bool LoadNext(int? thenStage) =>
            thenStage.HasValue ? LoadGame(thenStage.Value) : LoadTitle(TitlePage.Settings);

        public static TutorialRequest? TakePendingTutorial()
        {
            var request = _pendingTutorial;
            _pendingTutorial = null;
            return request;
        }

        public static bool LoadTitle(TitlePage page)
        {
            if (IsLoading)
                return false;
            _pendingPage = page;
            return Load(TitleScene);
        }

        // Forgets a scene change that has not happened yet (used when tests load scenes themselves).
        internal static void Cancel()
        {
            if (IsLoading && ScreenFader.HasInstance)
                ScreenFader.Instance.Cancel();
            IsLoading = false;
        }

        public static int? TakePendingStage()
        {
            var stage = _pendingStage;
            _pendingStage = null;
            return stage;
        }

        public static TitlePage TakePendingPage()
        {
            var page = _pendingPage;
            _pendingPage = TitlePage.Main;
            return page;
        }

        // The screen fades out, the scene loads behind the cover, then fades back in.
        static bool Load(string scene)
        {
            IsLoading = true;
            Leaving?.Invoke();
            ScreenFader.Instance.FadeOutThen(() =>
            {
                Time.timeScale = 1f;
                SceneManager.LoadScene(scene);
            });
            return true;
        }
    }
}
