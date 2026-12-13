using System;
using MarkSlash.Progress;
using MarkSlash.Theming;
using UnityEngine;
using UnityEngine.UI;

namespace MarkSlash.UI
{
    public class GameHud : MonoBehaviour
    {
        [SerializeField] Text stageLabel;
        [SerializeField] Text hpLabel;
        [SerializeField] Text scoreLabel;
        [SerializeField] Text comboLabel;
        [SerializeField] Text bossLabel;
        [SerializeField] GameObject tutorialPanel;
        [Tooltip("Explains the rules on the very first tutorial.")]
        [SerializeField] GameObject tutorialRules;
        [Tooltip("Explains armored enemies the first time they come.")]
        [SerializeField] GameObject tutorialArmor;
        [SerializeField] GameObject gameOverPanel;
        [SerializeField] GameObject clearPanel;
        [SerializeField] GameObject pausePanel;
        [SerializeField] Button pauseButton;
        [SerializeField] Button retryButton;
        [SerializeField] Button gameOverStagesButton;
        [SerializeField] Button nextButton;
        [SerializeField] Button clearRetryButton;
        [SerializeField] Button clearStagesButton;
        [SerializeField] Button resumeButton;
        [SerializeField] Button pauseRetryButton;
        [SerializeField] Button pauseStagesButton;

        [Header("Clear result")]
        [SerializeField] StarsView clearStars;
        [SerializeField] Text clearScoreLabel;
        [SerializeField] Text clearBestLabel;
        [SerializeField] Text clearComboLabel;

        public event Action PauseClicked;
        public event Action RetryClicked;
        public event Action NextClicked;
        public event Action ResumeClicked;
        public event Action StagesClicked;

        int _shownCombo = -1;
        Button[] _clearButtons;
        Vector2[] _clearSlots;
        RectTransform _clearCard;
        Vector2 _clearCardPosition;
        Vector2 _clearCardSize;

        void Awake()
        {
            CaptureClearSlots();
            Bind(pauseButton, () => PauseClicked?.Invoke());
            Bind(retryButton, () => RetryClicked?.Invoke());
            Bind(clearRetryButton, () => RetryClicked?.Invoke());
            Bind(pauseRetryButton, () => RetryClicked?.Invoke());
            Bind(nextButton, () => NextClicked?.Invoke());
            Bind(resumeButton, () => ResumeClicked?.Invoke());
            Bind(gameOverStagesButton, () => StagesClicked?.Invoke());
            Bind(clearStagesButton, () => StagesClicked?.Invoke());
            Bind(pauseStagesButton, () => StagesClicked?.Invoke());
        }

        // The clear panel's buttons keep their order and fill the slots from the top, so a hidden
        // Next button leaves no gap.
        void CaptureClearSlots()
        {
            var buttons = new System.Collections.Generic.List<Button>();
            foreach (var b in new[] { nextButton, clearRetryButton, clearStagesButton })
            {
                if (b != null)
                    buttons.Add(b);
            }
            _clearButtons = buttons.ToArray();
            _clearSlots = new Vector2[_clearButtons.Length];
            for (int i = 0; i < _clearButtons.Length; i++)
                _clearSlots[i] = ((RectTransform)_clearButtons[i].transform).anchoredPosition;
            _clearCard = clearPanel != null ? clearPanel.transform.Find("Card") as RectTransform : null;
            if (_clearCard != null)
            {
                _clearCardPosition = _clearCard.anchoredPosition;
                _clearCardSize = _clearCard.sizeDelta;
            }
        }

