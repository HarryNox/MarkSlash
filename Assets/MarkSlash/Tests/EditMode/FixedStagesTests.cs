using System.Collections.Generic;
using System.Linq;
using System.Text;
using MarkSlash.Stages;
using NUnit.Framework;
using UnityEditor;

namespace MarkSlash.Tests
{
    // Checks the stage assets shipped with the game (Data/Stages/Stage001-100).
    public class FixedStagesTests
    {
        const string DatabasePath = "Assets/MarkSlash/Data/StageDatabase.asset";
        const int StageCount = 100;

        static readonly (SymbolId symbol, int stage)[] ExpectedIntro =
        {
            (SymbolId.Horizontal, 1),
            (SymbolId.Vertical, 2),
            (SymbolId.V, 4),
            (SymbolId.Caret, 6),
            (SymbolId.Circle, 9),
            (SymbolId.Z, 13),
            (SymbolId.Corner, 17),
            (SymbolId.Triangle, 22),
        };

        StageDatabase _db;

        [SetUp]
        public void SetUp()
        {
            _db = AssetDatabase.LoadAssetAtPath<StageDatabase>(DatabasePath);
            Assert.IsNotNull(_db, DatabasePath);
        }

        [TearDown]
        public void TearDown()
        {
            _db.ClearGenerated();
        }

        IEnumerable<(int number, StageContent content)> Stages()
        {
            for (int n = 1; n <= StageCount; n++)
                yield return (n, _db.Get(n).ToContent());
        }

        static IEnumerable<SpawnEntry> AllEntries(StageContent content)
        {
            foreach (var s in content.Spawns)
                yield return s;
            if (content.HasBoss)
            {
                foreach (var s in content.Boss.summons)
                    yield return s;
            }
        }

        [Test]
        public void HundredStagesExistInOrder()
        {
            Assert.AreEqual(StageCount, _db.Count);
            Assert.IsNotNull(_db.Endless, "stages past 100 need difficulty settings");
            for (int n = 1; n <= StageCount; n++)
            {
                var stage = _db.Get(n);
                Assert.IsNotNull(stage, $"stage {n}");
                Assert.AreEqual($"Stage{n:000}", stage.name);
                Assert.IsTrue(AssetDatabase.Contains(stage), $"stage {n} is an asset");
                Assert.IsFalse(_db.IsGenerated(n));
            }
        }

        [Test]
        public void EverySpawnIsWellFormed()
        {
            foreach (var (n, content) in Stages())
            {
                Assert.Greater(content.Spawns.Count, 0, $"stage {n}");
                foreach (var s in AllEntries(content))
                {
                    Assert.Greater(s.SymbolCount, 0, $"stage {n}");
                    Assert.GreaterOrEqual(s.time, 0f, $"stage {n}");
                    Assert.That(s.angle, Is.InRange(0f, 360f), $"stage {n}");
                    Assert.GreaterOrEqual(s.speed, 0.1f, $"stage {n}");
                    for (int i = 1; i < s.symbols.Length; i++)
                        Assert.AreNotEqual(s.symbols[i - 1], s.symbols[i], $"stage {n}: the same symbol twice in a row");
                }
            }
        }

        [Test]
        public void BossOnEveryTenthStageOnly()
        {
            foreach (var (n, content) in Stages())
            {
                Assert.AreEqual(n % 10 == 0, content.HasBoss, $"stage {n}");
                if (!content.HasBoss)
                    continue;
                Assert.GreaterOrEqual(content.Boss.Hp, 5, $"stage {n} boss hp");
                Assert.Greater(content.Boss.summons.Count, 0, $"stage {n} boss calls minions");
                Assert.Greater(content.Boss.speed, 0f);
            }

            int previousHp = 0;
            for (int n = 10; n <= StageCount; n += 10)
            {
                int hp = _db.Get(n).Boss.Hp;
                Assert.Greater(hp, previousHp, $"boss on stage {n} is tougher than the one before");
                previousHp = hp;
            }
        }

