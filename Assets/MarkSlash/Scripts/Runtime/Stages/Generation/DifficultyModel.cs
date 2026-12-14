using System;
using System.Collections.Generic;

namespace MarkSlash.Stages
{
    public enum DifficultyCurve
    {
        EnemyCount,
        Speed,
        GroupInterval,
        MaxGroupSize,
        MultiSymbolRatio,
        MaxSymbolsPerEnemy,
        BossHp,
        BossSpeed,
        SummonCycle,
        SummonCount,
        StrokeBudget,
        SpeedSpread,
        RushRatio,
        SwoopRatio,
        ArmoredRatio,
        WaveChance,
        WaveSize,
    }

    [Serializable]
    public struct SymbolIntro
    {
        public int stage;
        public SymbolId symbol;

        public SymbolIntro(int stage, SymbolId symbol)
        {
            this.stage = stage;
            this.symbol = symbol;
        }
    }

    // Growth past the last fixed stage: per-stage increase and an upper limit for each value.
    // Counts and spacing follow DifficultyModel.Pace, like the curves for stages 1-100.
    [Serializable]
    public class EndlessRules
    {
        public float enemyCountPerStage = 0.1f * DifficultyModel.Pace;
        public float enemyCountMax = 54f * DifficultyModel.Pace;
        public float speedPerStage = 0.003f;
        public float speedMax = 2.2f;
        public float groupIntervalPerStage = -0.002f / DifficultyModel.Pace;
        public float groupIntervalMin = 1.0f / DifficultyModel.Pace;
        public float multiSymbolRatioPerStage = 0.002f;
        public float multiSymbolRatioMax = 0.55f;
        public float maxSymbolsPerEnemyPerStage = 0.005f;
        public float maxSymbolsPerEnemyMax = 4f;
        public float bossHpPerStage = 0.08f;
        public float bossHpMax = 30f;
        public float bossSpeedPerStage = 0.001f;
        public float bossSpeedMax = 0.6f;
        public float summonCyclePerStage = -0.01f;
        public float summonCycleMin = 4f;
        public float summonCountPerStage = 0.01f * DifficultyModel.Pace;
        public float summonCountMax = 4f * DifficultyModel.Pace;
        public float strokeBudgetPerStage = -0.001f / DifficultyModel.Pace;
        public float strokeBudgetMin = 1.15f / DifficultyModel.Pace;
        public float speedSpreadPerStage = 0.001f;
        public float speedSpreadMax = 0.45f;
        public float rushRatioPerStage = 0.001f;
        public float rushRatioMax = 0.3f;
        public float swoopRatioPerStage = 0.0005f;
        public float swoopRatioMax = 0.22f;
        public float armoredRatioPerStage = 0.0005f;
        public float armoredRatioMax = 0.26f;
        public float waveChancePerStage = 0.001f;
        public float waveChanceMax = 0.35f;
        public float waveSizePerStage = 0.005f;
        public float waveSizeMax = 6f;
    }

    public struct DifficultyParams
    {
        public int stage;
        public int enemyCount;
        public float speed;
        public float speedJitter;
        public float groupInterval;
        public int maxGroupSize;
        public float multiSymbolRatio;
        public int maxSymbolsPerEnemy;
        public SymbolId[] symbols;
        public SymbolId[] newSymbols;
        public SymbolId[] recentSymbols;
        public bool boss;
        public int bossHp;
        public float bossSpeed;
        public float summonCycle;
        public int summonCount;
        // Seconds per stroke the stage is laid out for: each enemy stays on screen long enough
        // for a player this fast, and bursts are never closer than this.
        public float strokeBudget;
        // Each enemy's speed is the base speed times 1 plus or minus up to this.
        public float speedSpread;
        public float rushRatio;
        public float swoopRatio;
        public float armoredRatio;
        // First stage with armored enemies: it opens with them alone and explains them.
        public bool newArmored;
        // Chance that a group is a wave: several enemies from all around arriving together.
        public float waveChance;
        public int waveSize;
    }

    public static class DifficultyModel
    {
        public const int FixedStageCount = 100;
        public const int BossEvery = 10;
        public const int RecentStages = 4;

