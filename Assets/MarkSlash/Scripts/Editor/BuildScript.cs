using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using Debug = UnityEngine.Debug;

namespace MarkSlash.Editor
{
    // Batch mode entry points, e.g.
    // Unity -batchmode -quit -projectPath . -executeMethod MarkSlash.Editor.BuildScript.BuildAll -logFile Logs/build.log
    // Optional arguments: -buildNumber <n>, -development. See docs/BUILD.md.
    public static class BuildScript
    {
        public const string OutputRoot = "Builds";
        public const string BuildNumberVariable = "MARKSLASH_BUILD_NUMBER";
        public const string KeystoreVariable = "MARKSLASH_KEYSTORE";
        public const string KeystorePassVariable = "MARKSLASH_KEYSTORE_PASS";
        public const string KeyAliasVariable = "MARKSLASH_KEY_ALIAS";
        public const string KeyPassVariable = "MARKSLASH_KEY_PASS";

        public enum Platform
        {
            Android,
            AndroidBundle,
            iOS,
            Mac,
            Windows,
        }

        [MenuItem("Tools/MarkSlash/Build/Android APK")]
        public static void BuildAndroid() => RunAndExit(Platform.Android);

        [MenuItem("Tools/MarkSlash/Build/Android App Bundle (release key)")]
        public static void BuildAndroidBundle() => RunAndExit(Platform.AndroidBundle);

        [MenuItem("Tools/MarkSlash/Build/iOS Xcode Project")]
        public static void BuildIOS() => RunAndExit(Platform.iOS);

        [MenuItem("Tools/MarkSlash/Build/macOS")]
        public static void BuildMac() => RunAndExit(Platform.Mac);

        [MenuItem("Tools/MarkSlash/Build/Windows")]
        public static void BuildWindows() => RunAndExit(Platform.Windows);

        // Everything that builds from a path with non-ASCII characters; tools/build-all.sh adds Android.
        [MenuItem("Tools/MarkSlash/Build/iOS + macOS + Windows")]
        public static void BuildAppleAndWindows() => RunAndExit(Platform.iOS, Platform.Mac, Platform.Windows);

        [MenuItem("Tools/MarkSlash/Build/All Platforms")]
        public static void BuildAll() => RunAndExit(Platform.Android, Platform.iOS, Platform.Mac, Platform.Windows);

        static void RunAndExit(params Platform[] platforms)
        {
            bool ok = true;
            foreach (var p in platforms)
            {
                try
                {
                    ok &= Build(p);
                }
                catch (Exception e)
                {
                    Debug.LogError($"MarkSlash build failed: {p}: {e}");
                    ok = false;
                }
            }
            if (UnityEngine.Application.isBatchMode)
                EditorApplication.Exit(ok ? 0 : 1);
        }

        public static string OutputPath(Platform platform)
        {
            switch (platform)
            {
                case Platform.Android: return Path.Combine(OutputRoot, "Android", ProjectSetup.ProductName + ".apk");
                case Platform.AndroidBundle: return Path.Combine(OutputRoot, "Android", ProjectSetup.ProductName + ".aab");
                case Platform.iOS: return Path.Combine(OutputRoot, "iOS");
                case Platform.Mac: return Path.Combine(OutputRoot, "Mac", ProjectSetup.ProductName + ".app");
                case Platform.Windows: return Path.Combine(OutputRoot, "Windows", ProjectSetup.ProductName + ".exe");
                default: throw new ArgumentOutOfRangeException(nameof(platform));
            }
        }

        static BuildTarget TargetOf(Platform platform)
        {
            switch (platform)
            {
                case Platform.Android:
                case Platform.AndroidBundle: return BuildTarget.Android;
                case Platform.iOS: return BuildTarget.iOS;
                case Platform.Mac: return BuildTarget.StandaloneOSX;
                case Platform.Windows: return BuildTarget.StandaloneWindows64;
                default: throw new ArgumentOutOfRangeException(nameof(platform));
            }
        }

