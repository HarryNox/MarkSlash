using System.Collections;
using System.Globalization;
using System.IO;
using MarkSlash.Gameplay;
using MarkSlash.Progress;
using MarkSlash.Stages;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MarkSlash.Flow
{
    // Desktop players only, so a fresh build can be checked without anyone at the keyboard:
    //   -captureScreenshot <png> -quitAfter <seconds>   saves the screen and quits
    //   -demoStage <n>                                  plays stage n first (a simple player draws)
    //   -benchmark <seconds> [-benchmarkLog <file>]     measures frame times in the busiest scene
    // The demo and the benchmark use a save file of their own, so the real one is not touched.
    public class LaunchCapture : MonoBehaviour
    {
        string _path;
        float _delay;
        int _demoStage;
        float _benchmark;
        string _benchmarkLog;

#if UNITY_STANDALONE && !UNITY_EDITOR
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            var args = System.Environment.GetCommandLineArgs();
            string path = null, log = null;
            float delay = 3f, benchmark = 0f;
            int stage = 0;
            var c = CultureInfo.InvariantCulture;
            for (int i = 0; i + 1 < args.Length; i++)
            {
                string next = args[i + 1];
                switch (args[i])
                {
                    case "-captureScreenshot": path = next; break;
                    case "-quitAfter": float.TryParse(next, NumberStyles.Float, c, out delay); break;
                    case "-demoStage": int.TryParse(next, NumberStyles.Integer, c, out stage); break;
                    case "-benchmark": float.TryParse(next, NumberStyles.Float, c, out benchmark); break;
                    case "-benchmarkLog": log = next; break;
                }
            }
            if (string.IsNullOrEmpty(path) && benchmark <= 0f)
                return;
            Application.runInBackground = true;
            var go = new GameObject("Launch Capture");
            DontDestroyOnLoad(go);
            var capture = go.AddComponent<LaunchCapture>();
            capture._path = path;
            capture._delay = Mathf.Max(0.5f, delay);
            capture._demoStage = stage;
            capture._benchmark = benchmark;
            capture._benchmarkLog = log;
        }
#endif

        IEnumerator Start()
        {
            float started = Time.unscaledTime;
            if (_benchmark > 0f)
            {
                yield return RunBenchmark();
            }
            else if (_demoStage > 0)
            {
                UseScratchSave(_demoStage);
                SceneFlow.LoadGame(_demoStage);
                while (SceneFlow.IsLoading)
                    yield return null;
                StartCoroutine(PlayDemo());
            }

            if (!string.IsNullOrEmpty(_path) && _benchmark <= 0f)
            {
                float wait = _delay - (Time.unscaledTime - started);
                if (wait > 0f)
                    yield return new WaitForSecondsRealtime(wait);
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(_path);
                yield return new WaitForSecondsRealtime(1f);
                Debug.Log($"Captured {_path} at {Screen.width}x{Screen.height}, target frame rate {Application.targetFrameRate}, data {Application.persistentDataPath}");
            }
            Application.Quit();
        }

        // Every symbol and explanation already seen, and every stage before this one cleared.
        static void UseScratchSave(int stage)
        {
            var path = Path.Combine(Application.temporaryCachePath, "launch-capture", PlayerProgress.FileName);
            if (File.Exists(path))
                File.Delete(path);
            var progress = PlayerProgress.Load(path);
            foreach (SymbolId s in System.Enum.GetValues(typeof(SymbolId)))
                progress.MarkTutorialSeen(s);
            progress.MarkIntroSeen(PlayerProgress.ArmoredIntro);
            for (int i = 1; i < stage; i++)
                progress.RecordClear(i, 3, 1000);
            PlayerProgress.Current = progress;
        }

        // Draws the next symbol of whichever enemy is closest to hitting the hero, once a second.
        IEnumerator PlayDemo()
        {
            var game = FindAnyObjectByType<GameController>();
            while (game != null && (game.State == GameState.Playing || game.State == GameState.Tutorial))
            {
                yield return new WaitForSeconds(0.9f);
                Enemy target = null;
                float best = float.MaxValue;
                foreach (var e in game.Enemies)
                {
                    if (e == null || e.Distance > 7.5f)
                        continue;
                    float slack = e.TimeToReach(game.Hero.Radius + e.Radius) - e.Remaining.Count;
                    if (slack < best)
                    {
                        best = slack;
                        target = e;
                    }
                }
                if (target != null)
                    game.StrikeSymbol(target.Symbol);
                else if (game.CurrentBoss != null && game.CurrentBoss.Hp > 0)
                    game.StrikeSymbol(game.CurrentBoss.Symbol);
            }
        }

        IEnumerator RunBenchmark()
        {
            UseScratchSave(2);
            SceneManager.LoadScene(SceneFlow.GameScene);
            yield return null;
            yield return null;
            var game = FindAnyObjectByType<GameController>();
            var idle = ScriptableObject.CreateInstance<StageData>();
            idle.SetSpawns(new[] { new SpawnEntry(9999f, new SymbolId[0], 0f, 0.1f) });
            var first = ScriptableObject.CreateInstance<StageData>();
            first.SetSpawns(new[] { new SpawnEntry(0f, SymbolId.Horizontal, 0f, 0.1f) });
            var db = ScriptableObject.CreateInstance<StageDatabase>();
            db.SetStages(new[] { first, idle });
            game.SetStageDatabase(db);
            game.LoadStage(2);

            // Uncapped, so the numbers are the real cost of a frame rather than the wait for the display.
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            yield return new WaitForSecondsRealtime(1f);

            bool shot = false;
            Benchmark.Result result = default;
            yield return Benchmark.Run(game, _benchmark, r => result = r, wave =>
            {
                if (!shot && wave == 2 && !string.IsNullOrEmpty(_path))
                {
                    shot = true;
                    ScreenCapture.CaptureScreenshot(_path);
                }
            });
            string line = $"MarkSlash benchmark: {Screen.width}x{Screen.height} {SystemInfo.graphicsDeviceName}: {result}";
            Debug.Log(line);
            if (!string.IsNullOrEmpty(_benchmarkLog))
                File.WriteAllText(_benchmarkLog, line + "\n");
            yield return new WaitForSecondsRealtime(0.5f);
        }
    }
}
