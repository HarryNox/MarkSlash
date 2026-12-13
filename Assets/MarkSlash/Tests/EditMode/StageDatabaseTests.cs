using System.Collections.Generic;
using MarkSlash.Stages;
using NUnit.Framework;
using UnityEngine;

namespace MarkSlash.Tests
{
    public class StageDatabaseTests
    {
        readonly List<Object> _created = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (var o in _created)
                Object.DestroyImmediate(o);
            _created.Clear();
        }

        StageData Stage(params SymbolId[] symbols)
        {
            var stage = ScriptableObject.CreateInstance<StageData>();
            var spawns = new List<SpawnEntry>();
            for (int i = 0; i < symbols.Length; i++)
                spawns.Add(new SpawnEntry(i, symbols[i], 0f, 1f));
            stage.SetSpawns(spawns);
            _created.Add(stage);
            return stage;
        }

        [Test]
        public void NewSymbolsAreThoseNotSeenInEarlierStages()
        {
            var db = ScriptableObject.CreateInstance<StageDatabase>();
            _created.Add(db);
            db.SetStages(new[]
            {
                Stage(SymbolId.Horizontal, SymbolId.Vertical, SymbolId.Horizontal),
                Stage(SymbolId.Vertical, SymbolId.V, SymbolId.Horizontal, SymbolId.Caret, SymbolId.V),
                Stage(SymbolId.V, SymbolId.Caret),
            });

            CollectionAssert.AreEqual(new[] { SymbolId.Horizontal, SymbolId.Vertical }, db.NewSymbolsIn(1));
            CollectionAssert.AreEqual(new[] { SymbolId.V, SymbolId.Caret }, db.NewSymbolsIn(2));
            CollectionAssert.IsEmpty(db.NewSymbolsIn(3));
            CollectionAssert.IsEmpty(db.NewSymbolsIn(4));
        }

        [Test]
        public void NewSymbolsCountEverySymbolOfEnemiesAndTheBossInTimeOrder()
        {
            var first = ScriptableObject.CreateInstance<StageData>();
            first.SetSpawns(new[] { new SpawnEntry(0f, new[] { SymbolId.Horizontal, SymbolId.V }, 0f, 1f) });
            var second = ScriptableObject.CreateInstance<StageData>();
            second.SetSpawns(new[]
            {
                new SpawnEntry(5f, SymbolId.Z, 0f, 1f),
                new SpawnEntry(0f, SymbolId.V, 0f, 1f),
            });
            second.SetBoss(new BossData
            {
                enabled = true,
                appearTime = 1f,
                symbols = new List<SymbolId> { SymbolId.Circle, SymbolId.Horizontal },
                summons = new List<SpawnEntry> { new SpawnEntry(1f, SymbolId.Triangle, 90f, 1f) },
            });
            _created.Add(first);
            _created.Add(second);
            var db = ScriptableObject.CreateInstance<StageDatabase>();
            _created.Add(db);
            db.SetStages(new[] { first, second });

            CollectionAssert.AreEqual(new[] { SymbolId.Horizontal, SymbolId.V }, db.NewSymbolsIn(1));
            CollectionAssert.AreEqual(new[] { SymbolId.Circle, SymbolId.Triangle, SymbolId.Z }, db.NewSymbolsIn(2));
            CollectionAssert.AreEquivalent(new[] { SymbolId.V, SymbolId.Z, SymbolId.Circle, SymbolId.Horizontal, SymbolId.Triangle }, second.UsedSymbols());
        }

        [Test]
        public void DisabledBossIsIgnored()
        {
            var stage = ScriptableObject.CreateInstance<StageData>();
            _created.Add(stage);
            stage.SetBoss(new BossData { enabled = false, symbols = new List<SymbolId> { SymbolId.Z } });
            Assert.IsFalse(stage.HasBoss);
            CollectionAssert.IsEmpty(stage.UsedSymbols());
        }

        [Test]
        public void StageNumbersStartAtOne()
        {
            var db = ScriptableObject.CreateInstance<StageDatabase>();
            _created.Add(db);
            var first = Stage(SymbolId.Circle);
            db.SetStages(new[] { first });

            Assert.AreSame(first, db.Get(1));
            Assert.IsNull(db.Get(0));
            Assert.IsNull(db.Get(2));
            Assert.IsTrue(db.Has(1));
            Assert.IsFalse(db.Has(2));
        }

