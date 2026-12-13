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
        public int bossDefeatPoints = 1000;
        [Tooltip("Added at stage clear for each HP left.")]
        public int hpBonus = 500;
        [Tooltip("Multiplier gained for each combo step after the first.")]
        public float comboStep = 0.1f;
        public float maxMultiplier = 3f;
    }

    public struct StrokeScore
    {
        public int Points;
        public int Hits;
        public int Combo;
        public bool ComboRaised => Hits > 0 && Combo >= 2;
    }

    // Hits are defeated enemies and symbols cleared from the boss. Every hit in one stroke, and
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
            var result = new StrokeScore();
            result.Points += Mathf.Max(0, symbolsCleared) * _rules.symbolPoints;

            int hits = Mathf.Max(0, enemiesDefeated) + Mathf.Max(0, bossHits);
            if (hits > 0)
            {
                if (time - _lastHitTime > _rules.comboWindow)
                    Combo = 0;
                for (int i = 0; i < hits; i++)
                {
                    Combo++;
                    int basePoints = i < enemiesDefeated ? _rules.enemyPoints : _rules.bossSymbolPoints;
                    result.Points += Mathf.RoundToInt(basePoints * Multiplier(Combo));
                }
                _lastHitTime = time;
                MaxCombo = Mathf.Max(MaxCombo, Combo);
            }
            if (bossDefeated)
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
