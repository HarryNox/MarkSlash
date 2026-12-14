using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using MarkSlash.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MarkSlash.Tests
{
    // The wording is Japanese and every character has a glyph in the font that draws it, read from
    // the font files themselves.
    public class JapaneseTextTests
    {
        static readonly string[] JapaneseFonts = { "MPLUS1p-Bold", "MPLUS1p-Black" };
        static readonly string[] Scenes = { "Assets/MarkSlash/Scenes/Title.unity", "Assets/MarkSlash/Scenes/Main.unity" };

        static Font Load(string name) => AssetDatabase.LoadAssetAtPath<Font>($"Assets/MarkSlash/Fonts/{name}.ttf");

        [Test]
        public void TheGlyphReaderAgreesWithKnownCharacters()
        {
            var bold = FontGlyphs.Of(Load("MPLUS1p-Bold"));
            foreach (char c in "あア漢Ａ0A！？")
                Assert.IsTrue(bold.Contains(c), $"{c} is in M PLUS 1p");
            Assert.IsFalse(bold.Contains(0x1F600), "no emoji");
            var orbitron = FontGlyphs.Of(Load("Orbitron-Black"));
            Assert.IsTrue(orbitron.Contains('7'));
            Assert.IsFalse(orbitron.Contains('あ'), "Orbitron has no Japanese");
        }

        [Test]
        public void EveryWordHasAGlyphInBothJapaneseFonts()
        {
            var all = string.Concat(Texts.All());
            Assert.Greater(all.Length, 300);
            foreach (var name in JapaneseFonts)
                Assert.IsEmpty(FontGlyphs.Missing(Load(name), all), $"characters missing from {name}");
        }

        [Test]
        public void NoEnglishInTheWording()
        {
            foreach (var text in Texts.All())
                Assert.IsFalse(Regex.IsMatch(text.Replace(Texts.Hp, ""), "[A-Za-z]"), $"English in \"{text}\"");
        }

        // Every text in both scenes, shown or not, as built: Japanese where it is words, Orbitron
        // only for numbers, and a glyph for every character.
        [Test]
        public void SceneTextsHaveTheirGlyphs()
        {
            var setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                var seen = new List<string>();
                foreach (var path in Scenes)
                {
                    var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                    var texts = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Text>(true)).ToList();
                    Assert.Greater(texts.Count, 10, path);
                    foreach (var text in texts)
                    {
                        string where = $"{Path.GetFileNameWithoutExtension(path)}: {text.transform.parent?.name}/{text.name}";
                        seen.Add(where);
                        Assert.IsNotNull(text.font, where);
                        StringAssert.StartsWith(Application.dataPath, FontGlyphs.PathOf(text.font));
                        Assert.IsTrue(File.Exists(FontGlyphs.PathOf(text.font)), $"{where} uses a font of the game: {text.font.name}");
                        Assert.IsEmpty(FontGlyphs.Missing(text.font, text.text), $"{where}: \"{text.text}\"");
                        Assert.IsFalse(Regex.IsMatch(text.text.Replace(Texts.Hp, ""), "[A-Za-z]"), $"{where}: English in \"{text.text}\"");
                        if (text.font.name.StartsWith("Orbitron"))
                            Assert.IsTrue(Regex.IsMatch(text.text, @"^[0-9+\-%/<>HP]*$"), $"{where}: Orbitron is for numbers only, not \"{text.text}\"");
                    }
                }
                Assert.Greater(seen.Count, 60);
            }
            finally
            {
                if (setup.Length > 0)
                    EditorSceneManager.RestoreSceneManagerSetup(setup);
                else
                    EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            }
        }
    }
}