        public static bool Build(Platform platform)
        {
            var target = TargetOf(platform);
            var group = BuildPipeline.GetBuildTargetGroup(target);
            if (!BuildPipeline.IsBuildTargetSupported(group, target))
                throw new InvalidOperationException($"{target} support is not installed");

            if (target == BuildTarget.Android && !IsAscii(Directory.GetCurrentDirectory()))
                throw new InvalidOperationException($"The Android tools need a project path without non-ASCII characters: {Directory.GetCurrentDirectory()}. See docs/BUILD.md");

            ProjectSetup.ApplyPlayerSettings();
            if (EditorUserBuildSettings.activeBuildTarget != target)
                EditorUserBuildSettings.SwitchActiveBuildTarget(group, target);

            var output = OutputPath(platform);
            var outputDir = platform == Platform.iOS ? output : Path.GetDirectoryName(output);
            if (Directory.Exists(outputDir))
                Directory.Delete(outputDir, true);
            Directory.CreateDirectory(outputDir);

            int buildNumber = ResolveBuildNumber(Environment.GetCommandLineArgs(), Environment.GetEnvironmentVariable(BuildNumberVariable), GitCommitCount);
            var saved = SavedSettings.Capture();
            try
            {
                ApplyBuildNumber(buildNumber);
                var options = HasArgument("-development") ? BuildOptions.Development : BuildOptions.None;
                switch (platform)
                {
                    case Platform.Android:
                    case Platform.AndroidBundle:
                        EditorUserBuildSettings.buildAppBundle = platform == Platform.AndroidBundle;
                        EditorUserBuildSettings.exportAsGoogleAndroidProject = false;
                        if (!ApplyReleaseKeystore() && platform == Platform.AndroidBundle)
                            throw new InvalidOperationException($"An app bundle for the store needs {KeystoreVariable}, {KeystorePassVariable} and {KeyAliasVariable}");
                        break;
                    case Platform.iOS:
                        PlayerSettings.iOS.sdkVersion = iOSSdkVersion.DeviceSDK;
                        break;
                    case Platform.Mac:
                        UnityEditor.OSXStandalone.UserBuildSettings.architecture = OSArchitecture.x64ARM64;
                        UnityEditor.OSXStandalone.UserBuildSettings.createXcodeProject = false;
                        break;
                }

                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
                    locationPathName = output,
                    target = target,
                    targetGroup = group,
                    options = options,
                });
                var summary = report.summary;
                if (summary.result != BuildResult.Succeeded)
                {
                    Debug.LogError($"MarkSlash build failed: {platform} {summary.result}, {summary.totalErrors} errors");
                    return false;
                }
                Debug.Log($"MarkSlash build succeeded: {platform} {output} {SizeOf(output)} bytes, version {PlayerSettings.bundleVersion} ({buildNumber}), {summary.totalTime.TotalSeconds:F0} s");
                return true;
            }
            finally
            {
                saved.Restore();
                AssetDatabase.SaveAssets();
            }
        }

        // -buildNumber wins, then the environment variable, then the number of commits.
        public static int ResolveBuildNumber(string[] args, string environmentValue, Func<int> commitCount)
        {
            var fromArgs = ArgumentValue(args, "-buildNumber");
            if (TryParseBuildNumber(fromArgs, out int n) || TryParseBuildNumber(environmentValue, out n))
                return n;
            if (!string.IsNullOrEmpty(fromArgs) || !string.IsNullOrEmpty(environmentValue))
                throw new ArgumentException($"Build number must be a whole number from 1 to 2100000000: {fromArgs ?? environmentValue}");
            return Math.Max(1, commitCount());
        }

        static bool TryParseBuildNumber(string value, out int number)
        {
            // Google Play allows version codes up to 2100000000.
            return int.TryParse(value, out number) && number >= 1 && number <= 2100000000;
        }

        public static void ApplyBuildNumber(int number)
        {
            PlayerSettings.Android.bundleVersionCode = number;
            PlayerSettings.iOS.buildNumber = number.ToString();
            PlayerSettings.macOS.buildNumber = number.ToString();
        }

        static int GitCommitCount()
        {
            try
            {
                var info = new ProcessStartInfo("git", "rev-list --count HEAD")
                {
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                };
                using var process = Process.Start(info);
                var text = process.StandardOutput.ReadToEnd().Trim();
                process.WaitForExit();
                return process.ExitCode == 0 && int.TryParse(text, out int count) ? count : 1;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"Could not count commits for the build number: {e.Message}");
                return 1;
            }
        }

        // Reads the release key from the environment. Nothing about it is written to the project.
        static bool ApplyReleaseKeystore()
        {
            var path = Environment.GetEnvironmentVariable(KeystoreVariable);
            if (string.IsNullOrEmpty(path))
            {
                PlayerSettings.Android.useCustomKeystore = false;
                return false;
            }
            if (!File.Exists(path))
                throw new FileNotFoundException($"{KeystoreVariable} does not exist", path);
            var storePass = Environment.GetEnvironmentVariable(KeystorePassVariable);
            var alias = Environment.GetEnvironmentVariable(KeyAliasVariable);
            if (string.IsNullOrEmpty(storePass) || string.IsNullOrEmpty(alias))
                throw new InvalidOperationException($"{KeystoreVariable} needs {KeystorePassVariable} and {KeyAliasVariable}");
            var keyPass = Environment.GetEnvironmentVariable(KeyPassVariable);
            PlayerSettings.Android.useCustomKeystore = true;
            PlayerSettings.Android.keystoreName = Path.GetFullPath(path);
            PlayerSettings.Android.keystorePass = storePass;
            PlayerSettings.Android.keyaliasName = alias;
            PlayerSettings.Android.keyaliasPass = string.IsNullOrEmpty(keyPass) ? storePass : keyPass;
            return true;
        }

        // Settings changed only for one build, put back so the project files stay unchanged.
        sealed class SavedSettings
        {
            int _versionCode;
            string _iosBuild, _macBuild;
            bool _customKeystore, _appBundle;
            string _keystoreName, _alias;

            public static SavedSettings Capture() => new SavedSettings
            {
                _versionCode = PlayerSettings.Android.bundleVersionCode,
                _iosBuild = PlayerSettings.iOS.buildNumber,
                _macBuild = PlayerSettings.macOS.buildNumber,
                _customKeystore = PlayerSettings.Android.useCustomKeystore,
                _keystoreName = PlayerSettings.Android.keystoreName,
                _alias = PlayerSettings.Android.keyaliasName,
                _appBundle = EditorUserBuildSettings.buildAppBundle,
            };

            public void Restore()
            {
                PlayerSettings.Android.bundleVersionCode = _versionCode;
                PlayerSettings.iOS.buildNumber = _iosBuild;
                PlayerSettings.macOS.buildNumber = _macBuild;
                PlayerSettings.Android.useCustomKeystore = _customKeystore;
                PlayerSettings.Android.keystoreName = _keystoreName;
                PlayerSettings.Android.keyaliasName = _alias;
                PlayerSettings.Android.keystorePass = "";
                PlayerSettings.Android.keyaliasPass = "";
                EditorUserBuildSettings.buildAppBundle = _appBundle;
            }
        }

        public static bool IsAscii(string path) => path.All(c => c < 128);

        static long SizeOf(string path)
        {
            if (File.Exists(path))
                return new FileInfo(path).Length;
            if (!Directory.Exists(path))
                return 0;
            return new DirectoryInfo(path).EnumerateFiles("*", SearchOption.AllDirectories).Sum(f => f.Length);
        }

        static bool HasArgument(string name) => Environment.GetCommandLineArgs().Contains(name);

        public static string ArgumentValue(string name) => ArgumentValue(Environment.GetCommandLineArgs(), name);

        public static string ArgumentValue(IReadOnlyList<string> args, string name)
        {
            for (int i = 0; i + 1 < args.Count; i++)
            {
                if (args[i] == name)
                    return args[i + 1];
            }
            return null;
        }
    }
}
