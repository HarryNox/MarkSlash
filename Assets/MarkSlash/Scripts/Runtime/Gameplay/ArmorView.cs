using UnityEngine;

namespace MarkSlash.Gameplay
{
    // One ring per plate, innermost first. Only the plates still on are shown.
    public class ArmorView : MonoBehaviour
    {
        [SerializeField] Renderer[] plates;

        public int Shown { get; private set; }
        public Renderer[] Plates => plates;

        public void Show(int left, int max)
        {
            Shown = 0;
            if (plates == null)
                return;
            for (int i = 0; i < plates.Length; i++)
            {
                bool on = i < left;
                if (plates[i] != null)
                    plates[i].enabled = on;
                if (on)
                    Shown++;
            }
        }

        // The outer plate is the brightest, the inner ones a little dimmer.
        public void SetTint(Color color)
        {
            if (plates == null)
                return;
            for (int i = 0; i < plates.Length; i++)
            {
                var c = Color.Lerp(color, Color.white, 0.15f * i);
                c.a = 0.7f + 0.3f * i / Mathf.Max(1, plates.Length - 1);
                switch (plates[i])
                {
                    case SpriteRenderer sprite:
                        sprite.color = c;
                        break;
                    case LineRenderer line:
                        line.startColor = c;
                        line.endColor = c;
                        break;
                }
            }
        }
    }
}
