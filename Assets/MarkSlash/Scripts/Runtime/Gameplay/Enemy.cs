using System;
using System.Collections.Generic;
using MarkSlash.Stages;
using MarkSlash.Visuals;
using UnityEngine;

namespace MarkSlash.Gameplay
{
    public class Enemy : MonoBehaviour
    {
        [SerializeField] SymbolQueueView symbols;
        [SerializeField] float radius = 0.45f;
        [SerializeField] SpriteRenderer body;
        [Tooltip("Optional. Shows the plates an armored enemy has left.")]
        [SerializeField] ArmorView armor;
        [Tooltip("How far the body shakes while a rushing enemy winds up.")]
        [SerializeField] float windupShake = 0.06f;
        [Tooltip("How much the body squashes while an armored enemy staggers.")]
        [SerializeField] float staggerSquash = 0.15f;
        [Tooltip("Body tint while a rushing enemy winds up and charges.")]
        [SerializeField] Color rushTint = new Color(1f, 0.55f, 0.4f);
        [Tooltip("Optional. Draws the enemy by kind; when set, it also shows the cues above.")]
        [SerializeField] EnemyView view;

        readonly List<SymbolId> _remaining = new List<SymbolId>();
        SymbolArt _art;
        Sprite _defaultBody;
        bool _bodyCaptured;
        Vector3 _bodyScale;
        Color _bodyColor;
        Vector3 _direction = Vector3.up;
        Approach _approach;
        float _knockback;
        float _stagger;
        float _recoilLimit = float.MaxValue;

        // The symbol that has to be drawn next.
        public SymbolId Symbol => _remaining[0];
        public IReadOnlyList<SymbolId> Remaining => _remaining;
        public float Radius => radius;
        public float BaseSpeed => _approach.BaseSpeed;
        // Current speed: zero while winding up or staggered, faster while charging or swooping.
        public float Speed => _approach.Speed;
        public float Distance => _approach.Distance;
        public EnemyKind Kind { get; private set; }
        public EnemyMotion Motion => _approach.Motion;
        public bool IsArmored => Kind == EnemyKind.Armored;
        public int ArmorMax { get; private set; }
        public int ArmorLeft => IsArmored ? _remaining.Count : 0;
        public bool IsWindingUp => _approach.IsWindingUp;
        public bool IsCharging => _approach.IsCharging;
        public bool IsStaggered => _approach.IsStalled;

        public SpriteRenderer Body => body;
        public EnemyView View => view;
        // How the enemy is drawn, from its kind, motion and number of symbols when it appeared.
        public EnemyLook Look { get; private set; }
        // From the hero toward the enemy.
        public Vector3 Direction => _direction;

        // An armored enemy lost its outer plate and still stands. ArmorLeft is already updated.
        public event Action<Enemy> ArmorBroken;

        // Starts at the current position and closes in on center.
        public void Init(IReadOnlyList<SymbolId> sequence, EnemyKind kind, EnemyMotion motion, float speed, Vector3 center,
            SymbolArt art, Sprite bodySprite = null)
        {
            BodySprites.Apply(body, bodySprite, ref _defaultBody, ref _bodyCaptured);
            if (body != null && _bodyScale == Vector3.zero)
            {
                _bodyScale = body.transform.localScale;
                _bodyColor = body.color;
            }
            _remaining.Clear();
            _remaining.AddRange(sequence);
            Kind = kind;
            ArmorMax = kind == EnemyKind.Armored ? _remaining.Count : 0;
            var offset = transform.position - center;
            offset.z = 0f;
            _direction = offset.sqrMagnitude > 1e-8f ? offset.normalized : Vector3.up;
            _approach = new Approach(kind == EnemyKind.Armored ? EnemyMotion.Steady : motion, speed, offset.magnitude);
            _art = art;
            Look = NeonPalette.LookOf(Kind, _approach.Motion, _remaining.Count);
            if (view != null)
                view.Setup(this, Look, bodySprite != null);
            Refresh();
        }

        // How a lost plate throws an armored enemy back (never farther out than limit).
        public void SetRecoil(float knockback, float stagger, float limit)
        {
            _knockback = knockback;
            _stagger = stagger;
            _recoilLimit = limit;
        }

        // Stops where it is (the tutorial keeps its enemies waiting short of the hero).
        public void Halt()
        {
            _approach = new Approach(EnemyMotion.Steady, 0f, _approach.Distance);
        }

        // Seconds until the enemy is this far from the hero's center.
        public float TimeToReach(float distance) => _approach.TimeTo(distance);

        // Clears the next symbol if it matches; defeated is set once none are left.
        public bool Strike(SymbolId symbol, out bool defeated)
        {
            defeated = false;
            if (_remaining.Count == 0 || _remaining[0] != symbol)
                return false;
            _remaining.RemoveAt(0);
            defeated = _remaining.Count == 0;
            if (defeated)
                return true;
            if (IsArmored)
            {
                var center = transform.position - _direction * _approach.Distance;
                _approach.Recoil(_knockback, _stagger, _recoilLimit);
                Place(center);
            }
            Refresh();
            if (view != null)
                view.Flash();
            if (IsArmored)
                ArmorBroken?.Invoke(this);
            return true;
        }

        public void Step(Vector3 target, float deltaTime)
        {
            _approach.Advance(deltaTime);
            Place(target);
        }

        void Place(Vector3 center)
        {
            transform.position = center + _direction * _approach.Distance;
            UpdateLook();
        }

        // Without a view: a rusher shakes while it winds up and is tinted until its charge ends,
        // an armored enemy squashes while it staggers.
        void UpdateLook()
        {
            if (view != null)
            {
                view.Tick();
                return;
            }
            if (body == null)
                return;
            var t = body.transform;
            if (IsWindingUp)
            {
                float phase = Time.time * 60f;
                t.localPosition = new Vector3(Mathf.Sin(phase) * windupShake, Mathf.Cos(phase * 1.3f) * windupShake, 0f);
            }
            else
            {
                t.localPosition = Vector3.zero;
            }
            body.color = IsWindingUp || IsCharging ? rushTint : _bodyColor;
            float squash = IsStaggered ? staggerSquash : 0f;
            t.localScale = new Vector3(_bodyScale.x * (1f + squash), _bodyScale.y * (1f - squash), _bodyScale.z);
        }

        void Refresh()
        {
            // An armored enemy shows only its outer plate's symbol; the next one is revealed when it breaks.
            if (symbols != null)
                symbols.Show(IsArmored && _remaining.Count > 0 ? _remaining.GetRange(0, 1) : _remaining, _art);
            if (armor != null)
                armor.Show(ArmorLeft, ArmorMax);
        }
    }
}
