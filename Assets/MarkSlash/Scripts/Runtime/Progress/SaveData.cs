using System;
using System.Collections.Generic;
using MarkSlash.Scoring;
using UnityEngine;

namespace MarkSlash.Progress
{
    [Serializable]
    public class StageRecord
    {
        public int stage;
        public int stars;
        public int bestScore;
    }

    // Everything kept between launches. Bump CurrentVersion when the layout changes.
    [Serializable]
    public class SaveData
    {
        public const int CurrentVersion = 1;
        public const float DefaultMusicVolume = 0.8f;
        public const float DefaultSoundVolume = 1f;
        public static readonly string[] KnownIntros = { "Armored", "Tutorial" };

        public int version = CurrentVersion;
        public List<StageRecord> stages = new List<StageRecord>();
        public List<string> tutorialsSeen = new List<string>();
        // Explanations of things other than symbols (such as armored enemies) already shown.
        // Added after version 1 without changing the layout of the rest; missing reads as none.
        public List<string> introsSeen = new List<string>();
        public int maxReachedStage = 1;
        public float musicVolume = DefaultMusicVolume;
        public float soundVolume = DefaultSoundVolume;
        public bool recognitionLog;
        // Calmer effects: no screen shake or flashes. Added after version 1; missing reads as off.
        public bool reduceEffects;

        public void Sanitize()
        {
            var merged = new Dictionary<int, StageRecord>();
            if (stages != null)
            {
                foreach (var r in stages)
                {
                    if (r == null || r.stage < 1)
                        continue;
                    int stars = Mathf.Clamp(r.stars, 1, StarRating.MaxStars);
                    int score = Mathf.Max(0, r.bestScore);
                    if (merged.TryGetValue(r.stage, out var existing))
                    {
                        existing.stars = Mathf.Max(existing.stars, stars);
                        existing.bestScore = Mathf.Max(existing.bestScore, score);
                    }
                    else
                    {
                        merged[r.stage] = new StageRecord { stage = r.stage, stars = stars, bestScore = score };
                    }
                }
            }
            stages = new List<StageRecord>(merged.Values);
            stages.Sort((a, b) => a.stage.CompareTo(b.stage));

            var known = new List<string>();
            if (tutorialsSeen != null)
            {
                foreach (var name in tutorialsSeen)
                {
                    if (Enum.TryParse(name, out SymbolId symbol) && Enum.IsDefined(typeof(SymbolId), symbol) && !known.Contains(symbol.ToString()))
                        known.Add(symbol.ToString());
                }
            }
            tutorialsSeen = known;

            var intros = new List<string>();
            if (introsSeen != null)
            {
                foreach (var name in introsSeen)
                {
                    if (Array.IndexOf(KnownIntros, name) >= 0 && !intros.Contains(name))
                        intros.Add(name);
                }
            }
            introsSeen = intros;

            int highest = stages.Count > 0 ? stages[stages.Count - 1].stage : 0;
            maxReachedStage = Mathf.Clamp(maxReachedStage, 1, highest + 1);
            musicVolume = Volume(musicVolume, DefaultMusicVolume);
            soundVolume = Volume(soundVolume, DefaultSoundVolume);
            version = CurrentVersion;
        }

        static float Volume(float value, float fallback) => float.IsNaN(value) || float.IsInfinity(value) ? fallback : Mathf.Clamp01(value);
    }
}
