using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace MarkSlash.UI
{
    // Fires after Required taps in a row, each within Gap seconds of the previous one.
    public class TapCounter : MonoBehaviour, IPointerClickHandler
    {
        [SerializeField] int required = 5;
        [SerializeField] float gap = 1f;

        public event Action Triggered;

        int _count;
        float _lastTap = float.NegativeInfinity;

        public int Required => required;

        public void OnPointerClick(PointerEventData eventData) => Tap();

        public void Tap()
        {
            float now = Time.unscaledTime;
            _count = now - _lastTap <= gap ? _count + 1 : 1;
            _lastTap = now;
            if (_count < required)
                return;
            _count = 0;
            Triggered?.Invoke();
        }
    }
}
