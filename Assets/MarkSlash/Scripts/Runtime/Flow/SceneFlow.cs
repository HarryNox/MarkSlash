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

    public static class SceneFlow
    {
        public const string TitleScene = "Title";
        public const string GameScene = "Main";

        static int? _pendingStage;
        static TitlePage _pendingPage;

        public static bool IsLoading { get; private set; }

        // Just before the screen starts to fade out to another scene.
        public static event Action Leaving;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Init()
        {
            _pendingStage = null;
            _pendingPage = TitlePage.Main;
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
            return Load(GameScene);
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
