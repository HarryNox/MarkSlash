using MarkSlash.Gameplay;
using UnityEngine;

namespace MarkSlash.Theming
{
    public enum ThemeSlot
    {
        Hero,
        Enemy,
        Boss,
        Background,
        Logo,
        Button,
        Panel,
        StarFilled,
        StarEmpty,
        SliderBackground,
        SliderFill,
        SliderHandle,
        StageLocked,
        ArmoredEnemy,
    }

    // All replaceable sprites in one place. An empty slot keeps the placeholder look.
    [CreateAssetMenu(menuName = "MarkSlash/Theme", fileName = "Theme")]
    public class Theme : ScriptableObject
    {
        [Header("World")]
        [SerializeField] Sprite hero;
        [SerializeField] Sprite enemy;
        [Tooltip("Body of an armored enemy. Empty uses the enemy body.")]
        [SerializeField] Sprite armoredEnemy;
        [SerializeField] Sprite boss;
        [SerializeField] Sprite background;
        [Tooltip("Sprites per symbol. Symbols without one are drawn as lines.")]
        [SerializeField] SymbolArt symbolArt;

        [Header("UI")]
        [SerializeField] Sprite logo;
        [SerializeField] Sprite button;
        [SerializeField] Sprite panel;
        [SerializeField] Sprite starFilled;
        [SerializeField] Sprite starEmpty;
        [SerializeField] Sprite sliderBackground;
        [SerializeField] Sprite sliderFill;
        [SerializeField] Sprite sliderHandle;
        [Tooltip("Drawn over stage buttons that are not unlocked yet.")]
        [SerializeField] Sprite stageLocked;

        [Header("Text")]
        [Tooltip("Text that sits straight on the background: HUD, tutorial, headings, page numbers, settings labels. Text on buttons and panels keeps its own color.")]
        [SerializeField] Color textOnBackground = DefaultTextOnBackground;
        [Tooltip("Thin outline around that text. Alpha 0 turns it off.")]
        [SerializeField] Color textOutline = DefaultTextOutline;

        public static readonly Color DefaultTextOnBackground = Color.white;
        public static readonly Color DefaultTextOutline = new Color(0f, 0f, 0f, 0.5f);

        public Color TextOnBackground
        {
            get => textOnBackground;
            set => textOnBackground = value;
        }

        public Color TextOutline
        {
            get => textOutline;
            set => textOutline = value;
        }

        public SymbolArt SymbolArt
        {
            get => symbolArt;
            set => symbolArt = value;
        }

        public Sprite Get(ThemeSlot slot)
        {
            switch (slot)
            {
                case ThemeSlot.Hero: return hero;
                case ThemeSlot.Enemy: return enemy;
                case ThemeSlot.Boss: return boss;
                case ThemeSlot.Background: return background;
                case ThemeSlot.Logo: return logo;
                case ThemeSlot.Button: return button;
                case ThemeSlot.Panel: return panel;
                case ThemeSlot.StarFilled: return starFilled;
                case ThemeSlot.StarEmpty: return starEmpty;
                case ThemeSlot.SliderBackground: return sliderBackground;
                case ThemeSlot.SliderFill: return sliderFill;
                case ThemeSlot.SliderHandle: return sliderHandle;
                case ThemeSlot.StageLocked: return stageLocked;
                case ThemeSlot.ArmoredEnemy: return armoredEnemy;
                default: return null;
            }
        }

        public void Set(ThemeSlot slot, Sprite sprite)
        {
            switch (slot)
            {
                case ThemeSlot.Hero: hero = sprite; break;
                case ThemeSlot.Enemy: enemy = sprite; break;
                case ThemeSlot.Boss: boss = sprite; break;
                case ThemeSlot.Background: background = sprite; break;
                case ThemeSlot.Logo: logo = sprite; break;
                case ThemeSlot.Button: button = sprite; break;
                case ThemeSlot.Panel: panel = sprite; break;
                case ThemeSlot.StarFilled: starFilled = sprite; break;
                case ThemeSlot.StarEmpty: starEmpty = sprite; break;
                case ThemeSlot.SliderBackground: sliderBackground = sprite; break;
                case ThemeSlot.SliderFill: sliderFill = sprite; break;
                case ThemeSlot.SliderHandle: sliderHandle = sprite; break;
                case ThemeSlot.StageLocked: stageLocked = sprite; break;
                case ThemeSlot.ArmoredEnemy: armoredEnemy = sprite; break;
            }
        }
    }
}
