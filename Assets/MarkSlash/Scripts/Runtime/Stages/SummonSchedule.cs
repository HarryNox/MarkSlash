using System.Collections.Generic;

namespace MarkSlash.Stages
{
    // When each of a boss's summons is due. Every summon repeats on its own every summon cycle,
    // so the order of the list and times past the end of a cycle do not matter.
    public class SummonSchedule
    {
        readonly BossData _boss;
        readonly float _start;
        readonly int[] _calls;

        public SummonSchedule(BossData boss, float start)
        {
            _boss = boss;
            _start = start;
            _calls = new int[boss.summons.Count];
        }

        // Adds every summon due by the given time to the list.
        public void TakeDue(float time, List<SpawnEntry> due)
        {
            var summons = _boss.summons;
            for (int i = 0; i < summons.Count; i++)
            {
                while (_calls[i] >= 0 && DueAt(i) <= time)
                {
                    due.Add(summons[i]);
                    _calls[i] = _boss.summonCycle > 0f ? _calls[i] + 1 : -1;
                }
            }
        }

        float DueAt(int i) => _start + _boss.summons[i].time + _calls[i] * _boss.summonCycle;
    }
}
