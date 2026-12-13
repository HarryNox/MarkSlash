using MarkSlash.Progress;
using NUnit.Framework;

namespace MarkSlash.Tests
{
    public class PlayerProgressTests
    {
        static PlayerProgress Fresh() => new PlayerProgress("unused.json", new SaveData(), LoadStatus.Missing);

        [Test]
        public void FirstLaunchUnlocksOnlyStageOne()
        {
            var p = Fresh();
            Assert.AreEqual(0, p.HighestCleared);
            Assert.AreEqual(1, p.UnlockedThrough);
            Assert.IsTrue(p.IsUnlocked(1));
            Assert.IsFalse(p.IsUnlocked(2));
            Assert.IsFalse(p.IsUnlocked(0));
            Assert.AreEqual(0, p.StarsFor(1));
            Assert.AreEqual(1, p.MaxReachedStage);
        }

        [Test]
        public void ClearingAStageUnlocksTheNext()
        {
            var p = Fresh();
            var r = p.RecordClear(1, 2, 1200);
            Assert.IsTrue(r.FirstClear);
            Assert.IsTrue(r.NewBestScore);
            Assert.AreEqual(2, r.BestStars);
            Assert.AreEqual(1200, r.BestScore);
            Assert.IsTrue(p.IsCleared(1));
            Assert.IsTrue(p.IsUnlocked(2));
            Assert.IsFalse(p.IsUnlocked(3));
        }

        [Test]
        public void BestStarsAndScoreNeverGoDown()
        {
            var p = Fresh();
            p.RecordClear(1, 3, 1000);

            var worse = p.RecordClear(1, 1, 500);
            Assert.IsFalse(worse.FirstClear);
            Assert.IsFalse(worse.NewBestScore);
            Assert.AreEqual(1, worse.Stars, "this run's stars");
            Assert.AreEqual(500, worse.Score);
            Assert.AreEqual(3, worse.BestStars);
            Assert.AreEqual(1000, worse.BestScore);
            Assert.AreEqual(3, p.StarsFor(1));
            Assert.AreEqual(1000, p.BestScoreFor(1));

            var moreScoreFewerStars = p.RecordClear(1, 2, 1500);
            Assert.IsTrue(moreScoreFewerStars.NewBestScore);
            Assert.AreEqual(3, p.StarsFor(1), "stars and score are kept separately");
            Assert.AreEqual(1500, p.BestScoreFor(1));
        }

        [Test]
        public void ReplayingAnOldStageKeepsTheFrontier()
        {
            var p = Fresh();
            for (int n = 1; n <= 5; n++)
                p.RecordClear(n, 3, 100);
            p.RecordClear(2, 1, 10);
            Assert.AreEqual(5, p.HighestCleared);
            Assert.AreEqual(6, p.UnlockedThrough);
        }

        [Test]
        public void EndlessStagesUnlockTheSameWay()
        {
            var p = Fresh();
            for (int n = 1; n <= 150; n++)
                p.RecordClear(n, 1 + n % 3, n * 10);
            Assert.AreEqual(151, p.UnlockedThrough);
            Assert.IsTrue(p.IsUnlocked(151));
            Assert.IsFalse(p.IsUnlocked(152));
            Assert.AreEqual(1 + 120 % 3, p.StarsFor(120));
        }

        [Test]
        public void ReachedStageOnlyMovesForwardWithinUnlocked()
        {
            var p = Fresh();
            Assert.IsFalse(p.NoteReached(1));
            Assert.IsFalse(p.NoteReached(2), "stage 2 is still locked");
            p.RecordClear(1, 3, 0);
            Assert.IsTrue(p.NoteReached(2));
            Assert.AreEqual(2, p.MaxReachedStage);
            Assert.IsFalse(p.NoteReached(1));
            Assert.AreEqual(2, p.MaxReachedStage);
        }

        [Test]
        public void TutorialsAreRememberedOnce()
        {
            var p = Fresh();
            Assert.IsFalse(p.HasSeenTutorial(SymbolId.V));
            Assert.IsTrue(p.MarkTutorialSeen(SymbolId.V));
            Assert.IsFalse(p.MarkTutorialSeen(SymbolId.V));
            Assert.IsTrue(p.HasSeenTutorial(SymbolId.V));
            Assert.IsFalse(p.HasSeenTutorial(SymbolId.Circle));
            Assert.AreEqual(1, p.Data.tutorialsSeen.Count);
        }

        [Test]
        public void VolumesAreClamped()
        {
            var p = Fresh();
            Assert.AreEqual(SaveData.DefaultMusicVolume, p.MusicVolume);
            Assert.AreEqual(SaveData.DefaultSoundVolume, p.SoundVolume);
            p.MusicVolume = 2f;
            p.SoundVolume = -1f;
            Assert.AreEqual(1f, p.MusicVolume);
            Assert.AreEqual(0f, p.SoundVolume);
        }

        [Test]
        public void OutOfRangeStarsAreClamped()
        {
            var p = Fresh();
            Assert.AreEqual(3, p.RecordClear(1, 9, -5).Stars);
            Assert.AreEqual(0, p.BestScoreFor(1));
            Assert.AreEqual(1, p.RecordClear(2, 0, 0).Stars, "a clear is worth at least one star");
        }
    }
}
