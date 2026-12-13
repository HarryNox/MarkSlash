using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace MarkSlash.Input
{
    // Collects a single stroke from the active pointer (touch or mouse) in screen space.
    public class StrokeInput : MonoBehaviour
    {
        [SerializeField] Camera targetCamera;
        [SerializeField] LineRenderer trail;
        [SerializeField] float minSampleDistance = 4f;
        [SerializeField] int maxPoints = 1024;

        public event Action StrokeBegan;
        public event Action<IReadOnlyList<Vector2>> StrokeEnded;

        public bool IsDrawing { get; private set; }
        public float StrokeDuration { get; private set; }
        public Rect Viewport => targetCamera.pixelRect;
        public IReadOnlyList<Vector2> Points => _points;

        readonly List<Vector2> _points = new List<Vector2>();
        readonly List<RaycastResult> _raycastResults = new List<RaycastResult>();
        float _beganAt;
        bool _acceptInput = true;

        public bool AcceptInput
        {
            get => _acceptInput;
            set
            {
                _acceptInput = value;
                if (!value)
                    Cancel();
            }
        }

        void Update()
        {
            var pointer = Pointer.current;
            if (pointer == null || !_acceptInput)
                return;

            var position = pointer.position.ReadValue();
            bool pressed = pointer.press.isPressed;

            if (!IsDrawing)
            {
                if (pointer.press.wasPressedThisFrame && CanStartAt(position))
                    Begin(position);
                return;
            }

            if (pressed)
                Add(position);
            else
                End();
        }

        bool CanStartAt(Vector2 position)
        {
            if (!targetCamera.pixelRect.Contains(position))
                return false;
            return !IsOverUI(position);
        }

        bool IsOverUI(Vector2 position)
        {
            var eventSystem = EventSystem.current;
            if (eventSystem == null)
                return false;
            var data = new PointerEventData(eventSystem) { position = position };
            _raycastResults.Clear();
            eventSystem.RaycastAll(data, _raycastResults);
            return _raycastResults.Count > 0;
        }

        void Begin(Vector2 position)
        {
            IsDrawing = true;
            _beganAt = Time.unscaledTime;
            StrokeDuration = 0f;
            _points.Clear();
            _points.Add(Clamp(position));
            RefreshTrail();
            StrokeBegan?.Invoke();
        }

        void Add(Vector2 position)
        {
            position = Clamp(position);
            if (_points.Count >= maxPoints)
                return;
            if (Vector2.Distance(_points[_points.Count - 1], position) < minSampleDistance)
                return;
            _points.Add(position);
            RefreshTrail();
        }

        void End()
        {
            IsDrawing = false;
            StrokeDuration = Time.unscaledTime - _beganAt;
            ClearTrail();
            StrokeEnded?.Invoke(_points);
        }

        public void Cancel()
        {
            IsDrawing = false;
            _points.Clear();
            ClearTrail();
        }

        Vector2 Clamp(Vector2 position)
        {
            var rect = targetCamera.pixelRect;
            return new Vector2(Mathf.Clamp(position.x, rect.xMin, rect.xMax), Mathf.Clamp(position.y, rect.yMin, rect.yMax));
        }

        public Vector3 ToWorld(Vector2 screen)
        {
            var world = targetCamera.ScreenToWorldPoint(new Vector3(screen.x, screen.y, -targetCamera.transform.position.z));
            world.z = 0f;
            return world;
        }

        void RefreshTrail()
        {
            if (trail == null)
                return;
            trail.positionCount = _points.Count;
            for (int i = 0; i < _points.Count; i++)
                trail.SetPosition(i, ToWorld(_points[i]));
        }

        void ClearTrail()
        {
            if (trail != null)
                trail.positionCount = 0;
        }
    }
}
