using System;
using System.Collections.Generic;
using UnityEngine;

namespace MarkSlash.Stages
{
    [Serializable]
    public class BossData
    {
        public bool enabled;
        [Min(0f)] public float appearTime;
        [Range(0f, 360f)] public float angle;
        [Tooltip("Cleared in order, one per stroke. The count is the boss HP.")]
        public List<SymbolId> symbols = new List<SymbolId>();
        [Min(0.05f)] public float speed = 0.4f;
        [Tooltip("Distance the boss is pushed back each time a symbol is cleared.")]
        [Min(0f)] public float knockback = 1f;
        [Tooltip("Minions the boss calls. Times are relative to the start of each cycle; the first cycle starts when the boss appears.")]
        public List<SpawnEntry> summons = new List<SpawnEntry>();
        [Min(1f)] public float summonCycle = 6f;

        public int Hp => symbols.Count;
        public bool IsActive => enabled && symbols.Count > 0;

        public BossData Clone()
        {
            var copy = (BossData)MemberwiseClone();
            copy.symbols = new List<SymbolId>(symbols);
            copy.summons = new List<SpawnEntry>(summons);
            return copy;
        }
    }
}
