using System.Collections;
using System.Collections.Generic;
using System.Linq;
using MarkSlash.Gameplay;
using MarkSlash.Progress;
using MarkSlash.Stages;
using MarkSlash.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace MarkSlash.Tests
{
    public class ArmoredAndPaceTests : GameTestBase
    {
        static readonly SymbolId[] AllSymbols =
        {
            SymbolId.Horizontal, SymbolId.Vertical, SymbolId.V, SymbolId.Caret,
            SymbolId.Circle, SymbolId.Z, SymbolId.Corner, SymbolId.Triangle,
        };

        GameHud Hud => Object.FindAnyObjectByType<GameHud>();

        Enemy SpawnAt(float angleDeg, float distance, EnemyKind kind, params SymbolId[] symbols)
        {
            Arena.Direction(angleDeg, out float x, out float y);
            return _game.SpawnAt(symbols, new Vector3(x, y) * distance, 0f, kind);
        }

        static void AssertPlates(Enemy enemy, params SymbolId[] left)
        {
            Assert.IsTrue(enemy != null, "the armored enemy should still stand");
            Assert.AreEqual(left.Length, enemy.ArmorLeft);
            CollectionAssert.AreEqual(left, enemy.Remaining.ToList());
            Assert.AreEqual(left[0], enemy.Symbol, "the outer plate's symbol is the one to draw");
            Assert.AreEqual(0, enemy.GetComponentInChildren<SymbolQueueView>().VisibleUpcoming, "the plates underneath stay hidden");
            Assert.AreEqual(left.Length, enemy.GetComponentInChildren<ArmorView>().Shown, "one ring per plate left");
        }

        [UnityTest]
        public IEnumerator ArmoredEnemyLosesOnePlatePerStroke()
        {
            yield return LoadMain();
            UseIdleStage(AllSymbols);
            Time.captureDeltaTime = 1f / 60f;
            var broken = new List<Enemy>();
            var defeated = new List<Enemy>();
            _game.ArmorBroken += broken.Add;
            _game.EnemyDefeated += defeated.Add;
            try
            {
                var armored = SpawnAt(0f, 4.2f, EnemyKind.Armored, SymbolId.Horizontal, SymbolId.Circle, SymbolId.Z);
                var twin = SpawnAt(215f, 4.6f, EnemyKind.Armored, SymbolId.Horizontal, SymbolId.V, SymbolId.Caret);
                var lone = SpawnAt(110f, 3.4f, EnemyKind.Normal, SymbolId.Horizontal);
                var multi = SpawnAt(290f, 3.6f, EnemyKind.Normal, SymbolId.Circle, SymbolId.V, SymbolId.Triangle);
                yield return null;

                Assert.IsTrue(armored.IsArmored);
                Assert.AreEqual(3, armored.ArmorMax);
                Assert.Greater(armored.Radius, lone.Radius, "armored enemies are bigger");
                Assert.AreEqual(2, multi.GetComponentInChildren<SymbolQueueView>().VisibleUpcoming, "a multi-symbol enemy shows what comes next");
                Assert.AreEqual(0, lone.ArmorLeft);
                AssertPlates(armored, SymbolId.Horizontal, SymbolId.Circle, SymbolId.Z);
                yield return Screenshots.Capture(_camera, "armored_3_plates", 720, 1280);

                // A symbol none of the outer plates shows breaks nothing, not even a deeper plate's.
                yield return DrawSymbol(SymbolId.Z);
                yield return DrawSymbol(SymbolId.V);
                AssertPlates(armored, SymbolId.Horizontal, SymbolId.Circle, SymbolId.Z);
                AssertPlates(twin, SymbolId.Horizontal, SymbolId.V, SymbolId.Caret);
                Assert.AreEqual(0, broken.Count);

                float before = armored.Distance;
                yield return DrawSymbol(SymbolId.Horizontal);
                yield return null;
                AssertPlates(armored, SymbolId.Circle, SymbolId.Z);
                AssertPlates(twin, SymbolId.V, SymbolId.Caret);
                Assert.IsTrue(lone == null, "the same stroke defeats an enemy with that symbol");
                CollectionAssert.AreEquivalent(new[] { armored, twin }, broken, "one event per plate broken");
                Assert.AreEqual(1, defeated.Count);
                Assert.AreEqual(_game.Arena.armorKnockback, armored.Distance - before, 0.05f, "knocked back");
                Assert.IsTrue(armored.IsStaggered, "and staggered");
                Assert.AreEqual(3, _game.Score.Combo, "the defeat and both plates are hits");
                var rules = _game.Score.Rules;
                Assert.AreEqual(rules.enemyPoints + Mathf.RoundToInt(rules.armorPoints * 1.1f) + Mathf.RoundToInt(rules.armorPoints * 1.2f), _game.Score.Score);
                yield return Screenshots.Capture(_camera, "armored_2_plates", 720, 1280);

                yield return DrawSymbol(SymbolId.Circle, 3f);
                AssertPlates(armored, SymbolId.Z);
                CollectionAssert.AreEqual(new[] { SymbolId.V, SymbolId.Triangle }, multi.Remaining.ToList(), "the multi-symbol enemy loses its first symbol too");
                yield return Screenshots.Capture(_camera, "armored_1_plate", 720, 1280);

                yield return DrawSymbol(SymbolId.Z);
                yield return null;
                Assert.IsTrue(armored == null, "the third plate defeats it");
                Assert.AreEqual(3, broken.Count);
                Assert.AreEqual(2, _game.Enemies.Count);
                AssertPlates(twin, SymbolId.V, SymbolId.Caret);
            }
            finally
            {
                _game.ArmorBroken -= broken.Add;
                _game.EnemyDefeated -= defeated.Add;
            }
        }

        [UnityTest]
        public IEnumerator ArmoredEnemyReachingTheHeroHurtsOnce()
        {
            yield return LoadMain();
            UseIdleStage(AllSymbols);
            SpawnAt(0f, 0.3f, EnemyKind.Armored, SymbolId.V, SymbolId.Z, SymbolId.Circle);
            yield return null;
            yield return null;
            Assert.AreEqual(_game.MaxHp - 1, _game.Hp);
            Assert.AreEqual(0, _game.Enemies.Count);
        }

        StageData ArmoredStage()
        {
            var stage = ScriptableObject.CreateInstance<StageData>();
            stage.SetSpawns(new[]
            {
                new SpawnEntry(0.5f, new[] { SymbolId.V, SymbolId.Z, SymbolId.Circle }, 30f, 0.5f, EnemyKind.Armored),
                new SpawnEntry(20f, SymbolId.Horizontal, 90f, 1f),
            });
            return stage;
        }

        void LoadSecondStage(StageData stage)
        {
            var first = ScriptableObject.CreateInstance<StageData>();
            first.SetSpawns(AllSymbols.Select(s => new SpawnEntry(0f, s, 0f, 0.1f)));
            var db = ScriptableObject.CreateInstance<StageDatabase>();
            db.SetStages(new[] { first, stage });
            _created.Add(first);
            _created.Add(stage);
            _created.Add(db);
            _game.SetStageDatabase(db);
            _game.LoadStage(2);
        }

        [UnityTest]
        public IEnumerator ArmoredEnemiesAreExplainedTheFirstTimeTheyCome()
        {
            yield return LoadMain();
            LoadSecondStage(ArmoredStage());
            yield return null;

            Assert.AreEqual(GameState.Tutorial, _game.State);
            Assert.IsNull(_game.TutorialSymbol, "no symbol to learn, only the armored enemy");
            var shown = _game.TutorialEnemy;
            Assert.IsNotNull(shown);
            Assert.IsTrue(shown.IsArmored);
            CollectionAssert.AreEqual(new[] { SymbolId.V, SymbolId.Z, SymbolId.Circle }, shown.Remaining.ToList(), "the plates of the stage's first armored enemy");
            Assert.IsTrue(Hud.ArmorExplained);
            Assert.IsFalse(Hud.RulesShown);
            Assert.AreEqual(0, _game.Enemies.Count, "the shown enemy is not part of the stage");
            Assert.IsTrue(OnScreen(shown.transform.position));
            yield return Screenshots.Capture(_camera, "armored_tutorial", 720, 1280);

            yield return DrawSymbol(SymbolId.Horizontal);
            Assert.AreEqual(1, _game.MissCount, "a symbol it does not show is a miss");
            Assert.AreEqual(3, shown.ArmorLeft);

            yield return DrawSymbol(SymbolId.V);
            Assert.AreEqual(2, shown.ArmorLeft);
            Assert.AreEqual(SymbolId.Z, shown.Symbol, "breaking a plate shows the next symbol");
            Assert.AreEqual(GameState.Tutorial, _game.State);
            yield return DrawSymbol(SymbolId.Z);
            yield return DrawSymbol(SymbolId.Circle, 3f);
            yield return null;

            Assert.AreEqual(GameState.Playing, _game.State);
            Assert.IsTrue(shown == null);
            Assert.IsFalse(Hud.ArmorExplained);
            Assert.IsTrue(PlayerProgress.Current.HasSeenIntro(PlayerProgress.ArmoredIntro));
            Assert.AreEqual(0, _game.Score.Score, "the explanation does not score");

            Relaunch();
            _game.Retry();
            Assert.AreEqual(GameState.Playing, _game.State, "explained only once, also after a relaunch");
        }

        [UnityTest]
        public IEnumerator RushingEnemyWindsUpThenCharges()
        {
            yield return LoadMain();
            UseIdleStage(AllSymbols);
            Time.captureDeltaTime = 1f / 60f;
            var rusher = _game.Spawn(new SpawnEntry(0f, new[] { SymbolId.V }, 0f, 1.5f, EnemyKind.Normal, EnemyMotion.Rush));
            Assert.AreEqual(EnemyMotion.Rush, rusher.Motion);
            Assert.AreEqual(1.5f, rusher.Speed, 1e-4f);

            yield return WaitFor(() => rusher.IsWindingUp, 10f, "the wind-up");
            Assert.AreEqual(Approach.RushStop, rusher.Distance, 0.05f, "it stops on screen");
            Assert.IsTrue(OnScreen(rusher.transform.position));
            Assert.AreEqual(0f, rusher.Speed);
            yield return new WaitForSeconds(Approach.RushWindup * 0.5f);
            Assert.AreEqual(Approach.RushStop, rusher.Distance, 0.05f, "and holds still");

            yield return WaitFor(() => rusher.IsCharging, 2f, "the charge");
            Assert.AreEqual(1.5f * Approach.RushCharge, rusher.Speed, 1e-3f);
            float chargeStart = Time.time;
            yield return WaitFor(() => _game.Hp < _game.MaxHp, 3f, "the charge to land");
            Assert.Less(Time.time - chargeStart, (Approach.RushStop - _game.Arena.EnemyContactDistance) / 1.5f * 0.5f, "much faster than walking");
        }

        [UnityTest]
        public IEnumerator SwoopingEnemyComesInFastThenSlows()
        {
            yield return LoadMain();
            UseIdleStage(AllSymbols);
            Time.captureDeltaTime = 1f / 60f;
            var swooper = _game.Spawn(new SpawnEntry(0f, new[] { SymbolId.V }, 180f, 1f, EnemyKind.Normal, EnemyMotion.Swoop));
            Assert.AreEqual(Approach.SwoopFast, swooper.Speed, 1e-4f);
            yield return WaitFor(() => swooper.Distance < Approach.SwoopEnd, 10f, "the swoop");
            Assert.AreEqual(Approach.SwoopSlow, swooper.Speed, 1e-4f);
        }

        // A stage in the twenties as it comes in: several enemies at once, a rusher winding up or
        // charging among others that walk or swoop. Nobody draws, so nothing is cut down early.
        [UnityTest]
        public IEnumerator StagesInTheTwentiesMixFastAndSlowEnemies()
        {
            yield return LoadMain();
            foreach (var s in AllSymbols)
                PlayerProgress.Current.MarkTutorialSeen(s);
            PlayerProgress.Current.MarkIntroSeen(PlayerProgress.ArmoredIntro);
            const int stage = 25;
            _game.LoadStage(stage);
            Assert.AreEqual(GameState.Playing, _game.State);
            Assert.IsTrue(_game.Stage.Spawns.Any(e => e.motion == EnemyMotion.Rush));
            Assert.IsTrue(_game.Stage.Spawns.Any(e => e.motion == EnemyMotion.Swoop));

            Time.captureDeltaTime = 1f / 30f;
            string seen = null;
            float end = Time.time + 90f;
            while (seen == null && _game.State == GameState.Playing && Time.time < end)
            {
                var onScreen = _game.Enemies.Where(e => e != null && OnScreen(e.transform.position)).ToList();
                bool rushing = onScreen.Any(e => e.IsWindingUp || e.IsCharging);
                bool others = onScreen.Count(e => !e.IsWindingUp && !e.IsCharging) >= 2;
                if (rushing && others)
                {
                    seen = $"Stage {stage} at {_game.StageTime:0.0}s: " + string.Join(", ", onScreen.Select(e =>
                        $"{(e.IsArmored ? "Armored " : "")}{e.Motion}{(e.IsWindingUp ? " winding up" : e.IsCharging ? " charging" : "")} speed {e.Speed:0.00}"));
                    yield return Screenshots.Capture(_camera, "pace_stage25", 720, 1280);
                    break;
                }
                yield return null;
            }
            TestContext.WriteLine(seen);
            Assert.IsNotNull(seen, "a rusher and other enemies on screen together");
        }
    }
}
