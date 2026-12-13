using UnityEngine;

namespace MarkSlash.Visuals
{
    // Stretches the background quad over everything the camera can show, with room for the
    // screen shake, on any screen shape.
    [RequireComponent(typeof(MeshRenderer))]
    public class BackgroundView : MonoBehaviour
    {
        [SerializeField] Camera viewCamera;
        [SerializeField] float margin = 1.5f;

        static readonly int PulseId = Shader.PropertyToID("_Pulse");
        static readonly int PulseColorId = Shader.PropertyToID("_PulseColor");

        MeshRenderer _renderer;
        MaterialPropertyBlock _block;
        float _pulse;
        Color _pulseColor = Color.red;

        void Awake()
        {
            _renderer = GetComponent<MeshRenderer>();
            _block = new MaterialPropertyBlock();
        }

        // Lights the edges of the field for a moment (damage in red, a boss in violet).
        public void Pulse(Color color, float amount = 1f)
        {
            _pulseColor = color;
            _pulse = Mathf.Max(_pulse, amount);
        }

        public float PulseLevel => _pulse;

        void LateUpdate()
        {
            if (viewCamera != null)
            {
                float h = viewCamera.orthographicSize * 2f + margin * 2f;
                float w = viewCamera.orthographicSize * 2f * Mathf.Max(viewCamera.aspect, 9f / 16f) + margin * 2f;
                transform.localScale = new Vector3(w, h, 1f);
            }
            _pulse = Mathf.MoveTowards(_pulse, 0f, EffectClock.Delta * 2.2f);
            _block.SetFloat(PulseId, _pulse);
            _block.SetColor(PulseColorId, _pulseColor);
            _renderer.SetPropertyBlock(_block);
        }
    }
}