        [Test]
        public void SpawnsAreSortedByTime()
        {
            var stage = ScriptableObject.CreateInstance<StageData>();
            _created.Add(stage);
            stage.SetSpawns(new[]
            {
                new SpawnEntry(3f, SymbolId.Z, 0f, 1f),
                new SpawnEntry(1f, SymbolId.V, 0f, 1f),
            });
            Assert.AreEqual(SymbolId.V, stage.Spawns[0].FirstSymbol);
            Assert.AreEqual(3f, stage.Duration);
        }

        [Test]
        public void PreparedStageMatchesOneBuiltOnTheSpot()
        {
            var settings = ScriptableObject.CreateInstance<DifficultySettings>();
            _created.Add(settings);
            var db = ScriptableObject.CreateInstance<StageDatabase>();
            _created.Add(db);
            db.SetStages(new[] { Stage(SymbolId.Horizontal) });
            db.SetEndless(settings);

            string expected = StageGenerator.Generate(settings.Evaluate(1000)).Fingerprint();
            db.Prepare(1000);
            var watch = System.Diagnostics.Stopwatch.StartNew();
            while (!db.IsReady(1000) && watch.Elapsed.TotalSeconds < 30)
                System.Threading.Thread.Sleep(5);
            Assert.IsTrue(db.IsReady(1000));
            watch.Restart();
            var stage = db.Get(1000);
            TestContext.WriteLine($"Get after Prepare: {watch.Elapsed.TotalMilliseconds:0.0} ms");
            Assert.AreEqual(expected, stage.ToContent().Fingerprint());
            Assert.Less(watch.Elapsed.TotalMilliseconds, 50, "a prepared stage is only handed over");

            Assert.IsFalse(db.IsReady(1001));
            db.Prepare(1);
            Assert.IsTrue(db.IsReady(1), "listed stages need no preparing");
            db.ClearGenerated();
        }

        [Test]
        public void NewSymbolsAreWorkedOutOncePerStage()
        {
            var db = ScriptableObject.CreateInstance<StageDatabase>();
            _created.Add(db);
            db.SetStages(new[] { Stage(SymbolId.Horizontal), Stage(SymbolId.Horizontal, SymbolId.V) });
            var first = db.NewSymbolsIn(2);
            CollectionAssert.AreEqual(new[] { SymbolId.V }, first);
            first.Clear();
            CollectionAssert.AreEqual(new[] { SymbolId.V }, db.NewSymbolsIn(2), "callers get their own copy");

            db.SetStages(new[] { Stage(SymbolId.Horizontal), Stage(SymbolId.Circle) });
            CollectionAssert.AreEqual(new[] { SymbolId.Circle }, db.NewSymbolsIn(2), "new stages start a new cache");
        }
            [Test]
        public void ArmoredEnemiesAreExplainedOnTheFirstStageWithThem()
        {
            var armored = ScriptableObject.CreateInstance<StageData>();
            armored.SetSpawns(new[] { new SpawnEntry(0f, new[] { SymbolId.Horizontal, SymbolId.Vertical, SymbolId.V }, 0f, 0.5f, EnemyKind.Armored) });
            var again = ScriptableObject.CreateInstance<StageData>();
            again.SetSpawns(new[] { new SpawnEntry(0f, new[] { SymbolId.V, SymbolId.Vertical, SymbolId.Horizontal }, 0f, 0.5f, EnemyKind.Armored) });
            _created.Add(armored);
            _created.Add(again);

            var db = ScriptableObject.CreateInstance<StageDatabase>();
            _created.Add(db);
            db.SetStages(new[] { Stage(SymbolId.Horizontal, SymbolId.Vertical, SymbolId.V), armored, again });
            Assert.IsFalse(db.IntroducesArmored(1));
            Assert.IsTrue(db.IntroducesArmored(2));
            Assert.IsFalse(db.IntroducesArmored(3));
            Assert.IsFalse(db.IntroducesArmored(4));

            // Stages past the list come with armored enemies already known.
            var settings = ScriptableObject.CreateInstance<DifficultySettings>();
            _created.Add(settings);
            var endless = ScriptableObject.CreateInstance<StageDatabase>();
            _created.Add(endless);
            endless.SetStages(new[] { Stage(SymbolId.Horizontal) });
            endless.SetEndless(settings);
            Assert.IsFalse(endless.IntroducesArmored(20));
            Assert.IsFalse(endless.IntroducesArmored(101));
            endless.ClearGenerated();
        }
    }
}
