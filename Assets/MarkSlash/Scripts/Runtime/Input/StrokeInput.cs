using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using UnityEngine.InputSystem.LowLevel;
using Finger = UnityEngine.InputSystem.EnhancedTouch.Finger;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace MarkSlash.Input
{
    // Collects one stroke at a time in screen space, from the finger that started it or from the
    // mouse. Every position the device reported is used, including those between two frames.
    // Other fingers, and the mouse while a finger draws, are ignored until the stroke ends.
    public class StrokeInput : MonoBehaviour
    {
        [SerializeField] Camera targetCamera;
        [SerializeField] LineRenderer trail;
        [SerializeField] float minSampleDistance = 4f;
        [SerializeField] int maxPoints = 1024;

        public event Action StrokeBegan;
        public event Action<IReadOnlyList<Vector2>> StrokeEnded;

        public bool IsDrawing => _source != Source.None;
        public float StrokeDuration { get; private set; }
        public Rect Viewport => targetCamera.pixelRect;
        public IReadOnlyList<Vector2> Points => _points;

        enum Source
        {
            None,
            Pointer,
            Touch,
        }

        struct PointerSample
        {
            public Pointer device;
            public Vector2 position;
            public bool pressed;
        }

        readonly List<Vector2> _points = new List<Vector2>();
        readonly List<RaycastResult> _raycastResults = new List<RaycastResult>();
        readonly List<PointerSample> _pointerSamples = new List<PointerSample>();
        readonly List<Vector2> _touchSamples = new List<Vector2>();
        readonly HashSet<int> _seenTouches = new HashSet<int>();
        readonly HashSet<int> _activeTouches = new HashSet<int>();
        readonly Dictionary<Pointer, bool> _pointerPressed = new Dictionary<Pointer, bool>();
        Action<InputEventPtr, InputDevice> _onEvent;
        Predicate<int> _isInactiveTouch;

        Source _source;
        Pointer _pointer;
        Finger _finger;
        int _touchId;
        double _lastTouchTime;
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

        void OnEnable()
        {
            _onEvent ??= OnInputEvent;
            _isInactiveTouch ??= id => !_activeTouches.Contains(id);
            EnhancedTouchSupport.Enable();
            InputSystem.onEvent += _onEvent;
        }

        void OnDisable()
        {
            InputSystem.onEvent -= _onEvent;
            EnhancedTouchSupport.Disable();
            Cancel();
            _pointerSamples.Clear();
        }

        // Mouse and pen positions arrive as events; reading them here keeps the ones a frame skips.
        void OnInputEvent(InputEventPtr eventPtr, InputDevice device)
        {
            if (!(device is Pointer pointer) || device is Touchscreen)
                return;
            if (!eventPtr.IsA<StateEvent>() && !eventPtr.IsA<DeltaStateEvent>())
                return;

            bool hasPosition = pointer.position.ReadValueFromEvent(eventPtr, out var position);
            bool hasPress = pointer.press.ReadValueFromEvent(eventPtr, out float press);
            if (!hasPosition && !hasPress)
                return;
            _pointerSamples.Add(new PointerSample
            {
                device = pointer,
                position = hasPosition ? position : pointer.position.ReadValue(),
                pressed = hasPress ? press >= 0.5f : pointer.press.isPressed,
            });
        }

        void Update()
        {
            if (_acceptInput)
            {
                ReadTouches();
                ReadPointers();
            }
            else
            {
                NoteTouches(true);
                foreach (var sample in _pointerSamples)
                    _pointerPressed[sample.device] = sample.pressed;
            }
            _pointerSamples.Clear();
        }

        void ReadTouches()
        {
            if (!EnhancedTouchSupport.enabled)
                return;

            if (_source == Source.Touch)
                FollowFinger();

            var touches = Touch.activeTouches;
            for (int i = 0; i < touches.Count; i++)
            {
                var touch = touches[i];
                if (!_seenTouches.Add(touch.touchId) || _source != Source.None)
                    continue;
                if (!CanStartAt(touch.startScreenPosition))
                    continue;
                _finger = touch.finger;
                _touchId = touch.touchId;
                _lastTouchTime = double.MinValue;
                Begin(touch.startScreenPosition, Source.Touch);
                FollowFinger();
            }
            NoteTouches(false);
        }

        // Remembers which touches are down, so that a finger that was already down when another
        // stroke ended, or while input was off, never starts a stroke.
        void NoteTouches(bool markSeen)
        {
            if (!EnhancedTouchSupport.enabled)
                return;
            _activeTouches.Clear();
            var touches = Touch.activeTouches;
            for (int i = 0; i < touches.Count; i++)
            {
                _activeTouches.Add(touches[i].touchId);
                if (markSeen)
                    _seenTouches.Add(touches[i].touchId);
            }
            if (_source == Source.Touch)
                _activeTouches.Add(_touchId);
            _seenTouches.RemoveWhere(_isInactiveTouch);
        }

        // Adds every recorded position of the drawing finger since the last frame, and ends the
        // stroke when the finger lifts.
        void FollowFinger()
        {
            var history = _finger.touchHistory;
            _touchSamples.Clear();
            bool found = false;
            bool ended = false;
            double newest = _lastTouchTime;
            for (int i = 0; i < history.Count; i++)
            {
                var record = history[i];
                if (record.touchId != _touchId)
                {
                    if (found)
                        break;
                    continue;
                }
                found = true;
                if (record.time <= _lastTouchTime)
                    break;
                newest = Math.Max(newest, record.time);
                _touchSamples.Add(record.screenPosition);
                if (record.phase == TouchPhase.Ended || record.phase == TouchPhase.Canceled)
                    ended = true;
            }
            _lastTouchTime = newest;
            for (int i = _touchSamples.Count - 1; i >= 0; i--)
                Add(_touchSamples[i]);
            if (ended || !found)
                End();
        }

        void ReadPointers()
        {
            foreach (var sample in _pointerSamples)
            {
                _pointerPressed.TryGetValue(sample.device, out bool wasPressed);
                _pointerPressed[sample.device] = sample.pressed;
                if (_source == Source.None)
                {
                    if (sample.pressed && !wasPressed && CanStartAt(sample.position))
                    {
                        _pointer = sample.device;
                        Begin(sample.position, Source.Pointer);
                    }
                }
                else if (_source == Source.Pointer && sample.device == _pointer)
                {
                    if (sample.pressed)
                        Add(sample.position);
                    else
                        End();
                }
            }

            // A release the events did not show, such as one outside the window.
            if (_source == Source.Pointer && (_pointer == null || !_pointer.added || !_pointer.press.isPressed))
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

        void Begin(Vector2 position, Source source)
        {
            _source = source;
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
            if (_source == Source.None)
                return;
            _source = Source.None;
            _pointer = null;
            _finger = null;
            StrokeDuration = Time.unscaledTime - _beganAt;
            ClearTrail();
            StrokeEnded?.Invoke(_points);
        }

        public void Cancel()
        {
            _source = Source.None;
            _pointer = null;
            _finger = null;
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
