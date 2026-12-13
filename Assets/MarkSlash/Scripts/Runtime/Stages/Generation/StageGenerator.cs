using System;
using System.Collections.Generic;

namespace MarkSlash.Stages
{
    public static class StageGenerator
    {
        const float StartDelay = 1.5f;
        const int IntroSolos = 3;
        const int ReseedAttempts = 4;
        const int MaxAttempts = 40;
        const int WideningAttempts = 16;
        const float WideningFactor = 1.25f;
        const float SharedSymbolChance = 0.35f;
        const float RecentWeight = 2.5f;
        const float BossPreWaveShare = 0.4f;
        const float BossAngleClearance = 40f;
        const float MinSpeed = 0.4f;
        const float FastestChecked = 0.7f;
        const float MinSpawnTime = 0.5f;
        const float FairSpeedMargin = 0.2f;
        const float BurstTightness = 0.75f;
        const float MinAngleGap = 40f;
        const int RememberedAngles = 3;

        // Builds a stage and checks it against the generator's target player and every faster
        // player down to FastestChecked. If any of them would take damage, the stage is rebuilt
        // with another seed, then with wider spacing. Only a stage that passed is ever returned.
        // The reference player must also clear it on a 20:9 screen.
        public static StageContent Generate(DifficultyParams p) => Generate(p, Arena.Reference, PlayerModel.GeneratorTarget, out _);

        public static bool IsFair(StageContent content, Arena arena, PlayerModel target)
        {
            if (!StageSimulator.Simulate(content, target, arena).Flawless)
                return false;
            // On a tall screen enemies show up earlier, which can change the order a player
            // takes them in; the stage must still be clean there.
            var tall = arena;
            tall.halfHeight = MathF.Max(arena.halfHeight, arena.halfWidth * 20f / 9f);
            if (!StageSimulator.Simulate(content.FitTo(arena, tall), PlayerModel.Reference, tall).Flawless)
                return false;
            for (float stroke = FastestChecked; stroke < target.strokeTime; stroke += 0.1f)
            {
                if (!StageSimulator.Simulate(content, new PlayerModel(stroke, target.reactionTime), arena).Flawless)
                    return false;
            }
            return true;
        }

        public static StageContent Generate(DifficultyParams p, Arena arena, PlayerModel target, out int attempts)
        {
            for (int attempt = 0; attempt < MaxAttempts; attempt++)
            {
                if (TryBuild(p, attempt, Stretch(attempt), false, arena, target, out var content))
                {
                    attempts = attempt + 1;
                    return content;
                }
            }

            // Still unfair: keep widening the spacing, then send the enemies one at a time.
            float stretch = Stretch(MaxAttempts - 1);
            for (int widen = 0; widen < WideningAttempts; widen++)
            {
                stretch *= WideningFactor;
                bool solo = widen >= WideningAttempts / 2;
                if (TryBuild(p, MaxAttempts + widen, stretch, solo, arena, target, out var content))
                {
                    attempts = MaxAttempts + widen + 1;
                    return content;
                }
            }
            throw new InvalidOperationException($"No fair layout found for stage {p.stage}");
        }

        static float Stretch(int attempt) => 1f + 0.08f * Math.Max(0, attempt - ReseedAttempts + 1);

        static bool TryBuild(DifficultyParams p, int attempt, float stretch, bool solo, Arena arena, PlayerModel target, out StageContent content)
        {
            content = Build(p, StageRandom.ForStage(p.stage, attempt), stretch, arena, target, solo);
            return IsFair(content, arena, target);
        }

