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

        public AudioClip Get(SoundCue cue, out float volume)
        {
            foreach (var e in sounds)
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

        public void Set(MusicCue cue, AudioClip clip, float volume = 1f)
        {
            music.RemoveAll(e => e.cue == cue);
            music.Add(new MusicEntry { cue = cue, clip = clip, volume = volume });
        }
    }
}