        // The hardest stage: every stage after it is as hard as this one (with the same easing
        // over each block of ten, and a boss every ten) and only the layout changes, since that
        // still follows the stage number.
        public const int CapStage = 500;

        // The stage whose difficulty a stage has: itself, or CapStage past it.
        public static int LevelOf(int stage) => Math.Min(stage, CapStage);

        // How many times more often enemies come than in the first tuning: enemy counts (and boss
        // summons) are multiplied by it, and the time between them (and the stroke time the
        // stages are laid out for) divided by it, so a stage lasts about as long as before.
        // PlayerModel follows it too, so the stages stay fair for a player who keeps up.
        public const float Pace = 2.5f;

        public static bool IsBossStage(int stage) => stage > 0 && stage % BossEvery == 0;

        // Default curve keys as (stage, value). Values between keys are linear.
        public static IReadOnlyList<(float stage, float value)> DefaultKeys(DifficultyCurve curve)
        {
            var keys = BaseKeys(curve);
            float scale = PaceScale(curve);
            if (scale == 1f)
                return keys;
            var paced = new (float stage, float value)[keys.Count];
            for (int i = 0; i < keys.Count; i++)
                paced[i] = (keys[i].stage, keys[i].value * scale);
            return paced;
        }

        static float PaceScale(DifficultyCurve curve)
        {
            switch (curve)
            {
                case DifficultyCurve.EnemyCount:
                case DifficultyCurve.SummonCount:
                    return Pace;
                case DifficultyCurve.GroupInterval:
                case DifficultyCurve.StrokeBudget:
                    return 1f / Pace;
                default:
                    return 1f;
            }
        }

        // The first tuning, before Pace.
        static IReadOnlyList<(float stage, float value)> BaseKeys(DifficultyCurve curve)
        {
            switch (curve)
            {
                case DifficultyCurve.EnemyCount:
                    return new[] { (1f, 16f), (10f, 22f), (20f, 26f), (30f, 30f), (60f, 38f), (100f, 46f) };
                case DifficultyCurve.Speed:
                    return new[] { (1f, 1.15f), (10f, 1.3f), (30f, 1.5f), (60f, 1.75f), (100f, 2.0f) };
                case DifficultyCurve.GroupInterval:
                    return new[] { (1f, 1.45f), (10f, 1.4f), (30f, 1.3f), (60f, 1.18f), (100f, 1.05f) };
                case DifficultyCurve.MaxGroupSize:
                    return new[] { (1f, 2f), (19f, 2f), (20f, 3f), (59f, 3f), (60f, 4f), (100f, 4f) };
                case DifficultyCurve.MultiSymbolRatio:
                    return new[] { (1f, 0f), (7f, 0f), (8f, 0.08f), (30f, 0.22f), (60f, 0.32f), (100f, 0.42f) };
                case DifficultyCurve.MaxSymbolsPerEnemy:
                    return new[] { (1f, 1f), (7f, 1f), (8f, 2f), (39f, 2f), (40f, 3f), (100f, 3f) };
                case DifficultyCurve.BossHp:
                    return new[] { (10f, 5f), (50f, 12f), (100f, 22f) };
                case DifficultyCurve.BossSpeed:
                    return new[] { (10f, 0.3f), (50f, 0.4f), (100f, 0.5f) };
                case DifficultyCurve.SummonCycle:
                    return new[] { (10f, 8f), (50f, 6.5f), (100f, 5f) };
                case DifficultyCurve.SummonCount:
                    return new[] { (10f, 1f), (40f, 2f), (70f, 3f), (100f, 3f) };
                case DifficultyCurve.StrokeBudget:
                    return new[] { (1f, 1.7f), (10f, 1.6f), (25f, 1.4f), (50f, 1.25f), (75f, 1.2f), (100f, 1.15f) };
                case DifficultyCurve.SpeedSpread:
                    return new[] { (1f, 0.1f), (17f, 0.1f), (20f, 0.25f), (40f, 0.35f), (100f, 0.4f) };
                case DifficultyCurve.RushRatio:
                    return new[] { (1f, 0f), (20f, 0f), (21f, 0.12f), (40f, 0.18f), (100f, 0.25f) };
                case DifficultyCurve.SwoopRatio:
                    return new[] { (1f, 0f), (24f, 0f), (25f, 0.08f), (60f, 0.14f), (100f, 0.18f) };
                case DifficultyCurve.ArmoredRatio:
                    return new[] { (1f, 0f), (14f, 0f), (15f, 0.1f), (50f, 0.13f), (100f, 0.16f) };
                case DifficultyCurve.WaveChance:
                    return new[] { (1f, 0f), (17f, 0f), (18f, 0.18f), (40f, 0.28f), (100f, 0.32f) };
                case DifficultyCurve.WaveSize:
                    return new[] { (1f, 3f), (50f, 4f), (100f, 5f) };
                default:
                    throw new ArgumentOutOfRangeException(nameof(curve));
            }
        }