        [Test]
        public void SymbolsAreIntroducedInOrder()
        {
            var firstSeen = new Dictionary<SymbolId, int>();
            foreach (var (n, content) in Stages())
            {
                foreach (var symbol in content.UsedSymbols())
                {
                    if (!firstSeen.ContainsKey(symbol))
                        firstSeen[symbol] = n;
                }
            }

            foreach (var (symbol, stage) in ExpectedIntro)
            {
                Assert.IsTrue(firstSeen.ContainsKey(symbol), $"{symbol} never appears");
                Assert.AreEqual(stage, firstSeen[symbol], $"{symbol} first appears on stage {firstSeen[symbol]}");
            }

            CollectionAssert.AreEquivalent(new[] { SymbolId.Horizontal }, _db.Get(1).UsedSymbols());
            CollectionAssert.AreEquivalent(new[] { SymbolId.Horizontal, SymbolId.Vertical }, _db.Get(2).UsedSymbols());

            for (int n = 1; n <= StageCount; n++)
            {
                var expected = ExpectedIntro.Where(e => e.stage == n).Select(e => e.symbol).ToList();
                CollectionAssert.AreEqual(expected, _db.NewSymbolsIn(n), $"tutorials on stage {n}");
                if (n % 10 == 0)
                    CollectionAssert.IsEmpty(_db.NewSymbolsIn(n), "no new symbol on a boss stage");
            }
        }

        [Test]
        public void NewSymbolComesAloneAtFirst()
        {
            foreach (var (symbol, stage) in ExpectedIntro)
            {
                var spawns = _db.Get(stage).ToContent().Spawns;
                CollectionAssert.AreEqual(new[] { symbol }, spawns[0].symbols, $"stage {stage} opens with a lone {symbol}");
                Assert.GreaterOrEqual(spawns.Count(s => s.SymbolCount == 1 && s.FirstSymbol == symbol), 3, $"stage {stage} practises {symbol}");
            }
        }

        [Test]
        public void MultiSymbolEnemiesAppearAndGrow()
        {
            int MaxSymbols(int from, int to) => Enumerable.Range(from, to - from + 1)
                .SelectMany(n => _db.Get(n).ToContent().Spawns).Where(s => !s.IsArmored).Max(s => s.SymbolCount);

            Assert.AreEqual(1, MaxSymbols(1, 7), "stages 1-7 only have single-symbol enemies");
            Assert.AreEqual(2, MaxSymbols(8, 39));
            Assert.AreEqual(3, MaxSymbols(40, 100));
            Assert.Greater(MultiRatio(91, 100), MultiRatio(11, 20));
        }

        float MultiRatio(int from, int to)
        {
            var spawns = Enumerable.Range(from, to - from + 1).SelectMany(n => _db.Get(n).ToContent().Spawns).Where(s => !s.IsArmored).ToList();
            return spawns.Count(s => s.SymbolCount > 1) / (float)spawns.Count;
        }

        // The pass mark for "can be cleared": PlayerModel.Reference (one stroke every 0.4 s, 0.3 s
        // to react once an enemy is on screen, no benefit from the slow-down while drawing, 9:16
        // view) clears every stage without taking a single hit.
        [Test]
        public void EveryStageIsClearableByTheReferencePlayer()
        {
            var arena = Arena.Reference;
            var report = new StringBuilder();
            var failures = new List<string>();
            foreach (var (n, content) in Stages())
            {
                var result = StageSimulator.Simulate(content, PlayerModel.Reference, arena);
                report.AppendLine($"Stage {n,3}: {result}");
                if (!result.Flawless)
                    failures.Add($"stage {n}: {result}");
            }
            TestContext.WriteLine(report.ToString());
            CollectionAssert.IsEmpty(failures);
        }

        internal static Arena TallArena => Arena.TallReference;

