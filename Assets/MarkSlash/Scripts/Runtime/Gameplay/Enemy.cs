using UnityEngine;

namespace MarkSlash.Gameplay
{
    public class Enemy : MonoBehaviour
    {
        [SerializeField] SymbolGraphic symbolGraphic;
        [SerializeField] float radius = 0.45f;

        public SymbolId Symbol { get; private set; }
        public float Radius => radius;

        float _speed;

        public void Init(SymbolId symbol, float speed, SymbolArt art)
        {
            Symbol = symbol;
            _speed = speed;
            if (symbolGraphic != null)
                symbolGraphic.Show(symbol, art);
        }

        public void Step(Vector3 target, float deltaTime)
        {
            transform.position = Vector3.MoveTowards(transform.position, target, _speed * deltaTime);
        }
    }
}
