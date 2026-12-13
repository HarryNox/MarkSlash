using System;
using UnityEngine;

namespace MarkSlash.Stages
{
    public enum EnemyKind
    {
        Normal = 0,
        // Slow and heavy. Each symbol is a plate of armor: only the outer one shows, and breaking
        // it knocks the enemy back and staggers it.
        Armored = 1,
    }

    public enum EnemyMotion
    {
        Steady = 0,
        // Walks in, stops to wind up, then charges.
        Rush = 1,
        // Swoops in fast, then slows down close to the hero.
        Swoop = 2,
    }

    [Serializable]
    public struct SpawnEntry
    {
        [Min(0f)] public float time;
        [Tooltip("Cleared in order, first to last. For an armored enemy, one plate each, outermost first.")]
        public SymbolId[] symbols;
        [Range(0f, 360f)] public float angle;
        [Tooltip("Base speed. Rush and Swoop go faster and slower than this on parts of the way.")]
        [Min(0.1f)] public float speed;
        public EnemyKind kind;
        public EnemyMotion motion;

        public SpawnEntry(float time, SymbolId symbol, float angle, float speed, EnemyMotion motion = EnemyMotion.Steady)
            : this(time, new[] { symbol }, angle, speed, EnemyKind.Normal, motion)
        {
        }

        public SpawnEntry(float time, SymbolId[] symbols, float angle, float speed,
            EnemyKind kind = EnemyKind.Normal, EnemyMotion motion = EnemyMotion.Steady)
        {
            this.time = time;
            this.symbols = symbols;
            this.angle = angle;
            this.speed = speed;
            this.kind = kind;
            this.motion = motion;
        }

        public SymbolId FirstSymbol => symbols[0];
        public int SymbolCount => symbols != null ? symbols.Length : 0;
        public bool IsArmored => kind == EnemyKind.Armored;
    }
}
