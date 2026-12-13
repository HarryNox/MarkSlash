using System.Collections.Generic;
using MarkSlash.Visuals;
using UnityEngine;

namespace MarkSlash.Gameplay
{
    public enum HitKind
    {
        Defeat,
        ArmoredDefeat,
        PlateBroken,
        SymbolCleared,
        BossHit,
        BossDefeat,
    }

    public struct HitInfo
    {
        public HitKind kind;
        public Vector3 position;
        public int points;
        public EnemyLook look;
        public Color color;
        // For broken plates: how many the enemy has left.
        public int platesLeft;
    }

    // What one recognized stroke did, in the order the score counts the hits.
    public class StrokeReport
    {
        public readonly List<HitInfo> Hits = new List<HitInfo>();
        public SymbolId Symbol;
        public int Combo;
        public int Points;

        public int Count(HitKind kind)
        {
            int n = 0;
            foreach (var h in Hits)
            {
                if (h.kind == kind)
                    n++;
            }
            return n;
        }

        public int Defeated => Count(HitKind.Defeat) + Count(HitKind.ArmoredDefeat);
        public bool Any => Hits.Count > 0;
    }
}
