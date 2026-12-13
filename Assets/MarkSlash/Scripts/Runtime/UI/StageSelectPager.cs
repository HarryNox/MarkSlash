using UnityEngine;

namespace MarkSlash.UI
{
    // Splits stage numbers into pages. Pages run up to the one holding the last unlocked stage.
    public readonly struct StageSelectPager
    {
        public readonly int PageSize;
        public readonly int UnlockedThrough;
        public readonly int LastStage;

        // lastStage is the highest stage that exists, or int.MaxValue when stages never end.
        public StageSelectPager(int pageSize, int unlockedThrough, int lastStage)
        {
            PageSize = Mathf.Max(1, pageSize);
            LastStage = Mathf.Max(1, lastStage);
            UnlockedThrough = Mathf.Clamp(unlockedThrough, 1, LastStage);
        }

        public int PageCount => PageOf(UnlockedThrough) + 1;

        public int PageOf(int stage) => (Mathf.Max(1, stage) - 1) / PageSize;

        public int ClampPage(int page) => Mathf.Clamp(page, 0, PageCount - 1);

        public int FirstStageOn(int page) => ClampPage(page) * PageSize + 1;

        public int StageAt(int page, int slot)
        {
            if (slot < 0 || slot >= PageSize)
                return 0;
            long stage = (long)FirstStageOn(page) + slot;
            return stage <= LastStage ? (int)stage : 0;
        }

        public bool IsSelectable(int stage) => stage >= 1 && stage <= UnlockedThrough;
    }
}
