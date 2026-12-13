using System.Collections.Generic;
using UnityEngine;

namespace MarkSlash.Stages
{
    [CreateAssetMenu(menuName = "MarkSlash/Stage Data", fileName = "Stage")]
    public class StageData : ScriptableObject
    {
        [SerializeField] List<SpawnEntry> spawns = new List<SpawnEntry>();

        public IReadOnlyList<SpawnEntry> Spawns => spawns;

        public float Duration
        {
            get
            {
                float max = 0f;
                foreach (var s in spawns)
                    max = Mathf.Max(max, s.time);
                return max;
            }
        }

        public void SetSpawns(IEnumerable<SpawnEntry> entries)
        {
            spawns = new List<SpawnEntry>(entries);
            spawns.Sort((a, b) => a.time.CompareTo(b.time));
        }

        public HashSet<SymbolId> UsedSymbols()
        {
            var set = new HashSet<SymbolId>();
            foreach (var s in spawns)
                set.Add(s.symbol);
            return set;
        }

        void OnValidate()
        {
            spawns.Sort((a, b) => a.time.CompareTo(b.time));
        }
    }
}
