using System.Collections;
using System.Collections.Generic;
using MarkSlash.Gameplay;
using MarkSlash.Stages;
using MarkSlash.View;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace MarkSlash.Tests
{
    public class GameplayTests : GameTestBase
    {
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
}
