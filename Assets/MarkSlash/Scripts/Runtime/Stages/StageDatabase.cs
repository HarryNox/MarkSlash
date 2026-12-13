using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace MarkSlash.Stages
{
    [CreateAssetMenu(menuName = "MarkSlash/Stage Database", fileName = "StageDatabase")]
    public class StageDatabase : ScriptableObject
    {
        const int GeneratedCacheSize = 3;

        [SerializeField] List<StageData> stages = new List<StageData>();
        [Tooltip("Stages past the end of the list are generated from these settings, seeded by the stage number. Leave empty to end the game at the last stage.")]
        [SerializeField] DifficultySettings endless;

        readonly Dictionary<int, StageData> _generated = new Dictionary<int, StageData>();
        readonly List<int> _generatedOrder = new List<int>();
        readonly Dictionary<int, Task<StageContent>> _preparing = new Dictionary<int, Task<StageContent>>();
        readonly Dictionary<int, List<SymbolId>> _newSymbols = new Dictionary<int, List<SymbolId>>();
        readonly Dictionary<int, bool> _introducesArmored = new Dictionary<int, bool>();

        public int Count => stages.Count;
        public DifficultySettings Endless => endless;

        // Stage numbers start at 1.
        public StageData Get(int stageNumber)
        {
            if (stageNumber < 1)
                return null;
            if (stageNumber <= stages.Count)
                return stages[stageNumber - 1];
            return endless != null ? Generated(stageNumber) : null;
        }

        public bool Has(int stageNumber)
        {
            if (stageNumber < 1)
                return false;
            return stageNumber <= stages.Count ? stages[stageNumber - 1] != null : endless != null;
        }

        public bool IsGenerated(int stageNumber) => stageNumber > stages.Count && endless != null;

        public void SetStages(IEnumerable<StageData> entries)
        {
            stages = new List<StageData>(entries);
            ClearGenerated();
        }

        public void SetEndless(DifficultySettings settings)
        {
            endless = settings;
            ClearGenerated();
        }

        public void ClearGenerated()
        {
            foreach (var stage in _generated.Values)
            {
                if (stage != null)
                    DestroyStage(stage);
            }
            _generated.Clear();
            _generatedOrder.Clear();
            _preparing.Clear();
            _newSymbols.Clear();
            _introducesArmored.Clear();
        }

        // Starts building a generated stage on a worker thread, so that entering it later does
        // not stall the game. Call it while the player is looking at something else.
        public void Prepare(int stageNumber)
        {
            if (!IsGenerated(stageNumber) || _generated.ContainsKey(stageNumber) || _preparing.ContainsKey(stageNumber))
                return;
            var parameters = endless.Evaluate(stageNumber);
            _preparing[stageNumber] = Task.Run(() => StageGenerator.Generate(parameters));
        }

        public bool IsReady(int stageNumber) =>
            !IsGenerated(stageNumber) || _generated.ContainsKey(stageNumber) ||
            (_preparing.TryGetValue(stageNumber, out var task) && task.IsCompleted);

        StageData Generated(int stageNumber)
        {
            if (_generated.TryGetValue(stageNumber, out var cached) && cached != null)
                return cached;

            var stage = CreateInstance<StageData>();
            stage.name = $"Stage{stageNumber}";
            stage.hideFlags = HideFlags.DontSave;
            stage.SetContent(TakePrepared(stageNumber) ?? StageGenerator.Generate(endless.Evaluate(stageNumber)));

            _generated[stageNumber] = stage;
            _generatedOrder.Add(stageNumber);
            while (_generatedOrder.Count > GeneratedCacheSize)
            {
                int oldest = _generatedOrder[0];
                _generatedOrder.RemoveAt(0);
                if (_generated.TryGetValue(oldest, out var old))
                {
                    _generated.Remove(oldest);
                    if (old != null)
                        DestroyStage(old);
                }
            }
            return stage;
        }

        StageContent TakePrepared(int stageNumber)
        {
            if (!_preparing.TryGetValue(stageNumber, out var task))
                return null;
            _preparing.Remove(stageNumber);
            try
            {
                return task.Result;
            }
            catch (System.AggregateException e)
            {
                Debug.LogWarning($"Preparing stage {stageNumber} failed: {e.InnerException?.Message}");
                return null;
            }
        }

        static void DestroyStage(StageData stage)
        {
            if (Application.isPlaying)
                Destroy(stage);
            else
                DestroyImmediate(stage);
        }

        // Symbols that appear in this stage for the first time, in the order the player meets them.
        public List<SymbolId> NewSymbolsIn(int stageNumber)
        {
            if (!_newSymbols.TryGetValue(stageNumber, out var symbols))
            {
                symbols = FindNewSymbols(stageNumber);
                _newSymbols[stageNumber] = symbols;
            }
            return new List<SymbolId>(symbols);
        }

        // True for the first stage with armored enemies, which explains them before play.
        public bool IntroducesArmored(int stageNumber)
        {
            if (!_introducesArmored.TryGetValue(stageNumber, out bool first))
            {
                first = FindIntroducesArmored(stageNumber);
                _introducesArmored[stageNumber] = first;
            }
            return first;
        }

        bool FindIntroducesArmored(int stageNumber)
        {
            var stage = Get(stageNumber);
            if (stage == null || !HasArmored(stage.ToContent()))
                return false;
            int listed = Mathf.Min(stageNumber - 1, stages.Count);
            for (int n = 1; n <= listed; n++)
            {
                if (stages[n - 1] != null && HasArmored(stages[n - 1].ToContent()))
                    return false;
            }
            // Generated stages have armored enemies once the settings bring them in.
            if (stageNumber - 1 > stages.Count && endless != null && endless.Evaluate(stageNumber - 1).armoredRatio > 0f)
                return false;
            return true;
        }

        static bool HasArmored(StageContent content)
        {
            foreach (var s in content.Spawns)
            {
                if (s.IsArmored)
                    return true;
            }
            return false;
        }

        List<SymbolId> FindNewSymbols(int stageNumber)
        {
            var result = new List<SymbolId>();
            var stage = Get(stageNumber);
            if (stage == null)
                return result;

            var seen = new HashSet<SymbolId>();
            int listed = Mathf.Min(stageNumber - 1, stages.Count);
            for (int n = 1; n <= listed; n++)
            {
                var previous = stages[n - 1];
                if (previous != null)
                    seen.UnionWith(previous.UsedSymbols());
            }
            // Generated stages only use symbols the settings have unlocked by then.
            if (stageNumber - 1 > stages.Count && endless != null)
                seen.UnionWith(endless.Evaluate(stageNumber - 1).symbols);

            foreach (var symbol in stage.ToContent().SymbolsInOrder())
            {
                if (seen.Add(symbol))
                    result.Add(symbol);
            }
            return result;
        }
    }
}
