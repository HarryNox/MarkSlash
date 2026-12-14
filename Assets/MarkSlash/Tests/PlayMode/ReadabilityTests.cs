using System.Collections;
using System.Collections.Generic;
using System.Linq;
using MarkSlash.Flow;
using MarkSlash.Gameplay;
using MarkSlash.Progress;
using MarkSlash.Theming;
using MarkSlash.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace MarkSlash.Tests
{
    // Text on a button or panel keeps its own light color; text straight on the background takes
    // the theme's text color with an outline. Either way, every text on screen is measured where it
    // is drawn: its brightest pixel (the letters) against what is behind them (the 30th percentile
    // of the letters' box and a margin around it) must reach 4.5:1 (WCAG AA for normal text).
    public class ReadabilityTests : GameTestBase
    {
        static readonly string[] MainOnBackground =
        {
            "Stage Label", "HP Label", "Score Label", "Combo Label", "Combo Label/Caption", "Boss Label",
            "Tutorial/Text/Message", "Tutorial/Text/Rules", "Tutorial/Text/Armor",
            "Lesson/Guide Caption/Text",
        };

        static readonly string[] TitleOnBackground =
        {
            "Main Menu/Tagline", "Main Menu/Version",
            "Stage Select/Header", "Stage Select/Page Label",
            "Settings/Header", "Settings/Music Label", "Settings/Music Value", "Settings/Sound Label", "Settings/Sound Value",
            "Settings/Reduce Effects/Label", "Settings/Reduce Effects/Caption",
            "Settings/Recognition Log/Recognition Log Toggle/Label", "Settings/Recognition Log/Path",
        };

        // Short-lived effect text (score popups, the multi-kill callout, the stage banner): drawn in
        // its own colors, but measured like the rest while it is on screen.
        static readonly string[] EffectRoots = { "Score Popups", "Callout", "Strip" };

        readonly HashSet<string> _onBackground = new HashSet<string>();
        readonly HashSet<string> _onBoard = new HashSet<string>();
        readonly HashSet<string> _measured = new HashSet<string>();

        GameHud Hud => Object.FindAnyObjectByType<GameHud>();

        public override void Setup()
        {
            base.Setup();
            _onBackground.Clear();
            _onBoard.Clear();
            _measured.Clear();
        }

        static string PathOf(Transform t)
        {
            var parts = new List<string>();
            for (; t != null && t.name != "Safe Area"; t = t.parent)
                parts.Insert(0, t.name);
            return string.Join("/", parts);
        }

        static Vector3 Center(RectTransform rect) => rect.TransformPoint(rect.rect.center);

        static bool Contains(RectTransform rect, Vector3 world) => rect.rect.Contains(rect.InverseTransformPoint(world));

        // On a board when an opaque image drawn before the text (a button, a panel's card) lies under its center.
        static bool IsOnBoard(Text text, List<Graphic> drawOrder)
        {
            var center = Center(text.rectTransform);
            int index = drawOrder.IndexOf(text);
            for (int i = 0; i < index; i++)
            {
                if (drawOrder[i] is Image image && image.enabled && image.color.a >= 0.9f
                    && Contains(image.rectTransform, center) && !IsBackdrop(image))
                    return true;
            }
            return false;
        }

        static bool FadingPopup(Text text)
        {
            var popups = text.GetComponentInParent<ScorePopups>();
            return popups != null && !popups.Steady(text);
        }

        // Text still fading in or out (the stage banner sliding past) is judged once it is fully shown.
        static float ShownAlpha(Text text)
        {
            float a = 1f;
            foreach (var g in text.GetComponentsInParent<CanvasGroup>())
                a *= g.alpha;
            return a;
        }

        // A panel's full-screen dimming, which is behind its card but is not a board.
        static bool IsBackdrop(Image image) => image.GetComponent<PanelIntro>() != null;

        // Dimmed on purpose by a panel's backdrop drawn over it.
        static bool IsCovered(Text text, List<Graphic> drawOrder)
        {
            var center = Center(text.rectTransform);
            for (int i = drawOrder.IndexOf(text) + 1; i < drawOrder.Count; i++)
            {
                if (drawOrder[i] is Image image && image.enabled && image.color.a > 0.1f && IsBackdrop(image) && Contains(image.rectTransform, center))
                    return true;
            }
            return false;
        }

        static bool IsEffect(string path) => EffectRoots.Any(r => path == r || path.StartsWith(r + "/") || path.Contains("/" + r + "/"));

        // Where the letters are inside the text's rectangle, so a bright border next to it is not
        // taken for the letters.
        static Rect GlyphRect(Text text)
        {
            var r = text.rectTransform.rect;
            float w = Mathf.Min(r.width, text.preferredWidth);
            float h = Mathf.Min(r.height, text.preferredHeight);
            int a = (int)text.alignment;
            float x = (a % 3) == 0 ? r.xMin : (a % 3) == 1 ? r.center.x - w * 0.5f : r.xMax - w;
            float y = a / 3 == 0 ? r.yMax - h : a / 3 == 1 ? r.center.y - h * 0.5f : r.yMin;
            return new Rect(x, y, w, h);
        }

        // Checks every text on screen, then renders the screen and measures each one.
        IEnumerator CheckScreen(string shot, int width = 720, int height = 1280)
        {
            // Panels are judged as they rest, after they have faded in.
            var intros = Object.FindObjectsByType<PanelIntro>(FindObjectsInactive.Exclude);
            float until = Time.realtimeSinceStartup + 3f;
            while (intros.Any(i => i != null && !i.Done) && Time.realtimeSinceStartup < until)
                yield return null;
            Canvas.ForceUpdateCanvases();
            // The screen's own canvas (the fader between scenes has a canvas of its own).
            var canvas = Object.FindObjectsByType<Canvas>(FindObjectsInactive.Exclude)
                .Where(c => c.isRootCanvas && c.GetComponent<ScreenFader>() == null)
                .OrderByDescending(c => c.GetComponentsInChildren<Text>().Length)
                .First();
            var background = _camera.backgroundColor;
            var drawOrder = canvas.GetComponentsInChildren<Graphic>().ToList();
            var measured = new List<Text>();
            foreach (var text in drawOrder.OfType<Text>().Where(t => t.enabled))
            {
                string path = PathOf(text.transform);
                bool effect = IsEffect(path);
                if (IsOnBoard(text, drawOrder))
                {
                    _onBoard.Add(path);
                    Assert.IsNull(text.GetComponent<ThemedText>(), $"{path} is on a board and keeps its own color");
                }
                else if (!effect)
                {
                    _onBackground.Add(path);
                    Assert.IsNotNull(text.GetComponent<ThemedText>(), $"{path} sits on the background but does not follow the theme");
                    float ratio = Contrast.Ratio(text.color, background);
                    Assert.GreaterOrEqual(ratio, Contrast.ReadableText, $"{path}: {text.color} on {background} is {ratio:0.00}:1");
                }
                if (!string.IsNullOrEmpty(text.text) && !IsCovered(text, drawOrder) && text.color.a > 0.9f && ShownAlpha(text) > 0.9f && !FadingPopup(text))
                    measured.Add(text);
            }

            var results = new List<(string path, float ratio, Color letters, Color behind)>();
            yield return Screenshots.Capture(_camera, shot, width, height, null, tex =>
            {
                foreach (var text in measured)
                {
                    // The letters with a little of their surroundings: heavy type can cover most of its own box.
                    var g = GlyphRect(text);
                    float pad = text.fontSize * 0.33f;
                    g = Rect.MinMaxRect(g.xMin - pad, g.yMin - pad, g.xMax + pad, g.yMax + pad);
                    var rt = text.rectTransform;
                    var min = RectTransformUtility.WorldToScreenPoint(_camera, rt.TransformPoint(new Vector3(g.xMin, g.yMin)));
                    var max = RectTransformUtility.WorldToScreenPoint(_camera, rt.TransformPoint(new Vector3(g.xMax, g.yMax)));
                    int x0 = Mathf.Clamp(Mathf.FloorToInt(min.x), 0, width - 1), x1 = Mathf.Clamp(Mathf.CeilToInt(max.x), x0 + 1, width);
                    int y0 = Mathf.Clamp(Mathf.FloorToInt(min.y), 0, height - 1), y1 = Mathf.Clamp(Mathf.CeilToInt(max.y), y0 + 1, height);
                    var pixels = tex.GetPixels(x0, y0, x1 - x0, y1 - y0);
                    var sorted = pixels.OrderBy(Contrast.Luminance).ToArray();
                    var behind = sorted[sorted.Length * 3 / 10];
                    var letters = sorted[sorted.Length - 1];
                    results.Add((PathOf(text.transform), Contrast.Ratio(letters, behind), letters, behind));
                }
            });

            foreach (var r in results)
            {
                _measured.Add(r.path);
                TestContext.WriteLine($"{shot} {r.path}: letters {r.letters} behind {r.behind} = {r.ratio:0.00}:1");
                Assert.GreaterOrEqual(r.ratio, Contrast.ReadableText, $"{shot} {r.path} on screen: letters {r.letters} behind {r.behind}");
            }
        }

        [UnityTest]
        public IEnumerator GameTextOnTheBackgroundIsReadable()
        {
            yield return LoadMain();
            Assert.AreEqual(GameState.Tutorial, _game.State);
            Assert.IsTrue(Hud.RulesShown);
            yield return CheckScreen("readable_tutorial_20x9", 1080, 2400);
            yield return CheckScreen("readable_tutorial_9x16");
            Hud.ShowTutorial(true, false, true);
            Assert.IsTrue(Hud.ArmorExplained);
            yield return CheckScreen("readable_armor_tutorial");

            // The tutorial's card, Skip and the caption under its guide symbol.
            _game.Lesson.Begin(1);
            yield return WaitFor(() => _game.Lesson.GuideSymbol.HasValue, 2f, "the tutorial's guide");
            yield return CheckScreen("readable_lesson");
            _game.Lesson.Stop();

            UseIdleStage(SymbolId.Horizontal);
            yield return null;
            yield return CheckScreen("readable_hud");

            Time.captureDeltaTime = 1f / 30f;
            SpawnAround(SymbolId.Horizontal, 90f, 3f);
            SpawnAround(SymbolId.Horizontal, 270f, 3f);
            yield return null;
            yield return DrawSymbol(SymbolId.Horizontal);
            Assert.AreEqual("2", Hud.ComboText);
            Assert.AreEqual(0, _game.Enemies.Count);
            yield return CheckScreen("readable_combo");

            Hud.SetBoss(5, 5);
            Assert.AreEqual(Texts.Boss(5, 5), Hud.BossText);
            yield return CheckScreen("readable_boss");
            Hud.HideBoss();

            _game.Pause();
            yield return CheckScreen("readable_pause");
            _game.Resume();
            yield return null;

            Hud.ShowGameOver(true);
            yield return CheckScreen("readable_game_over");
            Hud.ShowGameOver(false);

            Hud.ShowClear(new ClearRecord { Stage = 2, Stars = 2, Score = 300, BestStars = 2, BestScore = 300 }, 2, true, null);
            yield return CheckScreen("readable_clear");
            Hud.HideClear();

            CollectionAssert.AreEquivalent(MainOnBackground, _onBackground);
            CollectionAssert.IsSubsetOf(new[] { "Lesson/Card/Step", "Lesson/Card/Body", "Lesson/Skip Button/Text" }, _onBoard, "the tutorial's card and Skip");
            CollectionAssert.IsSubsetOf(new[] { "Pause Panel/Title", "Game Over Panel/Title", "Clear Panel/Title", "Clear Panel/Score", "Clear Panel/Best", "Clear Panel/Max Combo" }, _onBoard);
            CollectionAssert.IsSubsetOf(new[] { "Pause Panel/Resume Button/Text", "Clear Panel/Next Button/Text", "Game Over Panel/Retry Button/Text" }, _onBoard, "button labels are on a board");
            CollectionAssert.IsSubsetOf(new[] { "Callout" }, _measured, "the multi-kill callout was on screen and measured");
        }

        [UnityTest]
        public IEnumerator MenuTextOnTheBackgroundIsReadable()
        {
            PlayerProgress.Current.RecordClear(1, 3, 1000);
            SceneManager.LoadScene(SceneFlow.TitleScene);
            yield return WaitForScene(SceneFlow.TitleScene);
            var title = Object.FindAnyObjectByType<TitleScreen>();
            yield return CheckScreen("readable_title");

            yield return Click("Main Menu/Stage Select Button");
            yield return CheckScreen("readable_stage_select");
            yield return Click("Stage Select/Back Button");

            yield return Click("Main Menu/Settings Button");
            var header = (RectTransform)GameObject.Find("Settings/Header").transform;
            for (int i = 0; i < title.Settings.SecretTap.Required; i++)
            {
                Move(_mouse.position, RectTransformUtility.WorldToScreenPoint(_camera, Center(header)));
                yield return null;
                Press(_mouse.leftButton);
                yield return null;
                Release(_mouse.leftButton);
                yield return null;
            }
            Assert.IsTrue(title.Settings.RecognitionLogRowVisible);
            yield return CheckScreen("readable_settings");

            CollectionAssert.AreEquivalent(TitleOnBackground, _onBackground);
            CollectionAssert.IsSubsetOf(new[] { "Main Menu/Play Button/Text", "Stage Select/Stage Cell 1/Text", "Stage Select/Stage Cell 3/Text",
                "Settings/Tutorial Button/Text" }, _onBoard);
        }

        [UnityTest]
        public IEnumerator ThemeChangesTheBackgroundTextColor()
        {
            yield return LoadMain();
            UseIdleStage(SymbolId.Horizontal);
            yield return null;
            var themed = Object.FindObjectsByType<ThemedText>(FindObjectsInactive.Include);
            Assert.AreEqual(MainOnBackground.Length, themed.Length);
            var boardTexts = Object.FindObjectsByType<Text>(FindObjectsInactive.Include)
                .Where(t => t.GetComponent<ThemedText>() == null).ToList();
            Assert.IsNotEmpty(boardTexts);
            var boardColors = boardTexts.ToDictionary(t => t, t => t.color);

            var theme = ScriptableObject.CreateInstance<Theme>();
            theme.TextOnBackground = new Color(1f, 0.85f, 0.1f);
            theme.TextOutline = new Color(0.4f, 0f, 0f, 0.8f);
            _created.Add(theme);
            var original = _game.ThemeApplier.Theme;
            _game.ThemeApplier.SetTheme(theme);
            foreach (var t in themed)
            {
                Assert.AreEqual(theme.TextOnBackground, t.GetComponent<Text>().color, t.name);
                var outline = t.GetComponent<Outline>();
                Assert.AreEqual(theme.TextOutline, outline.effectColor, t.name);
                Assert.IsTrue(outline.enabled);
            }
            foreach (var t in boardTexts)
                Assert.AreEqual(boardColors[t], t.color, $"{t.name} on a board is not touched by the theme");

            var stage = GameObject.Find("Safe Area/Stage Label").GetComponent<Text>();
            Color letters = default;
            yield return Screenshots.Capture(_camera, "readable_theme_text", 720, 1280, null, tex =>
            {
                var corners = new Vector3[4];
                stage.rectTransform.GetWorldCorners(corners);
                var min = RectTransformUtility.WorldToScreenPoint(_camera, corners[0]);
                var max = RectTransformUtility.WorldToScreenPoint(_camera, corners[2]);
                var pixels = tex.GetPixels((int)min.x, (int)min.y, (int)(max.x - min.x), (int)(max.y - min.y));
                letters = pixels.OrderBy(Contrast.Luminance).Last();
            });
            Assert.Greater(letters.r, 0.8f, $"the stage label is drawn in the theme color: {letters}");
            Assert.Greater(letters.g, 0.65f, $"{letters}");
            Assert.Less(letters.b, 0.4f, $"{letters}");

            theme.TextOutline = new Color(0f, 0f, 0f, 0f);
            _game.ThemeApplier.SetTheme(theme);
            Assert.IsFalse(stage.GetComponent<Outline>().enabled, "alpha 0 turns the outline off");

            _game.ThemeApplier.SetTheme(original);
            foreach (var t in themed)
            {
                Assert.AreEqual(Color.white, t.GetComponent<Text>().color, t.name);
                Assert.IsTrue(t.GetComponent<Outline>().enabled);
            }

            SceneManager.LoadScene(SceneFlow.TitleScene);
            yield return WaitForScene(SceneFlow.TitleScene);
            var applier = Object.FindAnyObjectByType<ThemeApplier>();
            var titleThemed = Object.FindObjectsByType<ThemedText>(FindObjectsInactive.Include);
            Assert.AreEqual(TitleOnBackground.Length, titleThemed.Length);
            foreach (var t in titleThemed)
                Assert.AreEqual(Color.white, t.GetComponent<Text>().color, t.name);
            applier.SetTheme(theme);
            foreach (var t in titleThemed)
                Assert.AreEqual(theme.TextOnBackground, t.GetComponent<Text>().color, t.name);
            applier.SetTheme(original);
            foreach (var t in titleThemed)
                Assert.AreEqual(Color.white, t.GetComponent<Text>().color, t.name);
        }
    }
}