        public static float EvaluateKeys(IReadOnlyList<(float stage, float value)> keys, float x)
        {
            if (x <= keys[0].stage)
                return keys[0].value;
            for (int i = 1; i < keys.Count; i++)
            {
                if (x <= keys[i].stage)
                {
                    var a = keys[i - 1];
                    var b = keys[i];
                    return a.value + (b.value - a.value) * (x - a.stage) / (b.stage - a.stage);
                }
            }
            return keys[keys.Count - 1].value;
        }

        public static float EvaluateDefault(DifficultyCurve curve, float x) => EvaluateKeys(DefaultKeys(curve), x);

        public static List<SymbolIntro> DefaultSymbolIntro() => new List<SymbolIntro>
        {
            new SymbolIntro(1, SymbolId.Horizontal),
            new SymbolIntro(2, SymbolId.Vertical),
            new SymbolIntro(4, SymbolId.V),
            new SymbolIntro(6, SymbolId.Caret),
            new SymbolIntro(9, SymbolId.Circle),
            new SymbolIntro(13, SymbolId.Z),
            new SymbolIntro(17, SymbolId.Corner),
            new SymbolIntro(22, SymbolId.Triangle),
        };

        public const float DefaultSpeedJitter = 0.1f;
        public const float DefaultDecadeSwing = 0.1f;
        public const int DefaultArmoredFrom = 15;

        public static DifficultyParams EvaluateDefault(int stage) =>
            Evaluate(stage, EvaluateDefault, DefaultSymbolIntro(), new EndlessRules(), DefaultSpeedJitter, DefaultDecadeSwing, DefaultArmoredFrom);

