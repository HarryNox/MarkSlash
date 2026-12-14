using System;
using UnityEngine;
using UnityEngine.UI;

namespace MarkSlash.UI
{
    // The tutorial's interface: the card that says what to do, the Skip button, the caption under
    // the guide symbol, and the panel at the end.
    public class LessonView : MonoBehaviour
    {
        [SerializeField] GameObject card;
        [SerializeField] Text stepLabel;
        [SerializeField] Text bodyLabel;
        [SerializeField] Button skipButton;
        [SerializeField] GameObject guideCaption;

        [Header("At the end")]
        [SerializeField] GameObject donePanel;
        [SerializeField] Button doneButton;
        [SerializeField] Text doneButtonLabel;

        public event Action SkipClicked;
        public event Action DoneClicked;

        public Button SkipButton => skipButton;
        public Button DoneButton => doneButton;
        public bool DoneShown => donePanel != null && donePanel.activeSelf;
        public string StepText => card != null && card.activeSelf ? stepLabel.text : null;
        public string BodyText => card != null && card.activeSelf ? bodyLabel.text : null;

        void Awake()
        {
            if (skipButton != null)
                skipButton.onClick.AddListener(() => SkipClicked?.Invoke());
            if (doneButton != null)
                doneButton.onClick.AddListener(() => DoneClicked?.Invoke());
        }

        public void ShowStep(int step, int count, string title, string body)
        {
            stepLabel.text = Texts.LessonStep(step, count, title);
            bodyLabel.text = body;
            card.SetActive(true);
            SetSkipVisible(true);
        }

        public void SetGuideCaption(bool visible)
        {
            if (guideCaption != null)
                guideCaption.SetActive(visible);
        }

        public void SetSkipVisible(bool visible)
        {
            if (skipButton != null)
                skipButton.gameObject.SetActive(visible);
        }

        public void ShowDone(bool thenPlay)
        {
            card.SetActive(false);
            SetGuideCaption(false);
            SetSkipVisible(false);
            if (doneButtonLabel != null)
                doneButtonLabel.text = thenPlay ? Texts.StartGame : Texts.BackToSettings;
            if (donePanel != null)
                donePanel.SetActive(true);
        }

        public void Hide()
        {
            card.SetActive(false);
            SetGuideCaption(false);
            SetSkipVisible(false);
            if (donePanel != null)
                donePanel.SetActive(false);
        }
    }
}
