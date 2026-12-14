using System;
using System.Collections.Generic;

namespace MarkSlash.Stages
{
    // A simulated player: one finished stroke every strokeTime seconds, only for enemies that have
    // been on screen for at least reactionTime, always on the target with the least slack. The
    // slow-down while drawing is not used, so a real player of the same speed has more room.
    [Serializable]
    public struct PlayerModel
    {
        public float strokeTime;
        public float reactionTime;

        public PlayerModel(float strokeTime, float reactionTime)
        {
            this.strokeTime = strokeTime;
            this.reactionTime = reactionTime;
        }

        // The pass mark for every stage: every stage must be cleared without damage by this player.
        // Strokes get faster with DifficultyModel.Pace; the reaction time does not.
        public static PlayerModel Reference => new PlayerModel(1.0f / DifficultyModel.Pace, 0.3f);

        // What the generator aims for, slower than Reference to leave headroom.
        public static PlayerModel GeneratorTarget => new PlayerModel(1.15f / DifficultyModel.Pace, 0.3f);

        public override string ToString() => $"{strokeTime:0.00}s/stroke, {reactionTime:0.00}s reaction";
    }

    public struct SimulationResult
    {
        public bool cleared;
        public int hits;
        public int strokes;
        public float duration;
        // Smallest time left before contact when a stroke cleared the most urgent target.
        public float minSlack;
        public int peakEnemies;
        // Stage time at which any part of a body first came on screen, or NaN if none did.
        public float firstSeen;

        public bool Flawless => cleared && hits == 0;

        public override string ToString() =>
            $"cleared {cleared}, hits {hits}, strokes {strokes}, duration {duration:0.0}s, min slack {minSlack:0.00}s, peak {peakEnemies}";
    }

    public static class StageSimulator
    {
        public const float TimeStep = 1f / 60f;
        public const float TimeLimit = 900f;

        class Body
        {
            public float angle;
            public float distance;
            public float speed;
            public float radius;
            public float visibleAt = -1f;
            public readonly List<SymbolId> symbols = new List<SymbolId>();
            public bool isBoss;
            public bool armored;
            public Approach approach;
        }

        // startTime is where the stage clock begins, as in the game (StageContent.StartTime);
        // enemies due before it start part way in.
        public static SimulationResult Simulate(StageContent stage, PlayerModel player, Arena arena, float startTime = 0f)
        {
            var result = new SimulationResult { minSlack = float.MaxValue, firstSeen = float.NaN };
            var bodies = new List<Body>();
            var spawns = stage.Spawns;
            var boss = stage.HasBoss ? stage.Boss : null;

            int hp = arena.maxHp;
            float invulnerableUntil = float.MinValue;
            int spawnIndex = 0;
            Body bossBody = null;
            bool bossDefeated = false;
            SummonSchedule summons = null;
            var due = new List<SpawnEntry>();

            Body target = null;
            SymbolId strokeSymbol = default;
            float strokeEnd = -1f;
            float t = startTime;

            while (t < TimeLimit)
            {
                t += TimeStep;

                while (spawnIndex < spawns.Count && spawns[spawnIndex].time <= t)
                {
                    AddEnemy(bodies, spawns[spawnIndex], arena, startTime - spawns[spawnIndex].time);
                    spawnIndex++;
                }

                if (boss != null && bossBody == null && !bossDefeated && t >= boss.appearTime)
                {
                    bossBody = new Body
                    {
                        angle = boss.angle,
                        distance = arena.BossSpawnDistance,
                        speed = boss.speed,
                        radius = arena.bossRadius,
                        isBoss = true,
                    };
                    bossBody.symbols.AddRange(boss.symbols);
                    bodies.Add(bossBody);
                    summons = new SummonSchedule(boss, boss.appearTime);
                }

                if (bossBody != null)
                {
                    due.Clear();
                    summons.TakeDue(t, due);
                    foreach (var summon in due)
                        AddEnemy(bodies, summon, arena, 0f);
                }

                foreach (var b in bodies)
                {
                    if (b.isBoss)
                    {
                        b.distance -= arena.BossSpeed(b.angle, b.distance, b.speed) * TimeStep;
                    }
                    else
                    {
                        b.approach.Advance(TimeStep);
                        b.distance = b.approach.Distance;
                    }
                    if (b.visibleAt < 0f && arena.IsVisible(b.angle, b.distance, 0f))
                        b.visibleAt = t;
                    if (float.IsNaN(result.firstSeen) && arena.IsVisible(b.angle, b.distance, b.radius))
                        result.firstSeen = t;
                }
                result.peakEnemies = Math.Max(result.peakEnemies, bodies.Count - (bossBody != null ? 1 : 0));

                bool damaged = false;
                for (int i = bodies.Count - 1; i >= 0; i--)
                {
                    var b = bodies[i];
                    if (b.distance > arena.heroRadius + b.radius)
                        continue;
                    if (b.isBoss)
                    {
                        b.distance = arena.BossHoldDistance(b.angle);
                    }
                    else
                    {
                        bodies.RemoveAt(i);
                        if (target == b)
                            target = null;
                    }
                    if (t >= invulnerableUntil && hp > 0)
                        damaged = true;
                }
                if (damaged)
                {
                    hp--;
                    result.hits++;
                    invulnerableUntil = t + arena.invulnerableDuration;
                    if (hp <= 0)
                        break;
                }

                if (strokeEnd >= 0f && t >= strokeEnd)
                {
                    result.strokes++;
                    if (target != null && bodies.Contains(target) && target.symbols.Count > 0 && target.symbols[0] == strokeSymbol)
                        result.minSlack = MathF.Min(result.minSlack, TimeToContact(target, arena));
                    for (int i = bodies.Count - 1; i >= 0; i--)
                    {
                        var b = bodies[i];
                        if (b.symbols[0] != strokeSymbol)
                            continue;
                        b.symbols.RemoveAt(0);
                        if (b.isBoss)
                            b.distance = MathF.Min(b.distance + boss.knockback, MathF.Max(b.distance, arena.BossHoldDistance(b.angle)));
                        else if (b.armored && b.symbols.Count > 0)
                        {
                            b.approach.Recoil(arena.armorKnockback, arena.armorStagger, arena.RecoilLimit(b.angle));
                            b.distance = b.approach.Distance;
                        }
                        if (b.symbols.Count == 0)
                        {
                            bodies.RemoveAt(i);
                            if (b.isBoss)
                                bossDefeated = true;
                        }
                    }
                    strokeEnd = -1f;
                    target = null;

                    if (bossDefeated)
                    {
                        result.cleared = true;
                        break;
                    }
                }

                if (boss == null && spawnIndex >= spawns.Count && bodies.Count == 0)
                {
                    result.cleared = true;
                    break;
                }

                if (strokeEnd < 0f)
                {
                    target = MostUrgent(bodies, t, player, arena);
                    if (target != null)
                    {
                        strokeSymbol = target.symbols[0];
                        strokeEnd = t + player.strokeTime;
                    }
                }
            }

            result.duration = t;
            if (result.minSlack == float.MaxValue)
                result.minSlack = 0f;
            return result;
        }

