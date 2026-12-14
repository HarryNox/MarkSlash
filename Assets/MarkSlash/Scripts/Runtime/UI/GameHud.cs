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
        [Tooltip("In the tutorial these stand in for Retry and Stage Select on the pause panel.")]
        [SerializeField] Button pauseRestartTutorialButton;
        [SerializeField] Button pauseQuitTutorialButton;

        [Header("Clear result")]
        [SerializeField] StarsView clearStars;
        [SerializeField] Text clearScoreLabel;
        [SerializeField] Text clearBestLabel;
        [SerializeField] Text clearComboLabel;
        [SerializeField] ClearSequence clearSequence;

        [Header("Motion")]
        [SerializeField] Punch scorePunch;
        [SerializeField] Punch comboPunch;
        [SerializeField] HpPips hpPips;
        [Tooltip("Filled image under the boss label, showing the HP left.")]
        [SerializeField] Image bossBar;
        [SerializeField] Color[] comboColors = { new Color(0.22f, 0.95f, 1f), new Color(1f, 0.24f, 0.62f), new Color(1f, 0.85f, 0.3f) };

        public event Action PauseClicked;
        public event Action RetryClicked;
        public event Action NextClicked;
        public event Action ResumeClicked;
        public event Action StagesClicked;
        public event Action QuitTutorialClicked;

        int _shownCombo = -1;
        int _shownScore = -1;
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
            Bind(pauseRestartTutorialButton, () => RetryClicked?.Invoke());
            Bind(pauseQuitTutorialButton, () => QuitTutorialClicked?.Invoke());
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

        public void SetStage(int stageNumber) => SetStageText(Texts.Stage(stageNumber));

        public void SetStageText(string text)
        {
            if (stageLabel != null)
                stageLabel.text = text;
        }

        public string StageText => stageLabel != null ? stageLabel.text : null;

        // The pause panel of the tutorial offers to start it over or leave it.
        public void SetLessonMode(bool lesson)
        {
            SetActive(pauseRetryButton != null ? pauseRetryButton.gameObject : null, !lesson);
            SetActive(pauseStagesButton != null ? pauseStagesButton.gameObject : null, !lesson);
            SetActive(pauseRestartTutorialButton != null ? pauseRestartTutorialButton.gameObject : null, lesson);
            SetActive(pauseQuitTutorialButton != null ? pauseQuitTutorialButton.gameObject : null, lesson);
        }

        // The label is the caption; the pips show the count.
        public void SetHp(int hp, int max)
        {
            if (hpLabel != null)
                hpLabel.text = Texts.Hp;
            if (hpPips != null)
                hpPips.Show(hp, max);
        }

        public int HpShown => hpPips != null ? hpPips.Lit : 0;

        public void SetScore(int score)
        {
            if (scoreLabel != null && score != _shownScore)
            {
                scoreLabel.text = score.ToString();
                if (score > _shownScore && _shownScore >= 0 && scorePunch != null)
                    scorePunch.Play(0.22f);
                _shownScore = score;
            }
        }

        // The number of the combo, big, over a caption; it bounces each time it grows and
        // warms from cyan to pink (5 and up) to gold (10 and up).
        public void SetCombo(int combo)
        {
            if (comboLabel == null)
                return;
            bool visible = combo >= 2;
            if (visible && combo != _shownCombo)
            {
                comboLabel.text = combo.ToString();
                if (comboColors != null && comboColors.Length > 0)
                    comboLabel.color = comboColors[Mathf.Clamp(combo >= 10 ? 2 : combo >= 5 ? 1 : 0, 0, comboColors.Length - 1)];
                if (combo > _shownCombo && comboPunch != null)
                    comboPunch.Play(0.45f);
                _shownCombo = combo;
            }
            if (!visible)
                _shownCombo = -1;
            if (comboLabel.gameObject.activeSelf != visible)
                comboLabel.gameObject.SetActive(visible);
        }

        public string ComboText => comboLabel != null && comboLabel.gameObject.activeSelf ? comboLabel.text : null;
        public string ScoreText => scoreLabel != null ? scoreLabel.text : null;

        public void SetBoss(int hp, int max)
        {
            if (bossLabel == null)
                return;
            bossLabel.text = Texts.Boss(hp, max);
            bossLabel.gameObject.SetActive(true);
            if (bossBar != null)
                bossBar.fillAmount = max > 0 ? (float)hp / max : 0f;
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

        public void ShowClear(ClearRecord record, int maxCombo, bool hasNext, Theme theme, float delay = 0f)
        {
            if (clearPanel != null)
            {
                var intro = clearPanel.GetComponent<PanelIntro>();
                if (intro != null)
                    intro.Delay(delay);
            }
            SetActive(clearPanel, true);
            if (nextButton != null)
                nextButton.gameObject.SetActive(hasNext);
            LayoutClearButtons();
            if (clearStars != null)
                clearStars.Show(record.Stars, theme);
            if (clearScoreLabel != null)
                clearScoreLabel.text = Texts.Score(record.Score);
            if (clearBestLabel != null)
                clearBestLabel.text = record.NewBestScore ? Texts.NewBest : Texts.Best(record.BestScore);
            if (clearComboLabel != null)
                clearComboLabel.text = Texts.MaxCombo(maxCombo);
            if (clearSequence != null)
                clearSequence.Play(record.Stars, delay);
        }

        public ClearSequence ClearSequence => clearSequence;

        // True once every open panel has finished coming in.
        public bool PanelsSettled
        {
            get
            {
                foreach (var panel in new[] { clearPanel, gameOverPanel, pausePanel })
                {
                    if (panel == null || !panel.activeInHierarchy)
                        continue;
                    var intro = panel.GetComponent<PanelIntro>();
                    if (intro != null && !intro.Done)
                        return false;
                }
                return clearSequence == null || !clearPanel.activeInHierarchy || clearSequence.Finished;
            }
        }

        public int ClearStars => clearStars != null ? clearStars.Shown : 0;
        public string ClearScoreText => clearScoreLabel != null ? clearScoreLabel.text : null;
        public string ClearComboText => clearComboLabel != null ? clearComboLabel.text : null;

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
