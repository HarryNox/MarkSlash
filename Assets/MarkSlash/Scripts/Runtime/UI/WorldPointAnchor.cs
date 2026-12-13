using UnityEngine;

namespace MarkSlash.UI
{
    // Keeps a UI element at a point of the game world, so it lines up with sprites on any screen
    // shape: the world is framed to the screen width, while the UI follows the safe area.
    [RequireComponent(typeof(RectTransform))]
    public class WorldPointAnchor : MonoBehaviour
    {
        [SerializeField] Camera worldCamera;
        [SerializeField] Transform target;
        [SerializeField] Vector3 offset;

        RectTransform _rect;
        Canvas _canvas;

        void OnEnable()
        {
            _rect = (RectTransform)transform;
            _canvas = GetComponentInParent<Canvas>();
            Apply();
        }

        void LateUpdate() => Apply();

        public void Apply()
        {
            if (worldCamera == null || target == null || _rect == null || _canvas == null)
                return;
            var parent = _rect.parent as RectTransform;
            if (parent == null)
                return;
            Vector2 screen = worldCamera.WorldToScreenPoint(target.position + offset);
            var uiCamera = _canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : _canvas.worldCamera;
            if (RectTransformUtility.ScreenPointToWorldPointInRectangle(parent, screen, uiCamera, out var world))
                _rect.position = world;
        }
    }
}
