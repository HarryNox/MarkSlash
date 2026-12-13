using UnityEngine;
using UnityEngine.EventSystems;

namespace MarkSlash.UI
{
    // Buttons sink a little while pressed and spring back when released.
    public class ButtonFeel : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        [SerializeField] float pressed = 0.94f;

        float _target = 1f;

        public void OnPointerDown(PointerEventData eventData) => _target = pressed;
        public void OnPointerUp(PointerEventData eventData) => _target = 1f;
        public void OnPointerExit(PointerEventData eventData) => _target = 1f;

        void OnDisable()
        {
            _target = 1f;
            transform.localScale = Vector3.one;
        }

        void LateUpdate()
        {
            float s = transform.localScale.x;
            if (Mathf.Approximately(s, _target))
                return;
            s = Mathf.MoveTowards(s, _target, EffectClock.Delta * 2.5f);
            transform.localScale = new Vector3(s, s, 1f);
        }
    }
}
