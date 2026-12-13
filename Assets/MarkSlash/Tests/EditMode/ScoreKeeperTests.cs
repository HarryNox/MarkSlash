using MarkSlash.Scoring;
using NUnit.Framework;
using UnityEngine;

namespace MarkSlash.Tests
{
    public class ScoreKeeperTests
    {
        static ScoreKeeper NewKeeper() => new ScoreKeeper(new ScoreRules());

        [Test]
        public void EveryEnemyDefeatedInOneStrokeRaisesTheCombo()
        {
            var keeper = NewKeeper();
            var stroke = keeper.AddStroke(10f, 3, 0, 0, false);
            Assert.AreEqual(3, stroke.Combo);
            Assert.AreEqual(3, stroke.Hits);
            Assert.IsTrue(stroke.ComboRaised);
            Assert.AreEqual(100 + 110 + 120, stroke.Points);
            Assert.AreEqual(330, keeper.Score);
            Assert.AreEqual(3, keeper.MaxCombo);
        }

        [Test]
        public void SingleDefeatIsNotYetACombo()
        {
            var keeper = NewKeeper();
            var stroke = keeper.AddStroke(1f, 1, 0, 0, false);
            Assert.AreEqual(1, stroke.Combo);
            Assert.IsFalse(stroke.ComboRaised);
            Assert.AreEqual(100, keeper.Score);
        }

        [Test]
        public void DefeatsWithinTheWindowContinueTheCombo()
        {
            var keeper = NewKeeper();
            float window = keeper.Rules.comboWindow;
            keeper.AddStroke(0f, 1, 0, 0, false);
            var second = keeper.AddStroke(window * 0.9f, 1, 0, 0, false);
            Assert.AreEqual(2, second.Combo);
            Assert.AreEqual(110, second.Points);
            var third = keeper.AddStroke(window * 1.8f, 2, 0, 0, false);
            Assert.AreEqual(4, third.Combo);
            Assert.AreEqual(120 + 130, third.Points);
            Assert.AreEqual(100 + 110 + 120 + 130, keeper.Score);
        }

        [Test]
        public void ComboStartsOverAfterTheWindow()
        {
            var keeper = NewKeeper();
            float window = keeper.Rules.comboWindow;
            keeper.AddStroke(0f, 2, 0, 0, false);
            Assert.AreEqual(2, keeper.ComboAt(window));
            Assert.AreEqual(0, keeper.ComboAt(window + 0.01f), "the shown combo expires");

            var late = keeper.AddStroke(window + 0.01f, 1, 0, 0, false);
            Assert.AreEqual(1, late.Combo);
            Assert.AreEqual(100, late.Points);
            Assert.AreEqual(2, keeper.MaxCombo);
        }

        [Test]
        public void DamageBreaksTheComboButKeepsScoreAndMaxCombo()
        {
            var keeper = NewKeeper();
            keeper.AddStroke(0f, 4, 0, 0, false);
            int score = keeper.Score;
            keeper.BreakCombo();
            Assert.AreEqual(0, keeper.Combo);
            Assert.AreEqual(0, keeper.ComboAt(0.1f));
            Assert.AreEqual(score, keeper.Score);
            Assert.AreEqual(4, keeper.MaxCombo);

            var next = keeper.AddStroke(0.2f, 1, 0, 0, false);
            Assert.AreEqual(1, next.Combo, "a hit right after damage starts a new combo");
            Assert.AreEqual(100, next.Points);
        }

        [Test]
        public void StrokeWithoutDefeatsNeitherRaisesNorBreaksTheCombo()
        {
            var keeper = NewKeeper();
            keeper.AddStroke(0f, 2, 0, 0, false);
            var partial = keeper.AddStroke(1f, 0, 3, 0, false);
            Assert.AreEqual(30, partial.Points, "symbols cleared from enemies still standing");
            Assert.AreEqual(0, partial.Hits);
            Assert.IsFalse(partial.ComboRaised);
            Assert.AreEqual(2, keeper.Combo);

            var nothing = keeper.AddStroke(1.5f, 0, 0, 0, false);
            Assert.AreEqual(0, nothing.Points);
            Assert.AreEqual(2, keeper.Combo);
        }

