using System.Collections.Generic;
using UnityEngine;

namespace MarkSlash.Gameplay
{
    // Shows the symbol to clear next large, and the ones after it in a small row.
    public class SymbolQueueView : MonoBehaviour
    {
        [SerializeField] SymbolGraphic next;
        [Tooltip("Inactive template, copied once for each upcoming symbol shown.")]
        [SerializeField] SymbolGraphic upcomingTemplate;
        [SerializeField] Vector2 upcomingCenter = new Vector2(0f, -0.85f);
        [SerializeField] float upcomingSpacing = 0.45f;
        [SerializeField] int maxUpcoming = 3;

        readonly List<SymbolGraphic> _upcoming = new List<SymbolGraphic>();

        public int VisibleUpcoming { get; private set; }

        public void Show(IReadOnlyList<SymbolId> symbols, SymbolArt art)
        {
            bool any = symbols.Count > 0;
            if (next != null)
            {
                next.gameObject.SetActive(any);
                if (any)
                    next.Show(symbols[0], art);
            }

            int count = Mathf.Clamp(symbols.Count - 1, 0, maxUpcoming);
            VisibleUpcoming = upcomingTemplate != null ? count : 0;
            if (upcomingTemplate == null)
                return;

            while (_upcoming.Count < count)
            {
                var copy = Instantiate(upcomingTemplate, upcomingTemplate.transform.parent);
                copy.name = $"Upcoming {_upcoming.Count + 1}";
                _upcoming.Add(copy);
            }

            for (int i = 0; i < _upcoming.Count; i++)
            {
                var graphic = _upcoming[i];
                bool visible = i < count;
                graphic.gameObject.SetActive(visible);
                if (!visible)
                    continue;
                float x = (i - (count - 1) * 0.5f) * upcomingSpacing;
                graphic.transform.localPosition = new Vector3(upcomingCenter.x + x, upcomingCenter.y, 0f);
                graphic.Show(symbols[i + 1], art);
            }
        }
    }
}
