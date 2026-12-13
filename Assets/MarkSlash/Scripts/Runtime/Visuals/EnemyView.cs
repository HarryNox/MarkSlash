using System;
using MarkSlash.Gameplay;
using UnityEngine;

namespace MarkSlash.Visuals
{
    // The neon look of an enemy: body shape and color by kind, a halo, the symbol's glow, and the
    // cues of its motion (the rush warning line and wind-up pulse, the swoop and charge streaks,
    // the stagger squash). It only draws; the enemy's state comes from Enemy.
    public class EnemyView : MonoBehaviour
    {
        [Serializable]
        public struct LookArt
        {
            public EnemyLook look;
            public Sprite body;
            public Sprite glow;
            [Tooltip("Degrees per second. Rush and Swoop point at the hero instead.")]
            public float spin;
        }

        [SerializeField] SpriteRenderer body;
        [SerializeField] SpriteRenderer glow;
        [SerializeField] LookArt[] looks;
        [Tooltip("The dashed line from a rusher to the hero while it winds up.")]
        [SerializeField] LineRenderer warning;
        [Tooltip("Streak behind a charging rusher or a swooping enemy.")]
        [SerializeField] TrailRenderer streak;
        [Tooltip("Optional. Turns slowly against the body (an armored enemy's plates).")]
        [SerializeField] Transform counterSpin;
        [SerializeField] float appearTime = 0.28f;
        [SerializeField] float windupShake = 0.06f;
        [SerializeField] float staggerSquash = 0.18f;

        static readonly Color WindupHot = new Color(1f, 0.92f, 0.85f);

        Enemy _enemy;
        Color _color;
        bool _themed;
        float _bornAt;
        float _flashUntil;
        Vector3 _bodyScale;
        float _glowAlpha = 0.9f;

        public EnemyLook Look { get; private set; }
        public Color Color => _color;
        public bool WarningShown => warning != null && warning.enabled;
        public bool StreakShown => streak != null && streak.emitting;

        public void Setup(Enemy enemy, EnemyLook look, bool themedBody)
        {
            _enemy = enemy;
            Look = look;
            _themed = themedBody;
            _color = NeonPalette.For(look);
            _bornAt = Time.time;
            if (_bodyScale == Vector3.zero && body != null)
                _bodyScale = body.transform.localScale;

            var art = ArtFor(look);
            if (body != null && !themedBody && art.body != null)
                body.sprite = art.body;
            if (glow != null)
            {
                if (art.glow != null)
                    glow.sprite = art.glow;
                glow.enabled = glow.sprite != null;
            }
            if (warning != null)
                warning.enabled = false;
            if (streak != null)
            {
                streak.Clear();
                streak.emitting = false;
                streak.startColor = NeonPalette.WithAlpha(_color, 0.75f);
                streak.endColor = NeonPalette.WithAlpha(_color, 0f);
            }
            var queue = GetComponentInChildren<SymbolQueueView>(true);
            if (queue != null)
                queue.SetTint(_color);
            var armor = GetComponentInChildren<ArmorView>(true);
            if (armor != null)
                armor.SetTint(_color);
            Tick();
        }

        LookArt ArtFor(EnemyLook look)
        {
            if (looks != null)
            {
                foreach (var a in looks)
                {
                    if (a.look == look)
                        return a;
                }
            }
            return default;
        }

        // A short white flash, when a plate breaks or a symbol is cleared.
        public void Flash(float seconds = 0.1f) => _flashUntil = Time.time + seconds;

        public void Tick()
        {
            if (_enemy == null || body == null)
                return;
            float now = Time.time;
            var t = body.transform;

            float age = (now - _bornAt) / appearTime;
            float grow = age >= 1f ? 1f : BackOut(Mathf.Clamp01(age));
            float squash = _enemy.IsStaggered ? staggerSquash : 0f;
            float breathe = 1f + Mathf.Sin(now * 3.1f + _bornAt * 7f) * 0.025f;
            t.localScale = new Vector3(_bodyScale.x * grow * breathe * (1f + squash), _bodyScale.y * grow * breathe * (1f - squash), _bodyScale.z);

            if (_enemy.IsWindingUp)
            {
                float phase = now * 60f;
                t.localPosition = new Vector3(Mathf.Sin(phase) * windupShake, Mathf.Cos(phase * 1.3f) * windupShake, 0f);
            }
            else
            {
                t.localPosition = Vector3.zero;
            }

            float spin = ArtFor(Look).spin;
            if (Look == EnemyLook.Rush || Look == EnemyLook.Swoop)
            {
                var toHero = -_enemy.Direction;
                t.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(-toHero.x, toHero.y) * Mathf.Rad2Deg);
            }
            else if (spin != 0f)
            {
                t.localRotation = Quaternion.Euler(0f, 0f, (now + _bornAt * 13f) * spin);
            }
            if (counterSpin != null)
                counterSpin.localRotation = Quaternion.Euler(0f, 0f, -(now + _bornAt * 13f) * spin * 0.5f);

            var color = _themed ? Color.white : _color;
            float glowAlpha = _glowAlpha;
            if (_enemy.IsWindingUp)
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(now * 28f);
                color = Color.Lerp(NeonPalette.Rush, WindupHot, pulse * 0.7f);
                glowAlpha = 0.9f + pulse * 0.6f;
            }
            else if (_enemy.IsCharging)
            {
                color = Color.Lerp(NeonPalette.Rush, WindupHot, 0.35f);
                glowAlpha = 1.4f;
            }
            if (now < _flashUntil)
            {
                color = Color.Lerp(color, Color.white, 0.8f);
                glowAlpha = 1.6f;
            }
            body.color = color;
            if (glow != null)
            {
                var g = _themed && !_enemy.IsWindingUp && !_enemy.IsCharging ? _color : color;
                g.a = Mathf.Clamp01(glowAlpha * grow);
                glow.color = g;
            }

            UpdateWarning(now);
            if (streak != null)
                streak.emitting = _enemy.IsCharging || (_enemy.Motion == Stages.EnemyMotion.Swoop && _enemy.Speed > _enemy.BaseSpeed * 1.3f);
        }

        void UpdateWarning(float now)
        {
            if (warning == null)
                return;
            bool on = _enemy.IsWindingUp;
            warning.enabled = on;
            if (!on)
                return;
            var from = transform.position;
            var to = from - _enemy.Direction * (_enemy.Distance - 0.2f);
            warning.positionCount = 2;
            warning.SetPosition(0, from - _enemy.Direction * _enemy.Radius);
            warning.SetPosition(1, to);
            float pulse = 0.55f + 0.45f * Mathf.Sin(now * 22f);
            var c = NeonPalette.WithAlpha(NeonPalette.Rush, pulse);
            warning.startColor = c;
            warning.endColor = NeonPalette.WithAlpha(NeonPalette.Rush, pulse * 0.35f);
        }

        static float BackOut(float x)
        {
            const float s = 1.9f;
            x -= 1f;
            return x * x * ((s + 1f) * x + s) + 1f;
        }
    }
}
