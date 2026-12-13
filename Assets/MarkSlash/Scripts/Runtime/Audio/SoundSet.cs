using System;
using System.Collections.Generic;
using UnityEngine;

namespace MarkSlash.Audio
{
    [CreateAssetMenu(menuName = "MarkSlash/Sound Set", fileName = "Sounds")]
    public class SoundSet : ScriptableObject
    {
        [Serializable]
        public struct SoundEntry
        {
            public SoundCue cue;
            public AudioClip clip;
            [Range(0f, 1f)] public float volume;
            [Tooltip("Optional, for graded cues (Combo, Armor Break, Star): one clip per step. A step past the end uses the last one.")]
            public AudioClip[] steps;
        }

        [Serializable]
        public struct MusicEntry
        {
            public MusicCue cue;
            public AudioClip clip;
            [Range(0f, 1f)] public float volume;
        }

        [SerializeField] List<SoundEntry> sounds = new List<SoundEntry>();
        [SerializeField] List<MusicEntry> music = new List<MusicEntry>();

        public AudioClip Get(SoundCue cue, out float volume) => Get(cue, 0, out volume);

        // The clip of a step when the cue has steps, its single clip otherwise.
        public AudioClip Get(SoundCue cue, int step, out float volume)
        {
            foreach (var e in sounds)
            {
                if (e.cue != cue)
                    continue;
                var clip = e.clip;
                if (e.steps != null && e.steps.Length > 0)
                {
                    var stepped = e.steps[Mathf.Clamp(step, 0, e.steps.Length - 1)];
                    if (stepped != null)
                        clip = stepped;
                }
                if (clip == null)
                    continue;
                volume = e.volume;
                return clip;
            }
            volume = 0f;
            return null;
        }

        public AudioClip Get(MusicCue cue, out float volume)
        {
            foreach (var e in music)
            {
                if (e.cue == cue && e.clip != null)
                {
                    volume = e.volume;
                    return e.clip;
                }
            }
            volume = 0f;
            return null;
        }

        public void FillSlots()
        {
            foreach (SoundCue cue in Enum.GetValues(typeof(SoundCue)))
            {
                if (!sounds.Exists(e => e.cue == cue))
                    sounds.Add(new SoundEntry { cue = cue, volume = 1f });
            }
            foreach (MusicCue cue in Enum.GetValues(typeof(MusicCue)))
            {
                if (cue != MusicCue.None && !music.Exists(e => e.cue == cue))
                    music.Add(new MusicEntry { cue = cue, volume = 1f });
            }
        }

        public void Set(SoundCue cue, AudioClip clip, float volume = 1f)
        {
            sounds.RemoveAll(e => e.cue == cue);
            sounds.Add(new SoundEntry { cue = cue, clip = clip, volume = volume });
        }

        // A graded cue: the first step is also its single clip.
        public void SetSteps(SoundCue cue, AudioClip[] steps, float volume = 1f)
        {
            sounds.RemoveAll(e => e.cue == cue);
            sounds.Add(new SoundEntry { cue = cue, clip = steps != null && steps.Length > 0 ? steps[0] : null, volume = volume, steps = steps });
        }

        public void Set(MusicCue cue, AudioClip clip, float volume = 1f)
        {
            music.RemoveAll(e => e.cue == cue);
            music.Add(new MusicEntry { cue = cue, clip = clip, volume = volume });
        }
    }
}
