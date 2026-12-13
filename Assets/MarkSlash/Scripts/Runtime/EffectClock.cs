using UnityEngine;

namespace MarkSlash
{
    // Real time for effects that ignore Time.timeScale (hit stop, panels, popups, the blade).
    // Unity's unscaled time keeps running at wall-clock speed under Time.captureDeltaTime, so
    // frame-by-frame recordings would show these effects at the wrong pace; while a capture step
    // is set, this clock advances by exactly that step per frame instead.
    public static class EffectClock
    {
        static float _now;
        static int _frame = -1;
        static float _offset;
        static bool _capturing;

        public static float Delta => Time.captureDeltaTime > 0f ? Time.captureDeltaTime : Time.unscaledDeltaTime;

        public static float Now
        {
            get
            {
                if (_frame == Time.frameCount)
                    return _now;
                bool capturing = Time.captureDeltaTime > 0f;
                if (capturing)
                {
                    // One step per frame since the last reading.
                    int frames = _frame < 0 ? 0 : Time.frameCount - _frame;
                    _now += frames * Time.captureDeltaTime;
                }
                else
                {
                    if (_capturing || _frame < 0)
                        _offset = _now - Time.unscaledTime;
                    _now = Mathf.Max(_now, Time.unscaledTime + _offset);
                }
                _capturing = capturing;
                _frame = Time.frameCount;
                return _now;
            }
        }
    }
}
