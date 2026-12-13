using System;
using MarkSlash.Progress;
using UnityEngine;
using UnityEngine.UI;

namespace MarkSlash.Audio
{
    public class SoundPlayer : MonoBehaviour
    {
        [SerializeField] SoundSet sounds;
        [SerializeField] AudioSource effectSource;
        [SerializeField] AudioSource musicSource;
        [Tooltip("Every Button below these roots plays the Button cue when clicked.")]
        [SerializeField] GameObject[] buttonRoots;

        public event Action<SoundCue, AudioClip> SoundPlayed;
        public event Action<MusicCue, AudioClip> MusicStarted;

        public SoundSet Sounds
        {
            get => sounds;
            set => sounds = value;
        }

        public MusicCue CurrentMusic { get; private set; }

        float _musicClipVolume = 1f;

        static AudioSource s_buttonSource;

        // Buttons often load another scene, which would cut off a sound played from this one.
        public static AudioSource ButtonSource
        {
            get
            {
                if (s_buttonSource == null)
                {
                    var go = new GameObject("Button Sound");
                    DontDestroyOnLoad(go);
                    s_buttonSource = go.AddComponent<AudioSource>();
                    s_buttonSource.playOnAwake = false;
                }
                return s_buttonSource;
            }
        }

        void Start()
        {
            ApplyVolumes();
            if (buttonRoots == null)
                return;
            foreach (var root in buttonRoots)
                HookButtons(root);
        }

        public void HookButtons(GameObject root)
        {
            if (root == null)
                return;
            foreach (var button in root.GetComponentsInChildren<Button>(true))
                button.onClick.AddListener(() => Play(SoundCue.Button));
        }

        public void Play(SoundCue cue)
        {
            float volume = 0f;
            var clip = sounds != null ? sounds.Get(cue, out volume) : null;
            if (clip == null)
                return;
            if (cue == SoundCue.Button)
            {
                var source = ButtonSource;
                source.volume = PlayerProgress.Current.SoundVolume;
                source.PlayOneShot(clip, volume);
            }
            else if (effectSource != null)
            {
                effectSource.PlayOneShot(clip, volume);
            }
            SoundPlayed?.Invoke(cue, clip);
        }

        public void PlayMusic(MusicCue cue)
        {
            if (cue == CurrentMusic && musicSource != null && musicSource.isPlaying)
                return;
            CurrentMusic = cue;
            _musicClipVolume = 1f;
            var clip = sounds != null && cue != MusicCue.None ? sounds.Get(cue, out _musicClipVolume) : null;
            if (musicSource == null)
                return;
            if (clip == null)
            {
                musicSource.Stop();
                musicSource.clip = null;
                return;
            }
            musicSource.clip = clip;
            musicSource.loop = true;
            ApplyVolumes();
            musicSource.Play();
            MusicStarted?.Invoke(cue, clip);
        }

        public void PauseMusic(bool paused)
        {
            if (musicSource == null)
                return;
            if (paused)
                musicSource.Pause();
            else
                musicSource.UnPause();
        }

        public void StopMusic()
        {
            CurrentMusic = MusicCue.None;
            if (musicSource != null)
                musicSource.Stop();
        }

        public void ApplyVolumes()
        {
            var progress = PlayerProgress.Current;
            if (effectSource != null)
                effectSource.volume = progress.SoundVolume;
            if (musicSource != null)
                musicSource.volume = progress.MusicVolume * _musicClipVolume;
        }
    }
}
