using System.Collections.Generic;
using UnityEngine;

namespace MarkSlash.Stages
{
    [CreateAssetMenu(menuName = "MarkSlash/Stage Data", fileName = "Stage")]
    public class StageData : ScriptableObject
    {
        [Tooltip("The stage generator never overwrites a stage with this on. It is turned on automatically when a generated stage is edited by hand.")]
        [SerializeField] bool handTuned;
        [SerializeField, HideInInspector] string generatedFingerprint;
        [SerializeField] List<SpawnEntry> spawns = new List<SpawnEntry>();
        [SerializeField] BossData boss = new BossData();

        public IReadOnlyList<SpawnEntry> Spawns => spawns;
        public BossData Boss => boss;
        public bool HasBoss => boss != null && boss.IsActive;

        public bool HandTuned
        {
            get => handTuned;
            set => handTuned = value;
        }

        public string GeneratedFingerprint
        {
            get => generatedFingerprint;
            set => generatedFingerprint = value;
        }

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
            StageContent.SortByTime(spawns);
        }

        public void SetBoss(BossData data)
        {
            boss = data != null ? data.Clone() : new BossData();
        }

        public void SetContent(StageContent content)
        {
            SetSpawns(content.Spawns);
            SetBoss(content.Boss);
        }

        public StageContent ToContent() => new StageContent(spawns, boss);

        public HashSet<SymbolId> UsedSymbols() => ToContent().UsedSymbols();

        void OnValidate()
        {
            StageContent.SortByTime(spawns);
        }
    }
}