        void LayoutClearButtons()
        {
            if (_clearButtons == null)
                return;
            int slot = 0;
            foreach (var b in _clearButtons)
            {
                if (!b.gameObject.activeSelf)
                    continue;
                ((RectTransform)b.transform).anchoredPosition = _clearSlots[slot++];
            }
            if (_clearCard == null || slot == 0)
                return;
            // The card's bottom edge follows the last visible button; its top stays.
            float raise = _clearSlots[slot - 1].y - _clearSlots[_clearSlots.Length - 1].y;
            _clearCard.sizeDelta = new Vector2(_clearCardSize.x, _clearCardSize.y - raise);
            _clearCard.anchoredPosition = new Vector2(_clearCardPosition.x, _clearCardPosition.y + raise * 0.5f);
        }

        public Button NextButton => nextButton;
        public Button ClearRetryButton => clearRetryButton;
        public Button ClearStagesButton => clearStagesButton;

        static void Bind(Button button, Action action)
        {
            if (button != null)
                button.onClick.AddListener(() => action());
        }

        public void SetStage(int stageNumber)
        {
            if (stageLabel != null)
                stageLabel.text = $"Stage {stageNumber}";
        }

        public void SetHp(int hp, int max)
        {
            if (hpLabel != null)
                hpLabel.text = $"HP {hp}/{max}";
        }

        public void SetScore(int score)
        {
            if (scoreLabel != null)
                scoreLabel.text = $"Score {score}";
        }

        public void SetCombo(int combo)
        {
            if (comboLabel == null)
                return;
            bool visible = combo >= 2;
            if (visible && combo != _shownCombo)
            {
                comboLabel.text = $"{combo} Combo";
                _shownCombo = combo;
            }
            if (comboLabel.gameObject.activeSelf != visible)
                comboLabel.gameObject.SetActive(visible);
        }

        public string ComboText => comboLabel != null && comboLabel.gameObject.activeSelf ? comboLabel.text : null;
        public string ScoreText => scoreLabel != null ? scoreLabel.text : null;

        public void SetBoss(int hp, int max)
        {
            if (bossLabel == null)
                return;
            bossLabel.text = $"Boss {hp}/{max}";
            bossLabel.gameObject.SetActive(true);
        }

        public void HideBoss()
        {
            if (bossLabel != null)
                bossLabel.gameObject.SetActive(false);
        }

        public string BossText => bossLabel != null && bossLabel.gameObject.activeSelf ? bossLabel.text : null;

        public void ShowTutorial(bool visible, bool explainRules, bool explainArmor = false)
        {
            SetActive(tutorialPanel, visible);
            SetActive(tutorialRules, visible && explainRules);
            SetActive(tutorialArmor, visible && explainArmor);
        }

        public bool RulesShown => tutorialRules != null && tutorialRules.activeInHierarchy;
        public bool ArmorExplained => tutorialArmor != null && tutorialArmor.activeInHierarchy;
        public void ShowPause(bool visible) => SetActive(pausePanel, visible);
        public void ShowGameOver(bool visible) => SetActive(gameOverPanel, visible);

        public void HideClear() => SetActive(clearPanel, false);

        public void ShowClear(ClearRecord record, int maxCombo, bool hasNext, Theme theme)
        {
            SetActive(clearPanel, true);
            if (nextButton != null)
                nextButton.gameObject.SetActive(hasNext);
            LayoutClearButtons();
            if (clearStars != null)
                clearStars.Show(record.Stars, theme);
            if (clearScoreLabel != null)
                clearScoreLabel.text = $"Score {record.Score}";
            if (clearBestLabel != null)
                clearBestLabel.text = record.NewBestScore ? "New Best!" : $"Best {record.BestScore}";
            if (clearComboLabel != null)
                clearComboLabel.text = $"Max Combo {maxCombo}";
        }

        public int ClearStars => clearStars != null ? clearStars.Shown : 0;
        public string ClearScoreText => clearScoreLabel != null ? clearScoreLabel.text : null;

        public void SetPauseButtonVisible(bool visible)
        {
            if (pauseButton != null)
                pauseButton.gameObject.SetActive(visible);
        }

        static void SetActive(GameObject go, bool active)
        {
            if (go != null)
                go.SetActive(active);
        }
    }
}
