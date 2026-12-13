using System.IO;
using MarkSlash.Progress;
using NUnit.Framework;
using UnityEngine;

namespace MarkSlash.Tests
{
    public class SaveFileTests
    {
        string _dir;
        string _path;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "markslash-save-" + System.Guid.NewGuid().ToString("N"));
            _path = Path.Combine(_dir, "progress.json");
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_dir))
                Directory.Delete(_dir, true);
        }

        static PlayerProgress SampleProgress(string path)
        {
            var p = new PlayerProgress(path, new SaveData(), LoadStatus.Missing);
            p.RecordClear(1, 3, 1500);
            p.RecordClear(2, 2, 900);
            p.RecordClear(3, 1, 300);
            p.NoteReached(4);
            p.MarkTutorialSeen(SymbolId.Horizontal);
            p.MarkTutorialSeen(SymbolId.Vertical);
            p.MusicVolume = 0.25f;
            p.SoundVolume = 0.5f;
            return p;
        }

        static void AssertDefaults(PlayerProgress p)
        {
            Assert.AreEqual(0, p.ClearedCount);
            Assert.AreEqual(1, p.UnlockedThrough);
            Assert.AreEqual(1, p.MaxReachedStage);
            Assert.AreEqual(0, p.Data.tutorialsSeen.Count);
            Assert.AreEqual(SaveData.DefaultMusicVolume, p.MusicVolume);
            Assert.AreEqual(SaveData.DefaultSoundVolume, p.SoundVolume);
        }

        void WriteRaw(string path, string text)
        {
            Directory.CreateDirectory(_dir);
            File.WriteAllText(path, text);
        }

        [Test]
        public void SaveAndLoadRoundTrip()
        {
            var saved = SampleProgress(_path);
            Assert.IsTrue(saved.Save());
            Assert.IsTrue(File.Exists(_path), "the directory is created as needed");

            var loaded = PlayerProgress.Load(_path);
            Assert.AreEqual(LoadStatus.Loaded, loaded.LoadStatus);
            Assert.AreEqual(JsonUtility.ToJson(saved.Data), JsonUtility.ToJson(loaded.Data));
            Assert.AreEqual(3, loaded.StarsFor(1));
            Assert.AreEqual(900, loaded.BestScoreFor(2));
            Assert.AreEqual(1, loaded.StarsFor(3));
            Assert.AreEqual(4, loaded.UnlockedThrough);
            Assert.AreEqual(4, loaded.MaxReachedStage);
            Assert.IsTrue(loaded.HasSeenTutorial(SymbolId.Vertical));
            Assert.IsFalse(loaded.HasSeenTutorial(SymbolId.V));
            Assert.AreEqual(0.25f, loaded.MusicVolume);
            Assert.AreEqual(0.5f, loaded.SoundVolume);
            Assert.AreEqual(SaveData.CurrentVersion, loaded.Data.version);
            StringAssert.Contains("\"version\": " + SaveData.CurrentVersion, File.ReadAllText(_path));
        }

        [Test]
        public void MissingFileGivesDefaults()
        {
            var p = PlayerProgress.Load(_path);
            Assert.AreEqual(LoadStatus.Missing, p.LoadStatus);
            AssertDefaults(p);
        }

        [TestCase("", LoadStatus.Corrupt)]
        [TestCase("   \n", LoadStatus.Corrupt)]
        [TestCase("not json at all", LoadStatus.Corrupt)]
        [TestCase("{\"version\":1,\"stages\":[{\"stage\":1,\"sta", LoadStatus.Corrupt)]
        [TestCase("[1,2,3]", LoadStatus.Corrupt)]
        [TestCase("\u0000\u0000\u0000\u0000", LoadStatus.Corrupt)]
        [TestCase("{}", LoadStatus.UnsupportedVersion)]
        [TestCase("{\"version\":0,\"stages\":[{\"stage\":5,\"stars\":3,\"bestScore\":10}]}", LoadStatus.UnsupportedVersion)]
        [TestCase("{\"stages\":[{\"stage\":5,\"stars\":3,\"bestScore\":10}],\"maxReachedStage\":6}", LoadStatus.UnsupportedVersion)]
        [TestCase("{\"version\":99,\"stages\":[{\"stage\":5,\"stars\":3,\"bestScore\":10}]}", LoadStatus.UnsupportedVersion)]
        public void UnreadableFilesGiveDefaults(string content, LoadStatus expected)
        {
            WriteRaw(_path, content);
            PlayerProgress p = null;
            Assert.DoesNotThrow(() => p = PlayerProgress.Load(_path));
            Assert.AreEqual(expected, p.LoadStatus);
            AssertDefaults(p);
        }

        [Test]
        public void BinaryGarbageGivesDefaults()
        {
            Directory.CreateDirectory(_dir);
            var bytes = new byte[512];
            new System.Random(7).NextBytes(bytes);
            File.WriteAllBytes(_path, bytes);
            var p = PlayerProgress.Load(_path);
            Assert.AreNotEqual(LoadStatus.Loaded, p.LoadStatus);
            AssertDefaults(p);
        }

        [Test]
        public void WrongTypesAndBadValuesAreRepaired()
        {
            WriteRaw(_path, "{\"version\":1,\"stages\":[{\"stage\":-3,\"stars\":3,\"bestScore\":5}," +
                "{\"stage\":2,\"stars\":7,\"bestScore\":-40},{\"stage\":2,\"stars\":1,\"bestScore\":80},{\"stage\":1,\"stars\":0,\"bestScore\":1}]," +
                "\"tutorialsSeen\":[\"V\",\"Nope\",\"V\",\"\"],\"maxReachedStage\":5000,\"musicVolume\":4.5,\"soundVolume\":-2}");
            var p = PlayerProgress.Load(_path);
            Assert.AreEqual(LoadStatus.Loaded, p.LoadStatus);
            Assert.AreEqual(2, p.ClearedCount);
            Assert.AreEqual(3, p.StarsFor(2), "duplicates merge to the best");
            Assert.AreEqual(80, p.BestScoreFor(2));
            Assert.AreEqual(1, p.StarsFor(1));
            Assert.AreEqual(3, p.UnlockedThrough);
            Assert.AreEqual(3, p.MaxReachedStage);
            CollectionAssert.AreEqual(new[] { "V" }, p.Data.tutorialsSeen);
            Assert.AreEqual(1f, p.MusicVolume);
            Assert.AreEqual(0f, p.SoundVolume);
        }

        [Test]
        public void FieldOfWrongTypeDoesNotThrow()
        {
            WriteRaw(_path, "{\"version\":1,\"stages\":\"oops\",\"tutorialsSeen\":7,\"musicVolume\":\"loud\"}");
            PlayerProgress p = null;
            Assert.DoesNotThrow(() => p = PlayerProgress.Load(_path));
            Assert.AreEqual(1, p.UnlockedThrough);
        }

        [Test]
        public void SavingReplacesTheFileAndLeavesNoTemporary()
        {
            var p = SampleProgress(_path);
            p.Save();
            p.RecordClear(4, 3, 10);
            p.Save();
            Assert.IsFalse(File.Exists(SaveFile.TempPath(_path)));
            Assert.AreEqual(5, PlayerProgress.Load(_path).UnlockedThrough);
            Assert.IsTrue(File.Exists(SaveFile.BackupPath(_path)), "the previous save is kept as a backup");
            Assert.AreEqual(4, PlayerProgress.Load(SaveFile.BackupPath(_path)).UnlockedThrough);
        }

        [Test]
        public void CrashWhileWritingKeepsTheLastSave()
        {
            var p = SampleProgress(_path);
            p.Save();
            File.WriteAllText(SaveFile.TempPath(_path), "{\"version\":1,\"stages\":[{\"sta");

            var loaded = PlayerProgress.Load(_path);
            Assert.AreEqual(LoadStatus.Loaded, loaded.LoadStatus);
            Assert.AreEqual(4, loaded.UnlockedThrough, "a half-written temporary file is ignored");

            loaded.RecordClear(4, 2, 1);
            Assert.IsTrue(loaded.Save(), "a stale temporary file does not block saving");
            Assert.AreEqual(5, PlayerProgress.Load(_path).UnlockedThrough);
        }

        [Test]
        public void DamagedSaveFallsBackToTheBackup()
        {
            var p = SampleProgress(_path);
            p.Save();
            p.RecordClear(4, 3, 10);
            p.Save();
            File.WriteAllText(_path, "{\"version\":1,\"sta");

            var loaded = PlayerProgress.Load(_path);
            Assert.AreEqual(LoadStatus.RestoredFromBackup, loaded.LoadStatus);
            Assert.AreEqual(4, loaded.UnlockedThrough, "the save before the last one");
        }

        [Test]
        public void MissingSaveWithBackupUsesTheBackup()
        {
            var p = SampleProgress(_path);
            p.Save();
            p.Save();
            File.Delete(_path);
            var loaded = PlayerProgress.Load(_path);
            Assert.AreEqual(LoadStatus.RestoredFromBackup, loaded.LoadStatus);
            Assert.AreEqual(4, loaded.UnlockedThrough);
        }

        [Test]
        public void DamagedSaveAndBackupGiveDefaults()
        {
            WriteRaw(_path, "{");
            WriteRaw(SaveFile.BackupPath(_path), "");
            var p = PlayerProgress.Load(_path);
            Assert.AreEqual(LoadStatus.Corrupt, p.LoadStatus);
            AssertDefaults(p);
            Assert.IsTrue(p.Save(), "defaults can be saved over the damaged file");
            Assert.AreEqual(LoadStatus.Loaded, PlayerProgress.Load(_path).LoadStatus);
        }

        [Test]
        public void SaveFailureIsReportedNotThrown()
        {
            Directory.CreateDirectory(_path);
            var p = SampleProgress(_path);
            UnityEngine.TestTools.LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("Could not save progress"));
            Assert.IsFalse(p.Save());
        }

        // Errors outside file access (here a path the runtime refuses) must not escape either.
        [Test]
        public void UnexpectedSaveErrorIsReportedNotThrown()
        {
            var p = SampleProgress(_dir + "/bad\0name/progress.json");
            UnityEngine.TestTools.LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("Could not save progress"));
            bool saved = true;
            Assert.DoesNotThrow(() => saved = p.Save());
            Assert.IsFalse(saved);
        }

        // The path used when File.Replace is not available: the old save becomes the backup.
        [Test]
        public void ReplacingByMoveKeepsTheOldSaveAsBackup()
        {
            SampleProgress(_path).Save();
            var newer = SampleProgress(_path);
            newer.RecordClear(4, 3, 100);
            string tmp = SaveFile.TempPath(_path);
            File.WriteAllText(tmp, JsonUtility.ToJson(newer.Data));
            WriteRaw(SaveFile.BackupPath(_path), "old backup");

            SaveFile.ReplaceByMove(tmp, _path, SaveFile.BackupPath(_path));

            Assert.IsFalse(File.Exists(tmp));
            Assert.AreEqual(5, PlayerProgress.Load(_path).UnlockedThrough);
            Assert.AreEqual(4, new PlayerProgress(_path, SaveFile.Load(SaveFile.BackupPath(_path), out _)).UnlockedThrough);

            File.Delete(_path);
            File.WriteAllText(tmp, JsonUtility.ToJson(newer.Data));
            SaveFile.ReplaceByMove(tmp, _path, SaveFile.BackupPath(_path));
            Assert.AreEqual(5, PlayerProgress.Load(_path).UnlockedThrough, "works without an old save too");
        }
            [Test]
        public void ExplanationsSeenAreKeptAndFilesWithoutThemStillLoad()
        {
            WriteRaw(_path, "{\"version\":1,\"stages\":[],\"tutorialsSeen\":[\"V\"],\"maxReachedStage\":1}");
            var old = PlayerProgress.Load(_path);
            Assert.AreEqual(LoadStatus.Loaded, old.LoadStatus, "a save from before explanations were kept loads as it is");
            Assert.IsFalse(old.HasSeenIntro(PlayerProgress.ArmoredIntro));
            CollectionAssert.AreEqual(new[] { "V" }, old.Data.tutorialsSeen);

            Assert.IsTrue(old.MarkIntroSeen(PlayerProgress.ArmoredIntro));
            Assert.IsFalse(old.MarkIntroSeen(PlayerProgress.ArmoredIntro));
            old.Save();
            Assert.IsTrue(PlayerProgress.Load(_path).HasSeenIntro(PlayerProgress.ArmoredIntro));

            WriteRaw(_path, "{\"version\":1,\"introsSeen\":[\"Armored\",\"Nope\",\"Armored\",\"\"]}");
            CollectionAssert.AreEqual(new[] { "Armored" }, PlayerProgress.Load(_path).Data.introsSeen);
        }
    }
}
