using System.Collections.Generic;
using UnityEngine;

namespace MarkSlash.Stages
{
    [CreateAssetMenu(menuName = "MarkSlash/Stage Database", fileName = "StageDatabase")]
    public class StageDatabase : ScriptableObject
    {
        [SerializeField] List<StageData> stages = new List<StageData>();

        public int Count => stages.Count;

        // Stage numbers start at 1.
        public StageData Get(int stageNumber)
        {
            int index = stageNumber - 1;
            return index >= 0 && index < stages.Count ? stages[index] : null;
        }

        public bool Has(int stageNumber) => Get(stageNumber) != null;

        public void SetStages(IEnumerable<StageData> entries)
        {
            stages = new List<StageData>(entries);
        }

        // Symbols that appear in this stage for the first time, in order of first spawn.
        public List<SymbolId> NewSymbolsIn(int stageNumber)
        {
            var seen = new HashSet<SymbolId>();
            for (int n = 1; n < stageNumber; n++)
            {
                var previous = Get(n);
                if (previous != null)
                    seen.UnionWith(previous.UsedSymbols());
            }

            var result = new List<SymbolId>();
            var stage = Get(stageNumber);
            if (stage == null)
                return result;

            foreach (var s in stage.Spawns)
            {
                if (seen.Add(s.symbol))
                    result.Add(s.symbol);
            }
            return result;
        }
    }
}