        // On a tall screen each stage is fitted to the longer approach (as the game does) and must
        // still be cleared without a hit by the reference player.
        [Test]
        public void EveryStageIsClearableOnATallScreen()
        {
            var tall = TallArena;
            Assert.Greater(tall.SpawnDistance, Arena.Reference.SpawnDistance + 1.5f);
            var report = new StringBuilder();
            var failures = new List<string>();
            foreach (var (n, content) in Stages())
            {
                var result = StageSimulator.Simulate(content.FitTo(Arena.Reference, tall), PlayerModel.Reference, tall);
                report.AppendLine($"Stage {n,3} at 20:9: {result}");
                if (!result.Flawless)
                    failures.Add($"stage {n}: {result}");
            }
            TestContext.WriteLine(report.ToString());
            CollectionAssert.IsEmpty(failures);
        }

        // Fitting moves every arrival by the same amount, so the spacing the stage was designed
        // with is kept exactly; summons keep theirs relative to the boss's cycle.
        [Test]
        public void TallScreensKeepTheDesignedArrivals()
        {
            var designed = Arena.Reference;
            var tall = TallArena;
            foreach (var (n, content) in Stages())
            {
                var fitted = content.FitTo(designed, tall);
                Assert.AreEqual(content.Spawns.Count, fitted.Spawns.Count);
                var before = content.Spawns.Select(s => s.time + Approach.TravelTime(s, designed.SpawnDistance, 0f)).OrderBy(t => t).ToList();
                var after = fitted.Spawns.Select(s => s.time + Approach.TravelTime(s, tall.SpawnDistance, 0f)).OrderBy(t => t).ToList();
                Assert.GreaterOrEqual(fitted.Spawns.Min(s => s.time), 0f, $"stage {n}");
                float lead = before.Count > 0 ? after[0] - before[0] : 0f;
                Assert.GreaterOrEqual(lead, -1e-3f, $"stage {n}");
                for (int i = 0; i < before.Count; i++)
                    Assert.AreEqual(before[i] + lead, after[i], 1e-3f, $"stage {n}: arrival {i}");

                if (!content.HasBoss)
                    continue;
                Assert.GreaterOrEqual(fitted.Boss.appearTime, 0f, $"stage {n}");
                for (int i = 0; i < content.Boss.summons.Count; i++)
                {
                    var a = content.Boss.summons[i];
                    var b = fitted.Boss.summons.First(s => s.angle == a.angle && s.speed == a.speed && s.symbols.SequenceEqual(a.symbols));
                    Assert.GreaterOrEqual(b.time, 0f, $"stage {n}: summon {i} is due before the boss appears");
                    float designedArrival = content.Boss.appearTime + a.time + Approach.TravelTime(a, designed.SpawnDistance, 0f);
                    float fittedArrival = fitted.Boss.appearTime + b.time + Approach.TravelTime(b, tall.SpawnDistance, 0f);
                    Assert.AreEqual(designedArrival + lead, fittedArrival, 1e-3f, $"stage {n}: summon {i}");
                }
            }
        }

        // The game starts the stage clock past the stretch where nothing is on screen yet. Every
        // stage must still be clean from there, the boss must never start part way in, and the
        // first enemy must show LeadIn seconds into play on both screen shapes.
        [Test]
        public void EveryStageShowsAnEnemySoonAfterPlayStarts()
        {
            var designed = Arena.Reference;
            var tall = TallArena;
            var report = new StringBuilder();
            var failures = new List<string>();
            foreach (var (n, content) in Stages())
            {
                foreach (var (name, arena, stage) in new[] { ("9:16", designed, content), ("20:9", tall, content.FitTo(designed, tall)) })
                {
                    float start = stage.StartTime(arena);
                    Assert.GreaterOrEqual(start, -stage.Delay, $"stage {n} at {name}");
                    if (stage.HasBoss)
                        Assert.LessOrEqual(start, stage.Boss.appearTime, $"stage {n} at {name}: the boss starts part way in");

                    var from0 = StageSimulator.Simulate(stage, PlayerModel.Reference, arena);
                    var result = StageSimulator.Simulate(stage, PlayerModel.Reference, arena, start);
                    float quietBefore = from0.firstSeen;
                    float quiet = result.firstSeen - start;
                    report.AppendLine($"Stage {n,3} at {name}: start {start:0.00}s, first enemy seen {quietBefore:0.00}s -> {quiet:0.00}s, {result}");
                    if (!result.Flawless)
                        failures.Add($"stage {n} at {name}: {result}");
                    // Exactly LeadIn when there was a stretch to skip; sooner only when there was none.
                    float tolerance = 2f * StageSimulator.TimeStep;
                    bool skipped = start > -stage.Delay;
                    if (quiet > StageContent.LeadIn + tolerance || (skipped && quiet < StageContent.LeadIn - tolerance))
                        failures.Add($"stage {n} at {name}: first enemy seen {quiet:0.00}s after play starts");
                }
            }
            TestContext.WriteLine(report.ToString());
            CollectionAssert.IsEmpty(failures);
        }

