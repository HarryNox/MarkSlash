using System;

namespace MarkSlash.Stages
{
    // How an enemy closes in on the hero, shared by the game and the stage simulator. Distances
    // are from the hero's center. Every motion is a far part and a near part split at a fixed
    // distance, so it plays out the same on every screen shape:
    //   Steady  the base speed all the way.
    //   Rush    the base speed to RushStop, a wind-up of RushWindup seconds, then a charge.
    //   Swoop   fast down to SwoopEnd, then slow.
    // A pause (the rush wind-up, or the stagger of an armored enemy losing a plate) holds the
    // enemy in place before it moves on.
    public struct Approach
    {
        public const float RushStop = 3.4f;
        public const float RushWindup = 0.6f;
        public const float RushCharge = 3.2f;
        public const float SwoopEnd = 3.8f;
        public const float SwoopFast = 2.2f;
        public const float SwoopSlow = 0.6f;

        public EnemyMotion Motion { get; private set; }
        public float BaseSpeed { get; private set; }
        public float Distance { get; private set; }
        public float Pause { get; private set; }
        bool _woundUp;
        bool _stalled;

        public Approach(EnemyMotion motion, float speed, float distance)
        {
            Motion = motion;
            BaseSpeed = speed;
            Distance = distance;
            Pause = 0f;
            _woundUp = false;
            _stalled = false;
        }

        public static Approach Start(SpawnEntry entry, float distance) =>
            new Approach(entry.IsArmored ? EnemyMotion.Steady : entry.motion, entry.speed, distance);

        public bool IsWindingUp => Motion == EnemyMotion.Rush && Pause > 0f && Distance <= RushStop && !_stalled;
        public bool IsCharging => Motion == EnemyMotion.Rush && _woundUp && Pause <= 0f;
        public bool IsStalled => _stalled && Pause > 0f;
        public float Speed => Pause > 0f ? 0f : SpeedAt(Motion, BaseSpeed, Distance);

        public static float Split(EnemyMotion motion)
        {
            switch (motion)
            {
                case EnemyMotion.Rush: return RushStop;
                case EnemyMotion.Swoop: return SwoopEnd;
                default: return 0f;
            }
        }

        public static float FarSpeed(EnemyMotion motion, float speed) => motion == EnemyMotion.Swoop ? speed * SwoopFast : speed;

        public static float NearSpeed(EnemyMotion motion, float speed)
        {
            switch (motion)
            {
                case EnemyMotion.Rush: return speed * RushCharge;
                case EnemyMotion.Swoop: return speed * SwoopSlow;
                default: return speed;
            }
        }

        public static float TopSpeed(SpawnEntry entry)
        {
            var motion = entry.IsArmored ? EnemyMotion.Steady : entry.motion;
            return MathF.Max(FarSpeed(motion, entry.speed), NearSpeed(motion, entry.speed));
        }

        static float SpeedAt(EnemyMotion motion, float speed, float distance) =>
            distance > Split(motion) ? FarSpeed(motion, speed) : NearSpeed(motion, speed);

        public void Advance(float dt)
        {
            int guard = 0;
            while (dt > 0f && Distance > 0f && guard++ < 8)
            {
                if (Pause > 0f)
                {
                    float wait = MathF.Min(Pause, dt);
                    Pause -= wait;
                    dt -= wait;
                    if (Pause <= 0f)
                        _stalled = false;
                    continue;
                }

                float split = Split(Motion);
                float stop = Distance > split ? split : 0f;
                float speed = SpeedAt(Motion, BaseSpeed, Distance);
                if (speed <= 0f)
                    return;
                float step = speed * dt;
                if (Distance - step > stop)
                {
                    Distance -= step;
                    return;
                }
                dt -= (Distance - stop) / speed;
                Distance = stop;
                if (stop > 0f && Motion == EnemyMotion.Rush && !_woundUp)
                {
                    _woundUp = true;
                    Pause = RushWindup;
                }
            }
        }

        // Seconds until the enemy is at the given distance, if nothing pushes it back.
        public float TimeTo(float target)
        {
            if (Distance <= target)
                return 0f;
            float split = Split(Motion);
            float far = FarSpeed(Motion, BaseSpeed);
            float near = NearSpeed(Motion, BaseSpeed);
            float time = Pause;
            if (Distance > split && target < split)
            {
                time += (Distance - split) / far + (Motion == EnemyMotion.Rush && !_woundUp ? RushWindup : 0f) + (split - target) / near;
            }
            else
            {
                time += (Distance - target) / (Distance > split ? far : near);
            }
            return time;
        }

        // Knocked back (never past maxDistance) and held in place for the stagger.
        public void Recoil(float knockback, float stagger, float maxDistance)
        {
            Distance = MathF.Min(Distance + knockback, MathF.Max(Distance, maxDistance));
            if (Motion == EnemyMotion.Rush && Distance > RushStop)
                _woundUp = true;
            if (stagger > Pause)
            {
                Pause = stagger;
                _stalled = true;
            }
        }

        public static float TravelTime(SpawnEntry entry, float from, float to) => Start(entry, from).TimeTo(to);

        // Pauses included in a trip that starts outside the split.
        public static float Holds(EnemyMotion motion) => motion == EnemyMotion.Rush ? RushWindup : 0f;
    }
}
