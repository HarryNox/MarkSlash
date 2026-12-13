using UnityEngine;

namespace MarkSlash.Gameplay
{
    // One ring per plate, innermost first. Only the plates still on are shown.
    public class ArmorView : MonoBehaviour
    {
        [SerializeField] Renderer[] plates;

        public int Shown { get; private set; }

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
    }
}
