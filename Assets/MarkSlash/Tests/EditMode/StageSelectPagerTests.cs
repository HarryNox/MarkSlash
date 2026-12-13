using MarkSlash.UI;
using NUnit.Framework;

namespace MarkSlash.Tests
{
    public class StageSelectPagerTests
    {
        [Test]
        public void FirstLaunchHasOnePageWithOnlyStageOneSelectable()
        {
            var pager = new StageSelectPager(20, 1, int.MaxValue);
            Assert.AreEqual(1, pager.PageCount);
            Assert.AreEqual(1, pager.StageAt(0, 0));
            Assert.AreEqual(20, pager.StageAt(0, 19));
            Assert.IsTrue(pager.IsSelectable(1));
            Assert.IsFalse(pager.IsSelectable(2));
            Assert.AreEqual(0, pager.ClampPage(5), "cannot page past the frontier");
        }

        [Test]
        public void PagesReachTheFurthestUnlockedStage()
        {
            var pager = new StageSelectPager(20, 21, int.MaxValue);
            Assert.AreEqual(2, pager.PageCount);
            Assert.AreEqual(1, pager.PageOf(21));
            Assert.AreEqual(0, pager.PageOf(20));
            Assert.AreEqual(21, pager.FirstStageOn(1));
        }

        [Test]
        public void EndlessStagesArePagedToo()
        {
            var pager = new StageSelectPager(20, 151, int.MaxValue);
            Assert.AreEqual(8, pager.PageCount);
            Assert.AreEqual(7, pager.PageOf(151));
            Assert.AreEqual(141, pager.StageAt(7, 0));
            Assert.AreEqual(151, pager.StageAt(7, 10));
            Assert.IsTrue(pager.IsSelectable(151));
            Assert.IsFalse(pager.IsSelectable(152));

            var far = new StageSelectPager(20, 100001, int.MaxValue);
            Assert.AreEqual(100001, far.StageAt(far.PageCount - 1, 0));
        }

        [Test]
        public void FiniteListStopsAtItsLastStage()
        {
            var pager = new StageSelectPager(20, 500, 30);
            Assert.AreEqual(30, pager.UnlockedThrough);
            Assert.AreEqual(2, pager.PageCount);
            Assert.AreEqual(30, pager.StageAt(1, 9));
            Assert.AreEqual(0, pager.StageAt(1, 10), "no cell past the last stage");
            Assert.AreEqual(0, pager.StageAt(0, 20), "slot outside the page");
        }

        [Test]
        public void InvalidPagesAreClamped()
        {
            var pager = new StageSelectPager(20, 45, int.MaxValue);
            Assert.AreEqual(0, pager.ClampPage(-3));
            Assert.AreEqual(2, pager.ClampPage(99));
            Assert.AreEqual(41, pager.FirstStageOn(99));
        }
    }
}
