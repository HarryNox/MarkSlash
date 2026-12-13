using UnityEngine.InputSystem;

namespace MarkSlash.Input
{
    // Esc on PC. The Android back button arrives as Esc too.
    public static class BackInput
    {
        public static bool WasPressed()
        {
            var keyboard = Keyboard.current;
            return keyboard != null && keyboard.escapeKey.wasPressedThisFrame;
        }
    }
}
