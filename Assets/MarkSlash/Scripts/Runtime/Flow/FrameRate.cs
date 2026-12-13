using UnityEngine;

namespace MarkSlash.Flow
{
    // Phones run at 30 fps unless asked for more. Desktop players with vSync on ignore this.
    public static class FrameRate
    {
        public const int Target = 60;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ApplyOnLaunch()
        {
            // Left alone in the editor, where play mode tests run as fast as they can.
            if (!Application.isEditor)
                Apply();
        }

        public static void Apply() => Application.targetFrameRate = Target;
    }
}
