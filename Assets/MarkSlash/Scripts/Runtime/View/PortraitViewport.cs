using UnityEngine;

namespace MarkSlash.View
{
    // Keeps the play area at a portrait aspect. Wider screens get side bars;
    // taller screens keep the full width and show more vertically.
    [RequireComponent(typeof(Camera))]
    public class PortraitViewport : MonoBehaviour
    {
        [SerializeField] Vector2 referenceAspect = new Vector2(9f, 16f);
        [SerializeField] float referenceOrthographicSize = 8f;

        Camera _camera;
        int _lastWidth;
        int _lastHeight;

        public float TargetAspect => referenceAspect.x / referenceAspect.y;

        void OnEnable()
        {
            _camera = GetComponent<Camera>();
            Apply();
        }

        void Update()
        {
            var size = OutputSize();
            if (size.x != _lastWidth || size.y != _lastHeight)
                Apply();
        }

        Vector2Int OutputSize()
        {
            var target = _camera != null ? _camera.targetTexture : null;
            return target != null ? new Vector2Int(target.width, target.height) : new Vector2Int(Screen.width, Screen.height);
        }

        public void Apply()
        {
            if (_camera == null)
                _camera = GetComponent<Camera>();

            var size = OutputSize();
            _lastWidth = size.x;
            _lastHeight = size.y;
            if (_lastWidth <= 0 || _lastHeight <= 0)
                return;

            float screenAspect = (float)_lastWidth / _lastHeight;
            float target = TargetAspect;

            if (screenAspect > target)
            {
                float width = target / screenAspect;
                _camera.rect = new Rect((1f - width) * 0.5f, 0f, width, 1f);
                _camera.orthographicSize = referenceOrthographicSize;
            }
            else
            {
                _camera.rect = new Rect(0f, 0f, 1f, 1f);
                _camera.orthographicSize = referenceOrthographicSize * target / screenAspect;
            }
        }
    }
}
