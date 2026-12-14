using System.IO;
using MarkSlash.Progress;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MarkSlash.Flow
{
    // Temporary, for tuning: lets any stage from 1 to MaxStage be played, cleared or not. A run
    // started here plays on a throwaway copy of the save, and the real one comes back as soon as
    // the title screen loads again, so stars, clears and unlocks are never written to it.
    public static class DebugStages
    {
        // The one switch. false: no picker on the stage select screen, and no way to start a
        // stage that is still locked (docs/BUILD.md).
        public const bool On = true;

        public const int MaxStage = 500;
        public const int DefaultStage = 100;

        // Tests turn the picker off (false) or on (true) without touching On. null follows On.
        internal static bool? OverrideForTests;

        static PlayerProgress _real;

        public static bool Enabled => OverrideForTests ?? On;

        // True while a debug run is using the throwaway save.
        public static bool Active => _real != null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Init()
        {
            _real = null;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        public static string ScratchPath => Path.Combine(Application.temporaryCachePath, "debug-stages", PlayerProgress.FileName);

        public static bool Begin(int stage)
        {
            if (!Enabled || SceneFlow.IsLoading)
                return false;
            stage = Mathf.Clamp(stage, 1, MaxStage);
            if (_real == null)
                _real = PlayerProgress.Current;
            PlayerProgress.Current = Scratch(stage, _real);
            if (SceneFlow.LoadGame(stage))
                return true;
            End();
            return false;
        }

        // Puts the real save back.
        public static void End()
        {
            if (_real == null)
                return;
            PlayerProgress.Current = _real;
            _real = null;
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name == SceneFlow.TitleScene)
                End();
        }

        // Every stage before this one cleared and every explanation seen, with the real settings.
        static PlayerProgress Scratch(int stage, PlayerProgress real)
        {
            var path = ScratchPath;
            try
            {
                if (File.Exists(path))
                    File.Delete(path);
            }
            catch (IOException e)
            {
                Debug.LogWarning($"Could not clear {path}: {e.Message}");
            }
            var progress = new PlayerProgress(path, new SaveData(), LoadStatus.Missing)
            {
                MusicVolume = real.MusicVolume,
                SoundVolume = real.SoundVolume,
                ReduceEffects = real.ReduceEffects,
                RecognitionLogEnabled = real.RecognitionLogEnabled,
            };
            foreach (SymbolId s in System.Enum.GetValues(typeof(SymbolId)))
                progress.MarkTutorialSeen(s);
            progress.MarkIntroSeen(PlayerProgress.ArmoredIntro);
            for (int i = 1; i < stage; i++)
                progress.RecordClear(i, 1, 0);
            return progress;
        }
    }
}
