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

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Init()
        {
            _pendingStage = null;
            _pendingPage = TitlePage.Main;
            IsLoading = false;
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

        static bool Load(string scene)
        {
            IsLoading = true;
            Time.timeScale = 1f;
            SceneManager.LoadScene(scene);
            return true;
        }
    }
}
