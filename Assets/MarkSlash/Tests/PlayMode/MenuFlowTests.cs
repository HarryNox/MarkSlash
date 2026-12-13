using System.Collections;
using System.IO;
using System.Linq;
using MarkSlash.Flow;
using MarkSlash.Gameplay;
using MarkSlash.Progress;
using MarkSlash.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace MarkSlash.Tests
{
    public class MenuFlowTests : GameTestBase
    {
        TitleScreen _title;
        GameHud Hud => Object.FindAnyObjectByType<GameHud>();

        IEnumerator OpenTitle()
        {
            SceneManager.LoadScene(SceneFlow.TitleScene);
            yield return WaitForScene(SceneFlow.TitleScene);
            _title = Object.FindAnyObjectByType<TitleScreen>();
            Assert.IsNotNull(_title);
        }

        IEnumerator BackToTitle(TitlePage page)
        {
            yield return WaitForScene(SceneFlow.TitleScene);
            _title = Object.FindAnyObjectByType<TitleScreen>();
            Assert.IsNotNull(_title);
            Assert.AreEqual(page, _title.Page);
        }

        StageButton Cell(int stage)
        {
            var cell = _title.StageSelect.CellFor(stage);
            Assert.IsNotNull(cell, $"stage {stage} on the current page");
            return cell;
        }

        IEnumerator FinishTutorials()
        {
            while (_game.State == GameState.Tutorial)
            {
                var symbol = _game.TutorialSymbol ?? _game.TutorialEnemy.Symbol;
                yield return DrawSymbol(symbol, symbol == SymbolId.Circle || symbol == SymbolId.Triangle ? 3f : 4f);
            }
        }

        [UnityTest]
        public IEnumerator TitleToStageOneClearUnlocksStageTwoAndSurvivesRelaunch()
        {
            yield return OpenTitle();
            Assert.AreEqual(TitlePage.Main, _title.Page);
            Assert.IsTrue(GameObject.Find("Main Menu/Logo").GetComponent<Image>().enabled, "the built-in logo shows until a theme replaces it");
            Assert.AreEqual(TitleScreen.ShowsQuit(Application.platform), _title.QuitShown);
            yield return Screenshots.Capture(_camera, "title", 720, 1280);

            yield return Click("Main Menu/Stage Select Button");
            Assert.AreEqual(TitlePage.StageSelect, _title.Page);
            Assert.IsTrue(Cell(1).Selectable);
            Assert.IsFalse(Cell(2).Selectable, "stage 2 is locked on a first launch");
            Assert.AreEqual(1, _title.StageSelect.PageCount);

            yield return Click(Cell(2).Button);
            yield return null;
            yield return null;
            Assert.AreEqual(SceneFlow.TitleScene, SceneManager.GetActiveScene().name, "a locked stage cannot be chosen");

            yield return Click(Cell(1).Button);
            yield return WaitForScene(SceneFlow.GameScene);
            Assert.AreEqual(1, _game.StageNumber);
            Assert.AreEqual(GameState.Tutorial, _game.State);
            yield return FinishTutorials();
            Assert.IsTrue(PlayerProgress.Current.HasSeenTutorial(SymbolId.Horizontal));

            yield return PlayStage(240f);
            Assert.AreEqual(GameState.Cleared, _game.State);
            var record = _game.LastClear;
            Assert.AreEqual(_game.Hp, record.Stars, "one star per HP left");
            Assert.AreEqual(record.Stars, Hud.ClearStars);
            Assert.Greater(record.Score, 0);
            Assert.AreEqual($"Score {record.Score}", Hud.ClearScoreText);
            Assert.AreEqual($"{record.Score}", Hud.ScoreText);
            Assert.Greater(_game.Score.MaxCombo, 0, "stage 1 is cleared by slashing");
            Assert.AreEqual($"Max Combo {_game.Score.MaxCombo}", Hud.ClearComboText);
            Assert.IsTrue(record.FirstClear);
            Assert.IsNotNull(GameObject.Find("Clear Panel/Next Button"));
            yield return Screenshots.Capture(_camera, "clear", 720, 1280);

            Assert.IsTrue(File.Exists(_savePath), "the clear is saved right away");

            yield return Click("Clear Panel/Stages Button");
            yield return BackToTitle(TitlePage.StageSelect);
            Assert.AreEqual(record.Stars, Cell(1).Stars);
            Assert.IsTrue(Cell(2).Selectable, "the next stage is open");
            Assert.IsFalse(Cell(3).Selectable);

            Relaunch();
            Assert.AreEqual(LoadStatus.Loaded, PlayerProgress.Current.LoadStatus);
            yield return OpenTitle();
            Assert.AreEqual(TitlePage.Main, _title.Page, "a fresh launch opens on the main menu");
            Assert.AreEqual(2, _title.PlayStage);
            yield return Click("Main Menu/Stage Select Button");
            Assert.AreEqual(record.Stars, Cell(1).Stars);
            Assert.IsTrue(Cell(2).Selectable);
            Assert.IsFalse(Cell(3).Selectable);
            yield return Screenshots.Capture(_camera, "stage_select", 720, 1280);

            yield return PressBack();
            Assert.AreEqual(TitlePage.Main, _title.Page);
            yield return Click("Main Menu/Play Button");
            yield return WaitForScene(SceneFlow.GameScene);
            Assert.AreEqual(2, _game.StageNumber, "Play continues from the first stage not yet cleared");
            Assert.AreEqual(SymbolId.Vertical, _game.TutorialSymbol, "stage 2 brings a new symbol");

            _game.LoadStage(1);
            Assert.AreEqual(GameState.Playing, _game.State, "the tutorial seen before the relaunch is not shown again");
        }

        // Apple advises against apps closing themselves: iOS has no Quit, and the other three
        // buttons close up around the same middle with the same spacing.
        [UnityTest]
        public IEnumerator QuitIsLeftOutOnIOSAndTheOtherButtonsCloseUp()
        {
            Assert.IsFalse(TitleScreen.ShowsQuit(RuntimePlatform.IPhonePlayer));
            foreach (var platform in new[] { RuntimePlatform.Android, RuntimePlatform.OSXPlayer, RuntimePlatform.WindowsPlayer,
                         RuntimePlatform.OSXEditor, RuntimePlatform.WindowsEditor })
                Assert.IsTrue(TitleScreen.ShowsQuit(platform), $"{platform} keeps Quit");

            yield return OpenTitle();
            Assert.IsTrue(_title.QuitShown, "this is not iOS");
            var names = new[] { "Play Button", "Stage Select Button", "Settings Button", "Quit Button" };
            Vector2 At(string name) => ((RectTransform)GameObject.Find("Main Menu/" + name).transform).anchoredPosition;
            var four = new Vector2[4];
            for (int i = 0; i < 4; i++)
                four[i] = At(names[i]);
            float step = four[0].y - four[1].y;
            Assert.Greater(step, 0f);
            Assert.AreEqual(step, four[2].y - four[3].y, 0.01f);
            float middle = (four[0].y + four[3].y) * 0.5f;

            _title.ArrangeMenu(false);
            Assert.IsFalse(_title.QuitShown);
            Assert.IsNull(GameObject.Find("Main Menu/Quit Button"));
            var three = new Vector2[3];
            for (int i = 0; i < 3; i++)
                three[i] = At(names[i]);
            Assert.AreEqual(step, three[0].y - three[1].y, 0.01f, "same spacing");
            Assert.AreEqual(step, three[1].y - three[2].y, 0.01f, "same spacing");
            Assert.AreEqual(middle, (three[0].y + three[2].y) * 0.5f, 0.01f, "same middle");
            Assert.IsTrue(three.All(p => Mathf.Approximately(p.x, four[0].x)));
            yield return null;
            yield return Screenshots.Capture(_camera, "title_ios", 720, 1280);
            yield return Screenshots.Capture(_camera, "title_ios_20x9", 540, 1200);

            _title.ArrangeMenu(true);
            Assert.IsTrue(_title.QuitShown);
            for (int i = 0; i < 4; i++)
                Assert.Less(Vector2.Distance(four[i], At(names[i])), 0.01f, $"{names[i]} back in place");
        }

        [UnityTest]
        public IEnumerator StageSelectPagesUpToEndlessStagesAndKeepsLockedOnesClosed()
        {
            var progress = PlayerProgress.Current;
            for (int n = 1; n <= 150; n++)
                progress.RecordClear(n, 1 + n % 3, n * 100);
            Assert.IsTrue(progress.Save());
            Relaunch();

            yield return OpenTitle();
            yield return Click("Main Menu/Stage Select Button");
            var select = _title.StageSelect;
            Assert.AreEqual(8, select.PageCount);
            Assert.AreEqual(7, select.Page, "opens on the page with the furthest open stage");
            Assert.AreEqual("141-160", GameObject.Find("Stage Select/Page Label").GetComponent<Text>().text);
            Assert.IsTrue(Cell(150).Selectable);
            Assert.AreEqual(1, Cell(150).Stars);
            Assert.IsTrue(Cell(151).Selectable);
            Assert.AreEqual(0, Cell(151).Stars);
            Assert.IsFalse(Cell(152).Selectable);
            Assert.IsFalse(Cell(160).Selectable);
            Assert.IsFalse(GameObject.Find("Stage Select/Next Page Button").GetComponent<Button>().interactable, "no page past the frontier");
            yield return Screenshots.Capture(_camera, "stage_select_endless", 720, 1280);

            yield return Click("Stage Select/First Page Button");
            Assert.AreEqual(0, select.Page);
            Assert.AreEqual(2, Cell(1).Stars);
            Assert.AreEqual(3, Cell(2).Stars);
            yield return Click("Stage Select/Next Page Button");
            Assert.AreEqual(1, select.Page);
            yield return Click("Stage Select/Previous Page Button");
            Assert.AreEqual(0, select.Page);
            yield return Click("Stage Select/Last Page Button");
            Assert.AreEqual(7, select.Page);

            yield return Click(Cell(152).Button);
            yield return null;
            yield return null;
            Assert.AreEqual(SceneFlow.TitleScene, SceneManager.GetActiveScene().name);

            yield return Click(Cell(151).Button);
            yield return WaitForScene(SceneFlow.GameScene);
            Assert.AreEqual(151, _game.StageNumber);
            Assert.AreEqual(GameState.Playing, _game.State);
            Assert.AreEqual(151, PlayerProgress.Current.MaxReachedStage);

            Assert.IsTrue(SceneFlow.LoadGame(400));
            yield return WaitForScene(SceneFlow.GameScene);
            Assert.AreEqual(151, _game.StageNumber, "a locked stage request falls back to the furthest open one");
        }

        [UnityTest]
        public IEnumerator DamagedSaveStartsLikeAFirstLaunchAndIsRepairedByTheNextSave()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_savePath));
            File.WriteAllText(_savePath, "{\"version\":1,\"stages\":[{\"stage\":3,\"sta");
            Relaunch();
            Assert.AreEqual(LoadStatus.Corrupt, PlayerProgress.Current.LoadStatus);

            yield return OpenTitle();
            yield return Click("Main Menu/Stage Select Button");
            Assert.IsTrue(Cell(1).Selectable);
            Assert.IsFalse(Cell(2).Selectable);
            yield return Click(Cell(1).Button);
            yield return WaitForScene(SceneFlow.GameScene);
            Assert.AreEqual(GameState.Tutorial, _game.State, "tutorials start over too");
            _game.ForceClear();
            yield return null;

            Relaunch();
            Assert.AreEqual(LoadStatus.Loaded, PlayerProgress.Current.LoadStatus);
            Assert.IsTrue(PlayerProgress.Current.IsCleared(1));
            Assert.AreEqual(2, PlayerProgress.Current.UnlockedThrough);
        }

        [UnityTest]
        public IEnumerator SettingsChangeVolumeAndAreSaved()
        {
            yield return OpenTitle();
            yield return Click("Main Menu/Settings Button");
            Assert.AreEqual(TitlePage.Settings, _title.Page);
            var settings = _title.Settings;
            Assert.AreEqual(SaveData.DefaultMusicVolume, settings.MusicSlider.value, 1e-4f);
            Assert.AreEqual("80%", GameObject.Find("Settings/Music Value").GetComponent<Text>().text);

            settings.MusicSlider.value = 0.3f;
            settings.SoundSlider.value = 0.6f;
            Assert.AreEqual(0.3f, PlayerProgress.Current.MusicVolume, 1e-4f);
            Assert.AreEqual("30%", GameObject.Find("Settings/Music Value").GetComponent<Text>().text);
            var effectSource = _title.Sound.GetComponents<AudioSource>()[0];
            Assert.AreEqual(0.6f, effectSource.volume, 1e-4f, "the change is heard at once");
            yield return Screenshots.Capture(_camera, "settings", 720, 1280);

            yield return PressBack();
            Assert.AreEqual(TitlePage.Main, _title.Page);
            Relaunch();
            Assert.AreEqual(0.3f, PlayerProgress.Current.MusicVolume, 1e-4f);
            Assert.AreEqual(0.6f, PlayerProgress.Current.SoundVolume, 1e-4f);

            yield return OpenTitle();
            yield return Click("Main Menu/Settings Button");
            Assert.AreEqual(0.3f, _title.Settings.MusicSlider.value, 1e-4f);
            yield return Click("Settings/Back Button");
            Assert.AreEqual(TitlePage.Main, _title.Page);
        }

        [UnityTest]
        public IEnumerator MashingBackInGameAndMenusStaysConsistent()
        {
            yield return LoadMain();
            UseIdleStage(SymbolId.Horizontal);

            for (int i = 0; i < 7; i++)
                yield return PressBack();
            Assert.AreEqual(GameState.Paused, _game.State, "seven presses end paused");
            Assert.AreEqual(0f, Time.timeScale);
            Assert.IsNotNull(GameObject.Find("Pause Panel/Stages Button"));
            yield return PressBack();
            Assert.AreEqual(GameState.Playing, _game.State);
            Assert.AreEqual(1f, Time.timeScale);

            // Presses on consecutive frames, without waiting for the release.
            for (int i = 0; i < 6; i++)
            {
                Press(_keyboard.escapeKey);
                yield return null;
                Release(_keyboard.escapeKey);
            }
            yield return null;
            Assert.AreEqual(GameState.Playing, _game.State);

            _game.ForceClear();
            yield return null;
            Assert.AreEqual(GameState.Cleared, _game.State);
            for (int i = 0; i < 6; i++)
                yield return PressBack();
            // Presses during the fade out are ignored; the title opens where the first one led.
            yield return BackToTitle(TitlePage.StageSelect);
            for (int i = 0; i < 4; i++)
                yield return PressBack();
            Assert.AreEqual(TitlePage.Main, _title.Page, "further presses lead back to the main menu and stop there");
            Assert.AreEqual(1f, Time.timeScale);

            yield return Click("Main Menu/Settings Button");
            for (int i = 0; i < 5; i++)
                yield return PressBack();
            Assert.AreEqual(TitlePage.Main, _title.Page, "back stops at the main menu");
            Assert.AreEqual(SceneFlow.TitleScene, SceneManager.GetActiveScene().name);
        }

        [UnityTest]
        public IEnumerator BackDuringTutorialPausesAndResumesTheTutorial()
        {
            yield return LoadMain();
            Assert.AreEqual(GameState.Tutorial, _game.State);
            yield return PressBack();
            Assert.AreEqual(GameState.Paused, _game.State);
            yield return DrawSymbol(SymbolId.Horizontal);
            Assert.AreEqual(GameState.Paused, _game.State, "no drawing while paused");
            yield return PressBack();
            Assert.AreEqual(GameState.Tutorial, _game.State);
            Assert.AreEqual(SymbolId.Horizontal, _game.TutorialSymbol);
        }

        [UnityTest]
        public IEnumerator BackAfterGameOverGoesToStageSelect()
        {
            yield return LoadMain();
            UseIdleStage(SymbolId.Horizontal);
            for (int i = 0; i < _game.MaxHp; i++)
            {
                while (_game.IsInvulnerable)
                    yield return null;
                SpawnAround(SymbolId.Horizontal, 90f, 0.2f);
                yield return null;
                yield return null;
            }
            Assert.AreEqual(GameState.GameOver, _game.State);
            yield return PressBack();
            yield return BackToTitle(TitlePage.StageSelect);
        }

        [UnityTest]
        public IEnumerator PauseMenuRetryAndStageSelect()
        {
            yield return LoadMain();
            UseIdleStage(SymbolId.Horizontal);
            SpawnAround(SymbolId.Horizontal, 0f, 5f);
            yield return DrawSymbol(SymbolId.Horizontal);
            Assert.Greater(_game.Score.Score, 0);

            yield return Click("Canvas/Safe Area/Pause Button");
            Assert.AreEqual(GameState.Paused, _game.State);
            yield return Click("Pause Panel/Retry Button");
            Assert.AreEqual(GameState.Playing, _game.State);
            Assert.AreEqual(1f, Time.timeScale);
            Assert.AreEqual(0, _game.Score.Score, "retry starts the score over");
            Assert.AreEqual("0", Hud.ScoreText);

            yield return Click("Canvas/Safe Area/Pause Button");
            yield return Click("Pause Panel/Stages Button");
            yield return BackToTitle(TitlePage.StageSelect);
            Assert.AreEqual(1f, Time.timeScale);
        }
    }
}
