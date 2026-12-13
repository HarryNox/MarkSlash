using System;
using MarkSlash.Audio;
using MarkSlash.Effects;
using MarkSlash.Gameplay;
using MarkSlash.Theming;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace MarkSlash.Tests
{
    public class SlotAssetTests
    {
        [Test]
        public void EmptySlotsReturnNothing()
        {
            var sounds = ScriptableObject.CreateInstance<SoundSet>();
            var effects = ScriptableObject.CreateInstance<EffectSet>();
            var theme = ScriptableObject.CreateInstance<Theme>();
            try
            {
                sounds.FillSlots();
                effects.FillSlots();
                foreach (SoundCue cue in Enum.GetValues(typeof(SoundCue)))
                    Assert.IsNull(sounds.Get(cue, out _), cue.ToString());
                foreach (MusicCue cue in Enum.GetValues(typeof(MusicCue)))
                    Assert.IsNull(sounds.Get(cue, out _), cue.ToString());
                foreach (EffectCue cue in Enum.GetValues(typeof(EffectCue)))
                    Assert.IsNull(effects.Get(cue, out _), cue.ToString());
                foreach (ThemeSlot slot in Enum.GetValues(typeof(ThemeSlot)))
                    Assert.IsNull(theme.Get(slot), slot.ToString());
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(sounds);
                UnityEngine.Object.DestroyImmediate(effects);
                UnityEngine.Object.DestroyImmediate(theme);
            }
        }

        [Test]
        public void FillSlotsKeepsAssignedClips()
        {
            var sounds = ScriptableObject.CreateInstance<SoundSet>();
            var clip = AudioClip.Create("hit", 100, 1, 44100, false);
            try
            {
                sounds.Set(SoundCue.Damage, clip, 0.5f);
                sounds.FillSlots();
                sounds.FillSlots();
                Assert.AreSame(clip, sounds.Get(SoundCue.Damage, out float volume));
                Assert.AreEqual(0.5f, volume);
                var so = new SerializedObject(sounds);
                Assert.AreEqual(Enum.GetValues(typeof(SoundCue)).Length, so.FindProperty("sounds").arraySize, "one slot per cue");
                Assert.AreEqual(Enum.GetValues(typeof(MusicCue)).Length - 1, so.FindProperty("music").arraySize);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(sounds);
                UnityEngine.Object.DestroyImmediate(clip);
            }
        }

        [Test]
        public void ThemeSlotsRoundTrip()
        {
            var theme = ScriptableObject.CreateInstance<Theme>();
            var tex = new Texture2D(4, 4);
            var sprite = Sprite.Create(tex, new Rect(0, 0, 4, 4), Vector2.one * 0.5f);
            try
            {
                foreach (ThemeSlot slot in Enum.GetValues(typeof(ThemeSlot)))
                {
                    theme.Set(slot, sprite);
                    Assert.AreSame(sprite, theme.Get(slot), slot.ToString());
                    theme.Set(slot, null);
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(theme);
                UnityEngine.Object.DestroyImmediate(sprite);
                UnityEngine.Object.DestroyImmediate(tex);
            }
        }

        [Test]
        public void ProjectAssetsHaveEverySlot()
        {
            var theme = AssetDatabase.LoadAssetAtPath<Theme>("Assets/MarkSlash/Data/Theme.asset");
            var sounds = AssetDatabase.LoadAssetAtPath<SoundSet>("Assets/MarkSlash/Data/Sounds.asset");
            var effects = AssetDatabase.LoadAssetAtPath<EffectSet>("Assets/MarkSlash/Data/Effects.asset");
            Assert.IsNotNull(theme);
            Assert.IsNotNull(sounds);
            Assert.IsNotNull(effects);
            Assert.AreSame(AssetDatabase.LoadAssetAtPath<SymbolArt>("Assets/MarkSlash/Data/SymbolArt.asset"), theme.SymbolArt);
            Assert.AreEqual(Enum.GetValues(typeof(SoundCue)).Length, new SerializedObject(sounds).FindProperty("sounds").arraySize);
            Assert.AreEqual(Enum.GetValues(typeof(EffectCue)).Length, new SerializedObject(effects).FindProperty("entries").arraySize);
        }

        [Test]
        public void BuildStartsAtTheTitleScene()
        {
            var scenes = EditorBuildSettings.scenes;
            Assert.AreEqual(2, scenes.Length);
            StringAssert.EndsWith("Title.unity", scenes[0].path);
            StringAssert.EndsWith("Main.unity", scenes[1].path);
        }
    }
}
