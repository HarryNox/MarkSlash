using System.Collections;
using System.IO;
using MarkSlash.Flow;
using MarkSlash.Gameplay;
using MarkSlash.Progress;
using MarkSlash.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MarkSlash.Tests
{
    // The temporary stage picker for tuning: from a first launch it reaches stage 100 and the
    // generated stages past it, without writing anything to the real save; switched off it
    // leaves no trace on the screen and no way into a locked stage.
    public class DebugStagesTests : GameTestBase
    {
        TitleScreen _title;

        public override void TearDown()
        {
            DebugStages.OverrideForTests = null;
            DebugStages.End();
            base.TearDown();
        }

        IEnumerator OpenStageSelect()
        {
            SceneManager.LoadScene(SceneFlow.TitleScene);
            yield return WaitForScene(SceneFlow.TitleScene);
            _title = Object.FindAnyObjectByType<TitleScreen>();
            Assert.IsNotNull(_title);
            yield return Click("Main Menu/Stage Select Button");
            Assert.AreEqual(TitlePage.StageSelect, _title.Page);
        }

        DebugStagePicker Picker => _title.StageSelect.GetComponentInChildren<DebugStagePicker>(true);

        IEnumerator PlayThroughPicker(int stage)
        {
            var picker = Picker;
            Assert.IsNotNull(picker, "the picker is on the stage select screen");
            Assert.IsTrue(picker.OpenButton.gameObject.activeInHierarchy);
            yield return Click(picker.OpenButton);
            Assert.IsTrue(picker.IsOpen);
            picker.SetStage(stage);
            Assert.AreEqual(stage, picker.Stage);
            yield return Click(picker.PlayButton);
            yield return WaitForScene(SceneFlow.GameScene);
        }

        [UnityTest]
        public IEnumerator FirstLaunchReachesTheLastFixedStageAndBeyondWithoutTouchingTheSave()
        {
            DebugStages.OverrideForTests = true;
            var real = PlayerProgress.Current;
            yield return OpenStageSelect();
            Assert.IsFalse(_title.StageSelect.CellFor(2).Selectable, "a first launch has only stage 1 open");

            var picker = Picker;
            yield return Click(picker.OpenButton);
            Assert.AreEqual(DebugStages.DefaultStage, picker.Stage, "opens on the last fixed stage");
            yield return Screenshots.Capture(_camera, "debug_stage_picker", 720, 1280);
            yield return Click(picker.CloseButton);
            Assert.IsFalse(picker.IsOpen);

            yield return PlayThroughPicker(100);
            Assert.AreEqual(100, _game.StageNumber);
            Assert.AreEqual(GameState.Playing, _game.State, "no explanations in the way");
            Assert.IsTrue(DebugStages.Active);
            Assert.AreNotSame(real, PlayerProgress.Current, "plays on a throwaway save");
            yield return new WaitForSeconds(2f);
            yield return Screenshots.Capture(_camera, "debug_stage_100", 720, 1280);

            // Whatever happens in the debug run stays in the throwaway save.
            PlayerProgress.Current.RecordClear(100, 3, 99999);
            PlayerProgress.Current.Save();

            _game.GoToStageSelect();
            yield return WaitForScene(SceneFlow.TitleScene);
            _title = Object.FindAnyObjectByType<TitleScreen>();
            Assert.IsFalse(DebugStages.Active);
            Assert.AreSame(real, PlayerProgress.Current, "the real save is back on the title screen");
            Assert.AreEqual(0, real.ClearedCount);
            Assert.AreEqual(1, real.UnlockedThrough);
            Assert.IsFalse(File.Exists(_savePath), "nothing was written to the real save file");
            Assert.IsFalse(_title.StageSelect.CellFor(2).Selectable);

            yield return PlayThroughPicker(DebugStages.MaxStage);
            Assert.AreEqual(DebugStages.MaxStage, _game.StageNumber, "generated stages past 100 too");
            Assert.AreEqual(GameState.Playing, _game.State);
            Relaunch();
            Assert.AreEqual(0, PlayerProgress.Current.ClearedCount);
        }

        [UnityTest]
        public IEnumerator PickerKeepsTheStageInRange()
        {
            DebugStages.OverrideForTests = true;
            yield return OpenStageSelect();
            var picker = Picker;
            picker.SetStage(0);
            Assert.AreEqual(1, picker.Stage);
            picker.SetStage(DebugStages.MaxStage + 1);
            Assert.AreEqual(DebugStages.MaxStage, picker.Stage);
            yield return Click(picker.OpenButton);
            picker.SetStage(150);
            yield return Click(GameObject.Find("Debug Stage Panel/Step -100").GetComponent<UnityEngine.UI.Button>());
            Assert.AreEqual(50, picker.Stage);
            yield return Click(GameObject.Find("Debug Stage Panel/Preset 300").GetComponent<UnityEngine.UI.Button>());
            Assert.AreEqual(300, picker.Stage);
            yield return PressBack();
            Assert.AreEqual(TitlePage.Main, _title.Page);
            Assert.IsFalse(picker.IsOpen, "leaving the screen closes the panel");
        }

        [UnityTest]
        public IEnumerator SwitchedOffThereIsNoPickerAndNoWayIntoALockedStage()
        {
            DebugStages.OverrideForTests = false;
            yield return OpenStageSelect();
            Assert.IsNull(Picker);
            Assert.IsNull(GameObject.Find("Debug Stage Button"));
            Assert.IsNull(DebugStagePicker.Attach(_title.StageSelect), "cannot be added while off");

            Assert.IsFalse(DebugStages.Begin(100));
            Assert.IsFalse(DebugStages.Active);
            yield return null;
            yield return null;
            Assert.AreEqual(SceneFlow.TitleScene, SceneManager.GetActiveScene().name);
            Assert.IsFalse(SceneFlow.IsLoading);
        }
    }
}
