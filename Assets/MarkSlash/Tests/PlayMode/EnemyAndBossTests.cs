using System.Collections;
using System.Collections.Generic;
using System.Linq;
using MarkSlash.Gameplay;
using MarkSlash.Stages;
using MarkSlash.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace MarkSlash.Tests
{
    public class EnemyAndBossTests : GameTestBase
    {
        static readonly SymbolId[] AllSymbols =
        {
            SymbolId.Horizontal, SymbolId.Vertical, SymbolId.V, SymbolId.Caret,
            SymbolId.Circle, SymbolId.Z, SymbolId.Corner, SymbolId.Triangle,
        };

        Enemy SpawnSequence(float angleDeg, float distance, params SymbolId[] symbols)
        {
            Arena.Direction(angleDeg, out float x, out float y);
            return _game.SpawnAt(symbols, new Vector3(x, y) * distance, 0f);
        }

        static void AssertRemaining(Enemy enemy, params SymbolId[] expected)
        {
            Assert.IsTrue(enemy != null, "enemy should still be alive");
            CollectionAssert.AreEqual(expected, enemy.Remaining.ToList());
            Assert.AreEqual(expected[0], enemy.Symbol);
            Assert.AreEqual(expected.Length - 1, enemy.GetComponentInChildren<SymbolQueueView>().VisibleUpcoming,
                "the symbols after the next one are shown in a row");
        }

        GameHud Hud => Object.FindAnyObjectByType<GameHud>();

        [UnityTest]
        public IEnumerator MultiSymbolEnemyFallsOnlyInOrder()
        {
            yield return LoadMain();
            UseIdleStage(AllSymbols);
            var enemy = SpawnSequence(0f, 5f, SymbolId.Horizontal, SymbolId.V, SymbolId.Circle);
            yield return null;
            AssertRemaining(enemy, SymbolId.Horizontal, SymbolId.V, SymbolId.Circle);

            yield return DrawSymbol(SymbolId.V);
            AssertRemaining(enemy, SymbolId.Horizontal, SymbolId.V, SymbolId.Circle);
            yield return DrawSymbol(SymbolId.Circle, 3f);
            AssertRemaining(enemy, SymbolId.Horizontal, SymbolId.V, SymbolId.Circle);

            yield return DrawSymbol(SymbolId.Horizontal);
            AssertRemaining(enemy, SymbolId.V, SymbolId.Circle);
            yield return DrawSymbol(SymbolId.Horizontal);
            AssertRemaining(enemy, SymbolId.V, SymbolId.Circle);

            yield return DrawSymbol(SymbolId.V);
            AssertRemaining(enemy, SymbolId.Circle);
            Assert.AreEqual(1, _game.Enemies.Count);

            yield return DrawSymbol(SymbolId.Circle, 3f);
            yield return null;
            Assert.AreEqual(0, _game.Enemies.Count);
            Assert.IsTrue(enemy == null, "destroyed once every symbol is cleared");
        }

        [UnityTest]
        public IEnumerator OneStrokeClearsTheNextSymbolOfEveryMatchingEnemy()
        {
            yield return LoadMain();
            UseIdleStage(AllSymbols);
            var a = SpawnSequence(0f, 5.5f, SymbolId.Horizontal, SymbolId.V);
            var b = SpawnSequence(90f, 3.2f, SymbolId.Horizontal, SymbolId.Circle);
            var c = SpawnSequence(180f, 5.5f, SymbolId.V, SymbolId.Horizontal);
            var d = SpawnSequence(270f, 3.2f, SymbolId.Horizontal);
            var e = SpawnSequence(40f, 5f, SymbolId.Z, SymbolId.V, SymbolId.Circle);
            var f = SpawnSequence(140f, 5f, SymbolId.Triangle, SymbolId.Corner, SymbolId.Caret);
            yield return null;
            yield return Screenshots.Capture(_camera, "multi_symbol_enemies", 720, 1280);

            yield return DrawSymbol(SymbolId.Horizontal);
            yield return null;
            AssertRemaining(a, SymbolId.V);
            AssertRemaining(b, SymbolId.Circle);
            AssertRemaining(c, SymbolId.V, SymbolId.Horizontal);
            Assert.IsTrue(d == null, "a single-symbol enemy still falls to one stroke");
            AssertRemaining(e, SymbolId.Z, SymbolId.V, SymbolId.Circle);

            yield return DrawSymbol(SymbolId.V);
            yield return null;
            Assert.IsTrue(a == null);
            AssertRemaining(c, SymbolId.Horizontal);
            AssertRemaining(e, SymbolId.Z, SymbolId.V, SymbolId.Circle);
            yield return Screenshots.Capture(_camera, "multi_symbol_enemies_after", 720, 1280);

            yield return DrawSymbol(SymbolId.Z);
            AssertRemaining(e, SymbolId.V, SymbolId.Circle);
            yield return DrawSymbol(SymbolId.Horizontal);
            yield return DrawSymbol(SymbolId.Circle, 3f);
            yield return null;
            Assert.IsTrue(c == null);
            Assert.IsTrue(b == null);
            AssertRemaining(e, SymbolId.V, SymbolId.Circle);

            yield return DrawSymbol(SymbolId.V);
            yield return DrawSymbol(SymbolId.Circle, 3f);
            yield return null;
            Assert.IsTrue(e == null);
            AssertRemaining(f, SymbolId.Triangle, SymbolId.Corner, SymbolId.Caret);
            Assert.AreEqual(1, _game.Enemies.Count);
        }

        [UnityTest]
        public IEnumerator MultiSymbolEnemiesReachingTheHeroHurtOnce()
        {
            yield return LoadMain();
            UseIdleStage(AllSymbols);
            SpawnSequence(0f, 0.2f, SymbolId.Horizontal, SymbolId.V, SymbolId.Z);
            SpawnSequence(180f, 0.2f, SymbolId.Circle, SymbolId.V);
            yield return null;
            yield return null;
            Assert.AreEqual(_game.MaxHp - 1, _game.Hp);
            Assert.AreEqual(0, _game.Enemies.Count);
        }

        static StageData BossStage(float speed, float knockback, params SymbolId[] symbols)
        {
            var stage = ScriptableObject.CreateInstance<StageData>();
            stage.SetSpawns(new SpawnEntry[0]);
            stage.SetBoss(new BossData
            {
                enabled = true,
                appearTime = 0f,
                angle = 0f,
                symbols = symbols.ToList(),
                speed = speed,
                knockback = knockback,
                summonCycle = 4f,
            });
            return stage;
        }

        [UnityTest]
        public IEnumerator BossTakesSymbolsInOrderCallsMinionsAndClearsTheStage()
        {
            yield return LoadMain();
            var stage = BossStage(0.3f, 1f, SymbolId.Horizontal, SymbolId.V, SymbolId.Circle, SymbolId.Z, SymbolId.V);
            stage.Boss.summons.Add(new SpawnEntry(1f, SymbolId.Vertical, 150f, 0.6f));
            stage.Boss.summons.Add(new SpawnEntry(2f, new[] { SymbolId.Caret, SymbolId.Triangle }, 210f, 0.6f));
            UseStage(stage, AllSymbols);
            yield return null;

            var boss = _game.CurrentBoss;
            Assert.IsNotNull(boss, "the boss appears");
            Assert.AreEqual(5, boss.Hp);
            Assert.AreEqual(5, boss.MaxHp);
            Assert.AreEqual(Texts.Boss(5, 5), Hud.BossText);
            Assert.Greater(boss.Radius, 1f, "the boss is bigger than an enemy");

            float hold = _game.Arena.BossHoldDistance(boss.Angle);
            yield return WaitFor(() => boss.Distance <= hold + 0.01f, 5f, "the boss to walk in");
            yield return WaitFor(() => _game.Enemies.Count >= 2, 5f, "the boss to call minions");
            Assert.AreEqual(SymbolId.Vertical, _game.Enemies[0].Symbol);
            CollectionAssert.AreEqual(new[] { SymbolId.Caret, SymbolId.Triangle }, _game.Enemies[1].Remaining.ToList());
            yield return new WaitForSeconds(2.5f);
            yield return Screenshots.Capture(_camera, "boss_fight", 720, 1280);

            yield return DrawSymbol(SymbolId.V);
            Assert.AreEqual(5, boss.Hp, "the boss ignores a symbol that is not its next one");

            float before = boss.Distance;
            yield return DrawSymbol(SymbolId.Horizontal);
            Assert.AreEqual(4, boss.Hp);
            Assert.AreEqual(SymbolId.V, boss.Symbol);
            Assert.Greater(boss.Distance, before + 0.4f, "each cleared symbol pushes the boss back");
            Assert.LessOrEqual(boss.Distance, hold + 0.01f, "but never off screen");
            Assert.AreEqual(Texts.Boss(4, 5), Hud.BossText);

            yield return DrawSymbol(SymbolId.V);
            yield return DrawSymbol(SymbolId.Circle, 3f);
            yield return DrawSymbol(SymbolId.Z);
            Assert.AreEqual(1, boss.Hp);
            Assert.AreEqual(GameState.Playing, _game.State);
            Assert.Greater(_game.Enemies.Count, 0, "minions are still around");

            yield return DrawSymbol(SymbolId.V);
            yield return null;
            Assert.AreEqual(GameState.Cleared, _game.State, "defeating the boss clears the stage");
            Assert.IsTrue(_game.BossDefeated);
            Assert.IsNull(_game.CurrentBoss);
            Assert.AreEqual(0, _game.Enemies.Count, "minions go with the boss");
            Assert.IsNull(Hud.BossText);
            Assert.IsNotNull(GameObject.Find("Clear Panel"));
            yield return Screenshots.Capture(_camera, "boss_cleared", 720, 1280);
        }

        [UnityTest]
        public IEnumerator BossContactHurtsAndTheBossRetreats()
        {
            yield return LoadMain();
            UseStage(BossStage(2.5f, 1f, SymbolId.Horizontal, SymbolId.V), AllSymbols);
            yield return null;
            var boss = _game.CurrentBoss;
            float hold = _game.Arena.BossHoldDistance(boss.Angle);

            yield return WaitFor(() => _game.Hp < _game.MaxHp, 10f, "the boss to reach the hero");
            Assert.AreEqual(_game.MaxHp - 1, _game.Hp);
            Assert.IsNotNull(_game.CurrentBoss, "the boss survives touching the hero");
            Assert.AreEqual(2, boss.Hp);
            Assert.Greater(boss.Distance, hold - 0.5f, "and goes back up");
            Assert.IsTrue(_game.IsInvulnerable);
            yield return Screenshots.Capture(_camera, "boss_hit", 720, 1280);

            // It comes back about 1.1 s later, still inside the 1.5 s of invulnerability, and again after it.
            yield return WaitFor(() => boss.Distance < 3f, 5f, "the boss to come back");
            yield return WaitFor(() => boss.Distance > hold - 0.5f, 5f, "the second touch");
            Assert.AreEqual(_game.MaxHp - 1, _game.Hp, "no damage while invulnerable");

            yield return WaitFor(() => boss.Distance < 3f, 5f, "the boss to come back again");
            yield return WaitFor(() => boss.Distance > hold - 0.5f, 5f, "the third touch");
            Assert.AreEqual(_game.MaxHp - 2, _game.Hp);
            Assert.AreEqual(GameState.Playing, _game.State);
        }

        [UnityTest]
        public IEnumerator BossTouchWithOneHpLeftEndsTheGame()
        {
            yield return LoadMain();
            UseStage(BossStage(0.6f, 1f, SymbolId.Horizontal, SymbolId.V, SymbolId.Z), AllSymbols);
            yield return null;
            var boss = _game.CurrentBoss;

            for (int i = 0; i < 2; i++)
            {
                SpawnSequence(180f, 0.2f, SymbolId.Circle);
                yield return null;
                yield return null;
                while (_game.IsInvulnerable)
                    yield return null;
            }
            Assert.AreEqual(1, _game.Hp);
            Assert.AreEqual(GameState.Playing, _game.State);

            yield return DrawSymbol(SymbolId.Horizontal);
            Assert.AreEqual(2, boss.Hp);
            yield return WaitFor(() => _game.State != GameState.Playing, 30f, "the boss to reach the hero");
            Assert.AreEqual(GameState.GameOver, _game.State);
            Assert.AreEqual(0, _game.Hp);
            Assert.IsNotNull(GameObject.Find("Game Over Panel/Retry Button"));
            yield return Screenshots.Capture(_camera, "boss_game_over", 720, 1280);

            var retry = GameObject.Find("Game Over Panel/Retry Button").GetComponent<UnityEngine.UI.Button>();
            yield return Click(retry);
            yield return null;
            Assert.AreEqual(GameState.Playing, _game.State);
            Assert.AreEqual(_game.MaxHp, _game.Hp);
            Assert.IsNotNull(_game.CurrentBoss);
            Assert.AreEqual(3, _game.CurrentBoss.Hp, "retry brings the boss back at full strength");
        }

        // The stage simulator assumes these sizes; it must match the scene.
        [UnityTest]
        public IEnumerator SceneMatchesTheArenaTheSimulatorUses()
        {
            yield return LoadMain();
            var arena = _game.Arena;
            var reference = Arena.Reference;
            Assert.AreEqual(reference.heroRadius, arena.heroRadius);
            Assert.AreEqual(reference.enemyRadius, arena.enemyRadius);
            Assert.AreEqual(reference.armoredRadius, arena.armoredRadius);
            Assert.AreEqual(reference.armorKnockback, arena.armorKnockback);
            Assert.AreEqual(reference.armorStagger, arena.armorStagger);
            Assert.AreEqual(reference.bossRadius, arena.bossRadius);
            Assert.AreEqual(reference.spawnMargin, arena.spawnMargin);
            Assert.AreEqual(reference.invulnerableDuration, arena.invulnerableDuration);
            Assert.AreEqual(reference.maxHp, arena.maxHp);
            Assert.AreEqual(reference.halfWidth, arena.halfWidth, 0.01f);
            Assert.GreaterOrEqual(arena.halfHeight, reference.halfHeight - 0.01f);
        }
    }
}
