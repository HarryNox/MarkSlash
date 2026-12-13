using MarkSlash.Gameplay;
using UnityEngine;

namespace MarkSlash.Visuals
{
    // The hero's crystal: a ring with a turning diamond inside, an orbit ring, and one orb per HP
    // circling it. Taking damage knocks an orb off and flashes the ring red.
    public class HeroView : MonoBehaviour
    {
        [SerializeField] SpriteRenderer body;
        [SerializeField] SpriteRenderer glow;
        [SerializeField] Transform inner;
        [SerializeField] Transform orbit;
        [SerializeField] SpriteRenderer[] orbs;
        [SerializeField] float orbRadius = 0.78f;
        [SerializeField] float orbSpeed = 70f;

        int _shown = -1;
        Sprite _builtInBody;

        void Awake()
        {
            if (body != null)
                _builtInBody = body.sprite;
        }
        float _hurtUntil;
        float _scaleKick;

        public int OrbsShown { get; private set; }

        public void SetHp(int hp)
        {
            if (_shown > hp)
                _hurtUntil = EffectClock.Now + 0.45f;
            _shown = hp;
            OrbsShown = 0;
            if (orbs == null)
                return;
            for (int i = 0; i < orbs.Length; i++)
            {
                bool on = i < hp;
                if (orbs[i] != null)
                    orbs[i].enabled = on;
                if (on)
                    OrbsShown++;
            }
        }

        // A small bounce when a stroke lands.
        public void Kick(float amount = 0.12f) => _scaleKick = Mathf.Max(_scaleKick, amount);

        void LateUpdate()
        {
            float now = Time.time;
            float dt = EffectClock.Delta;
            if (inner != null)
                inner.localRotation = Quaternion.Euler(0f, 0f, now * -90f);
            if (orbit != null)
                orbit.localRotation = Quaternion.Euler(0f, 0f, now * 25f);
            if (orbs != null)
            {
                for (int i = 0; i < orbs.Length; i++)
                {
                    if (orbs[i] == null)
                        continue;
                    float a = (now * orbSpeed + i * 360f / orbs.Length) * Mathf.Deg2Rad;
                    orbs[i].transform.localPosition = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * orbRadius;
                }
            }

            _scaleKick = Mathf.MoveTowards(_scaleKick, 0f, dt * 0.8f);
            float pulse = 1f + Mathf.Sin(now * 2.4f) * 0.03f + _scaleKick;
            transform.localScale = Vector3.one * pulse;

            bool hurt = EffectClock.Now < _hurtUntil;
            var color = hurt ? Color.Lerp(NeonPalette.Hero, NeonPalette.Danger, 0.5f + 0.5f * Mathf.Sin(now * 40f)) : NeonPalette.Hero;
            // A theme's own hero picture keeps its colors, except for the hurt flash.
            if (body != null)
                body.color = body.sprite != _builtInBody && !hurt ? Color.white : color;
            if (glow != null)
                glow.color = NeonPalette.WithAlpha(color, hurt ? 1f : 0.85f);
        }
    }
}
