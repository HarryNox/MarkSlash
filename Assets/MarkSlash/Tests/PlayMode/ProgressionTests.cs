using System.Collections;
using System.Linq;
using MarkSlash.Gameplay;
using MarkSlash.Stages;
using MarkSlash.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace MarkSlash.Tests
{
    // Uses the real stage data in the Main scene.
    public class ProgressionTests : GameTestBase
    {
        Button NextButton()
        {
            var go = GameObject.Find("Clear Panel/Next Button");
            Assert.IsNotNull(go, $"Next button after stage {_game.StageNumber}");
            return go.GetComponent<Button>();
        }

        IEnumerator FinishTutorials()
        {
            while (_game.State == GameState.Tutorial)
            {
                // Either a symbol to copy, or the shown armored enemy whose next plate to break.
                var symbol = _game.TutorialSymbol ?? _game.TutorialEnemy.Symbol;
                yield return DrawSymbol(symbol, symbol == SymbolId.Circle || symbol == SymbolId.Triangle ? 3f : 4f);
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator NextLeadsFromStage1Through100IntoGeneratedStages()
        {
            yield return LoadMain();
            var tutorials = new System.Collections.Generic.List<(int stage, SymbolId symbol)>();
            var armorExplained = new System.Collections.Generic.List<int>();

            for (int n = 1; n <= 102; n++)
            {
                Assert.AreEqual(n, _game.StageNumber);
                while (_game.State == GameState.Tutorial)
                {
                    if (_game.TutorialSymbol.HasValue)
                        tutorials.Add((n, _game.TutorialSymbol.Value));
                    else
                        armorExplained.Add(n);
                    yield return FinishTutorials();
                }
                Assert.AreEqual(GameState.Playing, _game.State, $"stage {n}");
                Assert.IsNotNull(_game.Stage, $"stage {n} has data");
                Assert.Greater(_game.Stage.Spawns.Count, 0, $"stage {n}");
                Assert.AreEqual(n % 10 == 0, _game.Stage.HasBoss, $"stage {n}");

                _game.ForceClear();
                yield return null;
                Assert.AreEqual(GameState.Cleared, _game.State);
                yield return Click(NextButton());
            }

            Assert.AreEqual(103, _game.StageNumber);
            CollectionAssert.AreEqual(new[]
            {
                (1, SymbolId.Horizontal), (2, SymbolId.Vertical), (4, SymbolId.V), (6, SymbolId.Caret),
                (9, SymbolId.Circle), (13, SymbolId.Z), (17, SymbolId.Corner), (22, SymbolId.Triangle),
            }, tutorials, "one tutorial per new symbol, on the stage it first appears");
            CollectionAssert.AreEqual(new[] { 15 }, armorExplained, "armored enemies are explained once, where they first come");
        }

        [UnityTest]
        public IEnumerator GeneratedStagesDependOnlyOnTheirNumber()
        {
            yield return LoadMain();
            string Load(int n)
            {
                _game.LoadStage(n);
                Assert.AreEqual(GameState.Playing, _game.State, $"stage {n} needs no tutorial");
                Assert.Greater(_game.Stage.Spawns.Count, 0);
                return _game.Stage.Fingerprint();
            }

            string a = Load(101);
            string b = Load(150);
            string c = Load(999);
            string big = Load(123456);
            Assert.AreEqual(a, Load(101));
            Assert.AreEqual(b, Load(150));
            Assert.AreEqual(c, Load(999));
            CollectionAssert.AllItemsAreUnique(new[] { a, b, c, big });

            Load(1000);
            Assert.IsTrue(_game.Stage.HasBoss);
            Assert.AreEqual(Texts.Stage(1000), GameObject.Find("Stage Label").GetComponent<Text>().text);
            yield return WaitFor(() => _game.CurrentBoss != null || _game.Enemies.Count > 0, 30f, "stage 1000 to start spawning");
        }

        [UnityTest]
        public IEnumerator BossStage10PlaysThroughToClear()
        {
            yield return LoadMain();
            _game.LoadStage(10);
            Assert.AreEqual(GameState.Playing, _game.State);
            bool shot = false;
            yield return PlayStage(240f, () => Shoot(ref shot, "stage010_boss", () => _game.CurrentBoss != null && _game.CurrentBoss.Distance < 7f && _game.Enemies.Count > 0));
            TestContext.WriteLine($"Stage 10: {_game.State}, HP {_game.Hp}, time {_game.StageTime:0.0}s");
            Assert.AreEqual(GameState.Cleared, _game.State);
            Assert.IsTrue(_game.BossDefeated);
            Assert.IsTrue(shot, "screenshot taken");
        }

        [UnityTest]
        public IEnumerator LateStage95PlaysThroughToClear()
        {
            yield return LoadMain();
            _game.LoadStage(95);
            Assert.AreEqual(GameState.Playing, _game.State);
            yield return PlayStage(400f);
            TestContext.WriteLine($"Stage 95: {_game.State}, HP {_game.Hp}, time {_game.StageTime:0.0}s");
            Assert.AreEqual(GameState.Cleared, _game.State);
        }

        [UnityTest]
        public IEnumerator GeneratedStage101PlaysThroughToClear()
        {
            yield return LoadMain();
            _game.LoadStage(101);
            Assert.AreEqual(GameState.Playing, _game.State);
            yield return PlayStage(400f);
            TestContext.WriteLine($"Stage 101: {_game.State}, HP {_game.Hp}, time {_game.StageTime:0.0}s");
            Assert.AreEqual(GameState.Cleared, _game.State);
        }

        [UnityTest]
        public IEnumerator GeneratedBossStage110PlaysThroughToClear()
        {
            yield return LoadMain();
            _game.LoadStage(110);
            bool shot = false;
            var watcher = _game.StartCoroutine(CaptureWhen("stage110_boss",
                () => _game.CurrentBoss != null && OnScreen(_game.CurrentBoss.transform.position)
                    && _game.Enemies.Any(e => e != null && OnScreen(e.transform.position)),
                () => shot = true));
            yield return PlayStage(400f);
            _game.StopCoroutine(watcher);
            TestContext.WriteLine($"Stage 110: {_game.State}, HP {_game.Hp}, time {_game.StageTime:0.0}s");
            Assert.AreEqual(GameState.Cleared, _game.State);
            Assert.IsTrue(_game.BossDefeated);
            Assert.IsTrue(shot, "screenshot taken");
        }

        [UnityTest]
        public IEnumerator LateStagesFillTheScreenWhenLeftAlone([Values(95, 101)] int stage)
        {
            yield return LoadMain();
            _game.LoadStage(stage);
            Time.captureDeltaTime = 1f / 30f;
            yield return WaitFor(() => OnScreenCount() >= 3 && _game.Enemies.Any(e => e.Remaining.Count > 1 && OnScreen(e.transform.position)),
                60f, "three enemies on screen, one with several symbols");
            yield return Screenshots.Capture(_camera, $"stage{stage:000}", 720, 1280);
        }

        int OnScreenCount() => _game.Enemies.Count(e => e != null && OnScreen(e.transform.position));

        IEnumerator Shoot(ref bool done, string name, System.Func<bool> when)
        {
            if (done || !when())
                return Empty();
            done = true;
            return Screenshots.Capture(_camera, name, 720, 1280);
        }

        static IEnumerator Empty()
        {
            yield break;
        }
    }
}
