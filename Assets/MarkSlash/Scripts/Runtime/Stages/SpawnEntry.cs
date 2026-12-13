using System;
using UnityEngine;

namespace MarkSlash.Stages
{
    [Serializable]
    public struct SpawnEntry
    {
        [Min(0f)] public float time;
        [Tooltip("Cleared in order, first to last.")]
        public SymbolId[] symbols;
        [Range(0f, 360f)] public float angle;
        [Min(0.1f)] public float speed;

        public SpawnEntry(float time, SymbolId symbol, float angle, float speed)
            : this(time, new[] { symbol }, angle, speed)
        {
        }

        public SpawnEntry(float time, SymbolId[] symbols, float angle, float speed)
        {
            this.time = time;
            this.symbols = symbols;
            this.angle = angle;
            this.speed = speed;
        }

        public SymbolId FirstSymbol => symbols[0];
        public int SymbolCount => symbols != null ? symbols.Length : 0;
    }
}
