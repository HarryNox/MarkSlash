using System.Collections.Generic;
using MarkSlash.Stages;
using MarkSlash.Visuals;
using UnityEngine;

namespace MarkSlash.Gameplay
{
    // Closes in on the hero from a fixed angle. Every symbol cleared pushes it back; touching
    // the hero hurts like an enemy, but the boss stays and retreats instead of disappearing.
    public class Boss : MonoBehaviour
    {
        [SerializeField] SymbolQueueView symbols;
        [SerializeField] float radius = 1.4f;
        [SerializeField] SpriteRenderer body;
        [SerializeField] BossView view;

        readonly List<SymbolId> _remaining = new List<SymbolId>();
        SymbolArt _art;
        float _approachSpeed;
        float _knockback;
        Sprite _defaultBody;
        bool _bodyCaptured;

        public float Radius => radius;
        public float Angle { get; private set; }
        public float Distance { get; private set; }
        public int Hp => _remaining.Count;
        public int MaxHp { get; private set; }
        public SymbolId Symbol => _remaining[0];
        public IReadOnlyList<SymbolId> Remaining => _remaining;

        public SpriteRenderer Body => body;
        public BossView View => view;

        public void Init(BossData data, SymbolArt art, Vector3 center, float distance, Sprite bodySprite = null)
        {
            BodySprites.Apply(body, bodySprite, ref _defaultBody, ref _bodyCaptured);
            _remaining.Clear();
            _remaining.AddRange(data.symbols);
            MaxHp = _remaining.Count;
            _art = art;
            _approachSpeed = data.speed;
            _knockback = data.knockback;
            Angle = data.angle;
            Distance = distance;
            Place(center);
            if (view != null)
                view.Setup(bodySprite != null);
            Refresh();
        }

        public void Step(Vector3 center, float deltaTime, Arena arena)
        {
            Distance = Mathf.Max(0f, Distance - arena.BossSpeed(Angle, Distance, _approachSpeed) * deltaTime);
            Place(center);
        }

        public bool Strike(SymbolId symbol, Vector3 center, Arena arena)
        {
            if (_remaining.Count == 0 || _remaining[0] != symbol)
                return false;
            _remaining.RemoveAt(0);
            Distance = Mathf.Min(Distance + _knockback, Mathf.Max(Distance, arena.BossHoldDistance(Angle)));
            Place(center);
            Refresh();
            if (view != null)
                view.Flash();
            return true;
        }

        public void Retreat(Vector3 center, Arena arena)
        {
            Distance = arena.BossHoldDistance(Angle);
            Place(center);
        }

        void Place(Vector3 center)
        {
            Arena.Direction(Angle, out float x, out float y);
            transform.position = center + new Vector3(x, y, 0f) * Distance;
        }

        void Refresh()
        {
            if (symbols != null)
                symbols.Show(_remaining, _art);
        }
    }
}
