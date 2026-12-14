using System.Collections;
using System.Collections.Generic;
using System.IO;
using MarkSlash.Flow;
using MarkSlash.Gameplay;
using MarkSlash.Progress;
using MarkSlash.Recognition;
using MarkSlash.Stages;
using MarkSlash.UI;
using MarkSlash.View;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace MarkSlash.Tests
{
    public abstract class GameTestBase : InputTestFixture
    {
        protected Mouse _mouse;
        protected Keyboard _keyboard;
        protected GameController _game;
        protected Camera _camera;
        protected readonly List<Object> _created = new List<Object>();
        protected string _savePath;

        // Every test starts as a first launch, with its own save file.
        public override void Setup()
        {
            base.Setup();
            _mouse = InputSystem.AddDevice<Mouse>();
            _keyboard = InputSystem.AddDevice<Keyboard>();
            _savePath = Path.Combine(Application.temporaryCachePath, "markslash-tests", System.Guid.NewGuid().ToString("N"), PlayerProgress.FileName);
            PlayerProgress.Current = PlayerProgress.Load(_savePath);
            Assert.AreEqual(LoadStatus.Missing, PlayerProgress.Current.LoadStatus);
            SceneFlow.TakePendingStage();
            SceneFlow.TakePendingPage();
        }

        public override void TearDown()
        {
            foreach (var o in _created)
            {
                if (o != null)
                    Object.Destroy(o);
            }
            _created.Clear();
            Time.timeScale = 1f;
            Time.captureDeltaTime = 0f;
            SceneFlow.Cancel();
            var dir = Path.GetDirectoryName(_savePath);
            if (Directory.Exists(dir))
                Directory.Delete(dir, true);
            base.TearDown();
        }

        // Re-reads the save file, as a fresh launch of the app would.
        protected void Relaunch()
        {
            PlayerProgress.Current = PlayerProgress.Load(_savePath);
        }

        protected IEnumerator WaitForScene(string name)
        {
            yield return WaitFor(() => SceneManager.GetActiveScene().name == name && !SceneFlow.IsLoading, 10f, $"scene {name}");
            yield return null;
            _camera = Camera.main;
            _game = Object.FindAnyObjectByType<GameController>();
        }

        protected IEnumerator PressBack()
        {
            Press(_keyboard.escapeKey);
            yield return null;
            Release(_keyboard.escapeKey);
            yield return null;
        }

        protected IEnumerator Click(string path)
        {
            var go = GameObject.Find(path);
            Assert.IsNotNull(go, $"{path} should be visible");
            yield return Click(go.GetComponent<Button>());
        }

        // Play on the main menu always asks about the tutorial first; this answers it.
        protected IEnumerator PressPlay(bool tutorial)
        {
            yield return Click("Main Menu/Play Button");
            Assert.IsNotNull(GameObject.Find("Tutorial Prompt"), "Play asks about the tutorial");
            yield return Click(tutorial ? "Tutorial Prompt/Yes Button" : "Tutorial Prompt/No Button");
        }

        protected IEnumerator LoadMain()
        {
            yield return SceneManager.LoadSceneAsync("Main", LoadSceneMode.Single);
            yield return null;
            _game = Object.FindAnyObjectByType<GameController>();
            _camera = Camera.main;
            Assert.IsNotNull(_game);
        }

        // A stage whose single spawn is far in the future and has no enemy, so it never clears by
        // itself and nothing comes in (the stage clock skips ahead only to the first real enemy).
        protected void UseIdleStage(params SymbolId[] knownSymbols)
        {
            var first = ScriptableObject.CreateInstance<StageData>();
            var spawns = new List<SpawnEntry> { new SpawnEntry(0f, SymbolId.Horizontal, 0f, 0.1f) };
            foreach (var s in knownSymbols)
                spawns.Add(new SpawnEntry(0f, s, 0f, 0.1f));
            first.SetSpawns(spawns);

            var idle = ScriptableObject.CreateInstance<StageData>();
            idle.SetSpawns(new[] { new SpawnEntry(9999f, new SymbolId[0], 0f, 0.1f) });

            var db = ScriptableObject.CreateInstance<StageDatabase>();
            db.SetStages(new[] { first, idle });
            _created.Add(first);
            _created.Add(idle);
            _created.Add(db);

            _game.SetStageDatabase(db);
            _game.LoadStage(2);
            Assert.AreEqual(GameState.Playing, _game.State);
        }

        // Loads stage 2 of a database whose first stage uses every given symbol, so no tutorial interrupts.
        protected void UseStage(StageData stage, params SymbolId[] knownSymbols)
        {
            var first = ScriptableObject.CreateInstance<StageData>();
            var spawns = new List<SpawnEntry>();
            foreach (var s in knownSymbols)
                spawns.Add(new SpawnEntry(0f, s, 0f, 0.1f));
            first.SetSpawns(spawns);

            var db = ScriptableObject.CreateInstance<StageDatabase>();
            db.SetStages(new[] { first, stage });
            _created.Add(first);
            _created.Add(stage);
            _created.Add(db);

            _game.SetStageDatabase(db);
            _game.LoadStage(2);
            Assert.AreEqual(GameState.Playing, _game.State);
        }

        protected IEnumerator WaitFor(System.Func<bool> condition, float timeout, string what)
        {
            float end = Time.time + timeout;
            while (!condition())
            {
                if (Time.time > end)
                    Assert.Fail($"timed out waiting for {what}");
                yield return null;
            }
        }

        // Checks every frame (a test player only looks between strokes) and takes the screenshot
        // the first time the condition holds. Run it with _game.StartCoroutine next to the play.
        protected IEnumerator CaptureWhen(string name, System.Func<bool> when, System.Action taken)
        {
            while (!when())
                yield return null;
            taken();
            yield return Screenshots.Capture(_camera, name, 720, 1280);
        }

        protected bool OnScreen(Vector3 world)
        {
            var v = _camera.WorldToViewportPoint(world);
            return v.x >= 0f && v.x <= 1f && v.y >= 0f && v.y <= 1f;
        }

        // Plays like a person would: draws the next symbol of whatever on screen is closest to
        // hitting the hero, counting the strokes it still needs. One frame is 1/30 s of game time,
        // so a stroke takes about a second.
        protected IEnumerator PlayStage(float timeout, System.Func<IEnumerator> onFrame = null)
        {
            Time.captureDeltaTime = 1f / 30f;
            float end = Time.time + timeout;
            var center = Vector3.zero;
            while (_game.State == GameState.Playing && Time.time < end)
            {
                SymbolId? next = null;
                float best = float.MaxValue;
                foreach (var e in _game.Enemies)
                {
                    if (e == null || !OnScreen(e.transform.position))
                        continue;
                    float slack = e.TimeToReach(_game.Hero.Radius + e.Radius) - e.Remaining.Count;
                    if (slack < best)
                    {
                        best = slack;
                        next = e.Symbol;
                    }
                }
                var boss = _game.CurrentBoss;
                if (boss != null && boss.Hp > 0 && OnScreen(boss.transform.position))
                {
                    float slack = (boss.Distance - boss.Radius) / 0.5f - 1f;
                    if (slack < best)
                        next = boss.Symbol;
                }

                if (onFrame != null)
                    yield return onFrame();
                if (_game.State != GameState.Playing)
                    break;

                if (next.HasValue)
                    yield return DrawSymbol(next.Value, 3.5f);
                else
                    yield return null;
            }
        }

        protected Vector2 ToScreen(Vector3 world)
        {
            var p = _camera.WorldToScreenPoint(world);
            return new Vector2(p.x, p.y);
        }

        protected IEnumerator DrawScreen(IReadOnlyList<Vector2> screenPoints)
        {
            Move(_mouse.position, screenPoints[0]);
            yield return null;
            Press(_mouse.leftButton);
            yield return null;
            for (int i = 1; i < screenPoints.Count; i++)
            {
                Move(_mouse.position, screenPoints[i]);
                yield return null;
            }
            Release(_mouse.leftButton);
            yield return null;
        }

        // Draws a symbol shape centered on the hero, size in world units.
        protected IEnumerator DrawSymbol(SymbolId symbol, float size = 4f)
        {
            yield return DrawWorld(SymbolShapes.Get(symbol), size, Vector2.zero);
        }

        protected IEnumerator DrawWorld(IReadOnlyList<Vector2> shape, float size, Vector2 offset)
        {
            var points = new List<Vector2>();
            int perSegment = Mathf.Max(1, 24 / (shape.Count - 1));
            foreach (var p in StrokeFactory.Densify(shape, perSegment))
                points.Add(ToScreen(p * size + offset));
            yield return DrawScreen(points);
        }

        protected IEnumerator Click(Button button)
        {
            // A panel that is still holding back (after a boss falls) takes taps once it shows.
            var intro = button.GetComponentInParent<PanelIntro>();
            if (intro != null)
                yield return WaitFor(() => intro.AcceptsInput, 3f, $"{button.name} to take taps");
            var rect = (RectTransform)button.transform;
            var screen = RectTransformUtility.WorldToScreenPoint(_camera, rect.TransformPoint(rect.rect.center));
            Move(_mouse.position, screen);
            yield return null;
            Press(_mouse.leftButton);
            yield return null;
            Release(_mouse.leftButton);
            yield return null;
        }

        protected Enemy SpawnAround(SymbolId symbol, float angleDeg, float distance, float speed = 0f)
        {
            float rad = angleDeg * Mathf.Deg2Rad;
            return _game.SpawnAt(symbol, new Vector3(Mathf.Sin(rad), Mathf.Cos(rad)) * distance, speed);
        }

        protected int CountOf(SymbolId symbol)
        {
            int n = 0;
            foreach (var e in _game.Enemies)
            {
                if (e.Symbol == symbol)
                    n++;
            }
            return n;
        }
    }

    static class Screenshots
    {
        public static string Directory
        {
            get
            {
                var dir = System.Environment.GetEnvironmentVariable("MARKSLASH_SCREENSHOT_DIR");
                if (string.IsNullOrEmpty(dir))
                    dir = Path.Combine(Application.dataPath, "..", "Logs", "Screenshots");
                System.IO.Directory.CreateDirectory(dir);
                return dir;
            }
        }

        // Renders every camera into an offscreen target of the given size, as if the
        // window had that size, and writes a PNG.
        public static IEnumerator Capture(Camera main, string name, int width, int height, System.Action<Rect> onRendered = null,
            System.Action<Texture2D> onPixels = null)
        {
            var rt = new RenderTexture(width, height, 24);
            var cameras = Object.FindObjectsByType<Camera>(FindObjectsInactive.Exclude);
            foreach (var c in cameras)
                c.targetTexture = rt;
            var viewport = main.GetComponent<PortraitViewport>();
            if (viewport != null)
                viewport.Apply();
            Canvas.ForceUpdateCanvases();

            yield return null;
            yield return null;
            var rendered = main.pixelRect;

            var previous = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            tex.Apply();
            RenderTexture.active = previous;
            File.WriteAllBytes(Path.Combine(Directory, name + ".png"), tex.EncodeToPNG());
            onPixels?.Invoke(tex);
            Object.Destroy(tex);

            foreach (var c in cameras)
            {
                if (c != null)
                    c.targetTexture = null;
            }
            if (viewport != null)
                viewport.Apply();
            rt.Release();
            Object.Destroy(rt);
            // Lay the interface out for the real screen again before anything clicks on it.
            Canvas.ForceUpdateCanvases();
            yield return null;
            onRendered?.Invoke(rendered);
        }
    }
}