        [Test]
        public void TheDesignedViewNeedsNoFitting()
        {
            var content = _db.Get(5).ToContent();
            Assert.AreSame(content, content.FitTo(Arena.Reference, Arena.Reference));
        }

        // Independent of the simulation: every enemy is on screen long enough for its own strokes,
        // plus one stroke the player may already be drawing, at the reference speed. A rush
        // wind-up counts as time on screen; a charge or a swoop does not get any slack.
        [Test]
        public void EveryEnemyStaysOnScreenLongEnough()
        {
            var arena = Arena.Reference;
            var player = PlayerModel.Reference;
            foreach (var (n, content) in Stages())
            {
                foreach (var s in AllEntries(content))
                {
                    float onScreen = Approach.TravelTime(s, arena.EdgeDistance(s.angle), arena.ContactDistance(s.kind));
                    float needed = (s.SymbolCount + 1) * player.strokeTime + player.reactionTime;
                    Assert.GreaterOrEqual(onScreen, needed, $"stage {n}: {s.kind} {s.motion} enemy at {s.angle} deg, {s.SymbolCount} symbols, speed {s.speed}");
                }
                if (content.HasBoss)
                {
                    float hold = arena.BossHoldDistance(content.Boss.angle);
                    float toContact = (hold - arena.BossContactDistance) / content.Boss.speed;
                    Assert.GreaterOrEqual(toContact, 3f * player.strokeTime, $"stage {n}: boss reaches the hero too fast");
                }
            }
        }

        // No enemy hides behind another: when one reaches the hero, any other at nearly the same
        // angle that comes after it is still more than the two radii further out.
        [Test]
        public void EnemiesDoNotOverlapOnArrival()
        {
            var arena = Arena.Reference;
            foreach (var (n, content) in Stages())
            {
                var spawns = content.Spawns;
                var arrivals = spawns.Select(s => s.time + Approach.TravelTime(s, arena.SpawnDistance, 0f)).ToList();
                for (int i = 0; i < spawns.Count; i++)
                {
                    for (int j = 0; j < spawns.Count; j++)
                    {
                        if (i == j || arrivals[j] < arrivals[i])
                            continue;
                        float gap = UnityEngine.Mathf.Abs(UnityEngine.Mathf.DeltaAngle(spawns[i].angle, spawns[j].angle));
                        if (gap >= 20f)
                            continue;
                        var later = Approach.Start(spawns[j], arena.SpawnDistance);
                        later.Advance(UnityEngine.Mathf.Max(0f, arrivals[i] - spawns[j].time));
                        float apart = arena.RadiusOf(spawns[i].kind) + arena.RadiusOf(spawns[j].kind);
                        Assert.Greater(later.Distance, apart, $"stage {n}: enemy {j} is behind enemy {i} ({gap:0} deg apart)");
                    }
                }
            }
        }

