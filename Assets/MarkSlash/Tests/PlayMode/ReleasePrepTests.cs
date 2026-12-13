using System.Collections;
using System.IO;
using MarkSlash.Flow;
using MarkSlash.Gameplay;
using MarkSlash.Progress;
using MarkSlash.Recognition;
using MarkSlash.Stages;
using MarkSlash.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace MarkSlash.Tests
{
    public class ReleasePrepTests : GameTestBase
    {
        string LogPath => RecognitionLog.PathNextTo(_savePath);

        IEnumerator ClickRect(RectTransform rect)
        {
            var screen = RectTransformUtility.WorldToScreenPoint(_camera, rect.TransformPoint(rect.rect.center));
            Move(_mouse.position, screen);
            yield return null;
            Press(_mouse.leftButton);
            yield return null;
            Release(_mouse.leftButton);
            yield return null;
        }

        IEnumerator OpenSettings()
        {
            SceneManager.LoadScene(SceneFlow.TitleScene);
            yield return WaitForScene(SceneFlow.TitleScene);
            yield return Click("Main Menu/Settings Button");
        }

        [UnityTest]
        public IEnumerator StrokesAreLoggedOnlyWhileTheSwitchIsOn()
        {
            yield return LoadMain();
            UseIdleStage(SymbolId.Horizontal, SymbolId.V);
            Assert.IsFalse(PlayerProgress.Current.RecognitionLogEnabled, "off on a first launch");

            yield return DrawSymbol(SymbolId.V);
            Assert.IsTrue(_game.LastRecognition.Success);
            Assert.IsFalse(File.Exists(LogPath), "nothing is written while off");
            Assert.IsFalse(Directory.Exists(Path.GetDirectoryName(LogPath)));

            PlayerProgress.Current.RecognitionLogEnabled = true;
            yield return DrawSymbol(SymbolId.V);
            yield return DrawWorld(StrokeFactory.Zigzag(6, 1f, 0.4f), 3f, new Vector2(-1.5f, 0f));
            Assert.IsFalse(_game.LastRecognition.Success);
            var entries = RecognitionLog.Read(LogPath);
            Assert.AreEqual(2, entries.Count);
            Assert.AreEqual(2, entries[0].stage);
            Assert.AreEqual("play", entries[0].mode);
            Assert.IsTrue(entries[0].success);
            Assert.AreEqual("V", entries[0].symbol);
            Assert.Greater(entries[0].duration, 0f);
            Assert.AreEqual(_camera.pixelRect.width, entries[0].width);
            Assert.IsFalse(entries[1].success);
            Assert.AreEqual("", entries[1].symbol);

            PlayerProgress.Current.RecognitionLogEnabled = false;
            yield return DrawSymbol(SymbolId.V);
            Assert.AreEqual(2, RecognitionLog.Read(LogPath).Count, "turning it off stops the log");
        }

        [UnityTest]
        public IEnumerator TutorialStrokesRecordTheSymbolAskedFor()
        {
            PlayerProgress.Current.RecognitionLogEnabled = true;
            yield return LoadMain();
            var stage = ScriptableObject.CreateInstance<StageData>();
            stage.SetSpawns(new[] { new SpawnEntry(9999f, SymbolId.Circle, 0f, 0.1f) });
            var db = ScriptableObject.CreateInstance<StageDatabase>();
            db.SetStages(new[] { stage });
            _created.Add(stage);
            _created.Add(db);
            _game.SetStageDatabase(db);
            _game.LoadStage(1);
            Assert.AreEqual(GameState.Tutorial, _game.State);

            yield return DrawSymbol(SymbolId.Horizontal);
            yield return DrawSymbol(SymbolId.Circle);
            Assert.AreEqual(GameState.Playing, _game.State);
            var entries = RecognitionLog.Read(LogPath);
            Assert.AreEqual(2, entries.Count);
            Assert.AreEqual("tutorial", entries[0].mode);
            Assert.AreEqual("Circle", entries[0].expected);
            Assert.AreEqual("Horizontal", entries[0].symbol);
            Assert.AreEqual("Circle", entries[1].symbol);
        }

        [UnityTest]
        public IEnumerator HiddenSwitchInSettingsTurnsTheLogOnAndIsSaved()
        {
            yield return OpenSettings();
            var title = Object.FindAnyObjectByType<TitleScreen>();
            Assert.AreEqual(TitlePage.Settings, title.Page);
            var settings = title.Settings;
            Assert.IsFalse(settings.RecognitionLogRowVisible, "hidden by default");

            var header = (RectTransform)GameObject.Find("Settings/Header").transform;
            for (int i = 0; i < settings.SecretTap.Required - 1; i++)
                yield return ClickRect(header);
            Assert.IsFalse(settings.RecognitionLogRowVisible, "a few taps are not enough");
            yield return ClickRect(header);
            Assert.IsTrue(settings.RecognitionLogRowVisible);
            Assert.IsFalse(settings.RecognitionLogToggle.isOn);
            StringAssert.Contains("RecognitionLog", GameObject.Find("Settings/Recognition Log/Path").GetComponent<Text>().text);
            yield return Screenshots.Capture(_camera, "settings_recognition_log", 720, 1280);

            yield return ClickRect((RectTransform)settings.RecognitionLogToggle.transform);
            Assert.IsTrue(settings.RecognitionLogToggle.isOn);
            Assert.IsTrue(PlayerProgress.Current.RecognitionLogEnabled);

            yield return Click("Settings/Back Button");
            Relaunch();
            Assert.IsTrue(PlayerProgress.Current.RecognitionLogEnabled, "saved when the settings close");

            yield return OpenSettings();
            settings = Object.FindAnyObjectByType<TitleScreen>().Settings;
            Assert.IsTrue(settings.RecognitionLogRowVisible, "stays visible while on, so it can be turned off");
            yield return ClickRect((RectTransform)settings.RecognitionLogToggle.transform);
            Assert.IsFalse(PlayerProgress.Current.RecognitionLogEnabled);
        }

        [UnityTest]
        public IEnumerator ClearButtonsCloseUpWhenNextIsHidden()
        {
            yield return LoadMain();
            UseIdleStage(SymbolId.Horizontal);
            var hud = Object.FindAnyObjectByType<GameHud>();
            var record = new ClearRecord { Stage = 2, Stars = 3, Score = 100, BestStars = 3, BestScore = 100 };
            hud.ShowClear(record, 0, true, null);
            yield return null;
            var card = (RectTransform)GameObject.Find("Clear Panel/Card").transform;
            float nextY = Y(hud.NextButton), retryY = Y(hud.ClearRetryButton), stagesY = Y(hud.ClearStagesButton);
            Assert.Greater(nextY, retryY);
            Assert.Greater(retryY, stagesY);
            float cardTop = Top(card), cardBottom = Bottom(card);
            float gap = Bottom(hud.ClearStagesButton) - cardBottom;

            hud.ShowClear(record, 0, false, null);
            yield return null;
            Assert.IsFalse(hud.NextButton.gameObject.activeSelf);
            Assert.AreEqual(nextY, Y(hud.ClearRetryButton), 0.01f, "Retry moves up into Next's place");
            Assert.AreEqual(retryY, Y(hud.ClearStagesButton), 0.01f);
            Assert.AreEqual(cardTop, Top(card), 0.01f, "the card keeps its top");
            Assert.AreEqual(gap, Bottom(hud.ClearStagesButton) - Bottom(card), 0.01f, "and ends as far below the last button as before");
            yield return Screenshots.Capture(_camera, "clear_without_next", 720, 1280);

            hud.ShowClear(record, 0, true, null);
            yield return null;
            Assert.AreEqual(nextY, Y(hud.NextButton), 0.01f);
            Assert.AreEqual(retryY, Y(hud.ClearRetryButton), 0.01f, "showing Next again restores the layout");
            Assert.AreEqual(stagesY, Y(hud.ClearStagesButton), 0.01f);
            Assert.AreEqual(cardBottom, Bottom(card), 0.01f);
        }

        [UnityTest]
        public IEnumerator LastStageOfTheDatabaseClearsWithoutGap()
        {
            yield return LoadMain();
            var stage = ScriptableObject.CreateInstance<StageData>();
            stage.SetSpawns(new[] { new SpawnEntry(0f, SymbolId.V, 0f, 0.5f) });
            UseStage(stage, SymbolId.V);
            var hud = Object.FindAnyObjectByType<GameHud>();
            float nextY = Y(hud.NextButton);
            yield return DrawSymbol(SymbolId.V);
            yield return null;
            Assert.AreEqual(GameState.Cleared, _game.State);
            Assert.IsFalse(hud.NextButton.gameObject.activeSelf, "the last stage of this database has no next");
            Assert.AreEqual(nextY, Y(hud.ClearRetryButton), 0.01f);
        }

        static float Y(Button b) => ((RectTransform)b.transform).anchoredPosition.y;
        static float Top(RectTransform r) => r.anchoredPosition.y + r.sizeDelta.y * 0.5f;
        static float Bottom(RectTransform r) => r.anchoredPosition.y - r.sizeDelta.y * 0.5f;
        static float Bottom(Button b) => Bottom((RectTransform)b.transform);
    }
}
