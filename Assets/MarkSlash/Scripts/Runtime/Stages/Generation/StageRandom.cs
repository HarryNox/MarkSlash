namespace MarkSlash.Stages
{
    // SplitMix64. Same seed gives the same sequence on every platform.
    public class StageRandom
    {
        ulong _state;

        public StageRandom(ulong seed)
        {
            _state = seed;
        }

        public static StageRandom ForStage(int stageNumber, int attempt)
        {
            ulong seed = (ulong)(uint)stageNumber * 0x9E3779B97F4A7C15UL;
            seed ^= ((ulong)(uint)attempt + 1UL) * 0xC2B2AE3D27D4EB4FUL;
            return new StageRandom(seed);
        }

        public ulong NextULong()
        {
            ulong z = _state += 0x9E3779B97F4A7C15UL;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return z ^ (z >> 31);
        }

        // [0, 1)
        public float Value() => (NextULong() >> 40) / 16777216f;

        public float Range(float min, float max) => min + (max - min) * Value();

        // [min, maxExclusive)
        public int Range(int min, int maxExclusive)
        {
            if (maxExclusive <= min)
                return min;
            return min + (int)(NextULong() % (ulong)(maxExclusive - min));
        }

        public bool Chance(float probability) => Value() < probability;
    }
}
