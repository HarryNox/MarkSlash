using UnityEngine;

namespace MarkSlash.Gameplay
{
    public class MissMarker : MonoBehaviour
    {
        [SerializeField] float lifetime = 0.5f;

        float _age;

        void OnEnable()
        {
            _age = 0f;
        }

        void Update()
        {
            _age += Time.unscaledDeltaTime;
            if (_age >= lifetime)
                gameObject.SetActive(false);
        }

        public void ShowAt(Vector3 position)
        {
            transform.position = position;
            gameObject.SetActive(false);
            gameObject.SetActive(true);
        }
    }
}
