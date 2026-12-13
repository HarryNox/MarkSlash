using System;
using MarkSlash.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Build;

namespace MarkSlash.Tests
{
    public class BuildSettingsTests
    {
        [Test]
        public void ProjectHasTheReleaseIdentity()
        {
            Assert.AreEqual("MarkSlash", PlayerSettings.productName);
            Assert.AreEqual("HarryNox", PlayerSettings.companyName);
            Assert.AreEqual("1.0.0", PlayerSettings.bundleVersion);
            foreach (var target in new[] { NamedBuildTarget.Android, NamedBuildTarget.iOS, NamedBuildTarget.Standalone })
                Assert.AreEqual("com.harrynox.markslash", PlayerSettings.GetApplicationIdentifier(target), target.TargetName);
        }

        [Test]
        public void AndroidMeetsThePlayStoreTarget()
        {
            Assert.AreEqual(ScriptingImplementation.IL2CPP, PlayerSettings.GetScriptingBackend(NamedBuildTarget.Android));
            Assert.AreEqual(AndroidArchitecture.ARM64, PlayerSettings.Android.targetArchitectures);
            Assert.GreaterOrEqual((int)PlayerSettings.Android.targetSdkVersion, 36, "Google Play requires API 36 from 2026-08-31");
            Assert.AreEqual(AndroidSdkVersions.AndroidApiLevel26, PlayerSettings.Android.minSdkVersion);
            Assert.IsFalse(PlayerSettings.Android.useCustomKeystore, "no release key is set in the project");
            Assert.IsEmpty(PlayerSettings.Android.keystoreName ?? "");
        }

        [Test]
        public void IosTargetAndUnusedSensorsAreSet()
        {
            Assert.AreEqual(ProjectSetup.IosMinVersion, PlayerSettings.iOS.targetOSVersionString);
            Assert.AreEqual("15.0", ProjectSetup.IosMinVersion);
            Assert.AreEqual(0, PlayerSettings.accelerometerFrequency, "the game does not read the accelerometer");
        }

        [Test]
        public void PlayersAskForSixtyFramesASecond()
        {
            int before = UnityEngine.Application.targetFrameRate;
            try
            {
                MarkSlash.Flow.FrameRate.Apply();
                Assert.AreEqual(60, UnityEngine.Application.targetFrameRate);
            }
            finally
            {
                UnityEngine.Application.targetFrameRate = before;
            }
            var launch = typeof(MarkSlash.Flow.FrameRate).GetMethod("ApplyOnLaunch",
                System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
            Assert.IsNotNull(launch);
            var attribute = (UnityEngine.RuntimeInitializeOnLoadMethodAttribute)System.Attribute.GetCustomAttribute(
                launch, typeof(UnityEngine.RuntimeInitializeOnLoadMethodAttribute));
            Assert.IsNotNull(attribute, "applied on launch");
            Assert.AreEqual(UnityEngine.RuntimeInitializeLoadType.BeforeSceneLoad, attribute.loadType);
        }

        [Test]
        public void BuildNumberPrefersArgumentThenEnvironmentThenCommits()
        {
            Func<int> commits = () => 57;
            Assert.AreEqual(12, BuildScript.ResolveBuildNumber(new[] { "Unity", "-buildNumber", "12" }, "34", commits));
            Assert.AreEqual(34, BuildScript.ResolveBuildNumber(new[] { "Unity" }, "34", commits));
            Assert.AreEqual(57, BuildScript.ResolveBuildNumber(new[] { "Unity" }, null, commits));
            Assert.AreEqual(1, BuildScript.ResolveBuildNumber(new string[0], "", () => 0), "never below 1");
        }

        [Test]
        public void BuildNumberGrowsWithEachCommit()
        {
            int a = BuildScript.ResolveBuildNumber(new string[0], null, () => 100);
            int b = BuildScript.ResolveBuildNumber(new string[0], null, () => 101);
            Assert.Greater(b, a);
        }

        [TestCase("0")]
        [TestCase("-3")]
        [TestCase("abc")]
        [TestCase("2100000001")]
        public void BadBuildNumbersAreRefused(string value)
        {
            Assert.Throws<ArgumentException>(() => BuildScript.ResolveBuildNumber(new[] { "-buildNumber", value }, null, () => 5));
            Assert.Throws<ArgumentException>(() => BuildScript.ResolveBuildNumber(new string[0], value, () => 5));
        }

        [Test]
        public void BuildNumberIsAppliedToEveryPlatform()
        {
            int code = PlayerSettings.Android.bundleVersionCode;
            string ios = PlayerSettings.iOS.buildNumber, mac = PlayerSettings.macOS.buildNumber;
            try
            {
                BuildScript.ApplyBuildNumber(42);
                Assert.AreEqual(42, PlayerSettings.Android.bundleVersionCode);
                Assert.AreEqual("42", PlayerSettings.iOS.buildNumber);
                Assert.AreEqual("42", PlayerSettings.macOS.buildNumber);
            }
            finally
            {
                PlayerSettings.Android.bundleVersionCode = code;
                PlayerSettings.iOS.buildNumber = ios;
                PlayerSettings.macOS.buildNumber = mac;
            }
        }

        [Test]
        public void NonAsciiPathsAreDetectedForAndroid()
        {
            Assert.IsTrue(BuildScript.IsAscii("/Users/me/MarkSlash"));
            Assert.IsFalse(BuildScript.IsAscii("/Users/me/ソフト/MarkSlash"));
        }

        [Test]
        public void OutputsGoUnderBuilds()
        {
            foreach (BuildScript.Platform p in Enum.GetValues(typeof(BuildScript.Platform)))
                StringAssert.StartsWith("Builds", BuildScript.OutputPath(p));
            StringAssert.EndsWith(".apk", BuildScript.OutputPath(BuildScript.Platform.Android));
            StringAssert.EndsWith(".exe", BuildScript.OutputPath(BuildScript.Platform.Windows));
            StringAssert.EndsWith(".app", BuildScript.OutputPath(BuildScript.Platform.Mac));
        }
    }
}
