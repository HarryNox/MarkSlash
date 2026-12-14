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
        const float FastestChecked = 0.7f / DifficultyModel.Pace;
        const float CheckedStep = 0.1f / DifficultyModel.Pace;
        const float MinSpawnTime = 0.5f;
        const float FairSpeedMargin = 0.2f;
        const float BurstTightness = 0.75f;
        const float MinAngleGap = 40f;
        const int RememberedAngles = 3;
        const int ArmoredIntro = 2;
        public const int ArmorLayers = 3;
        public const float ArmoredSpeed = 0.5f;
        const float WaveAngleJitter = 8f;
        const float WaveSpread = 0.35f;
        const float WaveBreather = 1.5f;
        const float NearArrival = 1.5f;
        const int AngleTries = 48;
        // Two enemies closer than this in angle must be at least an enemy apart along the way in
        // when the first one reaches the hero, so that neither hides the other.
        public const float OverlapAngle = 20f;
        public const float OverlapClearance = 0.1f;

        // Builds a stage and checks it against the generator's target player and every faster
        // player down to FastestChecked. If any of them would take damage, the stage is rebuilt
        // with another seed, then with wider spacing. Only a stage that passed is ever returned.
        // The reference player must also clear it on a 20:9 screen.
        public static StageContent Generate(DifficultyParams p) => Generate(p, Arena.Reference, PlayerModel.GeneratorTarget, out _);

        public static bool IsFair(StageContent content, Arena arena, PlayerModel target)
        {
            if (!IsClean(content, target, arena) || !IsClean(content, PlayerModel.Reference, arena))
                return false;
            // On a tall screen enemies show up earlier, which can change the order a player
            // takes them in; the stage must still be clean there.
            var tall = arena;
            tall.halfHeight = MathF.Max(arena.halfHeight, arena.halfWidth * 20f / 9f);
            if (!IsClean(content.FitTo(arena, tall), PlayerModel.Reference, tall))
                return false;
            for (float stroke = FastestChecked; stroke < target.strokeTime; stroke += CheckedStep)
            {
                if (!StageSimulator.Simulate(content, new PlayerModel(stroke, target.reactionTime), arena).Flawless)
                    return false;
            }
            return true;
        }

        // Clean from the very start, and from where the game starts the clock.
        static bool IsClean(StageContent content, PlayerModel player, Arena arena)
        {
            return StageSimulator.Simulate(content, player, arena).Flawless &&
                StageSimulator.Simulate(content, player, arena, content.StartTime(arena)).Flawless;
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
            return !HasOverlap(content, arena) && IsFair(content, arena, target);
        }

        // True if some enemy comes in so close behind another, at nearly the same angle, that the
        // two would overlap on screen.
        public static bool HasOverlap(StageContent content, Arena arena)
        {
            var spawns = content.Spawns;
            int n = spawns.Count;
            var arrivals = new float[n];
            for (int i = 0; i < n; i++)
                arrivals[i] = spawns[i].time + Approach.TravelTime(spawns[i], arena.SpawnDistance, 0f);
            for (int i = 0; i < n; i++)
            {
                for (int j = 0; j < n; j++)
                {
                    if (i == j || arrivals[j] < arrivals[i] || (arrivals[j] == arrivals[i] && j < i))
                        continue;
                    if (AngleGap(spawns[i].angle, spawns[j].angle) >= OverlapAngle)
                        continue;
                    // Where j is when i reaches the hero.
                    var later = Approach.Start(spawns[j], arena.SpawnDistance);
                    later.Advance(MathF.Max(0f, arrivals[i] - spawns[j].time));
                    float needed = arena.RadiusOf(spawns[i].kind) + arena.RadiusOf(spawns[j].kind) + OverlapClearance;
                    if (later.Distance < needed)
                        return true;
                }
            }
            return false;
        }

        public static StageContent Build(DifficultyParams p, StageRandom rng, float stretch, Arena arena, PlayerModel target, bool solo = false)
        {
            var layout = new Layout(p, rng, stretch, arena, target);
            int total = p.boss ? Math.Max(3, (int)MathF.Round(p.enemyCount * BossPreWaveShare)) : p.enemyCount;
            int introLeft = p.newSymbols.Length > 0 ? IntroSolos * p.newSymbols.Length : 0;
            int armoredIntroLeft = p.newArmored && !p.boss ? ArmoredIntro : 0;
            int introIndex = 0;
            int made = 0;

            // Enemies are placed by when they reach the hero, so differences in speed never
            // pile arrivals up. A group with one shared symbol arrives together and falls to
            // one stroke; other groups arrive one after another. A wave comes from all around at
            // once and is followed by a breather.
            while (made < total)
            {
                if (introLeft > 0)
                {
                    var symbol = p.newSymbols[introIndex % p.newSymbols.Length];
                    introIndex++;
                    introLeft--;
                    layout.Single(new[] { symbol }, EnemyKind.Normal, EnemyMotion.Steady, p.speedJitter, true);
                    made++;
                    continue;
                }
                if (armoredIntroLeft > 0)
                {
                    armoredIntroLeft--;
                    layout.Single(layout.ArmorPlates(), EnemyKind.Armored, EnemyMotion.Steady, 0f, true);
                    made++;
                    continue;
                }

                if (p.armoredRatio > 0f && rng.Chance(p.armoredRatio))
                {
                    layout.Single(layout.ArmorPlates(), EnemyKind.Armored, EnemyMotion.Steady, 0f);
                    made++;
                    continue;
                }

                int left = total - made;
                if (!solo && left >= 3 && p.waveChance > 0f && rng.Chance(p.waveChance))
                {
                    made += layout.Wave(Math.Min(left, rng.Range(3, Math.Max(3, p.waveSize) + 1)));
                    continue;
                }

                int size = solo ? 1 : 1 + rng.Range(0, p.maxGroupSize);
                made += layout.Group(Math.Min(size, left));
            }

            var spawns = layout.Spawns;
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
                boss = BuildBoss(p, rng, stretch, layout.Cursor - arena.SpawnDistance / p.speed + 1f + shift, arena, target);

            return new StageContent(spawns, boss);
        }

        // Places enemies one beat after another, by the time each one reaches the hero.
        class Layout
        {
            readonly DifficultyParams _p;
            readonly StageRandom _rng;
            readonly Arena _arena;
            readonly PlayerModel _design;
            readonly float _gap;
            readonly float _burstGap;
            readonly float _spawnDistance;
            readonly List<float> _recentAngles = new List<float>();
            readonly List<float> _arrivals = new List<float>();

            public readonly List<SpawnEntry> Spawns = new List<SpawnEntry>();
            public float Cursor;

            public Layout(DifficultyParams p, StageRandom rng, float stretch, Arena arena, PlayerModel target)
            {
                _p = p;
                _rng = rng;
                _arena = arena;
                _design = new PlayerModel(MathF.Max(p.strokeBudget, target.strokeTime), target.reactionTime);
                _gap = p.groupInterval * stretch;
                _burstGap = MathF.Max(_gap * BurstTightness, _design.strokeTime * 1.05f);
                _spawnDistance = arena.SpawnDistance;
                Cursor = StartDelay + _spawnDistance / p.speed;
            }

            // An introduction (the first of a new symbol or of armored enemies) keeps the spacing
            // from before DifficultyModel.Pace, so there is time to take in what is new.
            public void Single(SymbolId[] symbols, EnemyKind kind, EnemyMotion motion, float spread, bool intro = false)
            {
                float angle = PickAngles(new[] { Cursor }, false)[0];
                Add(Cursor, symbols, angle, kind, motion, spread);
                Advance(Cursor, symbols.Length, intro ? DifficultyModel.Pace : 1f);
            }

            public int Group(int size)
            {
                bool shared = size > 1 && (_p.symbols.Length == 1 || _rng.Chance(SharedSymbolChance));
                var sharedSymbol = PickSymbol(_p, _rng, null);
                float arrival = Cursor;
                var plan = new List<(SymbolId[] symbols, EnemyKind kind)>();
                for (int k = 0; k < size; k++)
                {
                    if (_p.maxSymbolsPerEnemy >= 2 && _rng.Chance(_p.multiSymbolRatio))
                        plan.Add((PickSequence(_p, _rng, _rng.Range(2, _p.maxSymbolsPerEnemy + 1)), EnemyKind.Normal));
                    else
                        plan.Add((new[] { shared ? sharedSymbol : PickSymbol(_p, _rng, null) }, EnemyKind.Normal));
                }

                // Lone symbols the same as the one before arrive with it and fall to the same stroke.
                var arrivals = new float[size];
                int previousStrokes = 0;
                for (int k = 0; k < size; k++)
                {
                    var symbols = plan[k].symbols;
                    bool together = k > 0 && symbols.Length == 1 && plan[k - 1].symbols.Length == 1 &&
                        plan[k - 1].symbols[0] == symbols[0] && plan[k].kind == EnemyKind.Normal && plan[k - 1].kind == EnemyKind.Normal;
                    if (k > 0 && !together)
                        arrival += previousStrokes * _burstGap;
                    arrivals[k] = arrival;
                    previousStrokes = together ? Math.Max(previousStrokes, 1) : symbols.Length;
                }

                var angles = PickAngles(arrivals, shared);
                for (int k = 0; k < size; k++)
                {
                    var kind = plan[k].kind;
                    Add(arrivals[k], plan[k].symbols, angles[k], kind, kind == EnemyKind.Armored ? EnemyMotion.Steady : PickMotion(), Spread);
                }

                Advance(arrival, previousStrokes);
                return size;
            }

            // Angles for enemies arriving at the given times. Spread evenly around when they come
            // together, otherwise each picked on its own, all clear of anything arriving nearby.
            float[] PickAngles(float[] arrivals, bool even, float jitter = 0f)
            {
                int n = arrivals.Length;
                var angles = new float[n];
                float[] best = null;
                float bestGap = -1f;
                for (int tries = 0; tries < AngleTries; tries++)
                {
                    float baseAngle = _rng.Range(0f, 360f);
                    float worst = float.MaxValue;
                    for (int k = 0; k < n; k++)
                    {
                        angles[k] = even
                            ? Wrap(baseAngle + k * 360f / n + (jitter > 0f ? _rng.Range(-jitter, jitter) : 0f))
                            : (k == 0 ? baseAngle : _rng.Range(0f, 360f));
                        worst = MathF.Min(worst, Clearance(angles[k], arrivals[k], angles, arrivals, k));
                    }
                    if (worst > bestGap)
                    {
                        bestGap = worst;
                        best = (float[])angles.Clone();
                    }
                    if (worst >= MinAngleGap)
                        break;
                }
                return best;
            }

            // Enemies from all around at once: either one symbol for all of them (one stroke takes
            // the whole wave), or two symbols arriving one stroke apart. Speeds differ, so some
            // come in fast and some slow, but they all close in together.
            public int Wave(int size)
            {
                var first = PickSymbol(_p, _rng, null);
                var second = PickSymbol(_p, _rng, first);
                bool two = second != first && _rng.Chance(0.5f);
                var arrivals = new float[size];
                for (int k = 0; k < size; k++)
                    arrivals[k] = Cursor + (two && k % 2 == 1 ? _burstGap : 0f);
                var angles = PickAngles(arrivals, true, WaveAngleJitter);
                float last = Cursor;
                for (int k = 0; k < size; k++)
                {
                    bool late = two && k % 2 == 1;
                    Add(arrivals[k], new[] { late ? second : first }, angles[k], EnemyKind.Normal, PickMotion(), MathF.Max(Spread, WaveSpread));
                    last = MathF.Max(last, arrivals[k]);
                }
                Cursor = last + (two ? 2 : 1) * _gap * WaveBreather * _rng.Range(0.9f, 1.1f);
                return size;
            }

            float Spread => MathF.Max(_p.speedJitter, _p.speedSpread);

            void Advance(float arrival, int strokes, float slower = 1f)
            {
                Cursor = arrival + strokes * _gap * slower * _rng.Range(0.85f, 1.15f);
            }

            EnemyMotion PickMotion()
            {
                float r = _rng.Value();
                if (r < _p.rushRatio)
                    return EnemyMotion.Rush;
                if (r < _p.rushRatio + _p.swoopRatio)
                    return EnemyMotion.Swoop;
                return EnemyMotion.Steady;
            }

            public SymbolId[] ArmorPlates()
            {
                var plates = new SymbolId[ArmorLayers];
                for (int i = 0; i < plates.Length; i++)
                {
                    var symbol = PickSymbol(_p, _rng, i > 0 ? plates[i - 1] : (SymbolId?)null);
                    for (int tries = 0; tries < 8 && Array.IndexOf(plates, symbol, 0, i) >= 0 && _p.symbols.Length >= ArmorLayers; tries++)
                        symbol = PickSymbol(_p, _rng, i > 0 ? plates[i - 1] : (SymbolId?)null);
                    plates[i] = symbol;
                }
                return plates;
            }

            void Add(float arrival, SymbolId[] symbols, float angle, EnemyKind kind, EnemyMotion motion, float spread)
            {
                float speed = kind == EnemyKind.Armored
                    ? _p.speed * ArmoredSpeed
                    : _p.speed * (1f + spread * _rng.Range(-1f, 1f));
                speed = Round(FairSpeed(speed, angle, symbols.Length, kind, motion, _arena, _design), 100f);
                var entry = new SpawnEntry(0f, symbols, Round(angle, 10f), speed, kind, motion);
                entry.time = arrival - Approach.TravelTime(entry, _spawnDistance, 0f);
                Spawns.Add(entry);
                _arrivals.Add(arrival);
                Remember(_recentAngles, angle);
            }

            // Smallest angle to the last few angles, to anything already placed that arrives close
            // to the same time, and to the earlier members of the same beat. The further apart in
            // time, the less angle is needed, so dense stages still find room.
            float Clearance(float angle, float arrival, float[] beat, float[] beatArrivals, int index)
            {
                float gap = 180f;
                if (index == 0)
                {
                    foreach (float other in _recentAngles)
                        gap = MathF.Min(gap, AngleGap(angle, other));
                }
                for (int i = 0; i < Spawns.Count; i++)
                {
                    float apart = MathF.Abs(_arrivals[i] - arrival);
                    if (apart < NearArrival)
                        gap = MathF.Min(gap, AngleGap(angle, Spawns[i].angle) + MinAngleGap * apart / NearArrival);
                }
                for (int i = 0; i < index; i++)
                {
                    float apart = MathF.Abs(beatArrivals[i] - arrival);
                    if (apart < NearArrival)
                        gap = MathF.Min(gap, AngleGap(angle, beat[i]) + MinAngleGap * apart / NearArrival);
                }
                return gap;
            }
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
                var motion = rng.Chance(p.rushRatio * 0.5f) ? EnemyMotion.Rush : EnemyMotion.Steady;
                float spread = MathF.Max(p.speedJitter, p.speedSpread * 0.5f);
                float speed = FairSpeed(p.speed * 0.9f * (1f + rng.Range(-spread, spread)), angle, symbols.Length, EnemyKind.Normal, motion, arena, design);
                boss.summons.Add(new SpawnEntry(Round(first + step * i, 100f), symbols, Round(Wrap(angle), 10f), Round(speed, 100f), EnemyKind.Normal, motion));
            }
            return boss;
        }

        // Slows an enemy down so that it stays on screen long enough for all of its strokes, plus
        // one stroke the player may already be in the middle of when it appears. A rush wind-up
        // counts as time on screen.
        static float FairSpeed(float speed, float angle, int symbolCount, EnemyKind kind, EnemyMotion motion, Arena arena, PlayerModel target)
        {
            if (kind == EnemyKind.Armored)
                motion = EnemyMotion.Steady;
            float edge = arena.EdgeDistance(angle);
            float hold = edge > Approach.Split(motion) ? Approach.Holds(motion) : 0f;
            float atUnitSpeed = new Approach(motion, 1f, edge).TimeTo(arena.ContactDistance(kind)) - hold;
            float needed = (symbolCount + 1) * target.strokeTime + target.reactionTime + FairSpeedMargin;
            float limit = atUnitSpeed / MathF.Max(0.1f, needed - hold);
            return MathF.Max(MinSpeed, MathF.Min(speed, limit));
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
