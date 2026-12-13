using MarkSlash.Theming;
using UnityEngine;
using UnityEngine.UI;

namespace MarkSlash.UI
{
    public class StageButton : MonoBehaviour
    {
        [SerializeField] Button button;
        [SerializeField] Text label;
        [SerializeField] StarsView stars;

        public Button Button => button;
        public int Stage { get; private set; }
        public bool Selectable => Stage > 0 && button.interactable;
        public int Stars => stars != null && stars.gameObject.activeSelf ? stars.Shown : 0;

        public void Show(int stage, bool selectable, int starCount, Theme theme)
        {
            Stage = stage;
            gameObject.SetActive(stage > 0);
            if (stage <= 0)
                return;
            button.interactable = selectable;
            if (label != null)
                label.text = stage.ToString();
            if (stars != null)
            {
                stars.gameObject.SetActive(selectable);
                stars.Show(starCount, theme);
            }
        }
    }
}
