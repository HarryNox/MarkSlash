using System;
using MarkSlash.Progress;
using MarkSlash.Stages;
using MarkSlash.Theming;
using UnityEngine;
using UnityEngine.UI;

namespace MarkSlash.UI
{
    public class StageSelectView : MonoBehaviour
    {
        [SerializeField] StageButton[] cells;
        [SerializeField] Text pageLabel;
        [SerializeField] Button firstButton;
        [SerializeField] Button previousButton;
        [SerializeField] Button nextButton;
        [SerializeField] Button lastButton;

        public event Action<int> StageChosen;

        StageDatabase _database;
        PlayerProgress _progress;
        Theme _theme;
        StageSelectPager _pager;

        public int Page { get; private set; }
        public int PageCount => _pager.PageCount;
        public StageSelectPager Pager => _pager;
        public StageButton[] Cells => cells;
        public Text PageLabel => pageLabel;

        void Awake()
        {
            for (int i = 0; i < cells.Length; i++)
            {
                var cell = cells[i];
                cell.Button.onClick.AddListener(() => Choose(cell));
            }
            Bind(firstButton, () => ShowPage(0));
            Bind(previousButton, () => ShowPage(Page - 1));
            Bind(nextButton, () => ShowPage(Page + 1));
            Bind(lastButton, () => ShowPage(_pager.PageCount - 1));
        }

        static void Bind(Button button, Action action)
        {
            if (button != null)
                button.onClick.AddListener(() => action());
        }

        public void Open(StageDatabase database, PlayerProgress progress, Theme theme)
        {
            _database = database;
            _progress = progress;
            _theme = theme;
            int last = LastStage(database);
            _pager = new StageSelectPager(cells.Length, progress.UnlockedThrough, last);
            ShowPage(_pager.PageOf(_pager.UnlockedThrough));
        }

        public static int LastStage(StageDatabase database)
        {
            if (database == null)
                return 1;
            return database.Endless != null ? int.MaxValue : Mathf.Max(1, database.Count);
        }

        public void ShowPage(int page)
        {
            Page = _pager.ClampPage(page);
            int first = _pager.FirstStageOn(Page);
            int shownLast = first;
            for (int i = 0; i < cells.Length; i++)
            {
                int stage = _pager.StageAt(Page, i);
                bool selectable = _pager.IsSelectable(stage);
                cells[i].Show(stage, selectable, selectable && _progress != null ? _progress.StarsFor(stage) : 0, _theme);
                if (stage > 0)
                    shownLast = stage;
            }
            if (pageLabel != null)
                pageLabel.text = $"{first}-{shownLast}";
            SetInteractable(firstButton, Page > 0);
            SetInteractable(previousButton, Page > 0);
            SetInteractable(nextButton, Page < _pager.PageCount - 1);
            SetInteractable(lastButton, Page < _pager.PageCount - 1);
        }

        static void SetInteractable(Button button, bool value)
        {
            Interactable.Set(button, value);
        }

        public StageButton CellFor(int stage)
        {
            foreach (var cell in cells)
            {
                if (cell.gameObject.activeSelf && cell.Stage == stage)
                    return cell;
            }
            return null;
        }

        void Choose(StageButton cell)
        {
            if (!_pager.IsSelectable(cell.Stage) || (_database != null && !_database.Has(cell.Stage)))
                return;
            StageChosen?.Invoke(cell.Stage);
        }
    }
}
