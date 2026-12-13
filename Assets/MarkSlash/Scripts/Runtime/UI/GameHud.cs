using System;
using UnityEngine;
using UnityEngine.UI;

namespace MarkSlash.UI
{
    public class GameHud : MonoBehaviour
    {
        [SerializeField] Text stageLabel;
        [SerializeField] Text hpLabel;
        [SerializeField] Text bossLabel;
        [SerializeField] GameObject tutorialPanel;
        [SerializeField] GameObject gameOverPanel;
        [SerializeField] GameObject clearPanel;
        [SerializeField] GameObject pausePanel;
        [SerializeField] Button pauseButton;
        [SerializeField] Button retryButton;
        [SerializeField] Button nextButton;
        [SerializeField] Button clearRetryButton;
        [SerializeField] Button resumeButton;
        [SerializeField] Button quitButton;

        public event Action PauseClicked;
        public event Action RetryClicked;
        public event Action NextClicked;
        public event Action ResumeClicked;
        public event Action QuitClicked;

        void Awake()
        {
            Bind(pauseButton, () => PauseClicked?.Invoke());
            Bind(retryButton, () => RetryClicked?.Invoke());
            Bind(clearRetryButton, () => RetryClicked?.Invoke());
            Bind(nextButton, () => NextClicked?.Invoke());
            Bind(resumeButton, () => ResumeClicked?.Invoke());
            Bind(quitButton, () => QuitClicked?.Invoke());

#if UNITY_IOS
            if (quitButton != null)
                quitButton.gameObject.SetActive(false);
#endif
        }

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

        public void ShowTutorial(bool visible) => SetActive(tutorialPanel, visible);
        public void ShowPause(bool visible) => SetActive(pausePanel, visible);
        public void ShowGameOver(bool visible) => SetActive(gameOverPanel, visible);

        public void ShowClear(bool visible, bool hasNext)
        {
            SetActive(clearPanel, visible);
            if (nextButton != null)
                nextButton.gameObject.SetActive(hasNext);
        }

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
