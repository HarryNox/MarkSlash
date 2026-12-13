using System;
using MarkSlash.Progress;
using MarkSlash.Recognition;
using UnityEngine;
using UnityEngine.UI;

namespace MarkSlash.UI
{
    public class SettingsView : MonoBehaviour
    {
        [SerializeField] Slider musicSlider;
        [SerializeField] Slider soundSlider;
        [SerializeField] Text musicValue;
        [SerializeField] Text soundValue;
        [Tooltip("On: no screen shake or flashes.")]
        [SerializeField] Toggle reduceEffectsToggle;

        [Header("Hidden: tap the header to show")]
        [SerializeField] TapCounter secretTap;
        [SerializeField] GameObject recognitionLogRow;
        [SerializeField] Toggle recognitionLogToggle;
        [SerializeField] Text recognitionLogPath;

        public event Action Changed;

        PlayerProgress _progress;
        bool _refreshing;

        public bool Dirty { get; set; }
        public Slider MusicSlider => musicSlider;
        public Slider SoundSlider => soundSlider;
        public Toggle RecognitionLogToggle => recognitionLogToggle;
        public Toggle ReduceEffectsToggle => reduceEffectsToggle;
        public bool RecognitionLogRowVisible => recognitionLogRow != null && recognitionLogRow.activeSelf;
        public TapCounter SecretTap => secretTap;

        void Awake()
        {
            musicSlider.onValueChanged.AddListener(v => Set(v, true));
            soundSlider.onValueChanged.AddListener(v => Set(v, false));
            if (recognitionLogToggle != null)
                recognitionLogToggle.onValueChanged.AddListener(SetRecognitionLog);
            if (reduceEffectsToggle != null)
                reduceEffectsToggle.onValueChanged.AddListener(SetReduceEffects);
            if (secretTap != null)
                secretTap.Triggered += () => ShowRecognitionLogRow(true);
        }

        public void Open(PlayerProgress progress)
        {
            _progress = progress;
            _refreshing = true;
            musicSlider.SetValueWithoutNotify(progress.MusicVolume);
            soundSlider.SetValueWithoutNotify(progress.SoundVolume);
            if (recognitionLogToggle != null)
                recognitionLogToggle.SetIsOnWithoutNotify(progress.RecognitionLogEnabled);
            if (reduceEffectsToggle != null)
                reduceEffectsToggle.SetIsOnWithoutNotify(progress.ReduceEffects);
            _refreshing = false;
            ShowRecognitionLogRow(progress.RecognitionLogEnabled);
            RefreshLabels();
        }

        void ShowRecognitionLogRow(bool visible)
        {
            if (recognitionLogRow != null)
                recognitionLogRow.SetActive(visible);
            if (recognitionLogPath != null && _progress != null)
                recognitionLogPath.text = RecognitionLog.PathNextTo(_progress.Path);
        }

        void SetRecognitionLog(bool on)
        {
            if (_refreshing || _progress == null || _progress.RecognitionLogEnabled == on)
                return;
            _progress.RecognitionLogEnabled = on;
            Dirty = true;
            if (on)
                Debug.Log($"Recognition log: {RecognitionLog.PathNextTo(_progress.Path)}");
            Changed?.Invoke();
        }

        void SetReduceEffects(bool on)
        {
            if (_refreshing || _progress == null || _progress.ReduceEffects == on)
                return;
            _progress.ReduceEffects = on;
            Dirty = true;
            Changed?.Invoke();
        }

        void Set(float value, bool music)
        {
            if (_refreshing || _progress == null)
                return;
            if (music)
                _progress.MusicVolume = value;
            else
                _progress.SoundVolume = value;
            Dirty = true;
            RefreshLabels();
            Changed?.Invoke();
        }

        void RefreshLabels()
        {
            if (musicValue != null)
                musicValue.text = Percent(musicSlider.value);
            if (soundValue != null)
                soundValue.text = Percent(soundSlider.value);
        }

        static string Percent(float v) => $"{Mathf.RoundToInt(v * 100f)}%";
    }
}
