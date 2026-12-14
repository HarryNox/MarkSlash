using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using MarkSlash.Flow;
using MarkSlash.Gameplay;
using MarkSlash.Progress;
using MarkSlash.UI;
using MarkSlash.Visuals;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace MarkSlash.Tests
{
    // Every screen in Japanese, at 9:16 and at 20:9: each text on screen has a glyph in its font
    // for every character (no empty boxes), has no English left (the game's name is in the logo
    // picture, and "HP" is kept as games write it), fits its box on one line per line written, and
    // lies inside the screen. Each screen is saved as ja_<screen>_<shape>.png for the sheet.
    public class JapaneseScreensTests : GameTestBase
    {
        static readonly (string name, int width, int height)[] Shapes = { ("9x16", 720, 1280), ("20x9", 1080, 2400) };
        static readonly Regex Latin = new Regex("[A-Za-z]");

        readonly List<string> _shots = new List<string>();
        readonly HashSet<string> _checkedTexts = new HashSet<string>();

        GameHud Hud => Object.FindAnyObjectByType<GameHud>();

        public override void Setup()
        {
            base.Setup();
            _shots.Clear();
            _checkedTexts.Clear();
        }

        static string PathOf(Transform t)
        {
            var parts = new List<string>();
            for (; t != null && t.name != "Safe Area"; t = t.parent)
                parts.Insert(0, t.name);
            return string.Join("/", parts);
        }

        // The recognition log's file path is a path, not wording.
        static bool IsFilePath(Text text) => text.name == "Path";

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

        IEnumerator Shoot(string screen, System.Action<List<string>> alsoCheck = null)
        {
            var intros = Object.FindObjectsByType<PanelIntro>(FindObjectsInactive.Exclude);
            float until = Time.realtimeSinceStartup + 3f;
            while (intros.Any(i => i != null && !i.Done) && Time.realtimeSinceStartup < until)
                yield return null;

            foreach (var shape in Shapes)
            {
                var problems = new List<string>();
                List<Text> texts = null;
                yield return Screenshots.Capture(_camera, $"ja_{screen}_{shape.name}", shape.width, shape.height, null, _ =>
                {
                    texts = Object.FindObjectsByType<Text>(FindObjectsInactive.Exclude)
                        .Where(t => t.enabled && !string.IsNullOrEmpty(t.text) && t.color.a > 0.01f).ToList();
                    foreach (var text in texts)
                        Check(text, shape.width, shape.height, problems);
                    alsoCheck?.Invoke(problems);
                });
                _shots.Add($"ja_{screen}_{shape.name}");
                Assert.IsNotEmpty(texts, $"{screen}: some text on screen");
                Assert.IsEmpty(problems, $"{screen} at {shape.name}:\n" + string.Join("\n", problems));
            }
        }

        void Check(Text text, int width, int height, List<string> problems)
        {
            string path = PathOf(text.transform);
            _checkedTexts.Add(path);
            string missing = FontGlyphs.Missing(text.font, text.text);
            if (missing.Length > 0)
                problems.Add($"{path}: \"{text.text}\" has no glyph in {text.font.name} for \"{missing}\"");
            if (IsFilePath(text))
                return;
            if (Latin.IsMatch(text.text.Replace(Texts.Hp, "")))
                problems.Add($"{path}: English left in \"{text.text}\"");

            var rect = text.rectTransform.rect;
            if (text.preferredWidth > rect.width + 1f)
                problems.Add($"{path}: \"{text.text}\" is {text.preferredWidth:0} wide in a box of {rect.width:0}");
            if (text.preferredHeight > rect.height + 2f)
                problems.Add($"{path}: \"{text.text}\" is {text.preferredHeight:0} high in a box of {rect.height:0}");
            int lines = text.text.Split('\n').Length;
            if (text.cachedTextGenerator.lineCount > lines)
                problems.Add($"{path}: \"{text.text}\" wraps onto {text.cachedTextGenerator.lineCount} lines");

            var g = GlyphRect(text);
            var a = RectTransformUtility.WorldToScreenPoint(_camera, text.rectTransform.TransformPoint(new Vector3(g.xMin, g.yMin)));
            var b = RectTransformUtility.WorldToScreenPoint(_camera, text.rectTransform.TransformPoint(new Vector3(g.xMax, g.yMax)));
            if (Mathf.Min(a.x, b.x) < -1f || Mathf.Max(a.x, b.x) > width + 1f || Mathf.Min(a.y, b.y) < -1f || Mathf.Max(a.y, b.y) > height + 1f)
                problems.Add($"{path}: \"{text.text}\" runs off the screen ({a} to {b} on {width}x{height})");
        }

        static Rect ScreenRect(RectTransform rect, Rect local, Camera camera)
        {
            var a = RectTransformUtility.WorldToScreenPoint(camera, rect.TransformPoint(new Vector3(local.xMin, local.yMin)));
            var b = RectTransformUtility.WorldToScreenPoint(camera, rect.TransformPoint(new Vector3(local.xMax, local.yMax)));
            return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
        }

        // The callout's letters stay off the banner's band (the stage number, the boss warning).
        // Checked on the frame the picture is taken.
        void CalloutClearOfBanner(List<string> problems)
        {
            var callout = Object.FindAnyObjectByType<Callout>();
            var band = GameObject.Find("Banner/Strip/Band");
            if (callout.Shown == null || band == null)
            {
                problems.Add($"callout ({callout.Shown ?? "gone"}) and banner ({(band != null ? "shown" : "gone")}) both on screen");
                return;
            }
            var label = callout.Label.GetComponent<Text>();
            var letters = ScreenRect(callout.Label, GlyphRect(label), _camera);
            var bandRect = (RectTransform)band.transform;
            var strip = ScreenRect(bandRect, bandRect.rect, _camera);
            if (letters.Overlaps(strip))
                problems.Add($"\"{callout.Shown}\" at {letters} lies on the banner at {strip}");
        }

        [UnityTest]
        public IEnumerator MenusAreJapaneseAndFit()
        {
            PlayerProgress.Current.RecordClear(1, 3, 1200);
            PlayerProgress.Current.RecordClear(2, 2, 900);
            SceneManager.LoadScene(SceneFlow.TitleScene);
            yield return WaitForScene(SceneFlow.TitleScene);
            var title = Object.FindAnyObjectByType<TitleScreen>();
            yield return Shoot("title");

            yield return Click("Main Menu/Play Button");
            Assert.IsTrue(title.TutorialPromptShown);
            yield return Shoot("title_prompt");
            title.CloseTutorialPrompt();

            title.ArrangeMenu(false);
            yield return Shoot("title_ios");
            title.ArrangeMenu(TitleScreen.ShowsQuit(Application.platform));

            yield return Click("Main Menu/Stage Select Button");
            yield return Shoot("stage_select");
            // The temporary debug stage picker, while it is on (DebugStages.On).
            var picker = title.StageSelect.GetComponentInChildren<DebugStagePicker>(true);
            Assert.AreEqual(DebugStages.Enabled, picker != null, "the debug picker is there exactly while DebugStages is on");
            if (picker != null)
            {
                yield return Click(picker.OpenButton);
                Assert.IsTrue(picker.IsOpen);
                yield return Shoot("debug_stages");
                yield return Click(picker.CloseButton);
                CollectionAssert.IsSubsetOf(new[] { "Stage Select/Debug Stage Picker/Debug Stage Button/Text",
                    "Stage Select/Debug Stage Picker/Debug Stage Panel/Title", "Stage Select/Debug Stage Picker/Debug Stage Panel/Note",
                    "Stage Select/Debug Stage Picker/Debug Stage Panel/Stage", "Stage Select/Debug Stage Picker/Debug Stage Panel/Play Button/Text",
                    "Stage Select/Debug Stage Picker/Debug Stage Panel/Close Button/Text" }, _checkedTexts);
                foreach (var text in picker.GetComponentsInChildren<Text>(true))
                    Assert.IsTrue(text.font != null && (text.font.name.StartsWith("MPLUS1p") || text.font.name.StartsWith("Orbitron")),
                        $"{PathOf(text.transform)} uses the game's fonts, not {(text.font != null ? text.font.name : "none")}");
            }
            yield return Click("Stage Select/Back Button");

            yield return Click("Main Menu/Settings Button");
            yield return Shoot("settings");
            var header = GameObject.Find("Settings/Header").GetComponent<RectTransform>();
            for (int i = 0; i < title.Settings.SecretTap.Required; i++)
            {
                Move(_mouse.position, RectTransformUtility.WorldToScreenPoint(_camera, header.TransformPoint(header.rect.center)));
                yield return null;
                Press(_mouse.leftButton);
                yield return null;
                Release(_mouse.leftButton);
                yield return null;
            }
            Assert.IsTrue(title.Settings.RecognitionLogRowVisible);
            yield return Shoot("settings_log");

            CollectionAssert.IsSubsetOf(new[] { "Main Menu/Tagline", "Main Menu/Version", "Main Menu/Play Button/Text", "Main Menu/Quit Button/Text",
                "Tutorial Prompt/Title", "Tutorial Prompt/Yes Button/Text", "Tutorial Prompt/No Button/Text",
                "Stage Select/Header", "Stage Select/Back Button/Text", "Settings/Header", "Settings/Music Label", "Settings/Sound Label",
                "Settings/Reduce Effects/Label", "Settings/Reduce Effects/Caption", "Settings/Tutorial Button/Text",
                "Settings/Recognition Log/Recognition Log Toggle/Label" }, _checkedTexts);
        }

        [UnityTest]
        public IEnumerator PlayScreensAreJapaneseAndFit()
        {
            yield return LoadMain();
            Assert.AreEqual(GameState.Tutorial, _game.State);
            yield return Shoot("first_symbol");
            Hud.ShowTutorial(true, false, true);
            yield return Shoot("armor_explained");

            UseIdleStage(SymbolId.Horizontal);
            yield return null;
            var banner = Object.FindAnyObjectByType<Banner>();
            Assert.AreEqual(Texts.StageBanner(2), banner.Title);
            Time.captureDeltaTime = 1f / 30f;
            for (int i = 0; i < 4; i++)
                SpawnAround(SymbolId.Horizontal, 45f + 90f * i, 3f);
            yield return null;
            yield return DrawSymbol(SymbolId.Horizontal);
            Time.captureDeltaTime = 0f;
            Assert.AreEqual(Texts.MultiSlash(4), Object.FindAnyObjectByType<Callout>().Shown);
            yield return Shoot("multi_slash", CalloutClearOfBanner);

            Hud.SetBoss(30, 30);
            banner.ShowWarning();
            // Once it has slid in.
            yield return new WaitForSecondsRealtime(0.3f);
            yield return Shoot("boss_warning", CalloutClearOfBanner);
            Object.FindAnyObjectByType<Callout>().Show(Texts.BossDown, NeonPalette.Gold);
            yield return Shoot("boss_down", CalloutClearOfBanner);
            Hud.HideBoss();
            banner.Hide();

            _game.Pause();
            yield return Shoot("pause");
            _game.Resume();
            yield return null;

            Hud.ShowGameOver(true);
            yield return Shoot("game_over");
            Hud.ShowGameOver(false);

            Hud.ShowClear(new ClearRecord { Stage = 2, Stars = 3, Score = 123456, BestStars = 3, BestScore = 123456, NewBestScore = true }, 88, true, null);
            yield return Shoot("clear_new_best");
            Hud.ShowClear(new ClearRecord { Stage = 2, Stars = 1, Score = 9800, BestStars = 3, BestScore = 123456 }, 12, false, null);
            yield return Shoot("clear_best");
            Hud.HideClear();

            CollectionAssert.IsSubsetOf(new[] { "Stage Label", "HP Label", "Combo Label/Caption", "Boss Label", "Callout",
                "Tutorial/Text/Message", "Tutorial/Text/Rules", "Tutorial/Text/Armor", "Banner/Strip/Title", "Banner/Strip/Subtitle",
                "Pause Panel/Title", "Pause Panel/Stages Button/Text", "Game Over Panel/Title", "Clear Panel/Title",
                "Clear Panel/Score", "Clear Panel/Best", "Clear Panel/Max Combo", "Clear Panel/Next Button/Text" }, _checkedTexts);
        }

        [UnityTest]
        public IEnumerator TutorialScreensAreJapaneseAndFit()
        {
            SceneFlow.LoadTutorial(1);
            yield return WaitForScene(SceneFlow.GameScene);
            var lesson = _game.Lesson;
            Time.captureDeltaTime = 1f / 30f;
            yield return WaitFor(() => lesson.Enemies.Count > 0 && lesson.Enemies[0].Speed == 0f, 15f, "the first enemy waiting");
            Time.captureDeltaTime = 0f;
            yield return Shoot("lesson_1_draw");

            Time.captureDeltaTime = 1f / 30f;
            yield return DrawSymbol(SymbolId.Horizontal);
            Time.captureDeltaTime = 0f;
            Assert.AreEqual(Texts.Nice, Object.FindAnyObjectByType<Callout>().Shown);
            yield return Shoot("lesson_nice");

            Time.captureDeltaTime = 1f / 30f;
            yield return WaitFor(() => lesson.Step == LessonStep.Multi && lesson.Enemies.All(e => e.Speed == 0f), 15f, "step 2 with its enemies waiting");
            Time.captureDeltaTime = 0f;
            yield return Shoot("lesson_2_multi");

            Time.captureDeltaTime = 1f / 30f;
            yield return DrawSymbol(SymbolId.Vertical);
            yield return DrawSymbol(SymbolId.Horizontal);
            yield return WaitFor(() => lesson.Step == LessonStep.Damage && lesson.Enemies.Count > 0 && OnScreen(lesson.Enemies[0].transform.position), 10f, "step 3");
            Time.captureDeltaTime = 0f;
            yield return Shoot("lesson_3_damage");

            Time.captureDeltaTime = 1f / 30f;
            yield return WaitFor(() => lesson.Step == LessonStep.Armor && lesson.Enemies.Count > 0 && lesson.Enemies[0].Speed == 0f, 20f, "step 4 with the armored enemy waiting");
            Time.captureDeltaTime = 0f;
            yield return Shoot("lesson_4_armor");

            _game.Pause();
            yield return Shoot("lesson_pause");
            _game.Resume();

            Time.captureDeltaTime = 1f / 30f;
            foreach (var symbol in new[] { SymbolId.Horizontal, SymbolId.Vertical, SymbolId.Caret })
                yield return DrawSymbol(symbol);
            yield return WaitFor(() => lesson.Step == LessonStep.Done, 10f, "the end");
            Time.captureDeltaTime = 0f;
            yield return Shoot("lesson_done");

            CollectionAssert.IsSubsetOf(new[] { "Lesson/Card/Step", "Lesson/Card/Body", "Lesson/Skip Button/Text", "Lesson/Guide Caption/Text",
                "Pause Panel/Restart Tutorial Button/Text", "Pause Panel/Quit Tutorial Button/Text",
                "Lesson Done Panel/Title", "Lesson Done Panel/Body", "Lesson Done Panel/Done Button/Text" }, _checkedTexts);
        }
    }
}
