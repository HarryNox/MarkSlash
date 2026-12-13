using System;
using System.Collections.Generic;
using UnityEngine;

namespace MarkSlash.Effects
{
    public enum EffectCue
    {
        EnemyDefeat,
        SymbolClear,
        BossHit,
        BossDefeat,
        Damage,
        StageClear,
        ArmorBreak,
    }

    [CreateAssetMenu(menuName = "MarkSlash/Effect Set", fileName = "Effects")]
    public class EffectSet : ScriptableObject
    {
        [Serializable]
        public struct Entry
        {
            public EffectCue cue;
            public GameObject prefab;
            [Tooltip("Seconds before the spawned object is destroyed.")]
            public float lifetime;
        }

        [SerializeField] List<Entry> entries = new List<Entry>();

        public GameObject Get(EffectCue cue, out float lifetime)
        {
            foreach (var e in entries)
            {
                if (e.cue == cue && e.prefab != null)
                {
                    lifetime = e.lifetime > 0f ? e.lifetime : 2f;
                    return e.prefab;
                }
            }
            lifetime = 0f;
            return null;
        }

        public void FillSlots()
        {
            foreach (EffectCue cue in Enum.GetValues(typeof(EffectCue)))
            {
                if (!entries.Exists(e => e.cue == cue))
                    entries.Add(new Entry { cue = cue, lifetime = 2f });
            }
        }

        public void Set(EffectCue cue, GameObject prefab, float lifetime = 2f)
        {
            entries.RemoveAll(e => e.cue == cue);
            entries.Add(new Entry { cue = cue, prefab = prefab, lifetime = lifetime });
        }
    }
}
