using System.Collections;
using System.Linq;
using System.Text.RegularExpressions;
using MarkSlash.Flow;
using MarkSlash.Gameplay;
using MarkSlash.Input;
using MarkSlash.Progress;
using MarkSlash.Stages;
using MarkSlash.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace MarkSlash.Tests
{
    public class AppLifecycleTests : GameTestBase
    {
        StrokeInput Stroke => Object.FindAnyObjectByType<StrokeInput>();
        GameObject PausePanel => Object.FindAnyObjectByType<GameHud>().transform.Find("Safe Area/Pause Panel").gameObject;

        IEnumerator BeginStroke(Vector3 from, Vector3 to)
        {
            Move(_mouse.position, ToScreen(from));
            yield return null;
            Press(_mouse.leftButton);
            yield return null;
            Move(_mouse.position, ToScreen(to));
            yield return null;
        }

        [UnityTest]
        public IEnumerator GoingToTheBackgroundMidStrokePausesAndDropsTheStroke()
        {
            yield return LoadMain();
            UseIdleStage(SymbolId.Horizontal);
            var enemy = SpawnAround(SymbolId.Horizontal, 0f, 6f);
            yield return BeginStroke(new Vector3(-3f, -3f), new Vector3(3f, -3f));
            Assert.IsTrue(Stroke.IsDrawing);

            _game.SendMessage("OnApplicationPause", true);
            Assert.AreEqual(GameState.Paused, _game.State);
            Assert.AreEqual(0f, Time.timeScale);
            Assert.IsFalse(Stroke.IsDrawing, "the half-drawn stroke is dropped");
            Assert.IsTrue(PausePanel.activeSelf);

            // Coming back with the finger lifted: the dropped stroke does nothing.
            _game.SendMessage("OnApplicationPause", false);
            Release(_mouse.leftButton);
            yield return null;
            Assert.AreEqual(GameState.Paused, _game.State, "coming back keeps the pause until the player resumes");
            Assert.AreEqual(0, _game.MissCount);
            _game.Resume();
            yield return null;
            Assert.AreEqual(GameState.Playing, _game.State);
            Assert.IsTrue(enemy != null && _game.Enemies.Contains(enemy), "the dropped stroke defeated nothing");

            yield return DrawSymbol(SymbolId.Horizontal);
            Assert.AreEqual(0, CountOf(SymbolId.Horizontal), "drawing works again after resuming");
        }

        [UnityTest]
        public IEnumerator LosingFocusPausesTheTutorial()
        {
            yield return LoadMain();
            Assert.AreEqual(GameState.Tutorial, _game.State);
            _game.SendMessage("OnApplicationFocus", false);
            Assert.AreEqual(GameState.Paused, _game.State);
            _game.SendMessage("OnApplicationFocus", true);
            Assert.AreEqual(GameState.Paused, _game.State);
            _game.Resume();
            Assert.AreEqual(GameState.Tutorial, _game.State);
            Assert.AreEqual(SymbolId.Horizontal, _game.TutorialSymbol);
        }

        [UnityTest]
        public IEnumerator GoingToTheBackgroundWhilePausedOrOnAResultScreenChangesNothing()
        {
            yield return LoadMain();
            UseIdleStage(SymbolId.Horizontal);
            _game.Pause();
            _game.SendMessage("OnApplicationPause", true);
            _game.SendMessage("OnApplicationFocus", false);
            Assert.AreEqual(GameState.Paused, _game.State);
            _game.Resume();
            Assert.AreEqual(GameState.Playing, _game.State, "one resume is enough");
            Assert.AreEqual(1f, Time.timeScale);

            _game.ForceClear();
            _game.SendMessage("OnApplicationPause", true);
            Assert.AreEqual(GameState.Cleared, _game.State);
            Assert.IsFalse(PausePanel.activeSelf);
        }

        // A save that fails in a way nobody planned for must not stop the clear screen.
        [UnityTest]
        public IEnumerator ClearScreenAppearsWhenSavingFails()
        {
            yield return LoadMain();
            UseIdleStage(SymbolId.Horizontal);
            string badPath = Application.temporaryCachePath + "/bad\0name/progress.json";
            PlayerProgress.Current = new PlayerProgress(badPath, new SaveData());

            LogAssert.Expect(LogType.Warning, new Regex("Could not save progress"));
            _game.ForceClear();
            Assert.AreEqual(GameState.Cleared, _game.State);
            var hud = Object.FindAnyObjectByType<GameHud>();
            Assert.IsTrue(hud.ClearRetryButton.gameObject.activeInHierarchy, "the clear screen is up");
            Assert.AreEqual(3, hud.ClearStars);
            Assert.IsTrue(PlayerProgress.Current.IsCleared(2), "the clear still counts for this session");

            // Starting a further stage saves too; it must still start.
            LogAssert.Expect(LogType.Warning, new Regex("Could not save progress"));
            _game.LoadStage(3);
            Assert.AreEqual(3, _game.StageNumber);
            Assert.AreEqual(GameState.Playing, _game.State);
            yield return null;
        }

        // Stage 101 onwards is built while the clear screen is up, so Next does not stall.
        [UnityTest]
        public IEnumerator NextGeneratedStageIsBuiltDuringTheClearScreen()
        {
            yield return LoadMain();
            var db = _game.Database;
            db.ClearGenerated();
            PlayerProgress.Current.RecordClear(99, 3, 0);
            _game.LoadStage(100);
            Assert.AreEqual(GameState.Playing, _game.State);
            Assert.IsFalse(db.IsReady(101));
            _game.ForceClear();
            yield return WaitFor(() => db.IsReady(101), 30f, "stage 101 to be built");

            var watch = System.Diagnostics.Stopwatch.StartNew();
            _game.NextStage();
            TestContext.WriteLine($"Next to stage 101: {watch.Elapsed.TotalMilliseconds:0.0} ms");
            Assert.AreEqual(101, _game.StageNumber);
            Assert.AreEqual(GameState.Playing, _game.State);
            Assert.AreEqual(StageGenerator.Generate(db.Endless.Evaluate(101)).Fingerprint(), db.Get(101).ToContent().Fingerprint());
            db.ClearGenerated();
        }

        // Jumping straight to a far stage from the stage select, with nothing prepared.
        [UnityTest]
        public IEnumerator StagesPast100CanBeEnteredDirectly([Values(101, 1000)] int stage)
        {
            PlayerProgress.Current.RecordClear(stage - 1, 3, 0);
            var watch = System.Diagnostics.Stopwatch.StartNew();
            Assert.IsTrue(SceneFlow.LoadGame(stage));
            yield return WaitForScene(SceneFlow.GameScene);
            TestContext.WriteLine($"Scene with stage {stage} ready in {watch.Elapsed.TotalMilliseconds:0} ms");
            Assert.AreEqual(stage, _game.StageNumber);
            Assert.AreEqual(GameState.Playing, _game.State, "no new symbols past 100, so no tutorial");
            Assert.IsNotNull(_game.Stage);
            Assert.AreEqual(stage % 10 == 0, _game.Stage.HasBoss);
            Time.captureDeltaTime = 1f / 30f;
            yield return WaitFor(() => _game.Enemies.Count > 0 || _game.CurrentBoss != null, 30f, "the first enemy");
            Time.captureDeltaTime = 0f;
            _game.Database.ClearGenerated();
        }
    }
}
