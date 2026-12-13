using System.Collections;
using System.Linq;
using MarkSlash.Gameplay;
using MarkSlash.Progress;
using MarkSlash.Stages;
using MarkSlash.UI;
using MarkSlash.View;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace MarkSlash.Tests
{
    public class TallScreenTests : GameTestBase
    {
        RenderTexture _target;

        // Renders the game into a 20:9 target, as a tall phone screen would show it.
        IEnumerator UseScreen(int width, int height)
        {
            _target = new RenderTexture(width, height, 24);
            foreach (var c in Object.FindObjectsByType<Camera>(FindObjectsInactive.Exclude))
                c.targetTexture = _target;
            _camera.GetComponent<PortraitViewport>().Apply();
            Canvas.ForceUpdateCanvases();
            yield return null;
            yield return null;
        }

        public override void TearDown()
        {
            foreach (var c in Object.FindObjectsByType<Camera>(FindObjectsInactive.Exclude))
                c.targetTexture = null;
            if (_target != null)
            {
                _target.Release();
                Object.Destroy(_target);
                _target = null;
            }
            base.TearDown();
        }

        [UnityTest]
        public IEnumerator EnemiesArriveOnTheDesignedBeatOnATallScreen()
        {
            yield return LoadMain();
            yield return UseScreen(1080, 2400);
            var arena = _game.Arena;
            var designed = Arena.Reference;
            Assert.AreEqual(10f, arena.halfHeight, 0.01f);
            Assert.Greater(arena.SpawnDistance, designed.SpawnDistance + 1.5f);

            _game.LoadStage(5);
            var data = _game.Database.Get(5);
            var before = data.Spawns.Select(s => s.time + designed.SpawnDistance / s.speed).OrderBy(t => t).ToList();
            var after = _game.Stage.Spawns.Select(s => s.time + arena.SpawnDistance / s.speed).OrderBy(t => t).ToList();
            float lead = after[0] - before[0];
            Assert.GreaterOrEqual(lead, 0f);
            for (int i = 0; i < before.Count; i++)
                Assert.AreEqual(before[i] + lead, after[i], 1e-3f, $"arrival {i}");

            // The first enemy really is spawned at the far edge and reaches the hero on time.
            Time.captureDeltaTime = 1f / 30f;
            var first = _game.Stage.Spawns[0];
            yield return WaitFor(() => _game.Enemies.Count > 0, 30f, "the first enemy");
            var enemy = _game.Enemies[0];
            Assert.AreEqual(arena.SpawnDistance, enemy.transform.position.magnitude, first.speed * 0.1f);
        }

        [UnityTest]
        public IEnumerator TutorialTextSitsBelowTheGuideOnAnyScreen([Values(720, 1080)] int width)
        {
            int height = width == 720 ? 1280 : 2400;
            yield return LoadMain();
            Assert.AreEqual(GameState.Tutorial, _game.State);
            var hud = Object.FindAnyObjectByType<GameHud>();
            Assert.IsTrue(hud.RulesShown, "stage 1 explains the rules");
            var guide = GameObject.Find("Tutorial Guide").transform;
            var message = hud.transform.Find("Safe Area/Tutorial/Text/Message").GetComponent<Text>();
            var rules = hud.transform.Find("Safe Area/Tutorial/Text/Rules").GetComponent<Text>();

            string name = width == 720 ? "tutorial_stage1_9x16" : "tutorial_stage1_20x9";
            yield return Screenshots.Capture(_camera, name, width, height, null, tex =>
            {
                float guideBottom = _camera.WorldToScreenPoint(guide.position - new Vector3(0f, 1.25f, 0f)).y;
                float heroTop = _camera.WorldToScreenPoint(_game.Hero.transform.position + new Vector3(0f, _game.Hero.Radius, 0f)).y;
                float messageTop = Top(message), messageBottom = Bottom(message);
                float rulesTop = Top(rules), rulesBottom = Bottom(rules);
                TestContext.WriteLine($"{width}x{height}: guide bottom {guideBottom:0}, message {messageTop:0}-{messageBottom:0}, rules {rulesTop:0}-{rulesBottom:0}, hero top {heroTop:0}");
                Assert.Less(messageTop, guideBottom, "the message is below the guide");
                Assert.LessOrEqual(rulesTop, messageBottom + 1f, "the rules are below the message");
                Assert.Greater(rulesBottom, heroTop, "the rules stay above the hero");
            });

            // Later tutorials only ask for the symbol.
            yield return DrawSymbol(SymbolId.Horizontal);
            PlayerProgress.Current.RecordClear(1, 3, 0);
            _game.LoadStage(2);
            Assert.AreEqual(GameState.Tutorial, _game.State);
            Assert.IsFalse(hud.RulesShown);
            Assert.IsTrue(message.gameObject.activeInHierarchy);
        }

        float Top(Graphic g) => Corner(g, 1);
        float Bottom(Graphic g) => Corner(g, 0);

        float Corner(Graphic g, int index)
        {
            var corners = new Vector3[4];
            g.rectTransform.GetWorldCorners(corners);
            return RectTransformUtility.WorldToScreenPoint(_camera, corners[index]).y;
        }
    }
}
