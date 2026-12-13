using System;
using MarkSlash.Flow;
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
        [Tooltip("Plays looping effects such as the hiss while drawing. Made at start when empty.")]
        [SerializeField] AudioSource loopSource;
        [Tooltip("Every Button below these roots plays the Button cue when clicked (or its ButtonSound cue).")]
        [SerializeField] GameObject[] buttonRoots;

        public event Action<SoundCue, AudioClip> SoundPlayed;
        public event Action<MusicCue, AudioClip> MusicStarted;
        public event Action<SoundCue, AudioClip, bool> LoopChanged;

        public SoundSet Sounds
        {
            get => sounds;
            set => sounds = value;
        }

        public MusicCue CurrentMusic { get; private set; }
        public SoundCue? CurrentLoop { get; private set; }
        public AudioSource EffectSource => effectSource;
        public AudioSource MusicSource => musicSource;
        public AudioSource LoopSource => loopSource;

        float _musicClipVolume = 1f;
        float _loopClipVolume = 1f;

        static AudioSource s_persistentSource;

        // Buttons often load another scene, which would cut off a sound played from this one.
        public static AudioSource ButtonSource
        {
            get
            {
                if (s_persistentSource == null)
                {
                    var go = new GameObject("Button Sound");
                    DontDestroyOnLoad(go);
                    s_persistentSource = go.AddComponent<AudioSource>();
                    s_persistentSource.playOnAwake = false;
                }
                return s_persistentSource;
            }
        }

        // Cues that may outlive the scene they were played in.
        static bool Persists(SoundCue cue) => cue == SoundCue.Button || cue == SoundCue.UiBack || cue == SoundCue.Transition;

        void Awake()
        {
            if (loopSource == null)
            {
                loopSource = gameObject.AddComponent<AudioSource>();
                loopSource.playOnAwake = false;
                loopSource.loop = true;
            }
        }

        void OnEnable() => SceneFlow.Leaving += OnLeaving;

        void OnDisable() => SceneFlow.Leaving -= OnLeaving;

        void OnLeaving() => Play(SoundCue.Transition);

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
            {
                var marker = button.GetComponent<ButtonSound>();
                var cue = marker != null ? marker.Cue : SoundCue.Button;
                button.onClick.AddListener(() => Play(cue));
            }
        }

        public void Play(SoundCue cue) => Play(cue, 0);

        public void Play(SoundCue cue, int step)
        {
            float volume = 0f;
            var clip = sounds != null ? sounds.Get(cue, step, out volume) : null;
            if (clip == null)
                return;
            if (Persists(cue))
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

        // Starts or stops a looping cue. Asking for the state it is already in does nothing.
        public void SetLoop(SoundCue cue, bool on)
        {
            if (loopSource == null)
                return;
            if (on)
            {
                if (CurrentLoop == cue && loopSource.isPlaying)
                    return;
                var clip = sounds != null ? sounds.Get(cue, 0, out _loopClipVolume) : null;
                if (clip == null)
                    return;
                CurrentLoop = cue;
                loopSource.clip = clip;
                loopSource.loop = true;
                ApplyVolumes();
                loopSource.Play();
                LoopChanged?.Invoke(cue, clip, true);
            }
            else if (CurrentLoop == cue)
            {
                var clip = loopSource.clip;
                CurrentLoop = null;
                loopSource.Stop();
                LoopChanged?.Invoke(cue, clip, false);
            }
        }

        public void PlayMusic(MusicCue cue)
        {
            float clipVolume = 1f;
            var clip = sounds != null && cue != MusicCue.None ? sounds.Get(cue, out clipVolume) : null;
            // The same piece keeps playing on (a retry does not restart it).
            if (cue == CurrentMusic && musicSource != null && musicSource.isPlaying && musicSource.clip == clip)
                return;
            CurrentMusic = cue;
            _musicClipVolume = clipVolume;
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
            if (musicSource != null)
            {
                if (paused)
                    musicSource.Pause();
                else
                    musicSource.UnPause();
            }
            if (paused && CurrentLoop.HasValue)
                SetLoop(CurrentLoop.Value, false);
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
            if (loopSource != null)
                loopSource.volume = progress.SoundVolume * _loopClipVolume;
            if (musicSource != null)
                musicSource.volume = progress.MusicVolume * _musicClipVolume;
            if (s_persistentSource != null)
                s_persistentSource.volume = progress.SoundVolume;
        }
    }
}
