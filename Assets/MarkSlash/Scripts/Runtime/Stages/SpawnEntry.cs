using System;
using UnityEngine;

namespace MarkSlash.Stages
{
    [Serializable]
    public struct SpawnEntry
    {
        [Min(0f)] public float time;
        public SymbolId symbol;
        [Range(0f, 360f)] public float angle;
        [Min(0.1f)] public float speed;

        public SpawnEntry(float time, SymbolId symbol, float angle, float speed)
        {
            this.time = time;
            this.symbol = symbol;
            this.angle = angle;
            this.speed = speed;
        }
    }
}
