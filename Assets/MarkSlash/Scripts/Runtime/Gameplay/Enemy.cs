using System.Collections.Generic;
using UnityEngine;

namespace MarkSlash.Gameplay
{
    public class Enemy : MonoBehaviour
    {
        [SerializeField] SymbolQueueView symbols;
        [SerializeField] float radius = 0.45f;
        [SerializeField] SpriteRenderer body;

        readonly List<SymbolId> _remaining = new List<SymbolId>();
        SymbolArt _art;
        float _speed;
        Sprite _defaultBody;
        bool _bodyCaptured;

        // The symbol that has to be drawn next.
        public SymbolId Symbol => _remaining[0];
        public IReadOnlyList<SymbolId> Remaining => _remaining;
        public float Radius => radius;
        public float Speed => _speed;

        public SpriteRenderer Body => body;

        public void Init(IReadOnlyList<SymbolId> sequence, float speed, SymbolArt art, Sprite bodySprite = null)
        {
            BodySprites.Apply(body, bodySprite, ref _defaultBody, ref _bodyCaptured);
            _remaining.Clear();
            _remaining.AddRange(sequence);
            _speed = speed;
            _art = art;
            Refresh();
        }

        // Clears the next symbol if it matches; defeated is set once none are left.
        public bool Strike(SymbolId symbol, out bool defeated)
        {
            defeated = false;
            if (_remaining.Count == 0 || _remaining[0] != symbol)
                return false;
            _remaining.RemoveAt(0);
            defeated = _remaining.Count == 0;
            if (!defeated)
                Refresh();
            return true;
        }

        public void Step(Vector3 target, float deltaTime)
        {
            transform.position = Vector3.MoveTowards(transform.position, target, _speed * deltaTime);
        }

        void Refresh()
        {
            if (symbols != null)
                symbols.Show(_remaining, _art);
        }
    }
}
