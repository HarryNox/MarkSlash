using System;
using System.IO;
using System.Linq;
using MarkSlash.Audio;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace MarkSlash.Tests
{
    // What Rebuild Scenes sets up for the built-in look: the sound slots and their import
    // settings, the glow, the fonts and the app icon.
    public class NeonSetupTests
    {
        const string Sfx = "Assets/MarkSlash/Audio/Sfx";
        const string Music = "Assets/MarkSlash/Audio/Music";

        static SoundSet Sounds => AssetDatabase.LoadAssetAtPath<SoundSet>("Assets/MarkSlash/Data/Sounds.asset");

        [Test]
        public void EverySoundSlotHasItsFile()
        {
            var sounds = Sounds;
            var expected = new (SoundCue cue, string file)[]
            {
                (SoundCue.StrokeStart, "stroke_start"), (SoundCue.StrokeLoop, "stroke_loop"),
                (SoundCue.RecognizeSuccess, "recognize_success"), (SoundCue.RecognizeFail, "recognize_fail"),
                (SoundCue.EnemyDefeat, "defeat_single"), (SoundCue.DefeatMulti, "defeat_multi"),
                (SoundCue.Damage, "damage"), (SoundCue.BossAppear, "boss_appear"), (SoundCue.BossHit, "boss_hit"),
                (SoundCue.BossDefeat, "boss_defeat"), (SoundCue.StageStart, "stage_start"), (SoundCue.StageClear, "stage_clear"),
                (SoundCue.GameOver, "game_over"), (SoundCue.Button, "ui_button"), (SoundCue.UiBack, "ui_back"),
                (SoundCue.Transition, "transition"),
            };
            foreach (var (cue, file) in expected)
            {
                var clip = sounds.Get(cue, out float volume);
                Assert.IsNotNull(clip, cue.ToString());
                Assert.AreEqual(file, clip.name, cue.ToString());
                Assert.AreEqual(1f, volume, cue.ToString());
            }
            // Graded cues: step n plays file n + 1, and a step past the end keeps the last one.
            for (int step = 0; step < 10; step++)
                Assert.AreEqual($"combo_{Mathf.Min(step, 7) + 1:00}", sounds.Get(SoundCue.Combo, step, out _).name);
            for (int step = 0; step < 4; step++)
                Assert.AreEqual($"armor_break_{Mathf.Min(step, 2) + 1}", sounds.Get(SoundCue.ArmorBreak, step, out _).name);
            for (int step = 0; step < 3; step++)
                Assert.AreEqual($"star_{step + 1}", sounds.Get(SoundCue.Star, step, out _).name);
            Assert.AreEqual("title_bgm", sounds.Get(MusicCue.Title, out _).name);
            Assert.AreEqual("stage_bgm", sounds.Get(MusicCue.Stage, out _).name);
            Assert.AreEqual("boss_bgm", sounds.Get(MusicCue.Boss, out _).name);
            Assert.AreEqual(Enum.GetValues(typeof(SoundCue)).Length, new SerializedObject(sounds).FindProperty("sounds").arraySize);
        }

        [Test]
        public void EveryFileInAudioIsUsed()
        {
            var sounds = Sounds;
            var used = Enum.GetValues(typeof(SoundCue)).Cast<SoundCue>()
                .SelectMany(cue => Enumerable.Range(0, 8).Select(step => sounds.Get(cue, step, out _)))
                .Where(c => c != null).Select(c => c.name).ToHashSet();
            foreach (var path in Directory.GetFiles(Sfx, "*.wav"))
                Assert.IsTrue(used.Contains(Path.GetFileNameWithoutExtension(path)), path);
        }

        [Test]
        public void MusicStreamsAndSoundsAreReadyInMemory()
        {
            foreach (var path in Directory.GetFiles(Music, "*.ogg"))
            {
                var s = ((AudioImporter)AssetImporter.GetAtPath(path)).defaultSampleSettings;
                Assert.AreEqual(AudioClipLoadType.Streaming, s.loadType, path);
                Assert.AreEqual(AudioCompressionFormat.Vorbis, s.compressionFormat, path);
            }
            foreach (var path in Directory.GetFiles(Sfx, "*.wav"))
            {
                var s = ((AudioImporter)AssetImporter.GetAtPath(path)).defaultSampleSettings;
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                var expected = clip.length >= 3.5f ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
                Assert.AreEqual(expected, s.loadType, $"{path} ({clip.length:0.00} s)");
            }
        }

        [Test]
        public void BloomIsLightEnoughForPhones()
        {
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>("Assets/MarkSlash/Data/PostProcess.asset");
            Assert.IsNotNull(profile);
            Assert.IsTrue(profile.TryGet(out Bloom bloom));
            Assert.IsTrue(bloom.active);
            Assert.GreaterOrEqual(bloom.threshold.value, 1f, "only the lights brighter than white glow; text and panels do not");
            Assert.Greater(bloom.intensity.value, 0f);
            Assert.AreEqual(BloomDownscaleMode.Quarter, bloom.downscale.value, "starts at a quarter of the screen");
            Assert.IsFalse(bloom.highQualityFiltering.value);
            Assert.LessOrEqual(bloom.maxIterations.value, 5);
            Assert.IsNull(bloom.dirtTexture.value);
        }

        [Test]
        public void FontsShipWithTheirLicense()
        {
            foreach (var font in new[] { "Orbitron-Bold", "Orbitron-Black", "Orbitron-Medium", "Rajdhani-SemiBold", "Rajdhani-Bold" })
                Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<Font>($"Assets/MarkSlash/Fonts/{font}.ttf"), font);
            foreach (var license in new[] { "Orbitron-OFL.txt", "Rajdhani-OFL.txt" })
            {
                var text = File.ReadAllText(Path.Combine("Assets/MarkSlash/Fonts", license));
                StringAssert.Contains("SIL OPEN FONT LICENSE", text.ToUpperInvariant(), license);
            }
        }

        [Test]
        public void AppIconAndSplashAreTheNeonOnes()
        {
            var icons = PlayerSettings.GetIcons(NamedBuildTarget.Unknown, IconKind.Any);
            Assert.IsNotEmpty(icons);
            Assert.AreEqual("Assets/MarkSlash/Art/Icons/Icon.png", AssetDatabase.GetAssetPath(icons[0]));
            var adaptive = PlayerSettings.GetSupportedIconKinds(NamedBuildTarget.Android).First(k => k.ToString().Contains("Adaptive"));
            var layers = PlayerSettings.GetPlatformIcons(NamedBuildTarget.Android, adaptive)[0].GetTextures();
            Assert.AreEqual("IconBackground", layers[0].name);
            Assert.AreEqual("IconForeground", layers[1].name);
            Assert.IsFalse(PlayerSettings.SplashScreen.showUnityLogo);
            Assert.AreEqual(1, PlayerSettings.SplashScreen.logos.Length);
            Assert.AreEqual("Splash", PlayerSettings.SplashScreen.logos[0].logo.name);
            Assert.IsTrue(PlayerSettings.enableFrameTimingStats, "the benchmark reads frame timings");
        }
    }
}
