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
            Assert.AreEqual(SymbolId.V, stage.Spawns[0].symbol);
            Assert.AreEqual(3f, stage.Duration);
        }
    }
}