        // decadeSwing eases the start of each block of ten stages and tightens its end.
        public static DifficultyParams Evaluate(int stage, Func<DifficultyCurve, float, float> curve,
            IReadOnlyList<SymbolIntro> intro, EndlessRules endless, float speedJitter, float decadeSwing, int armoredFrom = DefaultArmoredFrom)
        {
            if (stage < 1)
                throw new ArgumentOutOfRangeException(nameof(stage));

            int level = LevelOf(stage);
            float x = Math.Min(level, FixedStageCount);
            int beyond = Math.Max(0, level - FixedStageCount);
            float Value(DifficultyCurve c) => curve(c, x);

            float enemyCount = Grow(Value(DifficultyCurve.EnemyCount), endless.enemyCountPerStage, endless.enemyCountMax, beyond);
            float speed = Grow(Value(DifficultyCurve.Speed), endless.speedPerStage, endless.speedMax, beyond);
            float interval = Grow(Value(DifficultyCurve.GroupInterval), endless.groupIntervalPerStage, endless.groupIntervalMin, beyond);
            float groupSize = Value(DifficultyCurve.MaxGroupSize);
            float multi = Grow(Value(DifficultyCurve.MultiSymbolRatio), endless.multiSymbolRatioPerStage, endless.multiSymbolRatioMax, beyond);
            float maxSymbols = Grow(Value(DifficultyCurve.MaxSymbolsPerEnemy), endless.maxSymbolsPerEnemyPerStage, endless.maxSymbolsPerEnemyMax, beyond);
            float bossHp = Grow(Value(DifficultyCurve.BossHp), endless.bossHpPerStage, endless.bossHpMax, beyond);
            float bossSpeed = Grow(Value(DifficultyCurve.BossSpeed), endless.bossSpeedPerStage, endless.bossSpeedMax, beyond);
            float summonCycle = Grow(Value(DifficultyCurve.SummonCycle), endless.summonCyclePerStage, endless.summonCycleMin, beyond);
            float summonCount = Grow(Value(DifficultyCurve.SummonCount), endless.summonCountPerStage, endless.summonCountMax, beyond);
            float strokeBudget = Grow(Value(DifficultyCurve.StrokeBudget), endless.strokeBudgetPerStage, endless.strokeBudgetMin, beyond);
            float speedSpread = Grow(Value(DifficultyCurve.SpeedSpread), endless.speedSpreadPerStage, endless.speedSpreadMax, beyond);
            float rush = Grow(Value(DifficultyCurve.RushRatio), endless.rushRatioPerStage, endless.rushRatioMax, beyond);
            float swoop = Grow(Value(DifficultyCurve.SwoopRatio), endless.swoopRatioPerStage, endless.swoopRatioMax, beyond);
            float armored = Grow(Value(DifficultyCurve.ArmoredRatio), endless.armoredRatioPerStage, endless.armoredRatioMax, beyond);
            float waveChance = Grow(Value(DifficultyCurve.WaveChance), endless.waveChancePerStage, endless.waveChanceMax, beyond);
            float waveSize = Grow(Value(DifficultyCurve.WaveSize), endless.waveSizePerStage, endless.waveSizeMax, beyond);
            bool armoredOn = armoredFrom > 0 && level >= armoredFrom;

            float position = ((stage - 1) % BossEvery) / (float)(BossEvery - 1);
            float swing = 1f + decadeSwing * (position * 2f - 1f);

            var unlocked = new List<SymbolId>();
            var fresh = new List<SymbolId>();
            var recent = new List<SymbolId>();
            var sorted = new List<SymbolIntro>(intro);
            sorted.Sort((a, b) => a.stage.CompareTo(b.stage));
            foreach (var entry in sorted)
            {
                if (entry.stage > level || unlocked.Contains(entry.symbol))
                    continue;
                unlocked.Add(entry.symbol);
                if (entry.stage == stage)
                    fresh.Add(entry.symbol);
                if (entry.stage > stage - RecentStages)
                    recent.Add(entry.symbol);
            }
            if (unlocked.Count == 0)
                unlocked.Add(SymbolId.Horizontal);

            if (fresh.Count > 0)
                multi *= 0.5f;

            return new DifficultyParams
            {
                stage = stage,
                enemyCount = Math.Max(1, (int)MathF.Round(enemyCount * swing)),
                speed = speed,
                speedJitter = speedJitter,
                groupInterval = interval / swing,
                maxGroupSize = Math.Max(1, (int)MathF.Round(groupSize)),
                multiSymbolRatio = Math.Clamp(multi, 0f, 1f),
                maxSymbolsPerEnemy = Math.Max(1, (int)MathF.Floor(maxSymbols + 1e-4f)),
                symbols = unlocked.ToArray(),
                newSymbols = fresh.ToArray(),
                recentSymbols = recent.ToArray(),
                boss = IsBossStage(stage),
                bossHp = Math.Max(1, (int)MathF.Round(bossHp)),
                bossSpeed = bossSpeed,
                summonCycle = summonCycle,
                summonCount = Math.Max(0, (int)MathF.Round(summonCount)),
                strokeBudget = strokeBudget,
                speedSpread = Math.Max(0f, speedSpread),
                rushRatio = Math.Clamp(rush, 0f, 1f),
                swoopRatio = Math.Clamp(swoop, 0f, 1f),
                armoredRatio = armoredOn ? Math.Clamp(armored, 0f, 1f) : 0f,
                newArmored = armoredOn && stage == armoredFrom,
                waveChance = Math.Clamp(waveChance, 0f, 1f),
                waveSize = Math.Max(2, (int)MathF.Floor(waveSize + 1e-4f)),
            };
        }

        // Moves from value by perStage for each stage, but never past limit.
        static float Grow(float value, float perStage, float limit, int stages)
        {
            if (stages <= 0 || perStage == 0f)
                return value;
            float next = value + perStage * stages;
            return perStage > 0f ? MathF.Max(value, MathF.Min(next, limit)) : MathF.Min(value, MathF.Max(next, limit));
        }
    }
}
