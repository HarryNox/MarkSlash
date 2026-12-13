using UnityEngine;

namespace MarkSlash.Visuals
{
    // The stroke being drawn as a blade of light: the input's line is the white core, this adds
    // the colored glow under it, a bright point at the tip and sparks shed as the tip moves.
    public class BladeView : MonoBehaviour
    {
        [SerializeField] LineRenderer core;
        [SerializeField] LineRenderer glow;
        [SerializeField] SpriteRenderer tip;
        [SerializeField] ParticleSystem sparks;

        Vector3[] _buffer = new Vector3[256];
        Vector3 _lastTip;
        int _lastCount;

        void LateUpdate()
        {
            int n = core != null ? core.positionCount : 0;
            if (n == 0)
            {
                if (glow != null && glow.positionCount != 0)
                    glow.positionCount = 0;
                if (tip != null)
                    tip.enabled = false;
                _lastCount = 0;
                return;
            }
            if (_buffer.Length < n)
                _buffer = new Vector3[Mathf.NextPowerOfTwo(n)];
            if (n != _lastCount)
            {
                core.GetPositions(_buffer);
                if (glow != null)
                {
                    glow.positionCount = n;
                    glow.SetPositions(_buffer);
                }
                _lastCount = n;
            }
            var head = core.GetPosition(n - 1);
            if (tip != null)
            {
                tip.enabled = true;
                tip.transform.position = head;
                float s = 0.55f + Mathf.Sin(EffectClock.Now * 30f) * 0.06f;
                tip.transform.localScale = new Vector3(s, s, 1f);
            }
            if (sparks != null && n > 1 && (head - _lastTip).sqrMagnitude > 0.04f)
            {
                var p = new ParticleSystem.EmitParams
                {
                    position = head,
                    velocity = (Vector3)(Random.insideUnitCircle * 1.5f) - (head - _lastTip) * 4f,
                    startSize = Random.Range(0.08f, 0.16f),
                    startColor = Color.Lerp(NeonPalette.Hero, Color.white, 0.4f),
                    startLifetime = Random.Range(0.2f, 0.35f),
                };
                sparks.Emit(p, 1);
            }
            _lastTip = head;
        }
    }
}
