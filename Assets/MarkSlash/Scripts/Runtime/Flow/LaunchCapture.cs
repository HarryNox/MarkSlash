using System.Collections;
using UnityEngine;

namespace MarkSlash.Flow
{
    // Desktop players only: "-captureScreenshot <png> -quitAfter <seconds>" saves the screen and
    // quits, so a fresh build can be checked without anyone at the keyboard.
    public class LaunchCapture : MonoBehaviour
    {
        string _path;
        float _delay;

#if UNITY_STANDALONE && !UNITY_EDITOR
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            var args = System.Environment.GetCommandLineArgs();
            string path = null;
            float delay = 3f;
            for (int i = 0; i + 1 < args.Length; i++)
            {
                if (args[i] == "-captureScreenshot")
                    path = args[i + 1];
                else if (args[i] == "-quitAfter")
                    float.TryParse(args[i + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out delay);
            }
            if (string.IsNullOrEmpty(path))
                return;
            Application.runInBackground = true;
            var go = new GameObject("Launch Capture");
            DontDestroyOnLoad(go);
            var capture = go.AddComponent<LaunchCapture>();
            capture._path = path;
            capture._delay = Mathf.Max(0.5f, delay);
        }
#endif

        IEnumerator Start()
        {
            yield return new WaitForSecondsRealtime(_delay);
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(_path);
            yield return new WaitForSecondsRealtime(1f);
            Debug.Log($"Captured {_path} at {Screen.width}x{Screen.height}, target frame rate {Application.targetFrameRate}, data {Application.persistentDataPath}");
            Application.Quit();
        }
    }
}
