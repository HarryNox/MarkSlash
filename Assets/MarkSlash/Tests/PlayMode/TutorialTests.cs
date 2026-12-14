using System.Collections;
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
    // Play asks about the tutorial every time; the tutorial is played with real strokes and can be
    // left at any point.
    public class TutorialTests : GameTestBase
    {
        TitleScreen _title;
        TutorialLesson Lesson => _game.Lesson;
        LessonView View => Object.FindAnyObjectByType<LessonView>();

        IEnumerator OpenTitle()
        {
            SceneManager.LoadScene(SceneFlow.TitleScene);
            yield return WaitForScene(SceneFlow.TitleScene);
            _title = Object.FindAnyObjectByType<TitleScreen>();
        }

        IEnumerator WaitForStep(LessonStep step) => WaitFor(() => Lesson.Step == step, 12f, $"tutorial step {step}");

        static string TextOf(string path) => GameObject.Find(path).GetComponent<Text>().text;

        [UnityTest]
        public IEnumerator PlayAsksInJapaneseAndYesStartsTheTutorial()
        {
            yield return OpenTitle();
            Assert.IsFalse(_title.TutorialPromptShown);
            yield return Click("Main Menu/Play Button");
            Assert.IsTrue(_title.TutorialPromptShown);
            Assert.AreEqual(Texts.TutorialPrompt, TextOf("Tutorial Prompt/Title"));
            Assert.AreEqual(Texts.Yes, TextOf("Tutorial Prompt/Yes Button/Text"));
            Assert.AreEqual(Texts.No, TextOf("Tutorial Prompt/No Button/Text"));
            Assert.IsTrue(ButtonLook.IsPrimary(GameObject.Find("Tutorial Prompt/Yes Button").GetComponent<Button>()),
                "before the tutorial has been played, Yes is the lit choice");
            Assert.AreEqual(SceneFlow.TitleScene, SceneManager.GetActiveScene().name, "nothing starts until it is answered");

            yield return Click("Tutorial Prompt/Yes Button");
            yield return WaitForScene(SceneFlow.GameScene);
            Assert.IsTrue(_game.InLesson);
            Assert.AreEqual(LessonStep.Draw, Lesson.Step);
            Assert.AreEqual(1, Lesson.ThenStage, "after the tutorial, the stage Play would have started");
            Assert.AreEqual(Texts.Tutorial, Object.FindAnyObjectByType<GameHud>().StageText);
        }

        [UnityTest]
        public IEnumerator NoStartsTheGameAndBackClosesTheQuestion()
        {
            yield return OpenTitle();
            yield return Click("Main Menu/Play Button");
            Assert.IsTrue(_title.TutorialPromptShown);
            yield return PressBack();
            Assert.IsFalse(_title.TutorialPromptShown, "back closes the question");
            Assert.AreEqual(TitlePage.Main, _title.Page);

            yield return Click("Main Menu/Play Button");
            Assert.IsTrue(_title.TutorialPromptShown, "asked again each time");
            yield return Click("Tutorial Prompt/No Button");
            yield return WaitForScene(SceneFlow.GameScene);
            Assert.IsFalse(_game.InLesson);
            Assert.AreEqual(1, _game.StageNumber);
            Assert.AreEqual(GameState.Tutorial, _game.State, "stage 1 still shows its first symbol");
        }

        // Each step moves on only once it has been done: one stroke, a stroke that takes three at
        // once, a hit taken, and an armored enemy's three plates.
        [UnityTest]
        public IEnumerator TheTutorialIsPlayedThroughWithStrokes()
        {
            SceneFlow.LoadTutorial(1);
            yield return WaitForScene(SceneFlow.GameScene);
            Time.captureDeltaTime = 1f / 30f;
            Assert.AreEqual(LessonStep.Draw, Lesson.Step);
            StringAssert.StartsWith("1 / 4", View.StepText);
            yield return WaitFor(() => Lesson.GuideSymbol.HasValue, 2f, "the guide symbol");
            Assert.AreEqual(SymbolId.Horizontal, Lesson.GuideSymbol);

            // A wrong symbol does nothing; the step waits.
            yield return DrawSymbol(SymbolId.Vertical);
            yield return null;
            Assert.AreEqual(LessonStep.Draw, Lesson.Step);
            Assert.AreEqual(1, Lesson.Enemies.Count);

            // The enemies stop short of the hero and wait to be drawn.
            yield return WaitFor(() => Lesson.Enemies[0].Speed == 0f, 15f, "the enemy to stop and wait");
            Assert.Greater(Lesson.Enemies[0].Distance, _game.Hero.Radius + Lesson.Enemies[0].Radius);
            Assert.AreEqual(3, _game.Hp);

            yield return DrawSymbol(SymbolId.Horizontal);
            yield return WaitForStep(LessonStep.Multi);
            StringAssert.StartsWith("2 / 4", View.StepText);
            Assert.AreEqual(4, Lesson.Enemies.Count);
            yield return DrawSymbol(SymbolId.Vertical);
            yield return null;
            Assert.AreEqual(3, Lesson.MostAtOnce, "one stroke took the three with that symbol");
            Assert.AreEqual(LessonStep.Multi, Lesson.Step, "the other one is still there");
            yield return DrawSymbol(SymbolId.Horizontal);

            yield return WaitForStep(LessonStep.Damage);
            StringAssert.StartsWith("3 / 4", View.StepText);
            Assert.IsFalse(Lesson.GuideSymbol.HasValue, "nothing to draw here");
            yield return WaitFor(() => _game.Hp == 2, 10f, "the hit");
            Assert.AreEqual(2, Object.FindAnyObjectByType<GameHud>().HpShown);
            Assert.AreEqual(LessonStep.Damage, Lesson.Step);

            yield return WaitForStep(LessonStep.Armor);
            StringAssert.StartsWith("4 / 4", View.StepText);
            var armored = Lesson.Enemies[0];
            Assert.IsTrue(armored.IsArmored);
            Assert.AreEqual(3, armored.ArmorLeft);
            foreach (var symbol in new[] { SymbolId.Horizontal, SymbolId.Vertical, SymbolId.Caret })
            {
                Assert.AreEqual(symbol, Lesson.GuideSymbol, "the guide follows the outer plate");
                yield return DrawSymbol(symbol);
                yield return null;
            }
            yield return WaitForStep(LessonStep.Done);
            Assert.IsTrue(View.DoneShown);
            Assert.AreEqual(Texts.StartGame, TextOf("Lesson Done Panel/Done Button/Text"));
            Assert.IsTrue(PlayerProgress.Current.HasSeenIntro(PlayerProgress.TutorialIntro), "played through is remembered");
            Relaunch();
            Assert.IsTrue(PlayerProgress.Current.HasSeenIntro(PlayerProgress.TutorialIntro), "and saved");

            yield return Click("Lesson Done Panel/Done Button");
            yield return WaitForScene(SceneFlow.GameScene);
            Assert.IsFalse(_game.InLesson);
            Assert.AreEqual(1, _game.StageNumber);
            Assert.AreEqual(GameState.Playing, _game.State, "the symbol drawn in the tutorial needs no second demonstration");
        }

        [UnityTest]
        public IEnumerator TheTutorialNeverEndsTheGame()
        {
            SceneFlow.LoadTutorial(1);
            yield return WaitForScene(SceneFlow.GameScene);
            Time.captureDeltaTime = 1f / 30f;
            for (int i = 0; i < 4; i++)
            {
                SpawnAround(SymbolId.Z, 90f * i, 1.5f, 4f);
                yield return WaitFor(() => !_game.IsInvulnerable && _game.Enemies.Count == 1, 5f, "the hit to pass");
            }
            Assert.AreEqual(1, _game.Hp, "hits stop at 1 HP");
            Assert.AreEqual(GameState.Playing, _game.State);
        }

        [UnityTest]
        public IEnumerator SkipLeavesAtOnceWithoutCountingItAsPlayed()
        {
            yield return OpenTitle();
            yield return Click("Main Menu/Settings Button");
            Assert.AreEqual(Texts.PlayTutorial, TextOf("Settings/Tutorial Button/Text"));
            yield return Click("Settings/Tutorial Button");
            yield return WaitForScene(SceneFlow.GameScene);
            Assert.IsTrue(_game.InLesson);
            Assert.IsNull(Lesson.ThenStage, "from the settings, it goes back there");
            Assert.AreEqual(Texts.Skip, TextOf("Lesson/Skip Button/Text"));

            yield return Click("Lesson/Skip Button");
            yield return WaitForScene(SceneFlow.TitleScene);
            Assert.AreEqual(TitlePage.Settings, Object.FindAnyObjectByType<TitleScreen>().Page);
            Assert.IsFalse(PlayerProgress.Current.HasSeenIntro(PlayerProgress.TutorialIntro));

            // Skipping from Play goes on to the game.
            _title = Object.FindAnyObjectByType<TitleScreen>();
            yield return Click("Settings/Back Button");
            yield return PressPlay(true);
            yield return WaitForScene(SceneFlow.GameScene);
            yield return Click("Lesson/Skip Button");
            Assert.IsTrue(SceneFlow.IsLoading);
            yield return WaitForScene(SceneFlow.GameScene);
            Assert.IsFalse(_game.InLesson);
            Assert.AreEqual(1, _game.StageNumber);
        }

        [UnityTest]
        public IEnumerator PauseOffersToRestartOrQuitTheTutorial()
        {
            SceneFlow.LoadTutorial(1);
            yield return WaitForScene(SceneFlow.GameScene);
            Time.captureDeltaTime = 1f / 30f;
            yield return DrawSymbol(SymbolId.Horizontal);
            yield return WaitForStep(LessonStep.Multi);

            yield return PressBack();
            Assert.AreEqual(GameState.Paused, _game.State);
            Assert.IsNull(GameObject.Find("Pause Panel/Retry Button"));
            Assert.IsNull(GameObject.Find("Pause Panel/Stages Button"));
            Assert.AreEqual(Texts.RestartTutorial, TextOf("Pause Panel/Restart Tutorial Button/Text"));
            Assert.AreEqual(Texts.QuitTutorial, TextOf("Pause Panel/Quit Tutorial Button/Text"));

            yield return Click("Pause Panel/Restart Tutorial Button");
            Assert.AreEqual(GameState.Playing, _game.State);
            Assert.AreEqual(LessonStep.Draw, Lesson.Step, "back to the first step");
            Assert.AreEqual(1, Lesson.Enemies.Count);

            _game.Pause();
            yield return Click("Pause Panel/Quit Tutorial Button");
            Assert.IsTrue(SceneFlow.IsLoading, "leaving the tutorial");
            yield return WaitForScene(SceneFlow.GameScene);
            Assert.IsFalse(_game.InLesson);
            Assert.AreEqual(1, _game.StageNumber);
            Assert.AreEqual(GameState.Tutorial, _game.State, "on to stage 1, not paused");
        }
    }
}
