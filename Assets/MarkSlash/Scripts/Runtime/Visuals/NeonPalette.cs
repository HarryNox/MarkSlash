using MarkSlash.Stages;
using UnityEngine;

namespace MarkSlash.Visuals
{
    // How an enemy is drawn. Each has its own color and outline shape, so the kinds can be told
    // apart at a glance (and by shape alone, for players who see color differently).
    public enum EnemyLook
    {
        Normal,
        Multi,
        Rush,
        Swoop,
        Armored,
        Boss,
    }

    public static class NeonPalette
    {
        public static readonly Color Hero = new Color(0.22f, 0.95f, 1f);
        public static readonly Color Normal = new Color(1f, 0.24f, 0.62f);
        public static readonly Color Multi = new Color(1f, 0.66f, 0.12f);
        public static readonly Color Rush = new Color(1f, 0.2f, 0.16f);
        public static readonly Color Swoop = new Color(0.5f, 1f, 0.28f);
        public static readonly Color Armored = new Color(0.45f, 0.56f, 1f);
        public static readonly Color Boss = new Color(0.78f, 0.32f, 1f);

        public static readonly Color Text = new Color(0.95f, 0.97f, 1f);
        public static readonly Color TextDim = new Color(0.66f, 0.7f, 0.86f);
        public static readonly Color Accent = Hero;
        public static readonly Color AccentHot = Normal;
        public static readonly Color Gold = new Color(1f, 0.85f, 0.3f);
        public static readonly Color Danger = new Color(1f, 0.18f, 0.28f);
        public static readonly Color Background = new Color(0.027f, 0.024f, 0.102f);

        public static Color For(EnemyLook look)
        {
            switch (look)
            {
                case EnemyLook.Multi: return Multi;
                case EnemyLook.Rush: return Rush;
                case EnemyLook.Swoop: return Swoop;
                case EnemyLook.Armored: return Armored;
                case EnemyLook.Boss: return Boss;
                default: return Normal;
            }
        }

        // Armor wins over the motion, the motion over the number of symbols: the thing that
        // changes how the player has to react is the one shown.
        public static EnemyLook LookOf(EnemyKind kind, EnemyMotion motion, int symbolCount)
        {
            if (kind == EnemyKind.Armored)
                return EnemyLook.Armored;
            if (motion == EnemyMotion.Rush)
                return EnemyLook.Rush;
            if (motion == EnemyMotion.Swoop)
                return EnemyLook.Swoop;
            return symbolCount > 1 ? EnemyLook.Multi : EnemyLook.Normal;
        }

        public static Color WithAlpha(Color c, float a)
        {
            c.a = a;
            return c;
        }
    }
}