        public static StageContent Build(DifficultyParams p, StageRandom rng, float stretch, Arena arena, PlayerModel target, bool solo = false)
        {
            var spawns = new List<SpawnEntry>();
            int total = p.boss ? Math.Max(3, (int)MathF.Round(p.enemyCount * BossPreWaveShare)) : p.enemyCount;
            int introLeft = p.newSymbols.Length > 0 ? IntroSolos * p.newSymbols.Length : 0;
            int introIndex = 0;
            float gap = p.groupInterval * stretch;
            var design = new PlayerModel(MathF.Max(p.strokeBudget, target.strokeTime), target.reactionTime);
            float burstGap = MathF.Max(gap * BurstTightness, design.strokeTime * 1.05f);
            float spawnDistance = arena.SpawnDistance;
            float cursor = StartDelay + spawnDistance / p.speed;
            var recentAngles = new List<float>();
            int made = 0;

            // Enemies are placed by when they reach the hero, so differences in speed never
            // pile arrivals up. A group with one shared symbol arrives together and falls to
            // one stroke; other groups arrive one after another.
            while (made < total)
            {
                int size = introLeft > 0 || solo ? 1 : 1 + rng.Range(0, p.maxGroupSize);
                size = Math.Min(size, total - made);
                bool shared = size > 1 && rng.Chance(SharedSymbolChance);
                var sharedSymbol = PickSymbol(p, rng, null);
                float baseAngle = PickAngle(rng, recentAngles);
                float arrival = cursor;
                int previousStrokes = 0;

                for (int k = 0; k < size; k++)
                {
                    SymbolId[] symbols;
                    if (introLeft > 0)
                    {
                        symbols = new[] { p.newSymbols[introIndex % p.newSymbols.Length] };
                        introIndex++;
                        introLeft--;
                    }
                    else if (p.maxSymbolsPerEnemy >= 2 && rng.Chance(p.multiSymbolRatio))
                    {
                        symbols = PickSequence(p, rng, rng.Range(2, p.maxSymbolsPerEnemy + 1));
                    }
                    else
                    {
                        symbols = new[] { shared ? sharedSymbol : PickSymbol(p, rng, null) };
                    }

                    bool together = shared && symbols.Length == 1 && previousStrokes <= 1;
                    if (k > 0 && !together)
                        arrival += previousStrokes * burstGap;

                    float angle = shared ? baseAngle + k * 360f / size : (k == 0 ? baseAngle : PickAngle(rng, recentAngles));
                    angle = Wrap(angle);
                    Remember(recentAngles, angle);
                    float speed = FairSpeed(p.speed * (1f + rng.Range(-p.speedJitter, p.speedJitter)), angle, symbols.Length, arena, design);
                    speed = Round(speed, 100f);
                    spawns.Add(new SpawnEntry(arrival - spawnDistance / speed, symbols, Round(angle, 10f), speed));
                    previousStrokes = together && k > 0 ? Math.Max(previousStrokes, 1) : symbols.Length;
                }

                made += size;
                cursor = arrival + previousStrokes * gap * rng.Range(0.85f, 1.15f);
            }

            // Shift everything so the first enemy appears at MinSpawnTime; arrivals keep their spacing.
            float earliest = float.MaxValue;
            foreach (var s in spawns)
                earliest = MathF.Min(earliest, s.time);
            float shift = MinSpawnTime - earliest;
            for (int i = 0; i < spawns.Count; i++)
            {
                var s = spawns[i];
                s.time = Round(s.time + shift, 100f);
                spawns[i] = s;
            }

            var boss = new BossData();
            if (p.boss)
                boss = BuildBoss(p, rng, stretch, cursor - spawnDistance / p.speed + 1f + shift, arena, target);

            return new StageContent(spawns, boss);
        }

