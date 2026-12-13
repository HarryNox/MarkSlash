using System.Collections;
using System.Collections.Generic;
using System.IO;
using MarkSlash.Gameplay;
using MarkSlash.Recognition;
using MarkSlash.Stages;
using MarkSlash.View;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace MarkSlash.Tests
{
    public class GameplayTests : InputTestFixture
    {
        Mouse _mouse;
        Keyboard _keyboard;
        GameController _game;
        Camera _camera;
        readonly List<Object> _created = new List<Object>();

        public override void Setup()
        {
            base.Setup();
            _mouse = InputSystem.AddDevice<Mouse>();
            _keyboard = InputSystem.AddDevice<Keyboard>();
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
            base.TearDown();
        }

        IEnumerator LoadMain()
        {
            yield return SceneManager.LoadSceneAsync("Main", LoadSceneMode.Single);
            yield return null;
            _game = Object.FindAnyObjectByType<GameController>();
            _camera = Camera.main;
            Assert.IsNotNull(_game);
        }

        // A stage whose single spawn is far in the future, so it never clears by itself.
        void UseIdleStage(params SymbolId[] knownSymbols)
        {
            var first = ScriptableObject.CreateInstance<StageData>();
            var spawns = new List<SpawnEntry> { new SpawnEntry(0f, SymbolId.Horizontal, 0f, 0.1f) };
            foreach (var s in knownSymbols)
                spawns.Add(new SpawnEntry(0f, s, 0f, 0.1f));
            first.SetSpawns(spawns);

            var idle = ScriptableObject.CreateInstance<StageData>();
            idle.SetSpawns(new[] { new SpawnEntry(9999f, SymbolId.Horizontal, 0f, 0.1f) });

            var db = ScriptableObject.CreateInstance<StageDatabase>();
            db.SetStages(new[] { first, idle });
            _created.Add(first);
            _created.Add(idle);
            _created.Add(db);

            _game.SetStageDatabase(db);
            _game.LoadStage(2);
            Assert.AreEqual(GameState.Playing, _game.State);
        }

        Vector2 ToScreen(Vector3 world)
        {
            var p = _camera.WorldToScreenPoint(world);
            return new Vector2(p.x, p.y);
        }

        IEnumerator DrawScreen(IReadOnlyList<Vector2> screenPoints)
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
        IEnumerator DrawSymbol(SymbolId symbol, float size = 4f)
        {
            yield return DrawWorld(SymbolShapes.Get(symbol), size, Vector2.zero);
        }

        IEnumerator DrawWorld(IReadOnlyList<Vector2> shape, float size, Vector2 offset)
        {
            var points = new List<Vector2>();
            int perSegment = Mathf.Max(1, 24 / (shape.Count - 1));
            foreach (var p in StrokeFactory.Densify(shape, perSegment))
                points.Add(ToScreen(p * size + offset));
            yield return DrawScreen(points);
        }

        IEnumerator Click(Button button)
        {
            var rect = (RectTransform)button.transform;
            var screen = RectTransformUtility.WorldToScreenPoint(_camera, rect.TransformPoint(rect.rect.center));
            Move(_mouse.position, screen);
            yield return null;
            Press(_mouse.leftButton);
            yield return null;
            Release(_mouse.leftButton);
            yield return null;
        }

        Enemy SpawnAround(SymbolId symbol, float angleDeg, float distance, float speed = 0f)
        {
            float rad = angleDeg * Mathf.Deg2Rad;
            return _game.SpawnAt(symbol, new Vector3(Mathf.Sin(rad), Mathf.Cos(rad)) * distance, speed);
        }

        int CountOf(SymbolId symbol)
        {
            int n = 0;
            foreach (var e in _game.Enemies)
            {
                if (e.Symbol == symbol)
                    n++;
            }
            return n;
        }

        [UnityTest]
        public IEnumerator FirstStageStartsWithTutorialForEachNewSymbol()
        {
            yield return LoadMain();
            Assert.AreEqual(1, _game.StageNumber);
            Assert.AreEqual(GameState.Tutorial, _game.State);
            Assert.AreEqual(SymbolId.Horizontal, _game.TutorialSymbol);
            yield return Screenshots.Capture(_camera, "tutorial_portrait", 720, 1280);

            yield return DrawSymbol(SymbolId.Vertical);
            Assert.AreEqual(SymbolId.Horizontal, _game.TutorialSymbol, "a wrong symbol must not pass the tutorial");
            Assert.AreEqual(1, _game.MissCount);

            yield return DrawSymbol(SymbolId.Horizontal);
            Assert.AreEqual(SymbolId.Vertical, _game.TutorialSymbol);

            yield return DrawSymbol(SymbolId.Vertical);
            Assert.AreEqual(GameState.Playing, _game.State);
            Assert.IsNull(_game.TutorialSymbol);
        }

        [UnityTest]
        public IEnumerator MatchingSymbolDefeatsAllEnemiesWithThatSymbolOnly()
        {
            yield return LoadMain();
            UseIdleStage(SymbolId.Horizontal, SymbolId.Vertical, SymbolId.V, SymbolId.Circle);

            for (int i = 0; i < 8; i++)
                SpawnAround(i % 2 == 0 ? SymbolId.Horizontal : SymbolId.Circle, i * 45f, 6f);
            SpawnAround(SymbolId.V, 20f, 5f);
            yield return null;
            yield return Screenshots.Capture(_camera, "enemies_all_around", 720, 1280);

            yield return DrawSymbol(SymbolId.Horizontal);
            Assert.AreEqual(SymbolId.Horizontal, _game.LastRecognition.Symbol);
            Assert.AreEqual(0, CountOf(SymbolId.Horizontal));
            Assert.AreEqual(4, CountOf(SymbolId.Circle));
            Assert.AreEqual(1, CountOf(SymbolId.V));

            yield return DrawSymbol(SymbolId.Z);
            Assert.AreEqual(4, CountOf(SymbolId.Circle), "a symbol with no enemies must not remove others");
            Assert.AreEqual(1, CountOf(SymbolId.V));

            yield return DrawWorld(StrokeFactory.Zigzag(8, 1f, 0.3f), 5f, new Vector2(-2.5f, 0f));
            Assert.IsFalse(_game.LastRecognition.Success);
            Assert.AreEqual(1, _game.MissCount);
            Assert.AreEqual(5, _game.Enemies.Count);
            yield return Screenshots.Capture(_camera, "miss_marker", 720, 1280);

            yield return DrawSymbol(SymbolId.Circle, 3f);
            Assert.AreEqual(0, CountOf(SymbolId.Circle));
            Assert.AreEqual(1, CountOf(SymbolId.V));
        }

        [UnityTest]
        public IEnumerator TapsAndTinyStrokesAreIgnored()
        {
            yield return LoadMain();
            UseIdleStage(SymbolId.Horizontal);
            SpawnAround(SymbolId.Horizontal, 90f, 6f);

            var center = ToScreen(Vector3.zero);
            yield return DrawScreen(new[] { center });
            yield return DrawScreen(new[] { center, center + new Vector2(3f, 0f) });
            Assert.AreEqual(0, _game.MissCount);
            Assert.AreEqual(1, _game.Enemies.Count);
        }

        [UnityTest]
        public IEnumerator LongAndOffscreenStrokesAreHandled()
        {
            yield return LoadMain();
            UseIdleStage(SymbolId.Horizontal, SymbolId.Vertical);
            SpawnAround(SymbolId.Horizontal, 90f, 6f);
            SpawnAround(SymbolId.Vertical, 0f, 6f);

            var rect = _camera.pixelRect;
            float y = rect.center.y;
            var points = new List<Vector2>();
            for (int i = 0; i <= 40; i++)
                points.Add(new Vector2(Mathf.Lerp(rect.xMin + 10f, rect.xMax + 3000f, i / 40f), y));
            yield return DrawScreen(points);
            Assert.AreEqual(SymbolId.Horizontal, _game.LastRecognition.Symbol);
            Assert.AreEqual(0, CountOf(SymbolId.Horizontal));

            var scribble = new List<Vector2>();
            for (int i = 0; i < 600; i++)
            {
                float a = i * 0.35f;
                scribble.Add(rect.center + new Vector2(Mathf.Cos(a) * rect.width, Mathf.Sin(a * 1.3f) * rect.height) * 0.4f);
            }
            int misses = _game.MissCount;
            yield return DrawScreen(scribble);
            Assert.IsFalse(_game.LastRecognition.Success);
            Assert.AreEqual(misses + 1, _game.MissCount);
            Assert.AreEqual(1, CountOf(SymbolId.Vertical));
        }

        [UnityTest]
        public IEnumerator DrawingWithNoEnemiesDoesNothingHarmful()
        {
            yield return LoadMain();
            UseIdleStage(SymbolId.Horizontal);
            Assert.AreEqual(0, _game.Enemies.Count);
            yield return DrawSymbol(SymbolId.Horizontal);
            Assert.IsTrue(_game.LastRecognition.Success);
            Assert.AreEqual(GameState.Playing, _game.State);
            Assert.AreEqual(_game.MaxHp, _game.Hp);
        }

        [UnityTest]
        public IEnumerator EnemiesSlowDownWhileDrawing()
        {
            yield return LoadMain();
            UseIdleStage(SymbolId.Horizontal);
            var enemy = SpawnAround(SymbolId.Horizontal, 90f, 7f, 2f);

            float before = enemy.transform.position.x;
            float t0 = Time.time;
            yield return new WaitForSeconds(0.5f);
            float normalSpeed = (before - enemy.transform.position.x) / (Time.time - t0);

            var start = ToScreen(new Vector3(-3f, -3f));
            Move(_mouse.position, start);
            yield return null;
            Press(_mouse.leftButton);
            yield return null;
            Assert.Less(_game.EnemyTimeScale, 1f);

            before = enemy.transform.position.x;
            t0 = Time.time;
            for (int i = 0; i < 20; i++)
            {
                Move(_mouse.position, start + new Vector2(i * 4f, 0f));
                yield return new WaitForSeconds(0.025f);
            }
            float slowSpeed = (before - enemy.transform.position.x) / (Time.time - t0);
            Release(_mouse.leftButton);
            yield return null;

            Assert.AreEqual(1f, _game.EnemyTimeScale);
            Assert.Less(slowSpeed, normalSpeed * 0.6f, $"normal {normalSpeed:F2} slow {slowSpeed:F2}");
        }

        [UnityTest]
        public IEnumerator HitsInvulnerabilityGameOverAndRetry()
        {
            yield return LoadMain();
            UseIdleStage(SymbolId.Horizontal, SymbolId.V);

            SpawnAround(SymbolId.Horizontal, 0f, 0.2f);
            SpawnAround(SymbolId.V, 180f, 0.2f);
            SpawnAround(SymbolId.V, 90f, 0.2f);
            yield return null;
            yield return null;
            Assert.AreEqual(_game.MaxHp - 1, _game.Hp, "simultaneous hits count once");
            Assert.AreEqual(0, _game.Enemies.Count, "enemies that reach the hero are removed");
            Assert.IsTrue(_game.IsInvulnerable);
            yield return Screenshots.Capture(_camera, "after_hit", 720, 1280);

            SpawnAround(SymbolId.V, 45f, 0.2f);
            yield return null;
            yield return null;
            Assert.AreEqual(_game.MaxHp - 1, _game.Hp, "no damage while invulnerable");

            while (_game.IsInvulnerable)
                yield return null;
            SpawnAround(SymbolId.V, 45f, 0.2f);
            yield return null;
            yield return null;
            Assert.AreEqual(_game.MaxHp - 2, _game.Hp);

            while (_game.IsInvulnerable)
                yield return null;
            SpawnAround(SymbolId.Horizontal, 270f, 0.2f);
            yield return null;
            yield return null;
            Assert.AreEqual(0, _game.Hp);
            Assert.AreEqual(GameState.GameOver, _game.State);

            var retry = GameObject.Find("Game Over Panel/Retry Button");
            Assert.IsNotNull(retry, "game over panel should be visible");
            yield return Screenshots.Capture(_camera, "game_over", 720, 1280);

            var enemy = SpawnAround(SymbolId.V, 0f, 5f, 1f);
            var frozen = enemy.transform.position;
            yield return null;
            Assert.AreEqual(frozen, enemy.transform.position, "enemies stop after game over");

            yield return Click(retry.GetComponent<Button>());
            Assert.AreEqual(GameState.Playing, _game.State);
            Assert.AreEqual(_game.MaxHp, _game.Hp);
            Assert.AreEqual(0, _game.Enemies.Count);
            Assert.IsNull(GameObject.Find("Game Over Panel"));
        }

        [UnityTest]
        public IEnumerator StageClearsWhenEverySpawnIsDefeated()
        {
            yield return LoadMain();
            var stage = ScriptableObject.CreateInstance<StageData>();
            stage.SetSpawns(new[]
            {
                new SpawnEntry(0f, SymbolId.V, 0f, 0.5f),
                new SpawnEntry(0f, SymbolId.V, 120f, 0.5f),
                new SpawnEntry(0f, SymbolId.V, 240f, 0.5f),
            });
            var db = ScriptableObject.CreateInstance<StageDatabase>();
            db.SetStages(new[] { stage, stage });
            _created.Add(stage);
            _created.Add(db);
            _game.SetStageDatabase(db);
            _game.LoadStage(2);
            yield return null;
            yield return null;
            Assert.AreEqual(3, _game.Enemies.Count);

            yield return DrawSymbol(SymbolId.V);
            yield return null;
            Assert.AreEqual(GameState.Cleared, _game.State);
        }

        [UnityTest]
        public IEnumerator EscapeTogglesPause()
        {
            yield return LoadMain();
            UseIdleStage(SymbolId.Horizontal);

            Press(_keyboard.escapeKey);
            yield return null;
            Release(_keyboard.escapeKey);
            yield return null;
            Assert.AreEqual(GameState.Paused, _game.State);
            Assert.AreEqual(0f, Time.timeScale);
            yield return Screenshots.Capture(_camera, "paused", 720, 1280);

            Press(_keyboard.escapeKey);
            yield return null;
            Release(_keyboard.escapeKey);
            yield return null;
            Assert.AreEqual(GameState.Playing, _game.State);
            Assert.AreEqual(1f, Time.timeScale);
        }

        [UnityTest]
        public IEnumerator PlayAreaKeepsPortraitAspectOnWideScreens()
        {
            yield return LoadMain();
            UseIdleStage(SymbolId.Horizontal, SymbolId.Circle);
            for (int i = 0; i < 8; i++)
                SpawnAround(i % 2 == 0 ? SymbolId.Horizontal : SymbolId.Circle, i * 45f, 5f);
            yield return null;

            var viewport = _camera.GetComponent<PortraitViewport>();
            foreach (var size in new[] { new Vector2Int(1280, 720), new Vector2Int(1920, 1080), new Vector2Int(720, 1280), new Vector2Int(1080, 2400) })
            {
                Rect pixelRect = default;
                yield return Screenshots.Capture(_camera, $"aspect_{size.x}x{size.y}", size.x, size.y, r => pixelRect = r);
                float aspect = pixelRect.width / pixelRect.height;
                if ((float)size.x / size.y > viewport.TargetAspect)
                {
                    Assert.AreEqual(viewport.TargetAspect, aspect, 0.01f, $"{size}");
                    Assert.AreEqual(size.x * 0.5f, pixelRect.center.x, 1f, "play area is centered");
                }
                else
                {
                    Assert.AreEqual(size.x, pixelRect.width, 1f, $"{size}");
                    Assert.GreaterOrEqual(_camera.orthographicSize, 8f - 0.01f);
                }
            }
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
        public static IEnumerator Capture(Camera main, string name, int width, int height, System.Action<Rect> onRendered = null)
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
            onRendered?.Invoke(rendered);
        }
    }
}
