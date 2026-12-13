using UnityEngine;

namespace MarkSlash.Audio
{
    // Which cue a button plays (Button by default). Back and close buttons play UiBack.
    public class ButtonSound : MonoBehaviour
    {
        [SerializeField] SoundCue cue = SoundCue.UiBack;

        public SoundCue Cue
        {
            get => cue;
            set => cue = value;
        }
    }
}