        // Difficulty is measured as the slowest stroke time that still clears the stage without a
        // hit. It must fall from one block of ten stages to the next (a little give is allowed).
        [Test]
        public void DifficultyRisesAcrossTheHundredStages()
        {
            var arena = Arena.Reference;
            var slowest = new float[StageCount + 1];
            var report = new StringBuilder();
            foreach (var (n, content) in Stages())
            {
                slowest[n] = StageSimulator.SlowestFlawlessStrokeTime(content, PlayerModel.Reference.reactionTime, arena);
                report.AppendLine($"Stage {n,3}: slowest flawless stroke {slowest[n]:0.00}s");
            }

            var blocks = new List<float>();
            for (int b = 0; b < 10; b++)
                blocks.Add(Enumerable.Range(b * 10 + 1, 10).Average(n => slowest[n]));
            report.AppendLine("Blocks of ten: " + string.Join(", ", blocks.Select(v => v.ToString("0.00"))));
            TestContext.WriteLine(report.ToString());

            for (int b = 1; b < blocks.Count; b++)
                Assert.LessOrEqual(blocks[b], blocks[b - 1] * 1.03f, $"stages {b * 10 + 1}-{b * 10 + 10} are easier than the ten before");
            // The first ten trade wide spacing for a steady stream, so they leave far more room
            // than the last ten, which sit close to what the generator's target player can do.
            Assert.Less(blocks[9], blocks[0] * 0.6f, "the last ten stages are much harder than the first ten");
            Assert.Less(blocks[9], 1.4f / DifficultyModel.Pace, "the last ten stages leave little room");
            Assert.Less(blocks[9], blocks[4], "the last ten stages are harder than the middle");

            // Early stages forgive a slow player; late stages do not.
            var beginner = new PlayerModel(1.6f / DifficultyModel.Pace, 0.4f);
            for (int n = 1; n <= 10; n++)
                Assert.IsTrue(StageSimulator.Simulate(_db.Get(n).ToContent(), beginner, arena).Flawless, $"stage {n} with {beginner}");
            int lateFailures = Enumerable.Range(91, 10).Count(n => !StageSimulator.Simulate(_db.Get(n).ToContent(), beginner, arena).cleared);
            Assert.GreaterOrEqual(lateFailures, 8, "stages 91-100 should defeat a beginner");
        }
        static float Arrival(SpawnEntry s) => s.time + Approach.TravelTime(s, Arena.Reference.SpawnDistance, 0f);

        // Seconds after play starts (as the game starts the clock) at which each enemy first shows.
        static IEnumerable<float> FirstSeen(StageContent content)
        {
            var arena = Arena.Reference;
            float start = content.StartTime(arena);
            foreach (var s in content.Spawns)
            {
                float entry = UnityEngine.Mathf.Min(arena.SpawnDistance, arena.EntryDistance(s.angle, arena.RadiusOf(s.kind)));
                yield return s.time + Approach.TravelTime(s, arena.SpawnDistance, entry) - start;
            }
        }

        // Stages 1-10 keep enemies coming: plenty of them, arriving about twice a second, several
        // within the first ten seconds of play (a new symbol's first few come at a gentler pace).
        [Test]
        public void EarlyStagesKeepEnemiesComing()
        {
            var report = new StringBuilder();
            for (int n = 1; n <= 10; n++)
            {
                var content = _db.Get(n).ToContent();
                var arrivals = content.Spawns.Select(Arrival).OrderBy(t => t).ToList();
                float meanGap = (arrivals[arrivals.Count - 1] - arrivals[0]) / (arrivals.Count - 1);
                int firstTen = FirstSeen(content).Count(t => t <= 10f);
                report.AppendLine($"Stage {n,2}: {content.Spawns.Count} enemies, one every {meanGap:0.00}s, {firstTen} in the first 10 s");
                if (n % 10 != 0)
                    Assert.GreaterOrEqual(content.Spawns.Count, 35, $"stage {n}");
                Assert.LessOrEqual(meanGap, 0.64f, $"stage {n}");
                Assert.GreaterOrEqual(firstTen, 8, $"stage {n}");
            }
            TestContext.WriteLine(report.ToString());
            Assert.GreaterOrEqual(_db.Get(1).ToContent().Spawns.Count, 35, "stage 1 has more than twice the fourteen enemies it had before the pace went up");
        }

