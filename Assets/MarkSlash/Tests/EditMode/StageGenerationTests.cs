using System.Collections.Generic;
using System.Linq;
using MarkSlash.Stages;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace MarkSlash.Tests
{
    public class StageGenerationTests
    {
        const string DatabasePath = "Assets/MarkSlash/Data/StageDatabase.asset";

        static readonly int[] EndlessSamples = { 101, 102, 109, 110, 150, 999, 1000, 1001, 12345, 1000000, int.MaxValue };

        readonly List<Object> _created = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (var o in _created)
                Object.DestroyImmediate(o);
            _created.Clear();
        }

        DifficultySettings NewSettings()
        {
            var settings = ScriptableObject.CreateInstance<DifficultySettings>();
            _created.Add(settings);
            return settings;
        }

        static StageContent Endless(int stage) => StageGenerator.Generate(DifficultyModel.EvaluateDefault(stage));

        [Test]
        public void SameStageNumberGivesTheSameStage()
        {
            foreach (int n in EndlessSamples)
            {
                string a = Endless(n).Fingerprint();
                string b = Endless(n).Fingerprint();
                Assert.AreEqual(a, b, $"stage {n}");
            }
        }

        [Test]
        public void DifferentStageNumbersGiveDifferentStages()
        {
            var fingerprints = EndlessSamples.Select(n => Endless(n).Fingerprint()).ToList();
            CollectionAssert.AllItemsAreUnique(fingerprints);

            var a = Endless(101);
            var b = Endless(150);
            CollectionAssert.AreNotEqual(a.Spawns.Select(s => s.angle).ToList(), b.Spawns.Select(s => s.angle).ToList());
        }

        [Test]
        public void EndlessStagesAreClearableByTheReferencePlayer()
        {
            var arena = Arena.Reference;
            var numbers = Enumerable.Range(101, 30).Concat(EndlessSamples).Distinct();
            foreach (int n in numbers)
            {
                var content = Endless(n);
                var result = StageSimulator.Simulate(content, PlayerModel.Reference, arena);
                TestContext.WriteLine($"Stage {n}: {content.Spawns.Count} spawns, boss {content.HasBoss}, {result}");
                Assert.IsTrue(result.Flawless, $"stage {n}: {result}");
                Assert.AreEqual(DifficultyModel.IsBossStage(n), content.HasBoss, $"stage {n}");
                Assert.Less(result.duration, 300f, $"stage {n} takes too long");
            }
        }

        // Every generated stage the game can reach is checked by the generator before it is used.
        // The normal run checks a spread of stages; MARKSLASH_FULL_ENDLESS=1 checks 101-2000 all.
        [Test]
        public void GeneratedStagesFrom101To2000AreAlwaysVerified()
        {
            bool full = System.Environment.GetEnvironmentVariable("MARKSLASH_FULL_ENDLESS") == "1";
            int step = full ? 1 : 19;
            var arena = Arena.Reference;
            var tall = FixedStagesTests.TallArena;
            var attemptCounts = new Dictionary<int, int>();
            var failures = new List<string>();
            int checkedCount = 0;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            for (int n = 101; n <= 2000; n += step)
            {
                var content = StageGenerator.Generate(DifficultyModel.EvaluateDefault(n), arena, PlayerModel.GeneratorTarget, out int attempts);
                attemptCounts.TryGetValue(attempts, out int count);
                attemptCounts[attempts] = count + 1;
                checkedCount++;
                if (!StageGenerator.IsFair(content, arena, PlayerModel.GeneratorTarget))
                    failures.Add($"stage {n}: not fair");
                var result = StageSimulator.Simulate(content, PlayerModel.Reference, arena);
                if (!result.Flawless)
                    failures.Add($"stage {n}: {result}");
                var fitted = content.FitTo(arena, tall);
                var onTall = StageSimulator.Simulate(fitted, PlayerModel.Reference, tall);
                if (!onTall.Flawless)
                    failures.Add($"stage {n} at 20:9: {onTall}");
                // From where the game starts the stage clock, on both shapes.
                var fromStart = StageSimulator.Simulate(content, PlayerModel.Reference, arena, content.StartTime(arena));
                if (!fromStart.Flawless)
                    failures.Add($"stage {n} from the start time: {fromStart}");
                var tallFromStart = StageSimulator.Simulate(fitted, PlayerModel.Reference, tall, fitted.StartTime(tall));
                if (!tallFromStart.Flawless)
                    failures.Add($"stage {n} at 20:9 from the start time: {tallFromStart}");
            }
            TestContext.WriteLine($"{checkedCount} stages in {watch.Elapsed.TotalSeconds:0.0}s (full: {full}). Attempts needed: " +
                string.Join(", ", attemptCounts.OrderBy(kv => kv.Key).Select(kv => $"{kv.Key}x{kv.Value}")));
            CollectionAssert.IsEmpty(failures);
        }

        // A stage too crowded for any seed at normal spacing is widened until it passes, instead
        // of being used unchecked.
        // Enemies come Pace times as often as in the first tuning: counts up, spacing and the
        // stroke time the stages are laid out for down, and the simulated players keep up.
        [Test]
        public void PaceScalesCountsSpacingAndThePlayers()
        {
            const float pace = DifficultyModel.Pace;
            Assert.That(pace, Is.InRange(2f, 3f));
            Assert.AreEqual(16f * pace, DifficultyModel.EvaluateDefault(DifficultyCurve.EnemyCount, 1f), 1e-4f);
            Assert.AreEqual(46f * pace, DifficultyModel.EvaluateDefault(DifficultyCurve.EnemyCount, 100f), 1e-4f);
            Assert.AreEqual(1.45f / pace, DifficultyModel.EvaluateDefault(DifficultyCurve.GroupInterval, 1f), 1e-4f);
            Assert.AreEqual(1.05f / pace, DifficultyModel.EvaluateDefault(DifficultyCurve.GroupInterval, 100f), 1e-4f);
            Assert.AreEqual(1.7f / pace, DifficultyModel.EvaluateDefault(DifficultyCurve.StrokeBudget, 1f), 1e-4f);
            Assert.AreEqual(1.15f / pace, DifficultyModel.EvaluateDefault(DifficultyCurve.StrokeBudget, 100f), 1e-4f);
            Assert.AreEqual(3f * pace, DifficultyModel.EvaluateDefault(DifficultyCurve.SummonCount, 100f), 1e-4f);
            Assert.AreEqual(2.0f, DifficultyModel.EvaluateDefault(DifficultyCurve.Speed, 100f), 1e-4f, "enemies do not move faster");
            Assert.AreEqual(1.0f / pace, PlayerModel.Reference.strokeTime, 1e-4f);
            Assert.AreEqual(1.15f / pace, PlayerModel.GeneratorTarget.strokeTime, 1e-4f);
            var rules = new EndlessRules();
            Assert.AreEqual(54f * pace, rules.enemyCountMax, 1e-4f);
            Assert.AreEqual(1.15f / pace, rules.strokeBudgetMin, 1e-4f);

            // Measured on the stages themselves: an enemy reaches the hero about every 0.6 s
            // (it was about every 1.5 s before).
            var arena = Arena.Reference;
            var gaps = new List<float>();
            foreach (int n in new[] { 5, 25, 45, 65, 85, 99, 105, 155, 305 })
            {
                var arrivals = Endless(n).Spawns.Select(s => s.time + Approach.TravelTime(s, arena.SpawnDistance, 0f)).OrderBy(t => t).ToList();
                gaps.Add((arrivals[arrivals.Count - 1] - arrivals[0]) / (arrivals.Count - 1));
            }
            TestContext.WriteLine("Mean gap between arrivals: " + string.Join(", ", gaps.Select(g => g.ToString("0.00"))));
            Assert.Less(gaps.Average(), 0.75f);
            Assert.Greater(gaps.Average(), 0.4f, "not so dense that it becomes a wall");
        }

        [Test]
        public void CrowdedStageIsWidenedUntilItIsFair()
        {
            var p = new DifficultyParams
            {
                stage = 4242,
                enemyCount = Mathf.RoundToInt(24 * DifficultyModel.Pace),
                speed = 2.4f,
                speedJitter = 0.1f,
                groupInterval = 0.02f,
                maxGroupSize = 6,
                multiSymbolRatio = 1f,
                maxSymbolsPerEnemy = 4,
                symbols = (SymbolId[])System.Enum.GetValues(typeof(SymbolId)),
                newSymbols = new SymbolId[0],
                recentSymbols = new SymbolId[0],
                strokeBudget = 1.0f / DifficultyModel.Pace,
            };
            var content = StageGenerator.Generate(p, Arena.Reference, PlayerModel.GeneratorTarget, out int attempts);
            TestContext.WriteLine($"attempts {attempts}");
            Assert.Greater(attempts, 40, "the usual seeds and spacing must not be enough for this stage");
            Assert.IsTrue(StageGenerator.IsFair(content, Arena.Reference, PlayerModel.GeneratorTarget));
            Assert.AreEqual(p.enemyCount, content.Spawns.Count);
        }

        [Test]
        public void SummonsRepeatEachOnItsOwnCycle()
        {
            var boss = new BossData
            {
                enabled = true,
                summonCycle = 4f,
                symbols = new List<SymbolId> { SymbolId.V },
                summons = new List<SpawnEntry>
                {
                    new SpawnEntry(5f, SymbolId.Z, 0f, 1f),
                    new SpawnEntry(0.5f, SymbolId.V, 90f, 1f),
                },
            };
            var schedule = new SummonSchedule(boss, 10f);
            var due = new List<SpawnEntry>();
            var log = new List<(float time, SymbolId symbol)>();
            for (float t = 0f; t <= 24f; t += 0.25f)
            {
                due.Clear();
                schedule.TakeDue(t, due);
                foreach (var s in due)
                    log.Add((t, s.symbols[0]));
            }
            CollectionAssert.AreEqual(new[] { 10.5f, 14.5f, 18.5f, 22.5f }, log.Where(e => e.symbol == SymbolId.V).Select(e => e.time));
            CollectionAssert.AreEqual(new[] { 15f, 19f, 23f }, log.Where(e => e.symbol == SymbolId.Z).Select(e => e.time));

            boss.summonCycle = 0f;
            var once = new SummonSchedule(boss, 0f);
            due.Clear();
            once.TakeDue(100f, due);
            Assert.AreEqual(2, due.Count, "without a cycle each summon comes once");
            due.Clear();
            once.TakeDue(200f, due);
            Assert.AreEqual(0, due.Count);
        }

        [Test]
        public void EndlessDifficultyGrowsSlowlyFromStage100()
        {
            var at100 = DifficultyModel.EvaluateDefault(100);
            var at101 = DifficultyModel.EvaluateDefault(101);
            Assert.LessOrEqual(at101.speed - at100.speed, 0.01f);
            Assert.LessOrEqual(at101.enemyCount - DifficultyModel.EvaluateDefault(99).enemyCount, 2);

            var previous = DifficultyModel.EvaluateDefault(101);
            for (int n = 111; n <= 1001; n += 10)
            {
                var p = DifficultyModel.EvaluateDefault(n);
                Assert.GreaterOrEqual(p.speed, previous.speed, $"stage {n}");
                Assert.GreaterOrEqual(p.enemyCount, previous.enemyCount, $"stage {n}");
                Assert.LessOrEqual(p.groupInterval, previous.groupInterval + 1e-4f, $"stage {n}");
                Assert.GreaterOrEqual(p.multiSymbolRatio, previous.multiSymbolRatio, $"stage {n}");
                Assert.LessOrEqual(p.strokeBudget, previous.strokeBudget + 1e-4f, $"stage {n}");
                previous = p;
            }
        }

        [Test]
        public void EndlessDifficultyHasACeiling()
        {
            var rules = new EndlessRules();
            var far = new[] { 5001, 100001, 2000000001 }.Select(DifficultyModel.EvaluateDefault).ToList();
            foreach (var p in far)
            {
                Assert.AreEqual(far[0].enemyCount, p.enemyCount);
                Assert.AreEqual(far[0].speed, p.speed);
                Assert.AreEqual(far[0].groupInterval, p.groupInterval);
                Assert.AreEqual(far[0].multiSymbolRatio, p.multiSymbolRatio);
                Assert.AreEqual(far[0].maxSymbolsPerEnemy, p.maxSymbolsPerEnemy);
                Assert.AreEqual(far[0].strokeBudget, p.strokeBudget);

                Assert.LessOrEqual(p.speed, rules.speedMax);
                Assert.LessOrEqual(p.enemyCount, Mathf.RoundToInt(rules.enemyCountMax * (1f + DifficultyModel.DefaultDecadeSwing)));
                Assert.GreaterOrEqual(p.groupInterval, rules.groupIntervalMin / (1f + DifficultyModel.DefaultDecadeSwing) - 1e-4f);
                Assert.LessOrEqual(p.multiSymbolRatio, rules.multiSymbolRatioMax);
                Assert.LessOrEqual(p.maxSymbolsPerEnemy, (int)rules.maxSymbolsPerEnemyMax);
                Assert.GreaterOrEqual(p.strokeBudget, PlayerModel.GeneratorTarget.strokeTime);
                Assert.AreEqual(far[0].rushRatio, p.rushRatio);
                Assert.AreEqual(far[0].waveSize, p.waveSize);
                Assert.LessOrEqual(p.speedSpread, rules.speedSpreadMax);
                Assert.LessOrEqual(p.rushRatio, rules.rushRatioMax);
                Assert.LessOrEqual(p.swoopRatio, rules.swoopRatioMax);
                Assert.LessOrEqual(p.armoredRatio, rules.armoredRatioMax);
                Assert.LessOrEqual(p.waveChance, rules.waveChanceMax);
                Assert.LessOrEqual(p.waveSize, (int)rules.waveSizeMax);
                Assert.IsFalse(p.newArmored);
                CollectionAssert.IsEmpty(p.newSymbols);
                Assert.AreEqual(8, p.symbols.Length);
            }

            var boss = new[] { 5000, 100000, 2000000000 }.Select(DifficultyModel.EvaluateDefault).ToList();
            foreach (var p in boss)
            {
                Assert.IsTrue(p.boss);
                Assert.AreEqual(Mathf.RoundToInt(rules.bossHpMax), p.bossHp);
                Assert.LessOrEqual(p.bossSpeed, rules.bossSpeedMax);
                Assert.GreaterOrEqual(p.summonCycle, rules.summonCycleMin);
                Assert.LessOrEqual(p.summonCount, Mathf.RoundToInt(rules.summonCountMax));
            }
        }

        static string Describe(DifficultyParams p) => string.Join("|", new object[]
        {
            p.stage, p.enemyCount, p.speed.ToString("R"), p.speedJitter.ToString("R"), p.groupInterval.ToString("R"),
            p.maxGroupSize, p.multiSymbolRatio.ToString("R"), p.maxSymbolsPerEnemy,
            string.Join(",", p.symbols), string.Join(",", p.newSymbols), string.Join(",", p.recentSymbols),
            p.boss, p.bossHp, p.bossSpeed.ToString("R"), p.summonCycle.ToString("R"), p.summonCount, p.strokeBudget.ToString("R"),
            p.speedSpread.ToString("R"), p.rushRatio.ToString("R"), p.swoopRatio.ToString("R"), p.armoredRatio.ToString("R"),
            p.newArmored, p.waveChance.ToString("R"), p.waveSize,
        });

        // Everything but the stage number, which only picks the layout.
        static string DescribeDifficulty(DifficultyParams p)
        {
            p.stage = 0;
            return Describe(p);
        }

        static ulong Hash(IEnumerable<string> lines)
        {
            ulong hash = 14695981039346656037UL;
            foreach (char c in string.Join("\n", lines))
            {
                hash ^= c;
                hash *= 1099511628211UL;
            }
            return hash;
        }

        [Test]
        public void StagesPastTheCapAreAsHardAsTheCap()
        {
            int cap = DifficultyModel.CapStage;
            Assert.AreEqual(500, cap);
            string atCap = DescribeDifficulty(DifficultyModel.EvaluateDefault(cap));
            foreach (int n in new[] { 1000, 5000, 100000, 2000000000 })
                Assert.AreEqual(atCap, DescribeDifficulty(DifficultyModel.EvaluateDefault(n)), $"stage {n}");

            // A stage past the cap is as hard as the stage at the same place in the next block
            // of ten, all the way up; 501 starts that block, so it is eased like 491 and 101.
            for (int offset = 1; offset <= DifficultyModel.BossEvery; offset++)
            {
                string first = DescribeDifficulty(DifficultyModel.EvaluateDefault(cap + offset));
                foreach (int block in new[] { 1, 7, 50, 9500, 199999 })
                {
                    int n = cap + block * DifficultyModel.BossEvery + offset;
                    Assert.AreEqual(first, DescribeDifficulty(DifficultyModel.EvaluateDefault(n)), $"stage {n}");
                }
            }

            var p500 = DifficultyModel.EvaluateDefault(cap);
            var p501 = DifficultyModel.EvaluateDefault(cap + 1);
            Assert.AreEqual(p500.speed, p501.speed);
            Assert.AreEqual(p500.multiSymbolRatio, p501.multiSymbolRatio);
            Assert.AreEqual(p500.maxSymbolsPerEnemy, p501.maxSymbolsPerEnemy);
            Assert.AreEqual(p500.strokeBudget, p501.strokeBudget);
            Assert.AreEqual(p500.armoredRatio, p501.armoredRatio);
            Assert.AreEqual(p500.bossHp, p501.bossHp);
            Assert.AreEqual(p500.summonCount, p501.summonCount);
            Assert.AreEqual(p500.waveSize, p501.waveSize);
            Assert.IsFalse(p501.boss);
        }

        // With rules that would still be climbing at the cap, the cap is what stops them.
        [Test]
        public void CapStopsRulesThatWouldStillGrow()
        {
            var rules = new EndlessRules
            {
                enemyCountPerStage = 0.01f, enemyCountMax = 1000f,
                speedPerStage = 0.0001f, speedMax = 10f,
                bossHpPerStage = 0.01f, bossHpMax = 1000f,
                armoredRatioPerStage = 0.0001f, armoredRatioMax = 1f,
            };
            DifficultyParams At(int stage) => DifficultyModel.Evaluate(stage, DifficultyModel.EvaluateDefault,
                DifficultyModel.DefaultSymbolIntro(), rules, DifficultyModel.DefaultSpeedJitter, DifficultyModel.DefaultDecadeSwing);

            int cap = DifficultyModel.CapStage;
            Assert.Greater(At(cap).speed, At(cap - 10).speed);
            Assert.Greater(At(cap).bossHp, At(cap - 100).bossHp);
            string atCap = DescribeDifficulty(At(cap));
            foreach (int n in new[] { cap + 10, 1000, 5000, 100000 })
                Assert.AreEqual(atCap, DescribeDifficulty(At(n)), $"stage {n}");
            Assert.AreEqual(At(cap).speed, At(cap + 1).speed);
        }

        [Test]
        public void StagesPastTheCapStillChangeTheirLayout()
        {
            var numbers = new[] { 500, 501, 510, 1000, 5000, 100000 };
            var fingerprints = numbers.Select(n => Endless(n).Fingerprint()).ToList();
            CollectionAssert.AllItemsAreUnique(fingerprints);
        }

        // Stages 1-500 are exactly what they were before the cap. MARKSLASH_FULL_ENDLESS=1 also
        // generates every one of them and compares the layouts.
        [Test]
        public void StagesUpToTheCapAreUnchanged()
        {
            var parameters = Enumerable.Range(1, 500).Select(n => Describe(DifficultyModel.EvaluateDefault(n)));
            Assert.AreEqual(0x58d24f5bf4f11a91UL, Hash(parameters));

            var layouts = new Dictionary<int, string>
            {
                { 101, "6cf9a4e570fd289b" }, { 150, "5cc08f295df32743" }, { 199, "33d7e132e37b90cd" }, { 250, "0436145a37b752fd" },
                { 333, "c4354ee985ba1a45" }, { 420, "a794b96589d0c40e" }, { 499, "6a2877a990ef1594" }, { 500, "1d2997596259739c" },
            };
            foreach (var kv in layouts)
                Assert.AreEqual(kv.Value, Endless(kv.Key).Fingerprint(), $"stage {kv.Key}");

            if (System.Environment.GetEnvironmentVariable("MARKSLASH_FULL_ENDLESS") == "1")
                Assert.AreEqual(0x316951a4da755cd9UL, Hash(Enumerable.Range(1, 500).Select(n => Endless(n).Fingerprint())));
        }

        [Test]
        public void DatabaseGeneratesStagesPastItsList()
        {
            var db = AssetDatabase.LoadAssetAtPath<StageDatabase>(DatabasePath);
            try
            {
                Assert.IsTrue(db.Has(101));
                Assert.IsTrue(db.Has(1000));
                Assert.IsTrue(db.IsGenerated(101));
                var stage = db.Get(101);
                Assert.IsNotNull(stage);
                Assert.IsFalse(AssetDatabase.Contains(stage), "generated stages are not saved");
                Assert.AreSame(stage, db.Get(101), "cached while in use");

                string expected = StageGenerator.Generate(db.Endless.Evaluate(101)).Fingerprint();
                Assert.AreEqual(expected, stage.ToContent().Fingerprint());
                CollectionAssert.IsEmpty(db.NewSymbolsIn(101));
                CollectionAssert.IsEmpty(db.NewSymbolsIn(1000));
                Assert.IsTrue(db.Get(110).HasBoss);
                Assert.IsTrue(db.Get(1000).HasBoss);
                Assert.IsFalse(db.Get(1001).HasBoss);
            }
            finally
            {
                db.ClearGenerated();
            }
        }

        [Test]
        public void DatabaseWithoutSettingsEndsAtItsLastStage()
        {
            var stage = ScriptableObject.CreateInstance<StageData>();
            var db = ScriptableObject.CreateInstance<StageDatabase>();
            _created.Add(stage);
            _created.Add(db);
            db.SetStages(new[] { stage });
            Assert.IsTrue(db.Has(1));
            Assert.IsFalse(db.Has(2));
            Assert.IsNull(db.Get(2));
        }

        // The settings asset stores the default curves as AnimationCurves; they must evaluate to
        // the same values as the plain tables the model is defined with.
        [Test]
        public void SettingsCurvesMatchTheModelDefaults()
        {
            var settings = NewSettings();
            for (int n = 1; n <= 130; n++)
            {
                var a = settings.Evaluate(n);
                var b = DifficultyModel.EvaluateDefault(n);
                Assert.AreEqual(b.enemyCount, a.enemyCount, $"stage {n}");
                Assert.AreEqual(b.speed, a.speed, 1e-3f, $"stage {n}");
                Assert.AreEqual(b.groupInterval, a.groupInterval, 1e-3f, $"stage {n}");
                Assert.AreEqual(b.maxGroupSize, a.maxGroupSize, $"stage {n}");
                Assert.AreEqual(b.multiSymbolRatio, a.multiSymbolRatio, 1e-3f, $"stage {n}");
                Assert.AreEqual(b.maxSymbolsPerEnemy, a.maxSymbolsPerEnemy, $"stage {n}");
                Assert.AreEqual(b.strokeBudget, a.strokeBudget, 1e-3f, $"stage {n}");
                Assert.AreEqual(b.bossHp, a.bossHp, $"stage {n}");
                Assert.AreEqual(b.speedSpread, a.speedSpread, 1e-3f, $"stage {n}");
                Assert.AreEqual(b.rushRatio, a.rushRatio, 1e-3f, $"stage {n}");
                Assert.AreEqual(b.swoopRatio, a.swoopRatio, 1e-3f, $"stage {n}");
                Assert.AreEqual(b.armoredRatio, a.armoredRatio, 1e-3f, $"stage {n}");
                Assert.AreEqual(b.newArmored, a.newArmored, $"stage {n}");
                Assert.AreEqual(b.waveChance, a.waveChance, 1e-3f, $"stage {n}");
                Assert.AreEqual(b.waveSize, a.waveSize, $"stage {n}");
                CollectionAssert.AreEqual(b.symbols, a.symbols, $"stage {n}");
            }
        }

        [Test]
        public void CurvesNeverGetEasierOverStages1To100()
        {
            foreach (DifficultyCurve curve in System.Enum.GetValues(typeof(DifficultyCurve)))
            {
                bool falling = curve == DifficultyCurve.GroupInterval || curve == DifficultyCurve.SummonCycle || curve == DifficultyCurve.StrokeBudget;
                float previous = DifficultyModel.EvaluateDefault(curve, 1);
                for (int n = 2; n <= 100; n++)
                {
                    float v = DifficultyModel.EvaluateDefault(curve, n);
                    if (falling)
                        Assert.LessOrEqual(v, previous, $"{curve} at stage {n}");
                    else
                        Assert.GreaterOrEqual(v, previous, $"{curve} at stage {n}");
                    previous = v;
                }
            }
        }

        [Test]
        public void RandomIsRepeatableAndSpread()
        {
            var a = StageRandom.ForStage(42, 0);
            var b = StageRandom.ForStage(42, 0);
            var c = StageRandom.ForStage(43, 0);
            var buckets = new int[10];
            bool differs = false;
            for (int i = 0; i < 10000; i++)
            {
                float x = a.Value();
                Assert.AreEqual(x, b.Value());
                differs |= x != c.Value();
                Assert.That(x, Is.InRange(0f, 0.9999999f));
                buckets[(int)(x * 10)]++;
            }
            Assert.IsTrue(differs);
            foreach (int count in buckets)
                Assert.That(count, Is.InRange(900, 1100));
        }

        [Test]
        public void StageClockSkipsTheTimeNothingIsOnScreen()
        {
            var arena = Arena.Reference;
            // From the side at 0.5: out of sight from the spawn distance down to the screen edge.
            var side = new StageContent(new[] { new SpawnEntry(0.5f, SymbolId.Horizontal, 90f, 0.5f) }, null);
            float hidden = (arena.SpawnDistance - (arena.halfWidth + arena.enemyRadius)) / 0.5f;
            Assert.Greater(hidden, 10f);
            Assert.AreEqual(0.5f + hidden - StageContent.LeadIn, side.StartTime(arena), 1e-4f);

            // Starting there, it is first seen LeadIn later, and it reaches the hero after the
            // same walk as from the far edge.
            float start = side.StartTime(arena);
            var late = StageSimulator.Simulate(side, PlayerModel.Reference, arena, start);
            var full = StageSimulator.Simulate(side, PlayerModel.Reference, arena);
            Assert.IsTrue(late.Flawless);
            Assert.AreEqual(StageContent.LeadIn, late.firstSeen - start, 2f * StageSimulator.TimeStep);
            Assert.AreEqual(full.firstSeen, late.firstSeen, 2f * StageSimulator.TimeStep);
            Assert.AreEqual(full.duration, late.duration, 2f * StageSimulator.TimeStep);

            // A fast enemy from the top is on screen almost at once: nothing to skip.
            var top = new StageContent(new[] { new SpawnEntry(0.2f, SymbolId.Horizontal, 0f, 3f) }, null);
            Assert.AreEqual(0f, top.StartTime(arena));
            Assert.AreEqual(0f, new StageContent(new SpawnEntry[0], null).StartTime(arena));
            Assert.AreEqual(0f, new StageContent(new[] { new SpawnEntry(9999f, new SymbolId[0], 0f, 0.1f) }, null).StartTime(arena));
        }

        // On a tall screen an early enemy is sent before 0 and the whole stage is pushed back.
        // The clock may then start before 0 by the push, so the lead-in stays LeadIn long.
        [Test]
        public void PushedBackStageStillShowsItsFirstEnemyAfterTheLeadIn()
        {
            var designed = Arena.Reference;
            var tall = Arena.TallReference;
            var stage = new StageContent(new[]
            {
                new SpawnEntry(0.5f, SymbolId.Horizontal, 25f, 1.1f),
                new SpawnEntry(2f, SymbolId.Horizontal, 196f, 1.1f),
            }, null);
            Assert.AreEqual(0f, stage.Delay);
            var fitted = stage.FitTo(designed, tall);
            Assert.Greater(fitted.Delay, 0.5f);
            Assert.AreEqual(0f, fitted.Spawns[0].time, 1e-4f, "the first enemy now starts at 0");

            float start = fitted.StartTime(tall);
            Assert.Less(start, 0f);
            Assert.GreaterOrEqual(start, -fitted.Delay);
            var run = StageSimulator.Simulate(fitted, PlayerModel.Reference, tall, start);
            Assert.IsTrue(run.Flawless);
            Assert.AreEqual(StageContent.LeadIn, run.firstSeen - start, 2f * StageSimulator.TimeStep);

        }

        [Test]
        public void StageClockNeverStartsPastTheBoss()
        {
            var arena = Arena.Reference;
            var boss = new BossData { enabled = true, appearTime = 2f, angle = 0f, speed = 0.05f };
            boss.symbols.Add(SymbolId.Vertical);
            var content = new StageContent(new[] { new SpawnEntry(30f, SymbolId.Horizontal, 90f, 0.5f) }, boss);
            arena.bossEntrySpeed = 0.1f;
            Assert.AreEqual(2f, content.StartTime(arena), 1e-4f);
        }

        [Test]
        public void SimulatorDetectsAnUnfairStage()
        {
            // Eight different symbols arriving together from all around cannot all be drawn in time.
            var spawns = ((SymbolId[])System.Enum.GetValues(typeof(SymbolId)))
                .Select((symbol, i) => new SpawnEntry(0f, symbol, i * 45f, 3f)).ToArray();
            var result = StageSimulator.Simulate(new StageContent(spawns, null), PlayerModel.Reference, Arena.Reference);
            Assert.IsFalse(result.Flawless);
            Assert.Greater(result.hits, 0);

            // The same eight, one symbol each and well apart, are easy.
            var spaced = spawns.Select((s, i) => new SpawnEntry(i * 4f, s.symbols, s.angle, 1f));
            Assert.IsTrue(StageSimulator.Simulate(new StageContent(spaced, null), PlayerModel.Reference, Arena.Reference).Flawless);
        }

        [Test]
        public void SimulatorShareOneStrokeAcrossMatchingEnemies()
        {
            var spawns = new[]
            {
                new SpawnEntry(0f, new[] { SymbolId.V, SymbolId.Z }, 0f, 1f),
                new SpawnEntry(0f, new[] { SymbolId.V, SymbolId.Circle }, 180f, 1f),
            };
            var result = StageSimulator.Simulate(new StageContent(spawns, null), PlayerModel.Reference, Arena.Reference);
            Assert.IsTrue(result.Flawless);
            Assert.AreEqual(3, result.strokes, "one V for both, then Z and Circle");
        }

        [Test]
        public void SimulatedBossIsPushedBackAndDefeated()
        {
            var boss = new BossData
            {
                enabled = true,
                appearTime = 0f,
                symbols = new List<SymbolId> { SymbolId.V, SymbolId.Z, SymbolId.Circle, SymbolId.V },
                speed = 0.4f,
                knockback = 1f,
                summonCycle = 5f,
                summons = new List<SpawnEntry> { new SpawnEntry(2f, SymbolId.Horizontal, 90f, 1f) },
            };
            var content = new StageContent(new SpawnEntry[0], boss);
            var result = StageSimulator.Simulate(content, PlayerModel.Reference, Arena.Reference);
            Assert.IsTrue(result.Flawless, result.ToString());

            // A boss that charges faster than anyone can draw wins.
            boss.speed = 6f;
            boss.symbols = Enumerable.Repeat(SymbolId.V, 1).Concat(Enumerable.Range(0, 30).Select(i => i % 2 == 0 ? SymbolId.Z : SymbolId.V)).ToList();
            var lost = StageSimulator.Simulate(new StageContent(new SpawnEntry[0], boss), PlayerModel.Reference, Arena.Reference);
            Assert.IsFalse(lost.cleared);
        }

        // Moving an enemy step by step takes as long as the travel time the generator plans with.
        [Test]
        public void ApproachTakesItsPlannedTime()
        {
            var arena = Arena.Reference;
            foreach (EnemyMotion motion in System.Enum.GetValues(typeof(EnemyMotion)))
            {
                var entry = new SpawnEntry(0f, new[] { SymbolId.V }, 0f, 1.2f, EnemyKind.Normal, motion);
                float planned = Approach.TravelTime(entry, arena.SpawnDistance, arena.EnemyContactDistance);
                var approach = Approach.Start(entry, arena.SpawnDistance);
                float t = 0f;
                bool woundUp = false, charged = false;
                float topSpeed = 0f;
                while (approach.Distance > arena.EnemyContactDistance && t < 60f)
                {
                    approach.Advance(StageSimulator.TimeStep);
                    t += StageSimulator.TimeStep;
                    woundUp |= approach.IsWindingUp;
                    charged |= approach.IsCharging;
                    topSpeed = Mathf.Max(topSpeed, approach.Speed);
                }
                Assert.AreEqual(planned, t, 2f * StageSimulator.TimeStep, motion.ToString());
                Assert.AreEqual(motion == EnemyMotion.Rush, woundUp, $"{motion} winds up");
                Assert.AreEqual(motion == EnemyMotion.Rush, charged, $"{motion} charges");
                Assert.AreEqual(Approach.TopSpeed(entry), topSpeed, 1e-4f, motion.ToString());
            }

            float steady = Approach.TravelTime(new SpawnEntry(0f, SymbolId.V, 0f, 1.2f), arena.SpawnDistance, arena.EnemyContactDistance);
            // From just outside the stop it still winds up; from the stop itself it is already past it.
            float rush = Approach.TravelTime(new SpawnEntry(0f, SymbolId.V, 0f, 1.2f, EnemyMotion.Rush), Approach.RushStop + 1e-3f, arena.EnemyContactDistance);
            Assert.AreEqual(Approach.RushWindup + (Approach.RushStop - arena.EnemyContactDistance) / (1.2f * Approach.RushCharge), rush, 2e-3f);
            Assert.Less(rush - Approach.RushWindup, (Approach.RushStop - arena.EnemyContactDistance) / 1.2f / 3f, "the charge is fast");
            Assert.Greater(steady, 0f);

            // Starting part way (as when the stage clock starts late) lands where walking would have.
            var rushEntry = new SpawnEntry(0f, SymbolId.V, 0f, 1.2f, EnemyMotion.Rush);
            var walked = Approach.Start(rushEntry, arena.SpawnDistance);
            for (int i = 0; i < 400; i++)
                walked.Advance(StageSimulator.TimeStep);
            var jumped = Approach.Start(rushEntry, arena.SpawnDistance);
            jumped.Advance(400 * StageSimulator.TimeStep);
            Assert.AreEqual(walked.Distance, jumped.Distance, 1e-3f);
        }

        [Test]
        public void ArmoredEnemiesAreSteadyAndRecoil()
        {
            var arena = Arena.Reference;
            var entry = new SpawnEntry(0f, new[] { SymbolId.V, SymbolId.Z, SymbolId.Circle }, 90f, 0.7f, EnemyKind.Armored, EnemyMotion.Rush);
            var approach = Approach.Start(entry, 3f);
            Assert.AreEqual(EnemyMotion.Steady, approach.Motion, "armored enemies never rush or swoop");

            approach.Recoil(arena.armorKnockback, arena.armorStagger, arena.RecoilLimit(90f));
            Assert.AreEqual(3f + arena.armorKnockback, approach.Distance, 1e-4f);
            Assert.IsTrue(approach.IsStalled);
            Assert.AreEqual(0f, approach.Speed);
            approach.Advance(arena.armorStagger * 0.5f);
            Assert.AreEqual(3f + arena.armorKnockback, approach.Distance, 1e-4f, "held in place while staggered");
            approach.Advance(arena.armorStagger);
            Assert.IsFalse(approach.IsStalled);
            Assert.Less(approach.Distance, 3f + arena.armorKnockback);

            // Never pushed off screen.
            var edge = Approach.Start(entry, arena.RecoilLimit(90f) - 0.1f);
            edge.Recoil(arena.armorKnockback, arena.armorStagger, arena.RecoilLimit(90f));
            Assert.AreEqual(arena.RecoilLimit(90f), edge.Distance, 1e-4f);
        }

        [Test]
        public void SimulatorBreaksArmorPlateByPlate()
        {
            var spawns = new[]
            {
                new SpawnEntry(0f, new[] { SymbolId.V, SymbolId.Z, SymbolId.Circle }, 0f, 0.7f, EnemyKind.Armored),
                new SpawnEntry(0f, SymbolId.V, 180f, 0.9f),
            };
            var result = StageSimulator.Simulate(new StageContent(spawns, null), PlayerModel.Reference, Arena.Reference);
            Assert.IsTrue(result.Flawless, result.ToString());
            Assert.AreEqual(3, result.strokes, "one V for the outer plate and the lone V, then Z and Circle");

            // Without the recoil the same armored enemy, fast enough, would reach the hero first.
            var fast = new[] { new SpawnEntry(0f, new[] { SymbolId.V, SymbolId.Z, SymbolId.Circle }, 90f, 1.6f, EnemyKind.Armored) };
            var hurried = StageSimulator.Simulate(new StageContent(fast, null), new PlayerModel(1.5f, 0.3f), Arena.Reference);
            var plain = new[] { new SpawnEntry(0f, new[] { SymbolId.V, SymbolId.Z, SymbolId.Circle }, 90f, 1.6f) };
            var multi = StageSimulator.Simulate(new StageContent(plain, null), new PlayerModel(1.5f, 0.3f), Arena.Reference);
            Assert.Greater(hurried.duration, multi.duration, "each broken plate buys time");
        }

        [Test]
        public void KindAndMotionChangeTheFingerprint()
        {
            var plain = new StageContent(new[] { new SpawnEntry(1f, SymbolId.V, 10f, 1f) }, null).Fingerprint();
            var rush = new StageContent(new[] { new SpawnEntry(1f, SymbolId.V, 10f, 1f, EnemyMotion.Rush) }, null).Fingerprint();
            var armored = new StageContent(new[] { new SpawnEntry(1f, new[] { SymbolId.V }, 10f, 1f, EnemyKind.Armored) }, null).Fingerprint();
            CollectionAssert.AllItemsAreUnique(new[] { plain, rush, armored });
        }

        [Test]
        public void PaceAndArmorComeInOnTheirStages()
        {
            for (int n = 1; n <= 130; n++)
            {
                var p = DifficultyModel.EvaluateDefault(n);
                Assert.AreEqual(n >= 15, p.armoredRatio > 0f, $"stage {n} armored");
                Assert.AreEqual(n == 15, p.newArmored, $"stage {n}");
                Assert.AreEqual(n >= 18, p.waveChance > 0f, $"stage {n} waves");
                Assert.AreEqual(n >= 21, p.rushRatio > 0f, $"stage {n} rush");
                Assert.AreEqual(n >= 25, p.swoopRatio > 0f, $"stage {n} swoop");
            }
        }
    }
}
