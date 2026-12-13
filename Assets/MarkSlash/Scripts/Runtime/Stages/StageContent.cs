using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace MarkSlash.Stages
{
    // What a stage spawns, independent of where it is stored.
    public class StageContent
    {
        public List<SpawnEntry> Spawns { get; }
        public BossData Boss { get; }

        public StageContent(IEnumerable<SpawnEntry> spawns, BossData boss)
        {
            Spawns = new List<SpawnEntry>(spawns);
            SortByTime(Spawns);
            Boss = boss != null ? boss.Clone() : new BossData();
            SortByTime(Boss.summons);
        }

        public bool HasBoss => Boss.IsActive;

        // Stages are laid out for the designed view. A taller view starts enemies farther out, so
        // each one is sent earlier by the extra distance over its speed and still arrives on the
        // designed beat. The boss walks in from farther too and is sent earlier the same way, or
        // earlier still so that no summon is due before it appears. Anything that would now start
        // before the stage does pushes the whole stage back instead.
        public StageContent FitTo(Arena designed, Arena actual)
        {
            float extra = actual.SpawnDistance - designed.SpawnDistance;
            if (MathF.Abs(extra) < 1e-4f)
                return this;

            float earliest = 0f;
            var spawns = new List<SpawnEntry>(Spawns.Count);
            foreach (var s in Spawns)
            {
                var e = s;
                e.time -= Lead(extra, s.speed);
                earliest = MathF.Min(earliest, e.time);
                spawns.Add(e);
            }

            var boss = Boss.Clone();
            if (HasBoss)
            {
                float bossExtra = actual.BossSpawnDistance - designed.BossSpawnDistance;
                float lead = Lead(bossExtra, MathF.Max(boss.speed, actual.bossEntrySpeed));
                foreach (var s in boss.summons)
                    lead = MathF.Max(lead, Lead(extra, s.speed) - s.time);
                boss.appearTime -= lead;
                for (int i = 0; i < boss.summons.Count; i++)
                {
                    var s = boss.summons[i];
                    s.time += lead - Lead(extra, s.speed);
                    boss.summons[i] = s;
                }
                earliest = MathF.Min(earliest, boss.appearTime);
            }

            if (earliest < 0f)
            {
                for (int i = 0; i < spawns.Count; i++)
                {
                    var s = spawns[i];
                    s.time -= earliest;
                    spawns[i] = s;
                }
                boss.appearTime -= earliest;
            }
            return new StageContent(spawns, boss);
        }

        static float Lead(float distance, float speed) => speed > 0f ? distance / speed : 0f;

        // Seconds from the start of play until the first enemy shows on screen.
        public const float LeadIn = 1f;

        // Enemies start beyond the corners, so one coming in from the side at a low speed can stay
        // out of sight for many seconds while the screen shows nothing. The stage clock starts at
        // the returned time instead of 0 so that the first enemy shows LeadIn seconds into play;
        // enemies already due by then start as far along their way as they would be. Everything
        // keeps its spacing. The boss is never started part way in.
        public float StartTime(Arena arena)
        {
            float firstSight = float.MaxValue;
            foreach (var s in Spawns)
            {
                if (s.SymbolCount > 0)
                    firstSight = MathF.Min(firstSight, s.time + Hidden(arena.SpawnDistance, arena.EntryDistance(s.angle, arena.enemyRadius), s.speed));
            }
            if (HasBoss)
            {
                float entrySpeed = MathF.Max(Boss.speed, arena.bossEntrySpeed);
                firstSight = MathF.Min(firstSight, Boss.appearTime + Hidden(arena.BossSpawnDistance, arena.EntryDistance(Boss.angle, arena.bossRadius), entrySpeed));
            }
            if (firstSight == float.MaxValue)
                return 0f;

            float start = firstSight - LeadIn;
            if (HasBoss)
                start = MathF.Min(start, Boss.appearTime);
            return MathF.Max(0f, start);
        }

        static float Hidden(float from, float entry, float speed) => speed > 0f ? MathF.Max(0f, from - entry) / speed : 0f;

        // Stable, so entries with the same time keep their order.
        public static void SortByTime(List<SpawnEntry> entries)
        {
            for (int i = 1; i < entries.Count; i++)
            {
                var item = entries[i];
                int j = i - 1;
                while (j >= 0 && entries[j].time > item.time)
                {
                    entries[j + 1] = entries[j];
                    j--;
                }
                entries[j + 1] = item;
            }
        }

        public HashSet<SymbolId> UsedSymbols()
        {
            var set = new HashSet<SymbolId>();
            AddSymbols(set, Spawns);
            if (HasBoss)
            {
                set.UnionWith(Boss.symbols);
                AddSymbols(set, Boss.summons);
            }
            return set;
        }

        // Symbols in the order the player first meets them.
        public List<SymbolId> SymbolsInOrder()
        {
            var events = new List<(float time, SymbolId[] symbols)>();
            foreach (var s in Spawns)
                events.Add((s.time, s.symbols));
            if (HasBoss)
            {
                events.Add((Boss.appearTime, Boss.symbols.ToArray()));
                foreach (var s in Boss.summons)
                    events.Add((Boss.appearTime + s.time, s.symbols));
            }

            var order = new List<int>();
            for (int i = 0; i < events.Count; i++)
                order.Add(i);
            order.Sort((a, b) =>
            {
                int c = events[a].time.CompareTo(events[b].time);
                return c != 0 ? c : a.CompareTo(b);
            });

            var seen = new HashSet<SymbolId>();
            var result = new List<SymbolId>();
            foreach (int i in order)
            {
                if (events[i].symbols == null)
                    continue;
                foreach (var symbol in events[i].symbols)
                {
                    if (seen.Add(symbol))
                        result.Add(symbol);
                }
            }
            return result;
        }

        public string Fingerprint()
        {
            var sb = new StringBuilder();
            foreach (var s in Spawns)
                Append(sb, s);
            if (HasBoss)
            {
                sb.Append("boss;");
                AppendFloat(sb, Boss.appearTime);
                AppendFloat(sb, Boss.angle);
                AppendFloat(sb, Boss.speed);
                AppendFloat(sb, Boss.knockback);
                AppendFloat(sb, Boss.summonCycle);
                foreach (var symbol in Boss.symbols)
                    sb.Append((int)symbol).Append(',');
                sb.Append('|');
                foreach (var s in Boss.summons)
                    Append(sb, s);
            }

            ulong hash = 14695981039346656037UL;
            foreach (char c in sb.ToString())
            {
                hash ^= c;
                hash *= 1099511628211UL;
            }
            return hash.ToString("x16");
        }

        static void Append(StringBuilder sb, SpawnEntry s)
        {
            AppendFloat(sb, s.time);
            AppendFloat(sb, s.angle);
            AppendFloat(sb, s.speed);
            if (s.symbols != null)
            {
                foreach (var symbol in s.symbols)
                    sb.Append((int)symbol).Append(',');
            }
            sb.Append(';');
        }

        static void AppendFloat(StringBuilder sb, float value)
        {
            sb.Append(value.ToString("R", CultureInfo.InvariantCulture)).Append(',');
        }

        static void AddSymbols(HashSet<SymbolId> set, List<SpawnEntry> entries)
        {
            foreach (var s in entries)
            {
                if (s.symbols != null)
                    set.UnionWith(s.symbols);
            }
        }
    }
}