        static void AddEnemy(List<Body> bodies, SpawnEntry entry, Arena arena, float late)
        {
            if (entry.symbols == null || entry.symbols.Length == 0)
                return;
            var approach = Approach.Start(entry, arena.SpawnDistance);
            approach.Advance(MathF.Max(0f, late));
            var b = new Body
            {
                angle = entry.angle,
                distance = approach.Distance,
                speed = entry.speed,
                radius = arena.RadiusOf(entry.kind),
                armored = entry.IsArmored,
                approach = approach,
            };
            b.symbols.AddRange(entry.symbols);
            bodies.Add(b);
        }

        static float TimeToContact(Body b, Arena arena)
        {
            float contact = arena.heroRadius + b.radius;
            return b.isBoss ? (b.distance - contact) / b.speed : b.approach.TimeTo(contact);
        }

        // Least slack first: time left before contact minus the strokes still needed. A boss
        // is pushed back by every stroke, so it only ever needs one.
        static Body MostUrgent(List<Body> bodies, float t, PlayerModel player, Arena arena)
        {
            Body best = null;
            float bestSlack = float.MaxValue;
            foreach (var b in bodies)
            {
                if (b.visibleAt < 0f || t < b.visibleAt + player.reactionTime)
                    continue;
                int strokes = b.isBoss ? 1 : b.symbols.Count;
                float slack = TimeToContact(b, arena) - strokes * player.strokeTime;
                if (slack < bestSlack)
                {
                    bestSlack = slack;
                    best = b;
                }
            }
            return best;
        }

        // Slowest stroke time (with the given reaction time) that still clears without damage.
        public static float SlowestFlawlessStrokeTime(StageContent stage, float reactionTime, Arena arena, float min = 0.3f, float max = 4f)
        {
            if (!Simulate(stage, new PlayerModel(min, reactionTime), arena).Flawless)
                return 0f;
            float lo = min, hi = max;
            for (int i = 0; i < 14; i++)
            {
                float mid = (lo + hi) * 0.5f;
                if (Simulate(stage, new PlayerModel(mid, reactionTime), arena).Flawless)
                    lo = mid;
                else
                    hi = mid;
            }
            return lo;
        }
    }
}
