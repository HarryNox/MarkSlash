using UnityEngine;

namespace MarkSlash.Scoring
{
    public static class StarRating
    {
        public const int MaxStars = 3;

        public static int ForClear(int hpLeft, int maxHp)
        {
            if (maxHp <= 0)
                return 1;
            int lost = Mathf.Max(0, maxHp - hpLeft);
            return Mathf.Clamp(MaxStars - lost, 1, MaxStars);
        }
    }
}
