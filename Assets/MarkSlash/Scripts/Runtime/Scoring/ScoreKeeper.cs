using System;
using UnityEngine;

namespace MarkSlash.Scoring
{
    [Serializable]
    public class ScoreRules
    {
        [Tooltip("A hit within this many seconds of the previous one continues the combo.")]
        public float comboWindow = 2.5f;
        public int enemyPoints = 100;
        [Tooltip("For each symbol cleared from an enemy that is still standing.")]
        public int symbolPoints = 10;
        public int bossSymbolPoints = 50;
        [Tooltip("For each plate broken off an armored enemy that is still standing.")]
        public int armorPoints = 30;
        [Tooltip("For defeating an armored enemy (its last plate).")]
        public int armoredEnemyPoints = 300;
        public int bossDefeatPoints = 1000;
        [Tooltip("Added at stage clear for each HP left.")]
        public int hpBonus = 500;
        [Tooltip("Multiplier gained for each combo step after the first.")]
        public float comboStep = 0.1f;
        public float maxMultiplier = 3f;
    }

    // What one stroke did.
    public struct StrokeHits
    {
        public int enemiesDefeated;
        public int armoredDefeated;
        public int armorBroken;
        public int symbolsCleared;
        public int bossHits;
        public bool bossDefeated;

        public int Hits => Mathf.Max(0, enemiesDefeated) + Mathf.Max(0, armoredDefeated) + Mathf.Max(0, armorBroken) + Mathf.Max(0, bossHits);
    }

    public struct StrokeScore
    {
        public int Points;
        public int Hits;
        public int Combo;
        public bool ComboRaised => Hits > 0 && Combo >= 2;
    }

    // Hits are defeated enemies, plates broken off armored enemies and symbols cleared from the
    // boss. Every hit in one stroke, and
    // every hit within the combo window of the previous one, raises the combo; taking damage
    // breaks it. Hit points grow with the combo.
    public class ScoreKeeper
    {
        readonly ScoreRules _rules;
        float _lastHitTime = float.NegativeInfinity;

        public int Score { get; private set; }
        public int Combo { get; private set; }
        public int MaxCombo { get; private set; }
        public ScoreRules Rules => _rules;

        public ScoreKeeper(ScoreRules rules = null)
        {
            _rules = rules ?? new ScoreRules();
        }

        public void Reset()
        {
            Score = 0;
            Combo = 0;
            MaxCombo = 0;
            _lastHitTime = float.NegativeInfinity;
        }

        // The combo as it should be shown at this time: zero once the window has passed.
        public int ComboAt(float time) => time - _lastHitTime <= _rules.comboWindow ? Combo : 0;

        public float Multiplier(int combo) => Mathf.Clamp(1f + _rules.comboStep * (combo - 1), 1f, Mathf.Max(1f, _rules.maxMultiplier));

        public StrokeScore AddStroke(float time, int enemiesDefeated, int symbolsCleared, int bossHits, bool bossDefeated)
        {
            return AddStroke(time, new StrokeHits
            {
                enemiesDefeated = enemiesDefeated,
                symbolsCleared = symbolsCleared,
                bossHits = bossHits,
                bossDefeated = bossDefeated,
            });
        }

        public StrokeScore AddStroke(float time, StrokeHits stroke)
        {
            var result = new StrokeScore();
            result.Points += Mathf.Max(0, stroke.symbolsCleared) * _rules.symbolPoints;

            int hits = stroke.Hits;
            if (hits > 0)
            {
                if (time - _lastHitTime > _rules.comboWindow)
                    Combo = 0;
                // In this order: enemies, armored enemies, plates, boss symbols.
                int enemies = Mathf.Max(0, stroke.enemiesDefeated);
                int armored = enemies + Mathf.Max(0, stroke.armoredDefeated);
                int plates = armored + Mathf.Max(0, stroke.armorBroken);
                for (int i = 0; i < hits; i++)
                {
                    Combo++;
                    int basePoints = i < enemies ? _rules.enemyPoints
                        : i < armored ? _rules.armoredEnemyPoints
                        : i < plates ? _rules.armorPoints
                        : _rules.bossSymbolPoints;
                    result.Points += Mathf.RoundToInt(basePoints * Multiplier(Combo));
                }
                _lastHitTime = time;
                MaxCombo = Mathf.Max(MaxCombo, Combo);
            }
            if (stroke.bossDefeated)
                result.Points += _rules.bossDefeatPoints;

            result.Hits = hits;
            result.Combo = Combo;
            Score += result.Points;
            return result;
        }

        public void BreakCombo()
        {
            Combo = 0;
            _lastHitTime = float.NegativeInfinity;
        }

        public int AddClearBonus(int hpLeft)
        {
            int bonus = Mathf.Max(0, hpLeft) * _rules.hpBonus;
            Score += bonus;
            return bonus;
        }
    }
}
