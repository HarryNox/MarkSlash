using System;
using MarkSlash.Progress;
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

        public event Action Changed;

        PlayerProgress _progress;
        bool _refreshing;

        public bool Dirty { get; set; }
        public Slider MusicSlider => musicSlider;
        public Slider SoundSlider => soundSlider;

        void Awake()
        {
            musicSlider.onValueChanged.AddListener(v => Set(v, true));
            soundSlider.onValueChanged.AddListener(v => Set(v, false));
        }

        public void Open(PlayerProgress progress)
        {
            _progress = progress;
            _refreshing = true;
            musicSlider.SetValueWithoutNotify(progress.MusicVolume);
            soundSlider.SetValueWithoutNotify(progress.SoundVolume);
            _refreshing = false;
            RefreshLabels();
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
