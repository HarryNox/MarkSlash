using System.Collections.Generic;
using UnityEngine;

namespace MarkSlash.Stages
{
    // Difficulty curves over stages 1-100 (x = stage number), the order in which symbols are
    // introduced, and how stages past 100 keep getting harder.
    [CreateAssetMenu(menuName = "MarkSlash/Difficulty Settings", fileName = "Difficulty")]
    public class DifficultySettings : ScriptableObject
    {
        [Header("Stages 1-100 (x = stage number)")]
        [SerializeField] AnimationCurve enemyCount = DefaultCurve(DifficultyCurve.EnemyCount);
        [SerializeField] AnimationCurve speed = DefaultCurve(DifficultyCurve.Speed);
        [Tooltip("Seconds between groups, per stroke the group needs.")]
        [SerializeField] AnimationCurve groupInterval = DefaultCurve(DifficultyCurve.GroupInterval);
        [Tooltip("Most enemies that come in at once.")]
        [SerializeField] AnimationCurve maxGroupSize = DefaultCurve(DifficultyCurve.MaxGroupSize);
        [SerializeField] AnimationCurve multiSymbolRatio = DefaultCurve(DifficultyCurve.MultiSymbolRatio);
        [SerializeField] AnimationCurve maxSymbolsPerEnemy = DefaultCurve(DifficultyCurve.MaxSymbolsPerEnemy);
        [Tooltip("Seconds per stroke the stage is laid out for. Lower is harder.")]
        [SerializeField] AnimationCurve strokeBudget = DefaultCurve(DifficultyCurve.StrokeBudget);
        [SerializeField, Range(0f, 0.5f)] float speedJitter = DifficultyModel.DefaultSpeedJitter;
        [Tooltip("Eases the first stages of every ten and tightens the last ones.")]
        [SerializeField, Range(0f, 0.5f)] float decadeSwing = DifficultyModel.DefaultDecadeSwing;

        [Header("Pace (x = stage number)")]
        [Tooltip("Each enemy's speed is the base speed times 1 plus or minus up to this.")]
        [SerializeField] AnimationCurve speedSpread = DefaultCurve(DifficultyCurve.SpeedSpread);
        [Tooltip("Share of enemies that stop to wind up on screen, then charge.")]
        [SerializeField] AnimationCurve rushRatio = DefaultCurve(DifficultyCurve.RushRatio);
        [Tooltip("Share of enemies that swoop in fast, then slow down.")]
        [SerializeField] AnimationCurve swoopRatio = DefaultCurve(DifficultyCurve.SwoopRatio);
        [Tooltip("Chance that the next group is a wave from all around at once.")]
        [SerializeField] AnimationCurve waveChance = DefaultCurve(DifficultyCurve.WaveChance);
        [Tooltip("Most enemies in one wave.")]
        [SerializeField] AnimationCurve waveSize = DefaultCurve(DifficultyCurve.WaveSize);

        [Header("Armored enemies")]
        [Tooltip("First stage with armored enemies. It opens with them alone and explains them.")]
        [SerializeField, Min(1)] int armoredFrom = DifficultyModel.DefaultArmoredFrom;
        [Tooltip("Chance that the next group is a lone armored enemy.")]
        [SerializeField] AnimationCurve armoredRatio = DefaultCurve(DifficultyCurve.ArmoredRatio);

        [Header("Boss stages")]
        [SerializeField] AnimationCurve bossHp = DefaultCurve(DifficultyCurve.BossHp);
        [SerializeField] AnimationCurve bossSpeed = DefaultCurve(DifficultyCurve.BossSpeed);
        [SerializeField] AnimationCurve summonCycle = DefaultCurve(DifficultyCurve.SummonCycle);
        [SerializeField] AnimationCurve summonCount = DefaultCurve(DifficultyCurve.SummonCount);

        [Header("Symbols")]
        [SerializeField] List<SymbolIntro> symbolIntro = DifficultyModel.DefaultSymbolIntro();

        [Header("Past stage 100")]
        [SerializeField] EndlessRules endless = new EndlessRules();

        public IReadOnlyList<SymbolIntro> SymbolIntro => symbolIntro;
        public EndlessRules Endless => endless;

        public DifficultyParams Evaluate(int stage)
        {
            return DifficultyModel.Evaluate(stage, (c, x) => GetCurve(c).Evaluate(x), symbolIntro, endless, speedJitter, decadeSwing, armoredFrom);
        }

        public AnimationCurve GetCurve(DifficultyCurve curve)
        {
            switch (curve)
            {
                case DifficultyCurve.EnemyCount: return enemyCount;
                case DifficultyCurve.Speed: return speed;
                case DifficultyCurve.GroupInterval: return groupInterval;
                case DifficultyCurve.MaxGroupSize: return maxGroupSize;
                case DifficultyCurve.MultiSymbolRatio: return multiSymbolRatio;
                case DifficultyCurve.MaxSymbolsPerEnemy: return maxSymbolsPerEnemy;
                case DifficultyCurve.BossHp: return bossHp;
                case DifficultyCurve.BossSpeed: return bossSpeed;
                case DifficultyCurve.SummonCycle: return summonCycle;
                case DifficultyCurve.SummonCount: return summonCount;
                case DifficultyCurve.StrokeBudget: return strokeBudget;
                case DifficultyCurve.SpeedSpread: return speedSpread;
                case DifficultyCurve.RushRatio: return rushRatio;
                case DifficultyCurve.SwoopRatio: return swoopRatio;
                case DifficultyCurve.ArmoredRatio: return armoredRatio;
                case DifficultyCurve.WaveChance: return waveChance;
                case DifficultyCurve.WaveSize: return waveSize;
                default: throw new System.ArgumentOutOfRangeException(nameof(curve));
            }
        }

        // Piecewise linear: each key's tangents match the slopes of the segments on either side.
        public static AnimationCurve DefaultCurve(DifficultyCurve curve)
        {
            var points = DifficultyModel.DefaultKeys(curve);
            var keys = new Keyframe[points.Count];
            for (int i = 0; i < points.Count; i++)
            {
                float inSlope = i > 0 ? Slope(points[i - 1], points[i]) : 0f;
                float outSlope = i < points.Count - 1 ? Slope(points[i], points[i + 1]) : 0f;
                keys[i] = new Keyframe(points[i].stage, points[i].value, inSlope, outSlope);
            }
            return new AnimationCurve(keys)
            {
                preWrapMode = WrapMode.ClampForever,
                postWrapMode = WrapMode.ClampForever,
            };
        }

        static float Slope((float stage, float value) a, (float stage, float value) b)
        {
            return (b.value - a.value) / (b.stage - a.stage);
        }

        void Reset() => ResetToDefaults();

        // Every curve and value back to the model's defaults.
        public void ResetToDefaults()
        {
            foreach (DifficultyCurve c in System.Enum.GetValues(typeof(DifficultyCurve)))
            {
                var curve = GetCurve(c);
                var fresh = DefaultCurve(c);
                curve.keys = fresh.keys;
                curve.preWrapMode = fresh.preWrapMode;
                curve.postWrapMode = fresh.postWrapMode;
            }
            speedJitter = DifficultyModel.DefaultSpeedJitter;
            decadeSwing = DifficultyModel.DefaultDecadeSwing;
            armoredFrom = DifficultyModel.DefaultArmoredFrom;
            symbolIntro = DifficultyModel.DefaultSymbolIntro();
            endless = new EndlessRules();
        }
    }
}
