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
        [SerializeField] Image lockedMark;
        [Tooltip("The lock shown on stages not reached yet, unless the theme has its own.")]
        [SerializeField] Sprite defaultLock;
        [SerializeField, Range(0f, 1f)] float lockedLabelAlpha = 0.35f;

        public Button Button => button;
        public Text Label => label;
        public Image LockedMark => lockedMark;
        public StarsView StarsView => stars;
        public int Stage { get; private set; }
        public bool Selectable => Stage > 0 && button.interactable;
        public int Stars => stars != null && stars.gameObject.activeSelf ? stars.Shown : 0;

        public void Show(int stage, bool selectable, int starCount, Theme theme)
        {
            Stage = stage;
            gameObject.SetActive(stage > 0);
            if (stage <= 0)
                return;
            Interactable.Set(button, selectable);
            if (label != null)
            {
                label.text = stage.ToString();
                var c = label.color;
                c.a = selectable ? 1f : lockedLabelAlpha;
                label.color = c;
            }
            if (lockedMark != null)
            {
                var sprite = theme != null ? theme.Get(ThemeSlot.StageLocked) : null;
                if (sprite == null)
                    sprite = defaultLock;
                lockedMark.sprite = sprite;
                lockedMark.enabled = !selectable && sprite != null;
            }
            if (stars != null)
            {
                stars.gameObject.SetActive(selectable);
                stars.Show(starCount, theme);
            }
        }
    }
}