        // From around stage 20 enemies differ in pace: some rush, some swoop, waves come from all
        // around at once, and speeds spread much wider than in the first stages.
        [Test]
        public void PaceVariesFromAroundStage20()
        {
            float SpeedSpread(int from, int to) => (float)Enumerable.Range(from, to - from + 1).Average(n =>
            {
                var speeds = _db.Get(n).ToContent().Spawns.Select(Approach.TopSpeed).ToList();
                float mean = speeds.Average();
                return System.Math.Sqrt(speeds.Average(v => (v - mean) * (v - mean)));
            });
            int Count(int from, int to, System.Func<SpawnEntry, bool> match) =>
                Enumerable.Range(from, to - from + 1).Sum(n => _db.Get(n).ToContent().Spawns.Count(match));
            int Waves(int n)
            {
                var arrivals = _db.Get(n).ToContent().Spawns.Select(Arrival).OrderBy(t => t).ToList();
                int waves = 0;
                for (int i = 0; i < arrivals.Count;)
                {
                    int j = i;
                    while (j + 1 < arrivals.Count && arrivals[j + 1] - arrivals[i] <= 0.35f)
                        j++;
                    if (j - i + 1 >= 3)
                        waves++;
                    i = j + 1;
                }
                return waves;
            }

            Assert.AreEqual(0, Count(1, 20, s => s.motion != EnemyMotion.Steady), "stages 1-20 only have steady enemies");
            Assert.Greater(Count(21, 21, s => s.motion == EnemyMotion.Rush), 0, "rushers come in on stage 21");
            for (int b = 21; b <= 91; b += 10)
            {
                Assert.Greater(Count(b, b + 9, s => s.motion == EnemyMotion.Rush), 10, $"stages {b}-{b + 9} rush");
                Assert.Greater(Enumerable.Range(b, 10).Sum(Waves), 5, $"stages {b}-{b + 9} send waves");
            }
            Assert.Greater(Count(31, 100, s => s.motion == EnemyMotion.Swoop), 100);

            float early = SpeedSpread(1, 10), mid = SpeedSpread(21, 30), late = SpeedSpread(91, 100);
            TestContext.WriteLine($"Top speed spread: 1-10 {early:0.000}, 21-30 {mid:0.000}, 91-100 {late:0.000}");
            Assert.Greater(mid, early * 4f);
            Assert.Greater(late, mid);
        }

        [Test]
        public void ArmoredEnemiesComeFromStage15()
        {
            int first = Enumerable.Range(1, StageCount).First(n => _db.Get(n).ToContent().Spawns.Any(s => s.IsArmored));
            Assert.AreEqual(15, first);
            var opening = _db.Get(15).ToContent().Spawns.OrderBy(Arrival).ToList();
            Assert.IsTrue(opening[0].IsArmored && opening[1].IsArmored, "stage 15 opens with armored enemies alone");
            Assert.Greater(Arrival(opening[1]) - Arrival(opening[0]), 2f, "the second one comes after the first is dealt with");
            Assert.Greater(Arrival(opening[2]) - Arrival(opening[1]), 2f);
            Assert.IsTrue(_db.IntroducesArmored(15));
            for (int n = 1; n <= StageCount; n++)
            {
                if (n != 15)
                    Assert.IsFalse(_db.IntroducesArmored(n), $"stage {n}");
            }

            int total = 0;
            foreach (var (n, content) in Stages())
            {
                foreach (var s in AllEntries(content).Where(s => s.IsArmored))
                {
                    total++;
                    Assert.AreEqual(3, s.SymbolCount, $"stage {n}: three plates");
                    Assert.AreEqual(3, s.symbols.Distinct().Count(), $"stage {n}: a different symbol on every plate");
                    Assert.AreEqual(EnemyMotion.Steady, s.motion);
                    Assert.Less(s.speed, DifficultyModel.EvaluateDefault(n).speed * 0.6f, $"stage {n}: armored enemies are slow");
                }
                if (content.HasBoss)
                    Assert.IsFalse(content.Boss.summons.Any(s => s.IsArmored), $"stage {n}: the boss does not call armored enemies");
            }
            Assert.Greater(total, 100);
        }
    }
}
