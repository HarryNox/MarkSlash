using UnityEngine;

namespace MarkSlash.View
{
    // Fits a RectTransform under a camera-space canvas to the device safe area.
    [RequireComponent(typeof(RectTransform))]
    public class SafeAreaFitter : MonoBehaviour
    {
        [SerializeField] Camera viewCamera;

        RectTransform _rect;
        Rect _lastSafeArea;
        Rect _lastCameraRect;

        void OnEnable()
        {
            _rect = (RectTransform)transform;
            Apply();
        }

        void Update()
        {
            if (Screen.safeArea != _lastSafeArea || CameraPixelRect() != _lastCameraRect)
                Apply();
        }

        Rect CameraPixelRect() => viewCamera != null ? viewCamera.pixelRect : new Rect(0, 0, Screen.width, Screen.height);

        void Apply()
        {
            _lastSafeArea = Screen.safeArea;
            _lastCameraRect = CameraPixelRect();
            if (_lastCameraRect.width <= 0f || _lastCameraRect.height <= 0f)
                return;

            if (viewCamera != null && viewCamera.targetTexture != null)
            {
                _rect.anchorMin = Vector2.zero;
                _rect.anchorMax = Vector2.one;
                _rect.offsetMin = Vector2.zero;
                _rect.offsetMax = Vector2.zero;
                return;
            }

            var min = (_lastSafeArea.min - _lastCameraRect.min) / _lastCameraRect.size;
            var max = (_lastSafeArea.max - _lastCameraRect.min) / _lastCameraRect.size;
            _rect.anchorMin = Vector2.Max(Vector2.zero, min);
            _rect.anchorMax = Vector2.Min(Vector2.one, max);
            _rect.offsetMin = Vector2.zero;
            _rect.offsetMax = Vector2.zero;
        }
    }
}