        [Test]
        public void BossSymbolsCountAsHitsAndDefeatAddsABonus()
        {
            var keeper = NewKeeper();
            var rules = keeper.Rules;
            var stroke = keeper.AddStroke(0f, 1, 0, 1, false);
            Assert.AreEqual(2, stroke.Combo);
            Assert.AreEqual(rules.enemyPoints + UnityEngine.Mathf.RoundToInt(rules.bossSymbolPoints * 1.1f), stroke.Points);

            var last = keeper.AddStroke(1f, 0, 0, 1, true);
            Assert.AreEqual(3, last.Combo);
            Assert.AreEqual(UnityEngine.Mathf.RoundToInt(rules.bossSymbolPoints * 1.2f) + rules.bossDefeatPoints, last.Points);
        }

        [Test]
        public void MultiplierIsCapped()
        {
            var keeper = NewKeeper();
            Assert.AreEqual(1f, keeper.Multiplier(1), 1e-5f);
            Assert.AreEqual(1.5f, keeper.Multiplier(6), 1e-5f);
            Assert.AreEqual(keeper.Rules.maxMultiplier, keeper.Multiplier(500), 1e-5f);
            var big = keeper.AddStroke(0f, 40, 0, 0, false);
            Assert.AreEqual(40, big.Combo);
            Assert.LessOrEqual(big.Points, 40 * keeper.Rules.enemyPoints * keeper.Rules.maxMultiplier);
        }

        [Test]
        public void ClearBonusPaysForEachHpLeft()
        {
            var keeper = NewKeeper();
            keeper.AddStroke(0f, 1, 0, 0, false);
            Assert.AreEqual(2 * keeper.Rules.hpBonus, keeper.AddClearBonus(2));
            Assert.AreEqual(100 + 2 * keeper.Rules.hpBonus, keeper.Score);
        }

        [Test]
        public void ResetClearsEverything()
        {
            var keeper = NewKeeper();
            keeper.AddStroke(0f, 3, 1, 0, false);
            keeper.Reset();
            Assert.AreEqual(0, keeper.Score);
            Assert.AreEqual(0, keeper.Combo);
            Assert.AreEqual(0, keeper.MaxCombo);
            Assert.AreEqual(1, keeper.AddStroke(0.5f, 1, 0, 0, false).Combo);
        }

        [TestCase(3, 3)]
        [TestCase(2, 2)]
        [TestCase(1, 1)]
        public void StarsFollowHpLeft(int hp, int stars)
        {
            Assert.AreEqual(stars, StarRating.ForClear(hp, 3));
        }

        [Test]
        public void StarsStayBetweenOneAndThree()
        {
            Assert.AreEqual(1, StarRating.ForClear(0, 3));
            Assert.AreEqual(3, StarRating.ForClear(5, 3));
            Assert.AreEqual(3, StarRating.ForClear(5, 5), "full HP is three stars whatever the maximum");
            Assert.AreEqual(2, StarRating.ForClear(4, 5));
        }
            // Breaking a plate is a hit, worth less than a defeat; the last plate defeats the enemy
        // for more than a plain enemy. Partly cleared multi-symbol enemies stay outside the combo.
        [Test]
        public void ArmorPlatesAreHits()
        {
            var keeper = NewKeeper();
            var rules = keeper.Rules;
            var first = keeper.AddStroke(0f, new StrokeHits { enemiesDefeated = 1, armorBroken = 2 });
            Assert.AreEqual(3, first.Hits);
            Assert.AreEqual(3, first.Combo);
            Assert.AreEqual(rules.enemyPoints + Mathf.RoundToInt(rules.armorPoints * 1.1f) + Mathf.RoundToInt(rules.armorPoints * 1.2f), first.Points);

            var last = keeper.AddStroke(1f, new StrokeHits { armoredDefeated = 1, symbolsCleared = 1 });
            Assert.AreEqual(4, last.Combo);
            Assert.AreEqual(Mathf.RoundToInt(rules.armoredEnemyPoints * 1.3f) + rules.symbolPoints, last.Points);
            Assert.Greater(rules.armoredEnemyPoints, rules.enemyPoints);
            Assert.Less(rules.armorPoints, rules.enemyPoints);
        }
    }
}
