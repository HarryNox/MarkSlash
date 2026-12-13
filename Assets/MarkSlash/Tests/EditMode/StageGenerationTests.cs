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
                var onTall = StageSimulator.Simulate(content.FitTo(arena, tall), PlayerModel.Reference, tall);
                if (!onTall.Flawless)
                    failures.Add($"stage {n} at 20:9: {onTall}");
            }
            TestContext.WriteLine($"{checkedCount} stages in {watch.Elapsed.TotalSeconds:0.0}s (full: {full}). Attempts needed: " +
                string.Join(", ", attemptCounts.OrderBy(kv => kv.Key).Select(kv => $"{kv.Key}x{kv.Value}")));
            CollectionAssert.IsEmpty(failures);
        }

        // A stage too crowded for any seed at normal spacing is widened until it passes, instead
        // of being used unchecked.
        [Test]
        public void CrowdedStageIsWidenedUntilItIsFair()
        {
            var p = new DifficultyParams
            {
                stage = 4242,
                enemyCount = 24,
                speed = 2.4f,
                speedJitter = 0.1f,
                groupInterval = 0.02f,
                maxGroupSize = 6,
                multiSymbolRatio = 1f,
                maxSymbolsPerEnemy = 4,
                symbols = (SymbolId[])System.Enum.GetValues(typeof(SymbolId)),
                newSymbols = new SymbolId[0],
                recentSymbols = new SymbolId[0],
                strokeBudget = 1.0f,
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
            // Four different symbols arriving together from four sides cannot all be drawn in time.
            var spawns = new[]
            {
                new SpawnEntry(0f, SymbolId.V, 0f, 3f),
                new SpawnEntry(0f, SymbolId.Z, 90f, 3f),
                new SpawnEntry(0f, SymbolId.Circle, 180f, 3f),
                new SpawnEntry(0f, SymbolId.Caret, 270f, 3f),
            };
            var result = StageSimulator.Simulate(new StageContent(spawns, null), PlayerModel.Reference, Arena.Reference);
            Assert.IsFalse(result.Flawless);
            Assert.Greater(result.hits, 0);

            // The same four, one symbol each and well apart, are easy.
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
    }
}
