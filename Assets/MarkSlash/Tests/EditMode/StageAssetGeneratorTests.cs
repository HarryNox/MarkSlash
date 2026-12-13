using System.Collections.Generic;
using MarkSlash.Editor;
using MarkSlash.Stages;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace MarkSlash.Tests
{
    public class StageAssetGeneratorTests
    {
        const string Root = "Assets/MarkSlashGeneratorTest";

        DifficultySettings _settings;
        string Folder => $"{Root}/{TestContext.CurrentContext.Test.Name}";

        [SetUp]
        public void SetUp()
        {
            AssetDatabase.DeleteAsset(Root);
            _settings = ScriptableObject.CreateInstance<DifficultySettings>();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_settings);
            AssetDatabase.DeleteAsset(Root);
        }

        StageData Load(int n) => AssetDatabase.LoadAssetAtPath<StageData>(StageAssetGenerator.StagePath(Folder, n));

        [Test]
        public void WritesStagesThatMatchTheSettings()
        {
            var stages = new List<StageData>();
            var report = StageAssetGenerator.Generate(_settings, Folder, 1, 3, stages);
            Assert.AreEqual(3, report.written);
            Assert.AreEqual(3, stages.Count);
            for (int n = 1; n <= 3; n++)
            {
                var stage = Load(n);
                Assert.IsNotNull(stage);
                Assert.AreSame(stage, stages[n - 1]);
                Assert.IsFalse(stage.HandTuned);
                string expected = StageGenerator.Generate(_settings.Evaluate(n)).Fingerprint();
                Assert.AreEqual(expected, stage.ToContent().Fingerprint());
                Assert.AreEqual(expected, stage.GeneratedFingerprint);
            }

            var again = StageAssetGenerator.Generate(_settings, Folder, 1, 3, null);
            Assert.AreEqual(0, again.written);
            Assert.AreEqual(3, again.unchanged);
            Assert.AreEqual(0, again.newlyMarkedHandTuned);
        }

        [Test]
        public void KeepsStagesThatWereEditedOrMarked()
        {
            StageAssetGenerator.Generate(_settings, Folder, 1, 3, null);

            var edited = Load(2);
            var spawns = new List<SpawnEntry>(edited.Spawns);
            spawns.RemoveAt(spawns.Count - 1);
            edited.SetSpawns(spawns);
            EditorUtility.SetDirty(edited);
            string editedPrint = edited.ToContent().Fingerprint();

            var marked = Load(3);
            marked.HandTuned = true;
            EditorUtility.SetDirty(marked);
            string markedPrint = marked.ToContent().Fingerprint();
            AssetDatabase.SaveAssets();

            string firstBefore = Load(1).ToContent().Fingerprint();
            var harder = _settings.GetCurve(DifficultyCurve.EnemyCount);
            var keys = harder.keys;
            for (int i = 0; i < keys.Length; i++)
                keys[i].value += 5f;
            harder.keys = keys;

            var report = StageAssetGenerator.Generate(_settings, Folder, 1, 3, null);
            Assert.AreEqual(1, report.written);
            Assert.AreEqual(2, report.keptHandTuned);
            Assert.AreEqual(1, report.newlyMarkedHandTuned);

            Assert.AreNotEqual(firstBefore, Load(1).ToContent().Fingerprint(), "an untouched stage follows the new settings");
            Assert.AreEqual(editedPrint, Load(2).ToContent().Fingerprint(), "a stage edited by hand is not overwritten");
            Assert.IsTrue(Load(2).HandTuned, "and is marked so from now on");
            Assert.AreEqual(markedPrint, Load(3).ToContent().Fingerprint());
            Assert.IsTrue(Load(3).HandTuned);
        }
    }
}
