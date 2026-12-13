using UnityEngine;

namespace MarkSlash.Gameplay
{
    public class Hero : MonoBehaviour
    {
        [SerializeField] float radius = 0.5f;
        [SerializeField] Renderer[] blinkRenderers;
        [SerializeField] float blinkInterval = 0.1f;

        public float Radius => radius;

        public void SetBlinking(bool blinking, float time)
        {
            bool visible = !blinking || Mathf.FloorToInt(time / blinkInterval) % 2 == 0;
            foreach (var r in blinkRenderers)
            {
                if (r != null)
                    r.enabled = visible;
            }
        }
    }
}
