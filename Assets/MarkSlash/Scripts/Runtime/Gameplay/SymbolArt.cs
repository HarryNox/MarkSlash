using System;
using System.Collections.Generic;
using UnityEngine;

namespace MarkSlash.Gameplay
{
    // Optional sprites per symbol. A symbol without a sprite is drawn from its stroke shape.
    [CreateAssetMenu(menuName = "MarkSlash/Symbol Art", fileName = "SymbolArt")]
    public class SymbolArt : ScriptableObject
    {
        [Serializable]
        public struct Entry
        {
            public SymbolId symbol;
            public Sprite sprite;
        }

        [SerializeField] List<Entry> entries = new List<Entry>();

        public Sprite GetSprite(SymbolId symbol)
        {
            foreach (var e in entries)
            {
                if (e.symbol == symbol)
                    return e.sprite;
            }
            return null;
        }

        public void SetSprite(SymbolId symbol, Sprite sprite)
        {
            entries.RemoveAll(e => e.symbol == symbol);
            if (sprite != null)
                entries.Add(new Entry { symbol = symbol, sprite = sprite });
        }
    }
}