        static BossData BuildBoss(DifficultyParams p, StageRandom rng, float stretch, float appearTime, Arena arena, PlayerModel target)
        {
            var design = new PlayerModel(MathF.Max(p.strokeBudget, target.strokeTime), target.reactionTime);
            var boss = new BossData
            {
                enabled = true,
                appearTime = Round(appearTime, 100f),
                angle = 0f,
                speed = Round(p.bossSpeed, 100f),
                knockback = 1f,
                summonCycle = Round(p.summonCycle * stretch, 100f),
            };

            SymbolId? previous = null;
            for (int i = 0; i < p.bossHp; i++)
            {
                var symbol = PickSymbol(p, rng, previous);
                boss.symbols.Add(symbol);
                previous = symbol;
            }

            float first = 2.5f;
            float step = (boss.summonCycle - first) / Math.Max(1, p.summonCount);
            for (int i = 0; i < p.summonCount; i++)
            {
                float angle = boss.angle + BossAngleClearance + rng.Range(0f, 360f - 2f * BossAngleClearance);
                SymbolId[] symbols = p.maxSymbolsPerEnemy >= 2 && rng.Chance(p.multiSymbolRatio * 0.6f)
                    ? PickSequence(p, rng, 2)
                    : new[] { PickSymbol(p, rng, null) };
                float speed = FairSpeed(p.speed * 0.9f * (1f + rng.Range(-p.speedJitter, p.speedJitter)), angle, symbols.Length, arena, design);
                boss.summons.Add(new SpawnEntry(Round(first + step * i, 100f), symbols, Round(Wrap(angle), 10f), Round(speed, 100f)));
            }
            return boss;
        }

        // Slows an enemy down so that it stays on screen long enough for all of its strokes, plus
        // one stroke the player may already be in the middle of when it appears.
        static float FairSpeed(float speed, float angle, int symbolCount, Arena arena, PlayerModel target)
        {
            float onScreen = arena.EdgeDistance(angle) - arena.EnemyContactDistance;
            float needed = (symbolCount + 1) * target.strokeTime + target.reactionTime + FairSpeedMargin;
            return MathF.Max(MinSpeed, MathF.Min(speed, onScreen / needed));
        }

        static float PickAngle(StageRandom rng, List<float> recent)
        {
            float angle = 0f;
            for (int i = 0; i < 12; i++)
            {
                angle = rng.Range(0f, 360f);
                bool clear = true;
                foreach (float other in recent)
                {
                    if (AngleGap(angle, other) < MinAngleGap)
                    {
                        clear = false;
                        break;
                    }
                }
                if (clear)
                    break;
            }
            return angle;
        }

        static void Remember(List<float> recent, float angle)
        {
            recent.Add(angle);
            if (recent.Count > RememberedAngles)
                recent.RemoveAt(0);
        }

        static float AngleGap(float a, float b)
        {
            float d = MathF.Abs(Wrap(a) - Wrap(b));
            return MathF.Min(d, 360f - d);
        }

        static SymbolId[] PickSequence(DifficultyParams p, StageRandom rng, int length)
        {
            var result = new SymbolId[length];
            SymbolId? previous = null;
            for (int i = 0; i < length; i++)
            {
                result[i] = PickSymbol(p, rng, previous);
                previous = result[i];
            }
            return result;
        }

        static SymbolId PickSymbol(DifficultyParams p, StageRandom rng, SymbolId? avoid)
        {
            float total = 0f;
            foreach (var s in p.symbols)
                total += Weight(p, s, avoid);
            if (total <= 0f)
                return p.symbols[0];

            float pick = rng.Value() * total;
            foreach (var s in p.symbols)
            {
                pick -= Weight(p, s, avoid);
                if (pick < 0f)
                    return s;
            }
            for (int i = p.symbols.Length - 1; i >= 0; i--)
            {
                if (Weight(p, p.symbols[i], avoid) > 0f)
                    return p.symbols[i];
            }
            return p.symbols[0];
        }

        static float Weight(DifficultyParams p, SymbolId symbol, SymbolId? avoid)
        {
            if (avoid.HasValue && avoid.Value == symbol && p.symbols.Length > 1)
                return 0f;
            return Array.IndexOf(p.recentSymbols, symbol) >= 0 ? RecentWeight : 1f;
        }

        static float Wrap(float angle)
        {
            angle %= 360f;
            return angle < 0f ? angle + 360f : angle;
        }

        static float Round(float value, float scale) => MathF.Round(value * scale) / scale;
    }
}
